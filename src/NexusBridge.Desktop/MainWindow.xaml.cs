using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using NexusBridge.Abstractions;
using NexusBridge.Core;
using NexusBridge.Infrastructure;

namespace NexusBridge.Desktop;

public partial class MainWindow : Window
{
    private readonly ConnectionSession _session;
    private readonly ProcessSupervisor _supervisor;
    private readonly IEventLog _log;
    private readonly Dashboard _dashboard;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private bool _busy;
    private bool _polling;
    private bool _closing;
    private bool _closed;

    public MainWindow(ConnectionSession session, ProcessSupervisor supervisor, IEventLog log, string logPath)
    {
        _session = session;
        _supervisor = supervisor;
        _log = log;
        _dashboard = new Dashboard(logPath);
        InitializeComponent();
        DataContext = _dashboard;
        RefreshIdleMonitorControl();
        Closing += OnClosing;
        _timer.Tick += OnTick;
        _timer.Start();
        UpdateDashboard();
    }

    private async void OnDiscover(object sender, RoutedEventArgs e) =>
        await RunAsync(token => _session.DiscoverAsync(token));

    private async void OnConnect(object sender, RoutedEventArgs e)
    {
        if (_dashboard.SelectedDevice is { } item)
            await RunAsync(token => _session.ConnectAsync(item.Device.Serial, token));
    }

    private async void OnDisconnect(object sender, RoutedEventArgs e) =>
        await RunAsync(token => _session.DisconnectAsync(token));

    private async void OnStartDisplay(object sender, RoutedEventArgs e)
    {
        var audio = _dashboard.AudioEnabled;
        var codec = (DisplayCodec)VideoCodec.SelectedIndex;
        var matchResolution = MatchVirtualResolution.IsChecked == true;
        var manageVirtualMonitor = ManageVirtualMonitor.IsChecked == true;
        await RunAsync(token => _session.StartDisplayAsync(audio, token, codec, matchResolution, manageVirtualMonitor));
    }

    private async void OnStopDisplay(object sender, RoutedEventArgs e) =>
        await RunAsync(token => _session.StopDisplayAsync(token));

    private async void OnConfigureIdleMonitor(object sender, RoutedEventArgs e)
    {
        var detach = !_session.UsesSavedIdleMonitorConfiguration;
        var message = detach
            ? "Salvar no Windows a configuração que deixa o MttVDD dedicado desligado após reiniciar? A tela física permanece ativa. O Nexus reativa a saída virtual durante as próximas sessões de tela."
            : "Salvar no Windows a configuração que mantém o MttVDD ligado mesmo com o Nexus fechado?";
        if (MessageBox.Show(this, message, "Monitor virtual", MessageBoxButton.YesNo, MessageBoxImage.Question,
            MessageBoxResult.No) != MessageBoxResult.Yes)
            return;

        await RunAsync(token => _session.ConfigureIdleVirtualMonitorAsync(detach, token));
        RefreshIdleMonitorControl();
    }

    private void RefreshIdleMonitorControl()
    {
        var saved = _session.UsesSavedIdleMonitorConfiguration;
        ManageVirtualMonitor.IsChecked = saved;
        ConfigureIdleMonitor.Content = saved ? "Restaurar MttVDD ao iniciar o Windows" :
            "Manter MttVDD desligado após reiniciar";
    }

    private async void OnCaptureToggle(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string action }) return;
        var engine = action.StartsWith("camera", StringComparison.Ordinal) ? EngineId.Camera : EngineId.Audio;
        var start = action.EndsWith("start", StringComparison.Ordinal);
        var facing = CameraLens.SelectedIndex == 1 ? CameraFacing.Front : CameraFacing.Back;
        var gain = _dashboard.Gain;
        await RunAsync(token => _session.ChangeCaptureAsync(engine, start, facing, gain, token));
    }

    private async void OnMicGainChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!IsLoaded || _closing) return;
        var gain = (int)e.NewValue;
        _dashboard.Gain = gain;
        await _session.SetMicrophoneGainAsync(gain, _lifetime.Token);
    }

    private async void OnPairing(object sender, RoutedEventArgs e)
    {
        if (_dashboard.PairingCode is { } code && sender is Button button)
            await RunAsync(token => _session.ConfirmPairingAsync(code, Equals(button.Tag, "confirm"), token));
    }

    private async void OnTick(object? sender, EventArgs e)
    {
        UpdateDashboard();
        if (_busy || _polling || _closing)
            return;

        _polling = true;
        try
        {
            await Task.Run(() => _session.MonitorAsync(_lifetime.Token));
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested) { }
        catch (Exception exception)
        {
            _log.Write(LogLevel.Error, "Dashboard", "monitor_error", exception.Message);
        }
        finally
        {
            _polling = false;
            if (!_closing)
                UpdateDashboard();
        }
    }

    private async Task RunAsync(Func<CancellationToken, Task> action)
    {
        if (_busy || _closing)
            return;

        _busy = true;
        _dashboard.SetBusy(true);
        try
        {
            await Task.Run(() => action(_lifetime.Token));
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested) { }
        catch (Exception exception)
        {
            _log.Write(LogLevel.Error, "Dashboard", "command_error", exception.Message);
        }
        finally
        {
            _busy = false;
            _dashboard.SetBusy(false);
            if (!_closing)
                UpdateDashboard();
        }
    }

    private void UpdateDashboard()
    {
        if (_dashboard.Update(_session.Snapshot(), _log.Snapshot()) && LogList.Items.Count != 0)
            LogList.ScrollIntoView(LogList.Items[^1]);
    }

    private async void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_closed)
            return;

        e.Cancel = true;
        if (_closing)
            return;

        _closing = true;
        _timer.Stop();
        await _lifetime.CancelAsync();
        try
        {
            await _session.DisconnectAsync();
            await _supervisor.DisposeAsync();
        }
        catch (Exception exception)
        {
            _log.Write(LogLevel.Error, "Dashboard", "shutdown_error", exception.Message);
        }
        finally
        {
            _closed = true;
            Close();
        }
    }
}
