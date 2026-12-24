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

        var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NexusBridge");
        var logPath = Path.Combine(data, "logs", "session.jsonl");
        var log = new StructuredLog(logPath);
        var supervisor = new ProcessSupervisor(log);
        var host = new WindowsAdbHost(supervisor, log, ComponentPath("NEXUSBRIDGE_ADB", "platform-tools", "adb.exe"),
            Environment.GetEnvironmentVariable("NEXUSBRIDGE_ADB_VERSION") ?? "37.0.3-16887417");
        var adb = new AdbManager(host, log);
        var engines = new EngineController(supervisor, log, adb, EngineAdapters.Configure());
        var display = new DisplaySession(supervisor, new AdbForwardBroker(adb, host, log), log,
            ComponentPath("NEXUSBRIDGE_DISPLAY_CLI", "workers", "display", "usethatscreen-win.exe"),
            Path.Combine(data, "display", "host.json"));
        var worker = ComponentPath("NEXUSBRIDGE_CAPTURE_WORKER", "workers", "capture", "nexus-capture.exe");
        var jar = Environment.GetEnvironmentVariable("NEXUSBRIDGE_SCRCPY_SERVER");
        if (jar is null && worker is not null && Path.IsPathFullyQualified(worker))
            jar = Path.Combine(Path.GetDirectoryName(worker)!, "scrcpy-server");
        var cameraDll = Environment.GetEnvironmentVariable("NEXUSBRIDGE_CAMERA_DLL") ??
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "NexusBridge", "NexusCamera.dll");
        var capture = new CaptureSession(supervisor, new ScrcpySessionBroker(adb, host,
            new PinnedScrcpyArtifact(jar), log), log, worker, cameraDll, CameraRegistration.IsRegistered);
        var session = new ConnectionSession(adb, engines, log, display, capture);
        log.Write(LogLevel.Info, "Nexus Bridge", "started", "Dashboard iniciado.");
        MainWindow = new MainWindow(session, supervisor, log, logPath);
        MainWindow.Show();
    }

    private static string? ComponentPath(string variable, params string[] relativePath)
    {
        var configured = Environment.GetEnvironmentVariable(variable);
        if (configured is not null)
            return configured;

        var packaged = Path.Combine(AppContext.BaseDirectory, Path.Combine(relativePath));
        return File.Exists(packaged) ? packaged : null;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _instance?.Dispose();
        base.OnExit(e);
    }
}
