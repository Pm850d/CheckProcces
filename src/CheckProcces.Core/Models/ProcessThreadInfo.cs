namespace CheckProcces.Core.Models;

public sealed class ProcessThreadInfo
{
    public int ThreadId { get; init; }

    public int CurrentPriority { get; init; }

    public string State { get; init; } = string.Empty;

    public string WaitReason { get; init; } = string.Empty;
}
