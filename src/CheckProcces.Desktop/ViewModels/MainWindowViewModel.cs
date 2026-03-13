using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Data;
using CheckProcces.Core.Models;
using CheckProcces.Core.Services;
using CheckProcces.Desktop.Commands;

namespace CheckProcces.Desktop.ViewModels;

public sealed class MainWindowViewModel : ViewModelBase, IDisposable
{
    private readonly IProcessMonitorService _processMonitorService;
    private readonly IShellNavigationService _shellNavigationService;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private readonly RelayCommand _openContainingFolderCommand;
    private readonly RelayCommand _showInExplorerCommand;
    private readonly RelayCommand _copyPathCommand;
    private string _searchQuery = string.Empty;
    private string _statusLine = "ready";
    private ProcessSummary? _selectedProcess;
    private ProcessNetworkSnapshot _network = new();
    private ProcessDiskDetails _disk = new();
    private VideoSnapshot _video = new();
    private ProcessThreadSnapshot _threads = new();
    private ProcessFileSnapshot _files = new();
    private DetailCategory _selectedCategory = DetailCategory.Network;
    private bool _selectionUpdateSuspended;

    public MainWindowViewModel(IProcessMonitorService processMonitorService, IShellNavigationService shellNavigationService)
    {
        _processMonitorService = processMonitorService;
        _shellNavigationService = shellNavigationService;

        Processes = new ObservableCollection<ProcessSummary>();
        ProcessesView = CollectionViewSource.GetDefaultView(Processes);
        ProcessesView.Filter = FilterProcess;

        Categories = new ObservableCollection<DetailCategory>(Enum.GetValues<DetailCategory>());
        ActivityEvents = new ObservableCollection<ActivityEvent>();

        RefreshCommand = new AsyncRelayCommand(() => RefreshAsync(true));

        _openContainingFolderCommand = new RelayCommand(_ => OpenContainingFolder(), _ => HasExecutablePath());
        _showInExplorerCommand = new RelayCommand(_ => ShowInExplorer(), _ => HasExecutablePath());
        _copyPathCommand = new RelayCommand(_ => CopyExecutablePath(), _ => HasExecutablePath());
    }

    public ObservableCollection<ProcessSummary> Processes { get; }

    public ICollectionView ProcessesView { get; }

    public ObservableCollection<DetailCategory> Categories { get; }

    public ObservableCollection<ActivityEvent> ActivityEvents { get; }

    public AsyncRelayCommand RefreshCommand { get; }

    public RelayCommand OpenContainingFolderCommand => _openContainingFolderCommand;

    public RelayCommand ShowInExplorerCommand => _showInExplorerCommand;

    public RelayCommand CopyPathCommand => _copyPathCommand;

    public string SearchQuery
    {
        get => _searchQuery;
        set
        {
            if (SetProperty(ref _searchQuery, value))
            {
                ProcessesView.Refresh();
            }
        }
    }

    public string StatusLine
    {
        get => _statusLine;
        private set => SetProperty(ref _statusLine, value);
    }

    public ProcessSummary? SelectedProcess
    {
        get => _selectedProcess;
        set
        {
            if (!SetProperty(ref _selectedProcess, value))
            {
                return;
            }

            OnPropertyChanged(nameof(HasSelection));
            OnPropertyChanged(nameof(SelectedProcessHeader));
            NotifyPathCommandState();

            if (!_selectionUpdateSuspended)
            {
                _ = RefreshDetailsOnlyAsync(value);
            }
        }
    }

    public DetailCategory SelectedCategory
    {
        get => _selectedCategory;
        set => SetProperty(ref _selectedCategory, value);
    }

    public ProcessNetworkSnapshot Network
    {
        get => _network;
        private set => SetProperty(ref _network, value);
    }

    public ProcessDiskDetails Disk
    {
        get => _disk;
        private set => SetProperty(ref _disk, value);
    }

    public VideoSnapshot Video
    {
        get => _video;
        private set => SetProperty(ref _video, value);
    }

    public ProcessThreadSnapshot Threads
    {
        get => _threads;
        private set => SetProperty(ref _threads, value);
    }

    public ProcessFileSnapshot Files
    {
        get => _files;
        private set
        {
            if (SetProperty(ref _files, value))
            {
                NotifyPathCommandState();
            }
        }
    }

    public bool HasSelection => SelectedProcess is not null;

    public string SelectedProcessHeader =>
        SelectedProcess is null ? string.Empty : $"{SelectedProcess.Name}  /  PID {SelectedProcess.ProcessId}";

    public async Task InitializeAsync()
    {
        await RefreshAsync(true);
    }

    public async Task RefreshAsync(bool refreshDetails)
    {
        await _refreshLock.WaitAsync();
        try
        {
            StatusLine = "refreshing process snapshot...";

            var selectedProcessId = SelectedProcess?.ProcessId;
            var summaries = await _processMonitorService.GetProcessSummariesAsync(CancellationToken.None);

            ApplyProcessSnapshot(summaries, selectedProcessId);

            if (refreshDetails && SelectedProcess is not null)
            {
                await LoadDetailsAsync(SelectedProcess);
            }
            else if (selectedProcessId.HasValue && SelectedProcess is null)
            {
                ResetDetails();
            }

            StatusLine = $"updated {DateTime.Now:HH:mm:ss} / {Processes.Count} processes";
        }
        catch (Exception ex)
        {
            StatusLine = $"refresh error: {ex.Message}";
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    public void Dispose()
    {
        _refreshLock.Dispose();
    }

    private async Task RefreshDetailsOnlyAsync(ProcessSummary? selectedProcess)
    {
        if (selectedProcess is null)
        {
            ResetDetails();
            return;
        }

        await _refreshLock.WaitAsync();
        try
        {
            await LoadDetailsAsync(selectedProcess);
            StatusLine = $"details updated {DateTime.Now:HH:mm:ss} / PID {selectedProcess.ProcessId}";
        }
        catch (Exception ex)
        {
            StatusLine = $"details error: {ex.Message}";
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    private async Task LoadDetailsAsync(ProcessSummary process)
    {
        var processId = process.ProcessId;
        var executablePath = process.ExecutablePath;

        var networkTask = _processMonitorService.GetNetworkSnapshotAsync(processId, CancellationToken.None);
        var diskTask = _processMonitorService.GetDiskDetailsAsync(processId, executablePath, CancellationToken.None);
        var videoTask = _processMonitorService.GetVideoSnapshotAsync(processId, CancellationToken.None);
        var threadTask = _processMonitorService.GetThreadSnapshotAsync(processId, CancellationToken.None);
        var fileTask = _processMonitorService.GetFileSnapshotAsync(processId, executablePath, CancellationToken.None);

        await Task.WhenAll(networkTask, diskTask, videoTask, threadTask, fileTask);

        if (SelectedProcess?.ProcessId != processId)
        {
            return;
        }

        Network = await networkTask;
        Disk = await diskTask;
        Video = await videoTask;
        Threads = await threadTask;
        Files = await fileTask;

        ActivityEvents.Clear();
        var events = await _processMonitorService.GetActivityTimelineAsync(processId, CancellationToken.None);
        foreach (var activityEvent in events)
        {
            ActivityEvents.Add(activityEvent);
        }
    }

    private void ApplyProcessSnapshot(IReadOnlyList<ProcessSummary> summaries, int? selectedProcessId)
    {
        _selectionUpdateSuspended = true;
        try
        {
            Processes.Clear();
            foreach (var summary in summaries)
            {
                Processes.Add(summary);
            }

            ProcessesView.Refresh();

            SelectedProcess = selectedProcessId.HasValue
                ? Processes.FirstOrDefault(item => item.ProcessId == selectedProcessId.Value)
                : null;
        }
        finally
        {
            _selectionUpdateSuspended = false;
        }
    }

    private bool FilterProcess(object obj)
    {
        if (obj is not ProcessSummary process)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(SearchQuery))
        {
            return true;
        }

        var query = SearchQuery.Trim();
        return process.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
               || process.ProcessId.ToString().Contains(query, StringComparison.OrdinalIgnoreCase);
    }

    private void ResetDetails()
    {
        Network = new ProcessNetworkSnapshot();
        Disk = new ProcessDiskDetails();
        Video = new VideoSnapshot();
        Threads = new ProcessThreadSnapshot();
        Files = new ProcessFileSnapshot();
        ActivityEvents.Clear();
        NotifyPathCommandState();
    }

    private bool HasExecutablePath()
    {
        var path = Files.ExecutablePath;
        if (!string.IsNullOrWhiteSpace(path))
        {
            return true;
        }

        return !string.IsNullOrWhiteSpace(SelectedProcess?.ExecutablePath);
    }

    private string ResolveExecutablePath() =>
        !string.IsNullOrWhiteSpace(Files.ExecutablePath)
            ? Files.ExecutablePath
            : SelectedProcess?.ExecutablePath ?? string.Empty;

    private void OpenContainingFolder()
    {
        var path = ResolveExecutablePath();
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        _shellNavigationService.OpenContainingFolder(path);
    }

    private void ShowInExplorer()
    {
        var path = ResolveExecutablePath();
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        _shellNavigationService.ShowInExplorer(path);
    }

    private void CopyExecutablePath()
    {
        var path = ResolveExecutablePath();
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        Clipboard.SetText(path);
        StatusLine = "executable path copied";
    }

    private void NotifyPathCommandState()
    {
        _openContainingFolderCommand.NotifyCanExecuteChanged();
        _showInExplorerCommand.NotifyCanExecuteChanged();
        _copyPathCommand.NotifyCanExecuteChanged();
    }
}
