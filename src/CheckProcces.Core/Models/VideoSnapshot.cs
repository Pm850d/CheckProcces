namespace CheckProcces.Core.Models;

public sealed class VideoSnapshot
{
    public IReadOnlyList<GpuAdapterInfo> Adapters { get; init; } = Array.Empty<GpuAdapterInfo>();

    public string ProcessUsageNote { get; init; } = string.Empty;
}
