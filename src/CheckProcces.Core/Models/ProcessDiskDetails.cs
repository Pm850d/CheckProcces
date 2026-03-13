namespace CheckProcces.Core.Models;

public sealed class ProcessDiskDetails
{
    public string ExecutablePath { get; init; } = string.Empty;

    public string DriveName { get; init; } = string.Empty;

    public string DiskModel { get; init; } = string.Empty;

    public long TotalSizeBytes { get; init; }

    public long FreeSpaceBytes { get; init; }

    public string FileSystem { get; init; } = string.Empty;

    public long? ReadBytes { get; init; }

    public long? WriteBytes { get; init; }

    public string RelatedFilesNote { get; init; } = string.Empty;
}
