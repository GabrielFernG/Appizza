$ErrorActionPreference = 'Stop'
$env:APPIZZA_E2E_SUITE = 'admin-reporting'
& (Join-Path $PSScriptRoot 'run-operations-refund-e2e.ps1')
exit $LASTEXITCODE
