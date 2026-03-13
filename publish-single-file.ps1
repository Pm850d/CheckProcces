param(
    [ValidateSet("win-x86", "win-x64")]
    [string]$RuntimeIdentifier = "win-x64"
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

Write-Host "Using $dotnet"
Write-Host "Restoring packages for $RuntimeIdentifier"

& $dotnet restore .\src\CheckProcces.Desktop\CheckProcces.Desktop.csproj `
    --configfile .\NuGet.Publish.Config `
    -r $RuntimeIdentifier `
    --ignore-failed-sources

if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "Publishing single-file self-contained app for $RuntimeIdentifier"

$publishDir = Join-Path $PSScriptRoot "publish\$RuntimeIdentifier"
if (Test-Path $publishDir) {
    Remove-Item $publishDir -Recurse -Force
}

& $dotnet publish .\src\CheckProcces.Desktop\CheckProcces.Desktop.csproj `
    --no-restore `
    --configfile .\NuGet.Publish.Config `
    -c Release `
    -r $RuntimeIdentifier `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:EnableCompressionInSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:CopyOutputSymbolsToPublishDirectory=false `
    -p:PublishTrimmed=false `
    -p:DebugType=None `
    -p:DebugSymbols=false `
    -p:PublishReadyToRun=false `
    -o $publishDir

if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Get-ChildItem $publishDir -Filter *.pdb -ErrorAction SilentlyContinue | Remove-Item -Force
Get-ChildItem $publishDir | Select-Object Name,Length,LastWriteTime
