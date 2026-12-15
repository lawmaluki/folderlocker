param([string]$Version = '0.2.0-preview.2', [switch]$IsolatedAppId, [string]$PayloadDir)
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$artifactRoot = Join-Path $projectRoot 'artifacts\installer'
$installer = Join-Path $artifactRoot ("dist\Folderlock-Setup-$Version-win-x64.exe")
if (-not (Test-Path -LiteralPath $installer)) { throw 'Build the installer first.' }
if (@(Get-Process Folderlock -ErrorAction SilentlyContinue).Count) { throw 'Close Folderlock normally before installer lifecycle tests.' }
$testIdentity = '{6CC97C8D-FA1A-4C44-897B-53921F390DB4}'
if ($IsolatedAppId) {
    if (-not $PayloadDir -or -not (Test-Path -LiteralPath (Join-Path $PayloadDir 'BUILD-MANIFEST.json'))) { throw 'Supply the exact published payload directory for the isolated identity test.' }
    $payloadManifest = Get-Content -LiteralPath (Join-Path $PayloadDir 'BUILD-MANIFEST.json') -Raw | ConvertFrom-Json
    if ($payloadManifest.version -ne $Version) { throw 'Payload version differs from the requested installer version.' }
    $compiler = Join-Path $projectRoot '.tools\inno-setup\compiler\ISCC.exe'
    if (-not (Test-Path -LiteralPath $compiler)) { throw 'The isolated identity test requires the local Inno Setup compiler.' }
    $fixtureOutput = Join-Path $artifactRoot 'fixture'
    New-Item -ItemType Directory -Path $fixtureOutput -Force | Out-Null
    & $compiler /Q /DLifecycleFixture=1 "/DAppVersion=$Version" "/DFileVersion=$($payloadManifest.fileVersion)" "/DPayloadDir=$PayloadDir" "/DOutputDir=$fixtureOutput" (Join-Path $PSScriptRoot 'Folderlock.iss')
    if ($LASTEXITCODE -ne 0) { throw 'Isolated installer compilation failed.' }
    $installer = Join-Path $fixtureOutput ("Folderlock-Setup-$Version-win-x64-lifecycle.exe")
    $testIdentity = '{A73BAA4B-D91C-4F16-89B3-BEC2E70FD270}'
}
$uninstallKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\' + $testIdentity + '_is1'
if (Test-Path -LiteralPath $uninstallKey) { throw 'A real packaged installation exists. Run lifecycle tests on a clean test account instead.' }
$smokeRoot = Join-Path $artifactRoot ('smoke\' + [Guid]::NewGuid().ToString('N'))
$appDirectory = Join-Path $smokeRoot 'installed'
$menu = 'HKCU:\Software\Classes\Directory\shell\Folderlock.Command'
$checks = New-Object System.Collections.Generic.List[string]
$group = 'Folderlock Installer Smoke Test'
New-Item -ItemType Directory -Path $smokeRoot -Force | Out-Null
function Assert-Check([bool]$Value, [string]$Name) {
    if (-not $Value) { throw ('FAILED: ' + $Name) }
    $checks.Add($Name); Write-Output ('PASS: ' + $Name)
}
function Read-Menu {
    $snapshot = [ordered]@{ exists = (Test-Path -LiteralPath $menu); values = @{}; commandExists = $false; command = '' }
    if ($snapshot.exists) {
        $key = Get-Item -LiteralPath $menu
        foreach ($name in $key.GetValueNames()) { $snapshot.values[$name] = $key.GetValue($name) }
        $snapshot.commandExists = Test-Path -LiteralPath (Join-Path $menu 'command')
        if ($snapshot.commandExists) { $snapshot.command = (Get-Item -LiteralPath (Join-Path $menu 'command')).GetValue('') }
    }
    return $snapshot
}
function Restore-Menu($Snapshot) {
    if (Test-Path -LiteralPath $menu) { Remove-Item -LiteralPath $menu -Recurse }
    if ($Snapshot.exists) {
        $key = New-Item -Path $menu -Force
        foreach ($name in $Snapshot.values.Keys) { $key.SetValue($name, [string]$Snapshot.values[$name], [Microsoft.Win32.RegistryValueKind]::String) }
        if ($Snapshot.commandExists) { $commandKey = New-Item -Path (Join-Path $menu 'command') -Force; $commandKey.SetValue('', [string]$Snapshot.command) }
    }
}
function Invoke-Setup([string]$Label, [string]$Tasks = 'explorer', [string]$Directory = $appDirectory) {
    $log = Join-Path $smokeRoot ($Label + '.log')
    $process = Start-Process -FilePath $installer -ArgumentList @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-',
        ('/DIR="' + $Directory + '"'), ('/GROUP="' + $group + '"'), ('/TASKS="' + $Tasks + '"'), ('/LOG="' + $log + '"')) -WindowStyle Hidden -Wait -PassThru
    return $process.ExitCode
}
$originalMenu = Read-Menu
if ($originalMenu.exists -and $originalMenu.values['FolderlockOwner'] -ne 'Folderlock.ExplorerIntegration.v1') { throw 'An unrecognized Explorer registration exists; test will not replace it.' }
$originalMenu | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $smokeRoot 'original-menu.json') -Encoding UTF8
$installed = $false
try {
    $guard = New-Object System.Threading.Mutex -ArgumentList $false,'Local\Folderlock.InstallerGuard'
    try { Assert-Check ((Invoke-Setup 'running-guard') -ne 0) 'setup refuses installation while the application guard is present' }
    finally { $guard.Dispose() }
    Assert-Check (-not (Test-Path -LiteralPath (Join-Path $appDirectory 'Folderlock.exe'))) 'running-app rejection installs no executable'
    Assert-Check ((Invoke-Setup 'fresh-install') -eq 0) 'fresh silent installation succeeds'
    $installed = $true
    $manifest = Get-Content -LiteralPath (Join-Path $appDirectory 'BUILD-MANIFEST.json') -Raw | ConvertFrom-Json
    foreach ($file in $manifest.payloadFiles) {
        $target = Join-Path $appDirectory $file.path
        if (-not (Test-Path -LiteralPath $target) -or (Get-FileHash -LiteralPath $target).Hash -ne $file.sha256) { throw ('Payload mismatch: ' + $file.path) }
    }
    Assert-Check ($manifest.selfContained -eq $true) 'installed payload hashes match the self-contained build manifest'
    Assert-Check ((Get-ItemProperty -LiteralPath $menu).MultiSelectModel -eq 'Single' -and
        (Get-Item -LiteralPath (Join-Path $menu 'command')).GetValue('') -eq ('"' + (Join-Path $appDirectory 'Folderlock.exe') + '" --explorer "%1"')) 'Explorer command quotes the installed executable and selected path'
    $emptyRuntime = Join-Path $smokeRoot 'empty-runtime'; New-Item -ItemType Directory -Path $emptyRuntime -Force | Out-Null
    $start = New-Object System.Diagnostics.ProcessStartInfo
    $start.FileName = Join-Path $appDirectory 'Folderlock.exe'; $start.Arguments = '--installation-check'
    $start.UseShellExecute = $false; $start.CreateNoWindow = $true
    $start.EnvironmentVariables['DOTNET_ROOT'] = $emptyRuntime
    $start.EnvironmentVariables['DOTNET_ROOT_X64'] = $emptyRuntime
    $start.EnvironmentVariables['DOTNET_MULTILEVEL_LOOKUP'] = '0'
    $probe = [System.Diagnostics.Process]::Start($start)
    if (-not $probe.WaitForExit(30000)) { throw 'Installation check did not exit. No vault operations are performed by this probe.' }
    Assert-Check ($probe.ExitCode -eq 0) 'packaged runtime and desktop controls initialize with external runtime paths disabled'
    $probe.Dispose()
    Assert-Check ((Get-Item -LiteralPath (Join-Path $appDirectory 'Folderlock.exe')).VersionInfo.FileVersion -eq $manifest.fileVersion) 'installed executable carries the preview file version'
    $fixture = Join-Path $appDirectory 'UserKeep.folderlock'; New-Item -ItemType Directory -Path $fixture -Force | Out-Null
    Set-Content -LiteralPath (Join-Path $fixture 'keep.txt') -Value 'Unrelated user data fixture; retain during uninstall.'
    $outsideFixture = Join-Path $smokeRoot 'RecoveryKeep'; New-Item -ItemType Directory -Path $outsideFixture -Force | Out-Null
    Set-Content -LiteralPath (Join-Path $outsideFixture 'keep.txt') -Value 'Recovery fixture; retain during uninstall.'
    Assert-Check ((Invoke-Setup 'update') -eq 0 -and (Test-Path -LiteralPath (Join-Path $fixture 'keep.txt'))) 'reinstall/update retains unrelated data in the application directory'
    Assert-Check ((Invoke-Setup 'without-explorer' '') -eq 0 -and -not (Test-Path -LiteralPath $menu)) 'Explorer integration can be unchecked on update'
    Assert-Check ((Invoke-Setup 'restore-explorer') -eq 0 -and (Test-Path -LiteralPath $menu)) 'Explorer integration can be re-enabled'
    $foreign = Join-Path $smokeRoot 'unrecognized'; New-Item -ItemType Directory -Path $foreign -Force | Out-Null
    Set-Content -LiteralPath (Join-Path $foreign 'keep.txt') -Value 'Foreign data'
    Assert-Check ((Invoke-Setup 'foreign-directory' 'explorer' $foreign) -ne 0 -and
        -not (Test-Path -LiteralPath (Join-Path $foreign 'Folderlock.exe')) -and (Get-Content -LiteralPath (Join-Path $foreign 'keep.txt')) -eq 'Foreign data') 'unrecognized installation directory is preserved and rejected'
    $owned = Read-Menu
    Set-ItemProperty -LiteralPath $menu -Name FolderlockOwner -Value 'Unrelated.Test.Registration'
    try { Assert-Check ((Invoke-Setup 'foreign-registration') -ne 0) 'setup refuses an unrecognized Explorer registration' }
    finally { Restore-Menu $owned }
    $uninstaller = Join-Path $appDirectory 'unins000.exe'
    $guard = New-Object System.Threading.Mutex -ArgumentList $false,'Local\Folderlock.InstallerGuard'
    try {
        $blocked = Start-Process -FilePath $uninstaller -ArgumentList @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART',('/LOG="' + (Join-Path $smokeRoot 'blocked-uninstall.log') + '"')) -WindowStyle Hidden -Wait -PassThru
        Assert-Check ($blocked.ExitCode -ne 0 -and (Test-Path -LiteralPath (Join-Path $appDirectory 'Folderlock.exe'))) 'uninstall refuses to remove a running application'
    } finally { $guard.Dispose() }
    $uninstall = Start-Process -FilePath $uninstaller -ArgumentList @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART',('/LOG="' + (Join-Path $smokeRoot 'uninstall.log') + '"')) -WindowStyle Hidden -Wait -PassThru
    Assert-Check ($uninstall.ExitCode -eq 0) 'silent uninstall succeeds'
    $installed = $false
    Assert-Check (-not (Test-Path -LiteralPath (Join-Path $appDirectory 'Folderlock.exe')) -and -not (Test-Path -LiteralPath $menu) -and -not (Test-Path -LiteralPath $uninstallKey)) 'uninstall removes app binary, owned Explorer registration and uninstall entry'
    Assert-Check ((Test-Path -LiteralPath (Join-Path $fixture 'keep.txt')) -and (Test-Path -LiteralPath (Join-Path $outsideFixture 'keep.txt'))) 'uninstall retains user vault and recovery fixtures'
    $report = @('Folderlock installer verification', ('Version: ' + $Version), ('UTC: ' + [DateTime]::UtcNow.ToString('O')), '', ('Passed: ' + $checks.Count), '') + @($checks | ForEach-Object { 'PASS: ' + $_ }) + @('',
        ('Tests used an isolated installation folder; isolated AppId: ' + $IsolatedAppId.IsPresent + '.'),
        'When enabled, the fixture differs only by AppId and output filename; its payload and installer code match the release build.',
        'Original Explorer registration was restored afterwards.',
        'External runtime lookup was disabled for the startup probe; a clean PC without an SDK was not available.',
        'The quiet startup probe created desktop controls without showing the app or accessing vaults.',
        'Interactive installer/app rendering, SmartScreen reputation and clean-machine behavior remain unverified.',
        'The installer is unsigned. No certificate or signing claim is included.')
    $report | Set-Content -LiteralPath (Join-Path $artifactRoot 'dist\INSTALLER-VERIFICATION.txt') -Encoding UTF8
} finally {
    if ($installed -and (Test-Path -LiteralPath (Join-Path $appDirectory 'unins000.exe'))) {
        $cleanup = Start-Process -FilePath (Join-Path $appDirectory 'unins000.exe') -ArgumentList @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART') -WindowStyle Hidden -Wait -PassThru
        Write-Output ('Test installation cleanup exit: ' + $cleanup.ExitCode)
    }
    Restore-Menu $originalMenu
}
