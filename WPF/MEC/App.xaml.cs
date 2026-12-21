using MEC.Core;
using Microsoft.Extensions.Logging;
using System.Windows;
using System.Windows.Threading;

namespace MEC;

/// <summary>
///     Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += App_DispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;
        TaskScheduler.UnobservedTaskException += TaskScheduler_UnobservedTaskException;

        AppHost.shared.Startup();

        var mainWindow = new MainView();
        mainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        AppHost.shared.Shutdown();

        base.OnExit(e);
    }

    private void App_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        AppHost.shared.GetLogger<App>().LogCritical(e.Exception, "Unhandled exception on the UI thread. Shutting down.");
        e.Handled = true;
        Shutdown(1);
    }

    private void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        // The runtime terminates the process once this handler returns.
        AppHost.shared.GetLogger<App>().LogCritical(e.ExceptionObject as Exception, "Unhandled exception on a background thread. Shutting down.");
    }

    private void TaskScheduler_UnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        // Raised on the finalizer thread, so marshal the shutdown to the UI thread.
        AppHost.shared.GetLogger<App>().LogCritical(e.Exception, "Unobserved task exception. Shutting down.");
        e.SetObserved();
        Dispatcher.InvokeAsync(() => Shutdown(1));
    }
}