namespace CheckProcces.Core.Models;

public sealed class FileEventInfo
{
    public DateTime Timestamp { get; init; }

    public string Action { get; init; } = string.Empty;

    public string Path { get; init; } = string.Empty;
}
