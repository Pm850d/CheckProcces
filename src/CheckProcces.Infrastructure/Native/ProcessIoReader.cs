using System.Diagnostics;
using System.Runtime.InteropServices;

namespace CheckProcces.Infrastructure.Native;

internal static class ProcessIoReader
{
    public static bool TryRead(Process process, out IoCounters counters)
    {
        counters = default;

        try
        {
            return GetProcessIoCounters(process.Handle, out counters);
        }
        catch
        {
            return false;
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetProcessIoCounters(IntPtr hProcess, out IoCounters lpIoCounters);
}

[StructLayout(LayoutKind.Sequential)]
internal struct IoCounters
{
    public ulong ReadOperationCount;
    public ulong WriteOperationCount;
    public ulong OtherOperationCount;
    public ulong ReadTransferCount;
    public ulong WriteTransferCount;
    public ulong OtherTransferCount;
}
