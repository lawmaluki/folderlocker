param([switch]$BuildOnly)
$ErrorActionPreference = 'Stop'
$sdk = Join-Path $env:ProgramFiles 'dotnet\dotnet.exe'
if (-not (Test-Path -LiteralPath $sdk)) { $sdk = (Get-Command dotnet -ErrorAction Stop).Source }
$output = Join-Path $PSScriptRoot 'bin\App'
$executable = Join-Path $output 'Folden.exe'
$running = @(Get-Process Folden,Folderlock -ErrorAction SilentlyContinue | Where-Object { $_.Path -in @($executable, (Join-Path $output 'Folderlock.exe')) })
if ($running.Count -gt 0) {
    throw 'The updated Folden is already open. Use that window, or close it before rebuilding. No additional app or test folder was created.'
}
& $sdk build (Join-Path $PSScriptRoot 'Folderlock.csproj') -c Release --nologo -o $output
if ($LASTEXITCODE -ne 0) { throw 'Folden did not build. See the errors above.' }
if (-not $BuildOnly) {
    Start-Process -FilePath $executable -WorkingDirectory $PSScriptRoot
}
