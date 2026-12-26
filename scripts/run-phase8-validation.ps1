$ErrorActionPreference = 'Stop'
$runId = [Guid]::NewGuid().ToString('N')
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$stateRoot = Join-Path $root '.recovery/phase8-validation'
New-Item -ItemType Directory -Path $stateRoot -Force | Out-Null
$statePath = Join-Path $stateRoot 'state.json'
$stages = @(
  @{ Name = 'admin-catalog'; Script = 'run-admin-catalog-e2e.ps1'; Suite = 'admin-catalog' },
  @{ Name = 'admin-devices-tables'; Script = 'run-admin-devices-tables-e2e.ps1'; Suite = 'admin-devices-tables' },
  @{ Name = 'admin-establishment'; Script = 'run-admin-establishment-e2e.ps1'; Suite = 'admin-establishment' },
  @{ Name = 'refunds'; Script = 'run-operations-refund-e2e.ps1'; Suite = 'refunds' }
)
$requested = $env:APPIZZA_PHASE8_STAGES
if ($requested) { $selected = $requested.Split(',') | ForEach-Object { $_.Trim() } } else { $selected = $stages.Name }
$state = [ordered]@{ runId = $runId; commit = (git rev-parse HEAD); startedAt = (Get-Date).ToUniversalTime().ToString('o'); stages = [ordered]@{} }
foreach ($stage in $stages) { $state.stages[$stage.Name] = [ordered]@{ status = 'PENDING'; script = $stage.Script; startedAt = $null; finishedAt = $null; exitCode = $null } }
function Save-State { $state | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath $statePath -Encoding UTF8 }
Save-State
$failed = @()
foreach ($stage in $stages) {
  if ($selected -notcontains $stage.Name) { continue }
  $entry = $state.stages[$stage.Name]
  $entry.status = 'RUNNING'; $entry.startedAt = (Get-Date).ToUniversalTime().ToString('o'); Save-State
  $log = Join-Path $stateRoot "$runId-$($stage.Name).log"
  Write-Host "=== Phase 8 stage $($stage.Name) [$runId] ==="
  $oldSuite = $env:APPIZZA_E2E_SUITE; $env:APPIZZA_E2E_SUITE = $stage.Suite
  try {
    & (Join-Path $PSScriptRoot $stage.Script) *> $log
    $entry.exitCode = $LASTEXITCODE
    if ($LASTEXITCODE -eq 0) { $entry.status = 'PASS' } else { $entry.status = 'FAIL'; $failed += $stage.Name }
  } catch {
    $_ | Out-String | Set-Content $log
    $entry.status = 'FAIL'; $entry.exitCode = 1; $failed += $stage.Name
  } finally {
    if ($null -eq $oldSuite) { Remove-Item Env:APPIZZA_E2E_SUITE -ErrorAction SilentlyContinue } else { $env:APPIZZA_E2E_SUITE = $oldSuite }
    $entry.finishedAt = (Get-Date).ToUniversalTime().ToString('o'); Save-State
  }
  Get-Content $log -Tail 20
  if ($entry.status -eq 'FAIL') { break }
}
$state.finishedAt = (Get-Date).ToUniversalTime().ToString('o')
$state.selectedStages = @($selected)
$state.consolidated = ($failed.Count -eq 0 -and @($selected).Count -eq $stages.Count)
Save-State
if ($failed.Count -gt 0) { Write-Error ("Phase 8 validation failed: " + ($failed -join ', ')); exit 1 }
if (-not $state.consolidated) { Write-Host "Selected Phase 8 stages: PASS [$runId]; consolidated certification: NOT RUN"; exit 0 }
Write-Host "Phase 8 validation: PASS [$runId]"
exit 0
