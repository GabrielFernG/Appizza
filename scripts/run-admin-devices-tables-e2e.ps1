$ErrorActionPreference = 'Stop'
$env:APPIZZA_E2E_SUITE = 'admin-devices-tables'
$env:APPIZZA_PRESERVE_E2E_TEMP = 'true'
$runner = Join-Path $PSScriptRoot 'run-operations-refund-e2e.ps1'
if (-not (Test-Path -LiteralPath $runner -PathType Leaf)) { throw "Shared E2E runner not found: $runner" }
& $runner
exit $LASTEXITCODE
