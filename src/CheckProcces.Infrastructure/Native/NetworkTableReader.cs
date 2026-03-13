using System.Net;
using System.Runtime.InteropServices;

namespace CheckProcces.Infrastructure.Native;

internal sealed class NetworkTableReader
{
    private const int AfInet = 2;
    private const uint ErrorSuccess = 0;
    private const uint ErrorInsufficientBuffer = 122;

    public IReadOnlyList<NetworkRow> GetOwnerRows()
    {
        var rows = new List<NetworkRow>();
        rows.AddRange(ReadTcpRows());
        rows.AddRange(ReadUdpRows());
        return rows;
    }

    private static IEnumerable<NetworkRow> ReadTcpRows()
    {
        var bufferLength = 0;
        var result = GetExtendedTcpTable(IntPtr.Zero, ref bufferLength, true, AfInet, TcpTableClass.OwnerPidAll, 0);
        if (result != ErrorInsufficientBuffer)
        {
            yield break;
        }

        var buffer = Marshal.AllocHGlobal(bufferLength);
        try
        {
            result = GetExtendedTcpTable(buffer, ref bufferLength, true, AfInet, TcpTableClass.OwnerPidAll, 0);
            if (result != ErrorSuccess)
            {
                yield break;
            }

            var rowCount = Marshal.ReadInt32(buffer);
            var rowSize = Marshal.SizeOf<MibTcpRowOwnerPid>();
            var rowPointer = IntPtr.Add(buffer, sizeof(int));

            for (var index = 0; index < rowCount; index++)
            {
                var row = Marshal.PtrToStructure<MibTcpRowOwnerPid>(rowPointer);
                var isListening = row.state == TcpState.Listen || (row.remoteAddr == 0 && row.remotePort == 0);
                yield return new NetworkRow(
                    row.owningPid,
                    "TCP",
                    new IPAddress(row.localAddr).ToString(),
                    ConvertPort(row.localPort),
                    isListening ? string.Empty : new IPAddress(row.remoteAddr).ToString(),
                    isListening ? 0 : ConvertPort(row.remotePort),
                    row.state.ToString());

                rowPointer = IntPtr.Add(rowPointer, rowSize);
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static IEnumerable<NetworkRow> ReadUdpRows()
    {
        var bufferLength = 0;
        var result = GetExtendedUdpTable(IntPtr.Zero, ref bufferLength, true, AfInet, UdpTableClass.OwnerPid, 0);
        if (result != ErrorInsufficientBuffer)
        {
            yield break;
        }

        var buffer = Marshal.AllocHGlobal(bufferLength);
        try
        {
            result = GetExtendedUdpTable(buffer, ref bufferLength, true, AfInet, UdpTableClass.OwnerPid, 0);
            if (result != ErrorSuccess)
            {
                yield break;
            }

            var rowCount = Marshal.ReadInt32(buffer);
            var rowSize = Marshal.SizeOf<MibUdpRowOwnerPid>();
            var rowPointer = IntPtr.Add(buffer, sizeof(int));

            for (var index = 0; index < rowCount; index++)
            {
                var row = Marshal.PtrToStructure<MibUdpRowOwnerPid>(rowPointer);
                yield return new NetworkRow(
                    row.owningPid,
                    "UDP",
                    new IPAddress(row.localAddr).ToString(),
                    ConvertPort(row.localPort),
                    string.Empty,
                    0,
                    "Listening");

                rowPointer = IntPtr.Add(rowPointer, rowSize);
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static int ConvertPort(uint port)
    {
        var bytes = BitConverter.GetBytes(port);
        return (bytes[0] << 8) + bytes[1];
    }

    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern uint GetExtendedTcpTable(
        IntPtr tcpTable,
        ref int outBufferLength,
        bool order,
        int ipVersion,
        TcpTableClass tableClass,
        uint reserved);

    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern uint GetExtendedUdpTable(
        IntPtr udpTable,
        ref int outBufferLength,
        bool order,
        int ipVersion,
        UdpTableClass tableClass,
        uint reserved);

    [StructLayout(LayoutKind.Sequential)]
    private struct MibTcpRowOwnerPid
    {
        public TcpState state;
        public uint localAddr;
        public uint localPort;
        public uint remoteAddr;
        public uint remotePort;
        public int owningPid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MibUdpRowOwnerPid
    {
        public uint localAddr;
        public uint localPort;
        public int owningPid;
    }

    private enum TcpTableClass
    {
        OwnerPidAll = 5
    }

    private enum UdpTableClass
    {
        OwnerPid = 1
    }

    private enum TcpState
    {
        Closed = 1,
        Listen = 2,
        SynSent = 3,
        SynReceived = 4,
        Established = 5,
        FinWait1 = 6,
        FinWait2 = 7,
        CloseWait = 8,
        Closing = 9,
        LastAck = 10,
        TimeWait = 11,
        DeleteTcb = 12
    }
}

internal sealed record NetworkRow(
    int ProcessId,
    string Protocol,
    string LocalAddress,
    int LocalPort,
    string RemoteAddress,
    int RemotePort,
    string State);
