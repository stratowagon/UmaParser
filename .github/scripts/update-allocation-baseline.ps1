# Rewrite tests/UmaParser.Core.Tests/Import/allocation-baseline.json from a
# Release run. Review the diff before committing. Debug builds are refused.
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$root = Resolve-Path (Join-Path $PSScriptRoot '../..')
Set-Location $root
$env:UPDATE_ALLOCATION_BASELINE = '1'
dotnet test tests/UmaParser.Core.Tests/UmaParser.Core.Tests.csproj -c Release --filter FullyQualifiedName~AllocationBudgetTests
