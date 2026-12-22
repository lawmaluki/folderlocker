param(
    [ValidateSet('Stage','Publish')][string]$Mode = 'Stage',
    [string]$Version = '0.2.0-preview.5',
    [string]$PythonPath
)
$ErrorActionPreference = 'Stop'
if (-not $PythonPath) { $PythonPath = (Get-Command python -ErrorAction Stop).Source }
& $PythonPath (Join-Path $PSScriptRoot 'publish_release.py') --mode $Mode --version $Version
if ($LASTEXITCODE -ne 0) { throw 'GitHub release operation did not complete. Inspect saved draft state before retrying.' }
