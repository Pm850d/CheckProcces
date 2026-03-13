namespace CheckProcces.Core.Models;

public sealed class GpuAdapterInfo
{
    public string Name { get; init; } = string.Empty;

    public string Vendor { get; init; } = string.Empty;

    public string DriverVersion { get; init; } = string.Empty;

    public ulong? MemoryBytes { get; init; }

    public string Status { get; init; } = string.Empty;
}
