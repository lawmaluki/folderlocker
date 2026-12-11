param([Parameter(Mandatory = $true)][string]$TrialPath)
$ErrorActionPreference = 'Stop'
$sample = Join-Path $TrialPath 'SampleFolder'
if (-not (Test-Path -LiteralPath $sample -PathType Container)) { throw 'Unlock SampleFolder in Folderlock before checking it.' }
$expected = Get-Content -LiteralPath (Join-Path $TrialPath 'expected-hashes.json') -Raw | ConvertFrom-Json
foreach ($item in $expected) {
    $path = Join-Path $sample $item.Path
    if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $item.SHA256) { throw "File contents differ: $($item.Path)" }
    Write-Host "PASS: $($item.Path)"
}
if (-not (Test-Path -LiteralPath (Join-Path $sample 'Nested\Empty') -PathType Container)) { throw 'The empty subfolder was not restored.' }
Write-Host 'PASS: empty subfolder'
Write-Host 'All original sample files are intact.'
