namespace CheckProcces.Core.Models;

public sealed class ProcessFileSnapshot
{
    public string ExecutablePath { get; init; } = string.Empty;

    public IReadOnlyList<FileEventInfo> Events { get; init; } = Array.Empty<FileEventInfo>();

    public string AuditNote { get; init; } = string.Empty;
}
