param(
    [ValidatePattern('^\d+\.\d+\.\d+(-preview\.\d+)?$')][string]$Version = '0.2.0-preview.5',
    [string]$CompilerPath
)
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$sdk = Join-Path $env:ProgramFiles 'dotnet\dotnet.exe'
if (-not (Test-Path -LiteralPath $sdk)) { $sdk = (Get-Command dotnet -ErrorAction Stop).Source }
if (-not $CompilerPath) {
    $candidates = @(
        (Join-Path $projectRoot '.tools\inno-setup\compiler\ISCC.exe'),
        (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
        (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe')
    )
    $CompilerPath = $candidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    if (-not $CompilerPath) { $CompilerPath = (Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source }
}
if (-not $CompilerPath -or -not (Test-Path -LiteralPath $CompilerPath)) {
    throw 'Install Inno Setup 6 from https://jrsoftware.org/inno-setup/downloads or supply -CompilerPath to ISCC.exe.'
}
$baseVersion = ($Version -split '-')[0]
$revision = if ($Version -match '-preview\.(\d+)$') { $Matches[1] } else { '0' }
$fileVersion = $baseVersion + '.' + $revision
$artifactRoot = Join-Path $projectRoot 'artifacts\installer'
$payload = Join-Path $artifactRoot ('payload\' + [Guid]::NewGuid().ToString('N'))
$output = Join-Path $artifactRoot ('dist\' + $Version)
New-Item -ItemType Directory -Path $payload,$output -Force | Out-Null
& $sdk publish (Join-Path $projectRoot 'Folderlock\Folderlock.csproj') -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=false -p:PublishTrimmed=false "-p:Version=$Version" "-p:FileVersion=$fileVersion" `
    "-p:AssemblyVersion=$baseVersion.0" "-p:InformationalVersion=$Version" -p:IncludeSourceRevisionInInformationalVersion=false `
    -o $payload --nologo
if ($LASTEXITCODE -ne 0) { throw 'Self-contained publish failed.' }
$runtimeConfig = Get-Content -LiteralPath (Join-Path $payload 'Folden.runtimeconfig.json') -Raw | ConvertFrom-Json
if (-not $runtimeConfig.runtimeOptions.includedFrameworks -or $runtimeConfig.runtimeOptions.frameworks) { throw 'Publish did not bundle its runtime.' }
foreach ($name in @('Folden.exe','Folderlock.exe','Folden.dll','coreclr.dll','hostfxr.dll','System.Windows.Forms.dll')) {
    if (-not (Test-Path -LiteralPath (Join-Path $payload $name))) { throw ('Missing self-contained payload file: ' + $name) }
}
# Include the runtime redistributors' notices from the exact restored pack versions.
$packageFolder = (Get-Content -LiteralPath (Join-Path $projectRoot 'Folderlock\obj\project.assets.json') -Raw | ConvertFrom-Json).packageFolders.PSObject.Properties.Name | Select-Object -First 1
$licenseFolder = Join-Path $payload 'Runtime-Licenses'
New-Item -ItemType Directory -Path $licenseFolder -Force | Out-Null
foreach ($framework in $runtimeConfig.runtimeOptions.includedFrameworks) {
    $packName = if ($framework.name -eq 'Microsoft.WindowsDesktop.App') { 'microsoft.windowsdesktop.app.runtime.win-x64' } else { 'microsoft.netcore.app.runtime.win-x64' }
    $packFolder = Join-Path (Join-Path $packageFolder $packName) $framework.version
    $notices = @(Get-ChildItem -LiteralPath $packFolder -File | Where-Object { $_.Name -match '(?i)license|third.*notice' })
    if (-not $notices.Count) { throw ('Runtime license notices missing: ' + $packName) }
    foreach ($notice in $notices) { Copy-Item -LiteralPath $notice.FullName -Destination (Join-Path $licenseFolder ($framework.name + '-' + $notice.Name)) }
}
$guide = (Get-Content -LiteralPath (Join-Path $PSScriptRoot 'TESTER-GUIDE.txt') -Raw).Replace('0.2.0-preview.5', $Version)
Set-Content -LiteralPath (Join-Path $payload 'TESTER-GUIDE.txt') -Value $guide -Encoding UTF8
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Enable-ExplorerIntegration.ps1'),(Join-Path $PSScriptRoot 'Enable-ExplorerIntegration.cmd') -Destination $payload
Set-Content -LiteralPath (Join-Path $output 'TESTER-GUIDE.txt') -Value $guide -Encoding UTF8
foreach ($name in @('Folden-Beginners-Guide.pdf','Folden-Beginners-Guide.docx')) {
    Copy-Item -LiteralPath (Join-Path $projectRoot ('Documents\' + $name)) -Destination $payload
    Copy-Item -LiteralPath (Join-Path $projectRoot ('Documents\' + $name)) -Destination $output
}
foreach ($destination in @($payload,$output)) { Copy-Item -LiteralPath (Join-Path $projectRoot 'Folderlock\KEYBOARD_SHORTCUTS.md') -Destination $destination }
$commit = (& git -C $projectRoot rev-parse HEAD).Trim()
# Reference documents and ignored artifacts are not application/package inputs.
$dirty = @(& git -C $projectRoot status --porcelain --untracked-files=all -- Folderlock Packaging '*.cmd' .gitignore README.md PROJECT_PROGRESS.md Documents/Folden-Beginners-Guide.pdf Documents/Folden-Beginners-Guide.docx docs/BEGINNERS_GUIDE.md).Count -gt 0
$payloadFiles = @(Get-ChildItem -LiteralPath $payload -File -Recurse | Where-Object { $_.Extension -ne '.pdb' } | ForEach-Object {
    [ordered]@{ path = $_.FullName.Substring($payload.Length + 1); bytes = $_.Length; sha256 = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash }
})
$manifest = [ordered]@{
    product = 'Folden'; version = $Version; fileVersion = $fileVersion; architecture = 'win-x64'; minimumWindowsBuild = 22621;
    selfContained = $true; signed = $false; builtAtUtc = [DateTime]::UtcNow.ToString('O');
    sourceCommit = $commit; sourceIncludesUncommittedChanges = $dirty;
    sourceStatusScope = 'Application, packaging, root launchers and project documentation; unrelated reference documents excluded.';
    runtimeFrameworks = $runtimeConfig.runtimeOptions.includedFrameworks; payloadFiles = $payloadFiles
}
$manifestText = $manifest | ConvertTo-Json -Depth 8
Set-Content -LiteralPath (Join-Path $payload 'BUILD-MANIFEST.json') -Value $manifestText -Encoding UTF8
Set-Content -LiteralPath (Join-Path $output 'BUILD-MANIFEST.json') -Value $manifestText -Encoding UTF8
& $CompilerPath /Q "/DAppVersion=$Version" "/DFileVersion=$fileVersion" "/DPayloadDir=$payload" "/DOutputDir=$output" (Join-Path $PSScriptRoot 'Folderlock.iss')
if ($LASTEXITCODE -ne 0) { throw 'Installer compilation failed.' }
$installer = Join-Path $output ("Folden-Setup-$Version-win-x64.exe")
$hash = (Get-FileHash -LiteralPath $installer -Algorithm SHA256).Hash
Set-Content -LiteralPath (Join-Path $output 'SHA256SUMS.txt') -Value ($hash + '  ' + [IO.Path]::GetFileName($installer)) -Encoding ASCII
Write-Host ('Installer: ' + $installer)
Write-Host ('SHA-256: ' + $hash)
Write-Host 'Unsigned test preview. Installer lifecycle checks must be recorded before distributing.'
