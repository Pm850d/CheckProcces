namespace CheckProcces.Core.Models;

public sealed class ProcessThreadSnapshot
{
    public int ThreadCount { get; init; }

    public int? ParentProcessId { get; init; }

    public string ParentProcessName { get; init; } = string.Empty;

    public TimeSpan? Uptime { get; init; }

    public string State { get; init; } = string.Empty;

    public IReadOnlyList<ProcessThreadInfo> Threads { get; init; } = Array.Empty<ProcessThreadInfo>();
}
