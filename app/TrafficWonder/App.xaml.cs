using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace TrafficWonder;

public partial class App : Application
{
    public static string CrashLogPath => Path.Combine(AppPaths.DataDir, "crash.log");

    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += OnUnhandled;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(CrashLogPath)!);
                File.AppendAllText(CrashLogPath, $"[{DateTime.Now:u}] FATAL {args.ExceptionObject}\r\n");
            }
            catch { /* ignore */ }
        };
        if (e.Args.Length >= 2 && e.Args[0] == "--shot")
        {
            SelfTest.RunShots(e.Args[1], e.Args.Length >= 3 ? e.Args[2] : null);
            Shutdown(0);
            return;
        }
        if (e.Args.Length >= 2 && e.Args[0] == "--selftest")
        {
            SelfTest.RunSelfTest(e.Args[1]);
            Shutdown(0);
            return;
        }
        if (e.Args.Length >= 2 && e.Args[0] == "--uitest")
        {
            SelfTest.RunUiTest(e.Args[1]);
            Shutdown(0);
            return;
        }
        base.OnStartup(e);
    }

    private void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(CrashLogPath)!);
            File.AppendAllText(CrashLogPath, $"[{DateTime.Now:u}] {e.Exception}\r\n");
        }
        catch { /* ignore */ }
        MessageBox.Show(
            "Traffic Wonder hit an unexpected error and will close.\n\n" + e.Exception.Message +
            "\n\nDetails were written to:\n" + CrashLogPath,
            "Traffic Wonder", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
        Shutdown(1);
    }
}
