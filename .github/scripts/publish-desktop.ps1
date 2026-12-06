# Publishes the self-contained single-file win-x64 desktop app and copies it to UmaParser.exe.
# Pass -Version 2.2.0 on a tagged release so the exe file and product version match the tag.
param(
    [string]$Version,
    [string]$OutputDirectory
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot '../..')
Set-Location -LiteralPath $repoRoot

if (-not $OutputDirectory) {
    if ($env:RUNNER_TEMP) {
        $OutputDirectory = $env:RUNNER_TEMP
    }
    else {
        $OutputDirectory = Join-Path $repoRoot 'publish'
    }
}

$OutputDirectory = [System.IO.Path]::GetFullPath($OutputDirectory)
$publishDir = Join-Path $OutputDirectory 'win-x64'
New-Item -ItemType Directory -Force -Path $publishDir | Out-Null

# CLI properties as well as the publish profile. A runtime identifier does not
# imply self-contained on .NET 8, and single-file compression defaults to off.
# Native libraries have to be included explicitly or WPF and SQLite land beside the exe.
$publishArgs = @(
    'publish'
    'UmaParser.Wpf/UmaParser.Wpf.csproj'
    '-c', 'Release'
    '-r', 'win-x64'
    '--self-contained', 'true'
    '-p:PublishProfile=win-x64'
    '-p:PublishSingleFile=true'
    '-p:SelfContained=true'
    '-p:EnableCompressionInSingleFile=true'
    '-p:IncludeNativeLibrariesForSelfExtract=true'
    '-p:PublishTrimmed=false'
    '-o', $publishDir
)

if ($Version) {
    if ($Version -notmatch '^\d+\.\d+(\.\d+){0,2}$') {
        throw "Version '$Version' is not a numeric release version such as 2.2.0."
    }
    $publishArgs += @(
        "-p:Version=$Version"
        '-p:IncludeSourceRevisionInInformationalVersion=false'
    )
}

Write-Host "dotnet $($publishArgs -join ' ')"
& dotnet @publishArgs
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE"
}

$built = Join-Path $publishDir 'UmaParser.Wpf.exe'
if (-not (Test-Path -LiteralPath $built)) {
    throw "Publish did not produce $built. The assembly name UmaParser.Wpf is kept so InternalsVisibleTo still matches."
}

$dlls = @(Get-ChildItem -LiteralPath $publishDir -Filter '*.dll' -File)
if ($dlls.Count -gt 0) {
    throw "Expected a single-file publish, but found DLLs: $($dlls.Name -join ', ')"
}

$shipped = Join-Path $OutputDirectory 'UmaParser.exe'
Copy-Item -LiteralPath $built -Destination $shipped -Force
$item = Get-Item -LiteralPath $shipped
$megabytes = [math]::Round($item.Length / 1MB, 1)
Write-Host "UmaParser.exe $megabytes MB ($($item.Length) bytes) at $($item.FullName)"
# V2.0.0 was 72,887,185 bytes and V2.1.0 was 72,905,694 bytes.
if ($item.Length -lt 40MB -or $item.Length -gt 120MB) {
    throw "UmaParser.exe is $megabytes MB. V2.0.0 and V2.1.0 shipped a compressed self-contained single-file exe of about 70 MB."
}
