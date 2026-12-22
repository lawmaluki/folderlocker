param()
$ErrorActionPreference = 'Stop'
$sdk = Join-Path $env:ProgramFiles 'dotnet\dotnet.exe'
if (-not (Test-Path -LiteralPath $sdk)) { $sdk = (Get-Command dotnet -ErrorAction Stop).Source }
$installDirectory = Join-Path $env:LOCALAPPDATA 'Programs\Folderlock'
$executable = Join-Path $installDirectory 'Folden.exe'
$registryPath = 'HKCU:\Software\Classes\Directory\shell\Folderlock.Command'
$owner = 'Folderlock.ExplorerIntegration.v1'
$installMarker = Join-Path $installDirectory '.folderlock-explorer-install'
if (Test-Path -LiteralPath $installDirectory) {
    if (-not (Test-Path -LiteralPath $installMarker) -or (Get-Content -LiteralPath $installMarker -Raw).Trim() -ne $owner) {
        throw 'The installation directory is not owned by this installer. Nothing was overwritten.'
    }
}
if (Test-Path -LiteralPath $registryPath) {
    $registeredOwner = (Get-ItemProperty -LiteralPath $registryPath -Name FolderlockOwner -ErrorAction SilentlyContinue).FolderlockOwner
    if ($registeredOwner -ne $owner) { throw 'An unrecognized registration already occupies Folderlock.Command. Nothing was changed.' }
}
$running = @(Get-Process Folden,Folderlock -ErrorAction SilentlyContinue | Where-Object { $_.Path -in @($executable, (Join-Path $installDirectory 'Folderlock.exe')) })
if ($running.Count -gt 0) { throw 'Close the installed Folden normally before updating Explorer integration.' }
$output = Join-Path $PSScriptRoot ('bin\ExplorerInstall\' + [Guid]::NewGuid().ToString('N'))
& $sdk publish (Join-Path $PSScriptRoot 'Folderlock.csproj') -c Release --self-contained false --nologo -o $output
if ($LASTEXITCODE -ne 0) { throw 'Build failed. Explorer registration was not changed.' }
New-Item -ItemType Directory -Path $installDirectory -Force | Out-Null
Set-Content -LiteralPath $installMarker -Value $owner -Encoding ASCII
# Publish output contains only app binaries and assets; vaults are never copied or removed here.
Get-ChildItem -LiteralPath $output -File -Recurse | Where-Object { $_.Extension -in '.exe', '.dll', '.json', '.ico', '.pdb', '.txt', '.md' } | ForEach-Object {
    $relative = $_.FullName.Substring($output.TrimEnd('\').Length + 1)
    $destination = Join-Path $installDirectory $relative
    New-Item -ItemType Directory -Path (Split-Path -Parent $destination) -Force | Out-Null
    Copy-Item -LiteralPath $_.FullName -Destination $destination -Force
}
New-Item -Path $registryPath -Force | Out-Null
New-ItemProperty -LiteralPath $registryPath -Name FolderlockOwner -Value $owner -PropertyType String -Force | Out-Null
New-ItemProperty -LiteralPath $registryPath -Name MUIVerb -Value 'Open / protect with Folden' -PropertyType String -Force | Out-Null
New-ItemProperty -LiteralPath $registryPath -Name Icon -Value ('"' + (Join-Path $installDirectory 'Folderlock.ico') + '",0') -PropertyType String -Force | Out-Null
New-ItemProperty -LiteralPath $registryPath -Name MultiSelectModel -Value 'Single' -PropertyType String -Force | Out-Null
$commandKey = New-Item -Path (Join-Path $registryPath 'command') -Force
$commandKey.SetValue('', ('"' + $executable + '" --explorer "%1"'), [Microsoft.Win32.RegistryValueKind]::String)
Write-Host 'Explorer integration installed for your Windows account.'
Write-Host 'Close older Folden / Folderlock windows normally before using this version.'
Write-Host 'Right-click one local folder > Show more options > Open / protect with Folden.'
Write-Host ('Application: ' + $executable)
