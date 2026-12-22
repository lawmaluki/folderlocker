param([switch]$PrepareOnly)
$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'Start-Folderlock.ps1') -BuildOnly

# Each launch creates a new disposable trial and never overwrites earlier tests.
$trial = Join-Path $PSScriptRoot ('TestData\Trial-' + [Guid]::NewGuid().ToString('N').Substring(0, 8))
$sample = Join-Path $trial 'SampleFolder'
$null = New-Item -ItemType Directory -Path (Join-Path $sample 'Nested\Empty')
[IO.File]::WriteAllText((Join-Path $sample 'hello.txt'), "Folden disposable test file.`r`nKeep this content unchanged for the hash check.")
[IO.File]::WriteAllText((Join-Path $sample 'Nested\notes.txt'), 'Nested folders should return to their original location.')
[IO.File]::WriteAllBytes((Join-Path $sample 'empty.bin'), [byte[]]@())
$bytes = New-Object byte[] (1048576 + 83)
$rng = [Security.Cryptography.RandomNumberGenerator]::Create()
try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
[IO.File]::WriteAllBytes((Join-Path $sample 'large.bin'), $bytes)
$expected = @(Get-ChildItem -LiteralPath $sample -File -Recurse | ForEach-Object {
    [PSCustomObject]@{ Path = $_.FullName.Substring($sample.Length + 1); SHA256 = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash }
})
$expected | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $trial 'expected-hashes.json') -Encoding UTF8
$instructions = @"
Folden disposable trial

1. Click Lock existing folder and select:
$sample
2. Choose a test password or passphrase of at least 16 characters.
3. Tick "Create a recovery code", choose Next, save all eight groups away from
   the folder, enter them again and continue. Confirm the folder.
   SampleFolder should disappear. SampleFolder.folderlock should remain.
4. Try a wrong password. SampleFolder must remain absent.
5. Choose Forgot password? and verify the saved code. Set a different password.
   The folder should stay locked. Unlock it with the new password.
6. While unlocked, double-click Verify-restored.cmd in this trial folder.
   It should report PASS for all files and the empty subfolder.
7. Edit a sample file, close its editor, then Lock folder and unlock again.
   Verify your edit manually; the original hash check will now intentionally fail.
8. Lock folder before closing. Reopen the app, choose Open vault, and select
   SampleFolder.folderlock to unlock again.

Only use disposable files until broader device testing and security review.
Keep the entire .folderlock directory. Recovery needs a saved code or working Windows Hello.
Use a unique password; copied vaults can be attacked offline.
"@
$instructions | Set-Content -LiteralPath (Join-Path $trial 'READ-ME.txt') -Encoding UTF8
$verifyScript = Join-Path $PSScriptRoot 'Verify-FolderlockDemo.ps1'
$verifyCommand = '@echo off' + "`r`n" + 'powershell.exe -NoProfile -ExecutionPolicy Bypass -File "' + $verifyScript + '" -TrialPath "%~dp0"' + "`r`npause`r`n"
[IO.File]::WriteAllText((Join-Path $trial 'Verify-restored.cmd'), $verifyCommand)
Write-Host "Disposable sample: $sample"
Write-Host 'Click Lock existing folder in the app, then select that folder.'
if (-not $PrepareOnly) {
    # These visible windows are the interactive app and test instructions for the user.
    Start-Process -FilePath (Join-Path $PSScriptRoot 'bin\App\Folden.exe') -WorkingDirectory $PSScriptRoot
    Start-Process -FilePath 'explorer.exe' -ArgumentList ('"' + $trial + '"')
    Start-Process -FilePath 'notepad.exe' -ArgumentList ('"' + (Join-Path $trial 'READ-ME.txt') + '"')
}
