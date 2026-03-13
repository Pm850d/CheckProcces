using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using CheckProcces.Desktop.ViewModels;

namespace CheckProcces.Desktop.Views;

public partial class MainWindow : Window
{
    private readonly DispatcherTimer _refreshTimer;

    public MainWindow(MainWindowViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;

        _refreshTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(3)
        };
        _refreshTimer.Tick += RefreshTimer_OnTick;

        Loaded += MainWindow_OnLoaded;
        Closed += MainWindow_OnClosed;
    }

    private MainWindowViewModel ViewModel => (MainWindowViewModel)DataContext;

    private async void MainWindow_OnLoaded(object sender, RoutedEventArgs e)
    {
        await ViewModel.InitializeAsync();
        _refreshTimer.Start();
    }

    private async void RefreshTimer_OnTick(object? sender, EventArgs e)
    {
        await ViewModel.RefreshAsync(ViewModel.HasSelection);
    }

    private void MainWindow_OnClosed(object? sender, EventArgs e)
    {
        _refreshTimer.Stop();
        ViewModel.Dispose();
    }

    private void TitleBar_OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            return;
        }

        DragMove();
    }

    private void MinimizeButton_OnClick(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void CloseButton_OnClick(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
