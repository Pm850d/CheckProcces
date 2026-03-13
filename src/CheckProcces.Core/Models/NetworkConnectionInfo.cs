namespace CheckProcces.Core.Models;

public sealed class NetworkConnectionInfo
{
    public string Protocol { get; init; } = string.Empty;

    public string LocalAddress { get; init; } = string.Empty;

    public int LocalPort { get; init; }

    public string RemoteAddress { get; init; } = string.Empty;

    public int RemotePort { get; init; }

    public string State { get; init; } = string.Empty;

    public int ObservationCount { get; init; }

    public long? BytesSent { get; init; }

    public long? BytesReceived { get; init; }

    public string RemoteDisplay =>
        string.IsNullOrWhiteSpace(RemoteAddress) ? "-" : $"{RemoteAddress}:{RemotePort}";

    public string LocalDisplay => $"{LocalAddress}:{LocalPort}";
}
