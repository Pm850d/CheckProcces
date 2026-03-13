namespace CheckProcces.Core.Models;

public sealed class ActivityEvent
{
    public DateTime Timestamp { get; init; }

    public string Category { get; init; } = string.Empty;

    public string Message { get; init; } = string.Empty;
}
