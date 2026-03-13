namespace CheckProcces.Core.Models;

public sealed class ProcessSummary
{
    public int ProcessId { get; init; }

    public string Name { get; init; } = string.Empty;

    public double CpuPercent { get; init; }

    public long WorkingSetBytes { get; init; }

    public DateTime? StartTime { get; init; }

    public int ActiveConnectionCount { get; init; }

    public string ExecutablePath { get; init; } = string.Empty;

    public bool AccessDenied { get; init; }

    public string NetworkActivityLabel => ActiveConnectionCount == 0 ? "idle" : $"{ActiveConnectionCount} conn";
}
