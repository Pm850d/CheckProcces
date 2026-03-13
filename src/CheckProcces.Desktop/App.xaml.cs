using System.Windows;
using CheckProcces.Core.Services;
using CheckProcces.Desktop.ViewModels;
using CheckProcces.Desktop.Views;
using CheckProcces.Infrastructure.Services;

namespace CheckProcces.Desktop;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        IProcessMonitorService processMonitorService = new WindowsProcessMonitorService();
        IShellNavigationService shellNavigationService = new WindowsShellNavigationService();

        var mainWindow = new MainWindow(new MainWindowViewModel(processMonitorService, shellNavigationService));
        MainWindow = mainWindow;
        mainWindow.Show();
    }
}
