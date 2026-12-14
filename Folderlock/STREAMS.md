# Preserving file streams

New vaults use format version 3 and preserve named file `$DATA` streams on local
storage that supports them. This includes `Zone.Identifier`, the Windows
download-origin marker that caused the earlier PDF protection failures. No
unblocking or removal of the marker is needed for new protection.

## What is preserved

The file's ordinary contents and each named stream are encrypted separately.
Stream names, lengths and SHA-256 hashes are authenticated inside the encrypted
manifest. Empty streams, binary streams larger than one encryption chunk, and
supported Unicode names are retained. Imported files are checked to ensure both
their ordinary contents and all named stream bytes were copied correctly.

Unlocking restores streams in private staging and verifies them before exposing
the restored folder. Relocking captures edits to stream contents. Before plaintext
is removed, cleanup verifies and holds the stream bytes and their encrypted
counterparts. Added, missing, changed, busy or corrupt streams stop the operation
and preserve affected recovery data. A failed restore does not publish a partial
workspace. Close applications using the files before locking.

Windows maintains sharing modes per stream. The implementation holds each known
stream against writers and rechecks the stream-name set before deletion. It does
not provide an atomic snapshot or guarantee against every malicious concurrent
stream-creation race. See [FORMAT.md](FORMAT.md) for the protocol and residual limit.
The Windows behavior is documented in [File Streams](https://learn.microsoft.com/en-us/windows/win32/fileio/file-streams)
and [FindFirstStreamW](https://learn.microsoft.com/en-us/windows/win32/api/fileapi/nf-fileapi-findfirststreamw).

## Limits and older vaults

- New version-3 vaults require this updated app. Earlier builds reject their
  header version rather than restore only ordinary file bytes.
- Version-1 and version-2 vaults remain readable and can be relocked with ordinary
  files. They are not upgraded in place and continue to reject named streams.
- To migrate, recover and verify your files, relock the old vault, and protect a
  verified copy with a new version-3 vault/password. Keep the old vault and backups
  until both ordinary contents and stream data have been checked. Copies used for
  migration must themselves preserve streams; the new import workflow verifies this.
- Named streams attached to directories, including the selected root, remain
  unsupported and are rejected. System, cloud-placeholder, hard-link and other
  existing restrictions still apply.
- Limits: 128 named streams per file, 100,000 named streams per vault, 255 UTF-16
  code units per supported stream name, and a 30 MiB serialized manifest. The
  existing 100,000 file/subfolder entry limit also applies. Stream bytes consume
  disk space in addition to ordinary file bytes and retained snapshots.
- Stream names containing path separators, colons, controls or unsupported
  characters are rejected. Other filesystem metadata such as original ACLs and
  timestamps is still not preserved.

## Try it with disposable files

After closing Folderlock normally, run `Install-ExplorerIntegration.cmd` from the
project root to build and install this version. Do not use an older app to open a
new vault. With disposable test files:

1. Choose a PDF carrying `Zone.Identifier` and record its ordinary-file hash and
   the stream names, sizes and hashes before protection.
2. Protect its folder using the Explorer command or **Lock existing folder**.
3. Confirm a verified lock and that the original folder has been removed.
4. Open the new shortcut, unlock, and compare both the ordinary contents and all
   recorded stream hashes. The original download marker should still be present.
5. Edit a test file, close editors, relock and unlock to verify persistence.

The executable `StreamTests` suite uses synthetic files and exercises round trips,
imports, stream edits, busy streams, late additions/removals, corrupt ciphertext,
unsafe manifest names, object-role substitution and version-2 compatibility.

```powershell
dotnet run --project Folderlock/Tests/Folderlock.Tests.csproj -c Release -- --stream-tests
```

The full test command runs this suite alongside the existing suites. Never delete
recovery directories merely because a vault or padlock shortcut exists.
