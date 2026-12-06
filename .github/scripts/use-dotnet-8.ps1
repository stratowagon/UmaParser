# Pins this job to the .NET 8 SDK.
#
# windows-latest and ubuntu-latest also have newer SDKs installed. Without an
# sdk pin, the dotnet host picks the newest one. The repo targets net8.0.
# global.json in the repo only opts dotnet test into Microsoft.Testing.Platform
# and does not select an SDK; this script adds the pin in the runner checkout
# (it is not committed). The .NET 8 SDK ignores that test runner setting and
# runs `dotnet test` through VSTest. The .NET 10 SDK requires the setting, so
# when this job has to create global.json it includes the same test runner.
$ErrorActionPreference = 'Stop'

$sdkPin = @'
  "sdk": {
    "version": "8.0.100",
    "rollForward": "latestFeature"
  },
'@

$path = Join-Path (Get-Location) 'global.json'
if (-not (Test-Path -LiteralPath $path)) {
    @'
{
  "sdk": {
    "version": "8.0.100",
    "rollForward": "latestFeature"
  },
  "test": {
    "runner": "Microsoft.Testing.Platform"
  }
}
'@ | Set-Content -LiteralPath $path -Encoding utf8NoBOM
}
else {
    $text = Get-Content -LiteralPath $path -Raw
    if ($text -notmatch '"sdk"\s*:') {
        $brace = $text.IndexOf('{')
        if ($brace -lt 0) {
            throw 'global.json does not contain a JSON object.'
        }
        $text = $text.Insert($brace + 1, "`r`n$sdkPin")
        Set-Content -LiteralPath $path -Value ($text.TrimEnd() + "`r`n") -Encoding utf8NoBOM
    }
}

$version = (dotnet --version).Trim()
if ($LASTEXITCODE -ne 0) {
    throw "dotnet --version failed with exit code $LASTEXITCODE"
}
if ($version -notlike '8.*') {
    throw "Expected the .NET 8 SDK (projects target net8.0). 'dotnet --version' returned '$version'. A global.json sdk pin selected a different SDK."
}
Write-Host "Using .NET SDK $version"
