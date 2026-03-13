# CheckProcces
<<<<<<< HEAD

Minimalist Windows desktop process watcher in a compact technical style. The MVP is built as a transparent monitor: it uses standard Windows APIs, shows data progressively, and explicitly reports when telemetry is unavailable without audit or ETW.

## Safety boundary

This project intentionally does **not** implement hidden monitoring, evasion, code injection, rootkits, driver tricks, stealth persistence, or anything designed to conceal observation from malware. If you need deeper telemetry, the safe path is to enable the appropriate Windows audit or ETW sources and surface that state clearly in the UI.

## Recommended stack

- UI: `C# + WPF` on `net8.0-windows`
- Pattern: lightweight `MVVM`
- Process data: `System.Diagnostics.Process`
- Network ownership: `GetExtendedTcpTable` / `GetExtendedUdpTable` from `iphlpapi.dll`
- Disk and GPU metadata: built-in PowerShell CIM queries, no external NuGet package
- Process I/O: `GetProcessIoCounters`
- File events: Windows Audit Policy or ETW, enabled transparently by the user

## Solution structure

```text
CheckProcces.sln
src/
  CheckProcces.Core/
    Models/
    Services/
  CheckProcces.Infrastructure/
    Native/
    Services/
  CheckProcces.Desktop/
    Commands/
    Converters/
    Styles/
    ViewModels/
    Views/
```

## Screens and components

1. `MainWindow`
   - custom compact title bar
   - search field
   - process table
   - lower detail section
2. Process table
   - name
   - PID
   - CPU
   - RAM
   - start time
   - network activity summary
   - executable path
3. Detail categories
   - `[СЕТЬ]`
   - `[ДИСК]`
   - `[ВИДЕО]`
   - `[ПОТОКИ]`
   - `[ФАЙЛЫ]`
   - `[ЖУРНАЛ]`

## Class architecture

- `IProcessMonitorService`: application-facing contract for process and detail snapshots
- `IShellNavigationService`: open folder / reveal executable in Explorer
- `WindowsProcessMonitorService`: safe Windows implementation of process, network, disk, GPU, thread, file-note, and journal snapshots
- `NetworkTableReader`: native TCP/UDP owner table reader
- `ProcessIoReader`: native process I/O counter reader
- `MainWindowViewModel`: search, selection, refresh loop, detail loading, shell commands
- `RelayCommand` / `AsyncRelayCommand`: small MVVM command helpers

## MVP coverage

- Process list with search and sorting
- Lower detail panel that stays hidden until a process is selected
- Category switcher on the right
- Network snapshot for the selected process
- Disk location and I/O counters
- Installed GPU list
- Thread snapshot, parent PID, uptime, state
- File path actions: open folder, show in Explorer, copy path
- Journal timeline built from process/network/file-availability events
- Honest limitation notes where byte counters, GPU-per-process metrics, or file audit events are not available by default

## Key code locations

- Process list snapshot:
  - `src/CheckProcces.Infrastructure/Services/WindowsProcessMonitorService.cs`
  - method `GetProcessSummariesInternal`
- Network connections by owning PID:
  - `src/CheckProcces.Infrastructure/Native/NetworkTableReader.cs`
  - method `GetOwnerRows`
- Selected-process network view model data:
  - `src/CheckProcces.Infrastructure/Services/WindowsProcessMonitorService.cs`
  - method `GetNetworkSnapshotInternal`
- Executable path and Explorer actions:
  - `src/CheckProcces.Infrastructure/Services/WindowsShellNavigationService.cs`
- Compact white UI:
  - `src/CheckProcces.Desktop/Styles/Theme.xaml`
  - `src/CheckProcces.Desktop/Views/MainWindow.xaml`

## File event telemetry

The MVP deliberately does not guess file activity. To add real file create/open/modify/delete events safely:

1. Enable `Advanced Audit Policy Configuration > Object Access > Audit File System`.
2. Add SACL entries on the directories you want to watch.
3. Read those events from Event Log, or wire explicit ETW file I/O providers.
4. Surface the enabled state in the UI so the operator understands the data source.

## Build note

This machine already has a usable SDK at `C:\Program Files (x86)\dotnet\dotnet.exe` with SDK `8.0.302`.

Build commands:

```powershell
.\build.ps1 -RestoreOnly
.\build.ps1
```

Desktop output:

```text
src/CheckProcces.Desktop/bin/Debug/net8.0-windows/CheckProcces.Desktop.exe
```
=======
Check Process - минималистичный монитор процессов Windows для тех, кто ценит прозрачность вместо магии
>>>>>>> 89def531f0d480430268be24038d81743cda2a1b
