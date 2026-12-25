$ErrorActionPreference = 'Stop'
$scripts = @(
    'run-admin-catalog-e2e.ps1',
    'run-admin-devices-tables-e2e.ps1',
    'run-admin-establishment-e2e.ps1',
    'run-operations-refund-e2e.ps1'
)
$failed = @()
foreach ($scriptName in $scripts) {
    $path = Join-Path $PSScriptRoot $scriptName
    Write-Host "=== Phase 8 E2E: $scriptName ==="
    & $path
    if ($LASTEXITCODE -ne 0) { $failed += $scriptName }
}
if ($failed.Count -gt 0) {
    Write-Error ("Phase 8 validation failed: " + ($failed -join ', '))
    exit 1
}
Write-Host 'Phase 8 E2E validation: PASS'
exit 0
