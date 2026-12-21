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

    private async void OnRetry(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: EngineId engine })
            await RunAsync(token => _session.RetryAsync(engine, token));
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
