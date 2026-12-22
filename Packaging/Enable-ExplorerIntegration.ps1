param()
$ErrorActionPreference = 'Stop'
# In the installed app this script sits beside Folderlock.exe. In the source
# checkout it repairs the standard per-user installation without rebuilding it.
$installDirectory = if ((Test-Path -LiteralPath (Join-Path $PSScriptRoot 'Folden.exe')) -or (Test-Path -LiteralPath (Join-Path $PSScriptRoot 'Folderlock.exe'))) {
    $PSScriptRoot
} else {
    $installed = Get-ItemProperty -LiteralPath 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{6CC97C8D-FA1A-4C44-897B-53921F390DB4}_is1' -ErrorAction SilentlyContinue
    if ($installed -and $installed.'Inno Setup: App Path') { $installed.'Inno Setup: App Path' }
    elseif (Test-Path -LiteralPath (Join-Path $env:LOCALAPPDATA 'Programs\Folden\Folden.exe')) { Join-Path $env:LOCALAPPDATA 'Programs\Folden' }
    else { Join-Path $env:LOCALAPPDATA 'Programs\Folderlock' }
}
$executable = Join-Path $installDirectory 'Folden.exe'
if (-not (Test-Path -LiteralPath $executable)) { $executable = Join-Path $installDirectory 'Folderlock.exe' }
$marker = Join-Path $installDirectory '.folderlock-explorer-install'
$owner = 'Folderlock.ExplorerIntegration.v1'
if (-not (Test-Path -LiteralPath $executable) -or -not (Test-Path -LiteralPath $marker) -or
    (Get-Content -LiteralPath $marker -Raw).Trim() -ne $owner) {
    throw 'A recognized Folden or legacy Folderlock installation was not found. Install Folden first.'
}
$menu = 'HKCU:\Software\Classes\Directory\shell\Folderlock.Command'
if (Test-Path -LiteralPath $menu) {
    if ((Get-ItemProperty -LiteralPath $menu -Name FolderlockOwner -ErrorAction SilentlyContinue).FolderlockOwner -ne $owner) {
        throw 'An unrecognized Explorer registration already occupies this command. Nothing was overwritten.'
    }
}
New-Item -Path $menu -Force | Out-Null
foreach ($entry in @{
    FolderlockOwner = $owner
    MUIVerb = 'Open / protect with Folden'
    Icon = ('"' + (Join-Path $installDirectory 'Folderlock.ico') + '",0')
    MultiSelectModel = 'Single'
}.GetEnumerator()) {
    New-ItemProperty -LiteralPath $menu -Name $entry.Key -Value $entry.Value -PropertyType String -Force | Out-Null
}
$command = New-Item -Path (Join-Path $menu 'command') -Force
$command.SetValue('', ('"' + $executable + '" --explorer "%1"'), [Microsoft.Win32.RegistryValueKind]::String)

# Keep the installer's remembered choice in sync so a later update does not
# silently remove the menu that the user has explicitly enabled here.
$uninstall = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{6CC97C8D-FA1A-4C44-897B-53921F390DB4}_is1'
if (Test-Path -LiteralPath $uninstall) {
    $settings = Get-ItemProperty -LiteralPath $uninstall
    $registeredDirectory = $settings.'Inno Setup: App Path'
    if ($registeredDirectory -and [string]::Equals([IO.Path]::GetFullPath($registeredDirectory).TrimEnd('\'),
        [IO.Path]::GetFullPath($installDirectory).TrimEnd('\'), [StringComparison]::OrdinalIgnoreCase)) {
        $selected = @($settings.'Inno Setup: Selected Tasks' -split ',' | ForEach-Object { $_.Trim() } | Where-Object { $_ -and $_ -ne 'explorer' }) + @('explorer')
        $deselected = @($settings.'Inno Setup: Deselected Tasks' -split ',' | ForEach-Object { $_.Trim() } | Where-Object { $_ -and $_ -ne 'explorer' })
        Set-ItemProperty -LiteralPath $uninstall -Name 'Inno Setup: Selected Tasks' -Value ($selected -join ',')
        Set-ItemProperty -LiteralPath $uninstall -Name 'Inno Setup: Deselected Tasks' -Value ($deselected -join ',')
    }
}
Write-Host 'Folden Explorer integration is enabled for your Windows account.'
Write-Host 'Right-click an actual folder > Show more options > Open / protect with Folden.'
Write-Host 'Close and reopen an already-open context menu. No app rebuild or restart is required.'
