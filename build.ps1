param(
    [switch]$RestoreOnly
)

$candidatePaths = @(
    "C:\Program Files\dotnet\dotnet.exe",
    "C:\Program Files (x86)\dotnet\dotnet.exe"
)

$dotnet = $null
foreach ($candidate in $candidatePaths) {
    if (-not (Test-Path $candidate)) {
        continue
    }

    $sdks = & $candidate --list-sdks
    if ($sdks) {
        $dotnet = $candidate
        break
    }
}

if (-not $dotnet) {
    throw "No usable dotnet SDK installation was found in Program Files."
}

${sdkInfo} = & $dotnet --list-sdks
Write-Host "Using $dotnet"
Write-Host "SDKs:"
$sdkInfo | ForEach-Object { Write-Host "  $_" }

& $dotnet restore .\src\CheckProcces.Core\CheckProcces.Core.csproj --configfile .\NuGet.Config
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

& $dotnet restore .\src\CheckProcces.Infrastructure\CheckProcces.Infrastructure.csproj --configfile .\NuGet.Config
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

& $dotnet restore .\src\CheckProcces.Desktop\CheckProcces.Desktop.csproj --configfile .\NuGet.Config
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

if ($RestoreOnly) {
    exit 0
}

& $dotnet build .\src\CheckProcces.Core\CheckProcces.Core.csproj --configfile .\NuGet.Config -c Debug
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

& $dotnet build .\src\CheckProcces.Infrastructure\CheckProcces.Infrastructure.csproj --configfile .\NuGet.Config -c Debug
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

& $dotnet build .\src\CheckProcces.Desktop\CheckProcces.Desktop.csproj --configfile .\NuGet.Config -c Debug
exit $LASTEXITCODE
