using System.Threading;
using System.Windows;

namespace PebbleDock;

public partial class App : Application
{
    private Mutex? instance;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        instance = new Mutex(true, @"Local\PebbleDock.C8609601", out var first);
        if (!first)
        {
            Shutdown();
            return;
        }

        MainWindow = new DockWindow();
        MainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        instance?.Dispose();
        base.OnExit(e);
    }
}
