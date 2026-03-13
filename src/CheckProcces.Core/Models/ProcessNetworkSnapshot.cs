namespace CheckProcces.Core.Models;

public sealed class ProcessNetworkSnapshot
{
    public IReadOnlyList<NetworkConnectionInfo> Connections { get; init; } = Array.Empty<NetworkConnectionInfo>();

    public string TopEndpoint { get; init; } = "n/a";

    public int UniqueRemoteTargets { get; init; }

    public string TrafficNote { get; init; } = string.Empty;

    public IReadOnlyList<string> RecentNotes { get; init; } = Array.Empty<string>();
}
