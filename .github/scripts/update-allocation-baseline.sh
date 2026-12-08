#!/usr/bin/env bash
# Rewrite tests/UmaParser.Core.Tests/Import/allocation-baseline.json from a
# Release run. Review the diff before committing. Debug builds are refused.
set -euo pipefail
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
cd "$root"
export UPDATE_ALLOCATION_BASELINE=1
dotnet test tests/UmaParser.Core.Tests/UmaParser.Core.Tests.csproj -c Release --filter FullyQualifiedName~AllocationBudgetTests
