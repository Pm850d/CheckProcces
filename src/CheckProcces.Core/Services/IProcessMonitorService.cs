using CheckProcces.Core.Models;

namespace CheckProcces.Core.Services;

public interface IProcessMonitorService
{
    Task<IReadOnlyList<ProcessSummary>> GetProcessSummariesAsync(CancellationToken cancellationToken);

    Task<ProcessNetworkSnapshot> GetNetworkSnapshotAsync(int processId, CancellationToken cancellationToken);

    Task<ProcessDiskDetails> GetDiskDetailsAsync(int processId, string? executablePath, CancellationToken cancellationToken);

    Task<VideoSnapshot> GetVideoSnapshotAsync(int processId, CancellationToken cancellationToken);

    Task<ProcessThreadSnapshot> GetThreadSnapshotAsync(int processId, CancellationToken cancellationToken);

    Task<ProcessFileSnapshot> GetFileSnapshotAsync(int processId, string? executablePath, CancellationToken cancellationToken);

    Task<IReadOnlyList<ActivityEvent>> GetActivityTimelineAsync(int processId, CancellationToken cancellationToken);
}
