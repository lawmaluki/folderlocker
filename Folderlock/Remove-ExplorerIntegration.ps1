param()
$ErrorActionPreference = 'Stop'
$registryPath = 'HKCU:\Software\Classes\Directory\shell\Folderlock.Command'
if (Test-Path -LiteralPath $registryPath) {
    $owner = (Get-ItemProperty -LiteralPath $registryPath -Name FolderlockOwner -ErrorAction SilentlyContinue).FolderlockOwner
    if ($owner -ne 'Folderlock.ExplorerIntegration.v1') { throw 'This registration is not owned by this installer. Nothing was removed.' }
    # Fixed, app-owned registry key only. No filesystem deletion and no other shell verbs.
    Remove-Item -LiteralPath $registryPath -Recurse
}
Write-Host 'Folderlock Explorer menu removed. The application, vaults and shortcuts were retained.'
