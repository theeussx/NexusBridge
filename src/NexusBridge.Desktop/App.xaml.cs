using System.IO;
using System.Windows;
using NexusBridge.Abstractions;
using NexusBridge.Core;
using NexusBridge.Infrastructure;

namespace NexusBridge.Desktop;

public partial class App : Application
{
    private Mutex? _instance;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _instance = new Mutex(false, @"Local\NexusBridge.Desktop", out var firstInstance);
        if (!firstInstance)
        {
            MessageBox.Show("O Nexus Bridge já está aberto nesta sessão.", "Nexus Bridge");
            Shutdown();
            return;
        }

        var logPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "NexusBridge", "logs", "session.jsonl");
        var log = new StructuredLog(logPath);
        var supervisor = new ProcessSupervisor(log);
        var host = new WindowsAdbHost(supervisor, log, Environment.GetEnvironmentVariable("NEXUSBRIDGE_ADB"),
            Environment.GetEnvironmentVariable("NEXUSBRIDGE_ADB_VERSION") ?? "37.0.3-16887417");
        var adb = new AdbManager(host, log);
        var engines = new EngineController(supervisor, log, adb, EngineAdapters.Configure());
        var session = new ConnectionSession(adb, engines, log);
        log.Write(LogLevel.Info, "Nexus Bridge", "started", "Dashboard iniciado.");
        MainWindow = new MainWindow(session, supervisor, log, logPath);
        MainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _instance?.Dispose();
        base.OnExit(e);
    }
}
