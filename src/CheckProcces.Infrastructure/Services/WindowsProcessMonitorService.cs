using System.Collections.Concurrent;
using System.Globalization;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using CheckProcces.Core.Models;
using CheckProcces.Core.Services;
using CheckProcces.Infrastructure.Native;
using ProcessActivityEvent = CheckProcces.Core.Models.ActivityEvent;

namespace CheckProcces.Infrastructure.Services;

public sealed class WindowsProcessMonitorService : IProcessMonitorService
{
    private readonly NetworkTableReader _networkTableReader = new();
    private readonly object _syncRoot = new();
    private readonly Dictionary<int, CpuSample> _cpuSamples = new();
    private readonly HashSet<int> _knownPids = new();
    private readonly ConcurrentDictionary<int, Dictionary<string, int>> _networkObservations = new();
    private readonly ConcurrentDictionary<int, List<ProcessActivityEvent>> _activityStore = new();
    private readonly ConcurrentDictionary<int, string> _lastNetworkMessage = new();
    private readonly ConcurrentDictionary<int, bool> _fileAuditMessageRecorded = new();

    public Task<IReadOnlyList<ProcessSummary>> GetProcessSummariesAsync(CancellationToken cancellationToken)
    {
        return Task.Run<IReadOnlyList<ProcessSummary>>(
            () => GetProcessSummariesInternal(cancellationToken),
            cancellationToken);
    }

    public Task<ProcessNetworkSnapshot> GetNetworkSnapshotAsync(int processId, CancellationToken cancellationToken)
    {
        return Task.Run(
            () => GetNetworkSnapshotInternal(processId, cancellationToken),
            cancellationToken);
    }

    public Task<ProcessDiskDetails> GetDiskDetailsAsync(int processId, string? executablePath, CancellationToken cancellationToken)
    {
        return Task.Run(
            () => GetDiskDetailsInternal(processId, executablePath, cancellationToken),
            cancellationToken);
    }

    public Task<VideoSnapshot> GetVideoSnapshotAsync(int processId, CancellationToken cancellationToken)
    {
        return Task.Run(
            () => GetVideoSnapshotInternal(cancellationToken),
            cancellationToken);
    }

    public Task<ProcessThreadSnapshot> GetThreadSnapshotAsync(int processId, CancellationToken cancellationToken)
    {
        return Task.Run(
            () => GetThreadSnapshotInternal(processId, cancellationToken),
            cancellationToken);
    }

    public Task<ProcessFileSnapshot> GetFileSnapshotAsync(int processId, string? executablePath, CancellationToken cancellationToken)
    {
        return Task.Run(
            () => GetFileSnapshotInternal(processId, executablePath, cancellationToken),
            cancellationToken);
    }

    public Task<IReadOnlyList<ProcessActivityEvent>> GetActivityTimelineAsync(int processId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!_activityStore.TryGetValue(processId, out var events))
        {
            return Task.FromResult<IReadOnlyList<ProcessActivityEvent>>(Array.Empty<ProcessActivityEvent>());
        }

        List<ProcessActivityEvent> snapshot;
        lock (events)
        {
            snapshot = events
                .OrderByDescending(item => item.Timestamp)
                .ToList();
        }

        return Task.FromResult<IReadOnlyList<ProcessActivityEvent>>(snapshot);
    }

    private IReadOnlyList<ProcessSummary> GetProcessSummariesInternal(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var timestamp = DateTime.UtcNow;
        var networkCounts = _networkTableReader.GetOwnerRows()
            .GroupBy(row => row.ProcessId)
            .ToDictionary(group => group.Key, group => group.Count());

        var result = new List<ProcessSummary>();
        var currentPids = new HashSet<int>();

        foreach (var process in Process.GetProcesses().OrderBy(item => item.ProcessName, StringComparer.OrdinalIgnoreCase))
        {
            using (process)
            {
                cancellationToken.ThrowIfCancellationRequested();
                currentPids.Add(process.Id);

                var accessDenied = false;
                var cpuPercent = 0d;
                var workingSet = 0L;
                DateTime? startTime = null;
                string executablePath = string.Empty;

                try
                {
                    workingSet = process.WorkingSet64;
                }
                catch
                {
                    accessDenied = true;
                }

                try
                {
                    startTime = process.StartTime;
                }
                catch
                {
                    accessDenied = true;
                }

                try
                {
                    executablePath = process.MainModule?.FileName ?? string.Empty;
                }
                catch
                {
                    accessDenied = true;
                }

                try
                {
                    cpuPercent = CalculateCpuPercent(process, timestamp);
                }
                catch
                {
                    accessDenied = true;
                }

                result.Add(new ProcessSummary
                {
                    ProcessId = process.Id,
                    Name = process.ProcessName,
                    CpuPercent = cpuPercent,
                    WorkingSetBytes = workingSet,
                    StartTime = startTime,
                    ActiveConnectionCount = networkCounts.TryGetValue(process.Id, out var count) ? count : 0,
                    ExecutablePath = executablePath,
                    AccessDenied = accessDenied
                });
            }
        }

        UpdateLifecycleTracking(currentPids, result);
        TrimState(currentPids);
        return result;
    }

    private ProcessNetworkSnapshot GetNetworkSnapshotInternal(int processId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var rows = _networkTableReader.GetOwnerRows()
            .Where(row => row.ProcessId == processId)
            .OrderBy(row => row.Protocol)
            .ThenBy(row => row.RemoteAddress)
            .ThenBy(row => row.RemotePort)
            .ToList();

        var observations = _networkObservations.GetOrAdd(processId, _ => new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase));
        var connections = new List<NetworkConnectionInfo>(rows.Count);

        lock (observations)
        {
            foreach (var row in rows)
            {
                var observationKey = BuildObservationKey(row);
                observations.TryGetValue(observationKey, out var observationCount);
                observationCount += 1;
                observations[observationKey] = observationCount;

                connections.Add(new NetworkConnectionInfo
                {
                    Protocol = row.Protocol,
                    LocalAddress = row.LocalAddress,
                    LocalPort = row.LocalPort,
                    RemoteAddress = row.RemoteAddress,
                    RemotePort = row.RemotePort,
                    State = NormalizeState(row.State),
                    ObservationCount = observationCount,
                    BytesSent = null,
                    BytesReceived = null
                });
            }
        }

        var targetGroups = connections
            .Where(item => !string.IsNullOrWhiteSpace(item.RemoteAddress))
            .GroupBy(item => item.RemoteDisplay)
            .OrderByDescending(group => group.Count())
            .ThenBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var topEndpoint = targetGroups.Count == 0 ? "n/a" : targetGroups[0].Key;
        var note = "TCP/UDP owner tables show socket ownership, but they do not expose per-process packet or byte counters without ETW or performance counters.";
        var recentNotes = new List<string>
        {
            connections.Count == 0
                ? "No active IPv4 TCP/UDP sockets were captured in the current snapshot."
                : $"Captured {connections.Count} socket entries in the current snapshot.",
            topEndpoint == "n/a"
                ? "No remote endpoint dominance yet."
                : $"Most frequent remote target in history: {topEndpoint}."
        };

        var networkMessage = topEndpoint == "n/a"
            ? $"Snapshot: {connections.Count} sockets."
            : $"Snapshot: {connections.Count} sockets, top target {topEndpoint}.";

        if (!_lastNetworkMessage.TryGetValue(processId, out var previousMessage) || !string.Equals(previousMessage, networkMessage, StringComparison.Ordinal))
        {
            _lastNetworkMessage[processId] = networkMessage;
            AppendActivity(processId, "NETWORK", networkMessage);
        }

        return new ProcessNetworkSnapshot
        {
            Connections = connections,
            TopEndpoint = topEndpoint,
            UniqueRemoteTargets = targetGroups.Count,
            TrafficNote = note,
            RecentNotes = recentNotes
        };
    }

    private ProcessDiskDetails GetDiskDetailsInternal(int processId, string? executablePath, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var path = string.IsNullOrWhiteSpace(executablePath) ? TryReadExecutablePath(processId) : executablePath ?? string.Empty;
        var driveRoot = string.IsNullOrWhiteSpace(path) ? string.Empty : Path.GetPathRoot(path) ?? string.Empty;

        var driveName = string.Empty;
        var diskModel = string.Empty;
        var fileSystem = string.Empty;
        var totalSizeBytes = 0L;
        var freeSpaceBytes = 0L;

        if (!string.IsNullOrWhiteSpace(driveRoot))
        {
            try
            {
                var driveInfo = new DriveInfo(driveRoot);
                driveName = driveInfo.Name;
                fileSystem = driveInfo.IsReady ? driveInfo.DriveFormat : string.Empty;
                totalSizeBytes = driveInfo.IsReady ? driveInfo.TotalSize : 0;
                freeSpaceBytes = driveInfo.IsReady ? driveInfo.AvailableFreeSpace : 0;
            }
            catch
            {
                // Ignore inaccessible drive metadata.
            }

            diskModel = TryReadDiskModel(driveRoot);
        }

        long? readBytes = null;
        long? writeBytes = null;

        try
        {
            using var process = Process.GetProcessById(processId);
            if (ProcessIoReader.TryRead(process, out var ioCounters))
            {
                readBytes = checked((long)ioCounters.ReadTransferCount);
                writeBytes = checked((long)ioCounters.WriteTransferCount);
            }
        }
        catch
        {
            // Process may have exited or denied access.
        }

        return new ProcessDiskDetails
        {
            ExecutablePath = path,
            DriveName = driveName,
            DiskModel = diskModel,
            TotalSizeBytes = totalSizeBytes,
            FreeSpaceBytes = freeSpaceBytes,
            FileSystem = fileSystem,
            ReadBytes = readBytes,
            WriteBytes = writeBytes,
            RelatedFilesNote = "MVP exposes the executable path and process I/O counters. Detailed file-open history should be collected transparently through File System audit policy or ETW instead of hidden handle walking."
        };
    }

    private static VideoSnapshot GetVideoSnapshotInternal(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var adapters = new List<GpuAdapterInfo>();

        const string script = """
                              $ErrorActionPreference = 'Stop'
                              Get-CimInstance -ClassName Win32_VideoController |
                                  Select-Object Name, AdapterCompatibility, DriverVersion, AdapterRAM, Status |
                                  ConvertTo-Json -Compress
                              """;

        var root = PowerShellJsonReader.TryExecute(script);
        if (root.HasValue)
        {
            foreach (var item in PowerShellJsonReader.EnumerateSingleOrArray(root.Value))
            {
                adapters.Add(new GpuAdapterInfo
                {
                    Name = PowerShellJsonReader.GetString(item, "Name"),
                    Vendor = PowerShellJsonReader.GetString(item, "AdapterCompatibility"),
                    DriverVersion = PowerShellJsonReader.GetString(item, "DriverVersion"),
                    MemoryBytes = PowerShellJsonReader.GetUInt64(item, "AdapterRAM"),
                    Status = PowerShellJsonReader.GetString(item, "Status")
                });
            }
        }

        if (adapters.Count == 0)
        {
            adapters.Add(new GpuAdapterInfo
            {
                Name = "GPU query unavailable",
                Vendor = "PowerShell CIM access failed",
                DriverVersion = "n/a",
                Status = "n/a"
            });
        }

        return new VideoSnapshot
        {
            Adapters = adapters,
            ProcessUsageNote = "Installed GPU adapters are shown via WMI. Per-process GPU usage is not sampled in the MVP; add Performance Counters or ETW later if you need that telemetry."
        };
    }

    private static ProcessThreadSnapshot GetThreadSnapshotInternal(int processId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var threadInfos = new List<ProcessThreadInfo>();
        int? parentProcessId = null;
        var parentProcessName = string.Empty;
        TimeSpan? uptime = null;
        var state = "Running";

        try
        {
            using var process = Process.GetProcessById(processId);
            state = process.HasExited ? "Exited" : "Running";

            try
            {
                uptime = DateTime.Now - process.StartTime;
            }
            catch
            {
                // Ignore inaccessible start time.
            }

            foreach (ProcessThread thread in process.Threads)
            {
                var waitReason = "-";
                try
                {
                    if (thread.ThreadState == System.Diagnostics.ThreadState.Wait)
                    {
                        waitReason = thread.WaitReason.ToString();
                    }
                }
                catch
                {
                    waitReason = "n/a";
                }

                threadInfos.Add(new ProcessThreadInfo
                {
                    ThreadId = thread.Id,
                    CurrentPriority = thread.CurrentPriority,
                    State = thread.ThreadState.ToString(),
                    WaitReason = waitReason
                });
            }

            threadInfos.Sort(static (left, right) => left.ThreadId.CompareTo(right.ThreadId));
        }
        catch
        {
            state = "Unavailable";
        }

        parentProcessId = TryReadParentProcessId(processId);
        if (parentProcessId.HasValue)
        {
            try
            {
                using var parent = Process.GetProcessById(parentProcessId.Value);
                parentProcessName = parent.ProcessName;
            }
            catch
            {
                parentProcessName = string.Empty;
            }
        }

        return new ProcessThreadSnapshot
        {
            ThreadCount = threadInfos.Count,
            ParentProcessId = parentProcessId,
            ParentProcessName = parentProcessName,
            Uptime = uptime,
            State = state,
            Threads = threadInfos
        };
    }

    private ProcessFileSnapshot GetFileSnapshotInternal(int processId, string? executablePath, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var path = string.IsNullOrWhiteSpace(executablePath) ? TryReadExecutablePath(processId) : executablePath ?? string.Empty;
        const string auditNote = "Detailed file create/open/modify/delete events are not available by default. Enable Advanced Audit Policy > Object Access > Audit File System and add SACL entries on the folders you care about, or wire ETW File I/O providers explicitly.";

        if (_fileAuditMessageRecorded.TryAdd(processId, true))
        {
            AppendActivity(processId, "FILES", "File event history is unavailable until Windows File System auditing or ETW is enabled.");
        }

        return new ProcessFileSnapshot
        {
            ExecutablePath = path,
            Events = Array.Empty<FileEventInfo>(),
            AuditNote = auditNote
        };
    }

    private double CalculateCpuPercent(Process process, DateTime timestampUtc)
    {
        var totalProcessorTime = process.TotalProcessorTime;
        lock (_syncRoot)
        {
            if (!_cpuSamples.TryGetValue(process.Id, out var sample))
            {
                _cpuSamples[process.Id] = new CpuSample(totalProcessorTime, timestampUtc);
                return 0;
            }

            _cpuSamples[process.Id] = new CpuSample(totalProcessorTime, timestampUtc);

            var elapsedMs = (timestampUtc - sample.TimestampUtc).TotalMilliseconds;
            if (elapsedMs <= 0)
            {
                return 0;
            }

            var cpuMs = (totalProcessorTime - sample.TotalProcessorTime).TotalMilliseconds;
            var normalized = cpuMs / (elapsedMs * Environment.ProcessorCount) * 100.0;
            return Math.Round(Math.Max(0, normalized), 1);
        }
    }

    private void UpdateLifecycleTracking(HashSet<int> currentPids, List<ProcessSummary> currentSnapshot)
    {
        lock (_syncRoot)
        {
            var newcomers = currentPids.Except(_knownPids).ToList();
            var exited = _knownPids.Except(currentPids).ToList();

            foreach (var processId in newcomers)
            {
                var process = currentSnapshot.FirstOrDefault(item => item.ProcessId == processId);
                var timestamp = process?.StartTime ?? DateTime.Now;
                var message = process is null
                    ? "Process entered the snapshot."
                    : $"Process {process.Name} entered the snapshot.";

                AppendActivity(processId, "PROCESS", message, timestamp);
            }

            foreach (var processId in exited)
            {
                AppendActivity(processId, "PROCESS", "Process left the snapshot.");
            }

            _knownPids.Clear();
            foreach (var processId in currentPids)
            {
                _knownPids.Add(processId);
            }
        }
    }

    private void TrimState(HashSet<int> currentPids)
    {
        lock (_syncRoot)
        {
            var inactiveSampleKeys = _cpuSamples.Keys.Where(item => !currentPids.Contains(item)).ToList();
            foreach (var key in inactiveSampleKeys)
            {
                _cpuSamples.Remove(key);
            }
        }

        foreach (var key in _networkObservations.Keys.Where(item => !currentPids.Contains(item)).ToList())
        {
            _networkObservations.TryRemove(key, out _);
            _lastNetworkMessage.TryRemove(key, out _);
            _fileAuditMessageRecorded.TryRemove(key, out _);
        }
    }

    private static string TryReadExecutablePath(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return process.MainModule?.FileName ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static string TryReadDiskModel(string driveRoot)
    {
        if (string.IsNullOrWhiteSpace(driveRoot))
        {
            return string.Empty;
        }

        var deviceId = driveRoot.TrimEnd('\\');
        var script = string.Create(
            CultureInfo.InvariantCulture,
            $$"""
              $ErrorActionPreference = 'Stop'
              $logical = Get-CimInstance -ClassName Win32_LogicalDisk -Filter "DeviceID = '{{deviceId}}'"
              if ($null -eq $logical) { return }
              $partition = Get-CimAssociatedInstance -InputObject $logical -ResultClassName Win32_DiskPartition | Select-Object -First 1
              if ($null -eq $partition) { return }
              Get-CimAssociatedInstance -InputObject $partition -ResultClassName Win32_DiskDrive |
                  Select-Object -First 1 Model |
                  ConvertTo-Json -Compress
              """);

        var root = PowerShellJsonReader.TryExecute(script);
        if (!root.HasValue)
        {
            return string.Empty;
        }

        if (root.Value.ValueKind == JsonValueKind.String)
        {
            return root.Value.GetString() ?? string.Empty;
        }

        if (root.Value.ValueKind == JsonValueKind.Object)
        {
            return PowerShellJsonReader.GetString(root.Value, "Model", string.Empty);
        }

        return root.Value.ToString();
    }

    private static int? TryReadParentProcessId(int processId)
    {
        var script = string.Create(
            CultureInfo.InvariantCulture,
            $$"""
              $ErrorActionPreference = 'Stop'
              Get-CimInstance -ClassName Win32_Process -Filter "ProcessId = {{processId}}" |
                  Select-Object -ExpandProperty ParentProcessId |
                  ConvertTo-Json -Compress
              """);

        var root = PowerShellJsonReader.TryExecute(script);
        if (!root.HasValue)
        {
            return null;
        }

        return root.Value.ValueKind switch
        {
            JsonValueKind.Number when root.Value.TryGetInt32(out var number) => number,
            JsonValueKind.String when int.TryParse(root.Value.GetString(), out var parsed) => parsed,
            _ => null
        };
    }

    private static string BuildObservationKey(NetworkRow row)
    {
        var builder = new StringBuilder();
        builder.Append(row.Protocol);
        builder.Append('|');
        builder.Append(row.LocalAddress);
        builder.Append(':');
        builder.Append(row.LocalPort);
        builder.Append('|');
        builder.Append(row.RemoteAddress);
        builder.Append(':');
        builder.Append(row.RemotePort);
        return builder.ToString();
    }

    private static string NormalizeState(string state)
    {
        return state switch
        {
            "Listen" => "Listening",
            "SynSent" => "SYN Sent",
            "SynReceived" => "SYN Received",
            "FinWait1" => "FIN Wait 1",
            "FinWait2" => "FIN Wait 2",
            "CloseWait" => "Close Wait",
            "LastAck" => "Last Ack",
            "TimeWait" => "Time Wait",
            "DeleteTcb" => "Delete TCB",
            _ => state
        };
    }

    private void AppendActivity(int processId, string category, string message, DateTime? timestamp = null)
    {
        var list = _activityStore.GetOrAdd(processId, _ => new List<ProcessActivityEvent>());
        lock (list)
        {
            list.Add(new ProcessActivityEvent
            {
                Timestamp = timestamp ?? DateTime.Now,
                Category = category,
                Message = message
            });

            if (list.Count > 100)
            {
                list.RemoveRange(0, list.Count - 100);
            }
        }
    }

    private readonly record struct CpuSample(TimeSpan TotalProcessorTime, DateTime TimestampUtc);
}
