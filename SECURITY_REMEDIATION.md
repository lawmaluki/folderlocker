**Security remediation — 13 December 2026**

**Current-source addition:** optional Windows Hello has been reintroduced with
required platform-authenticator verification and PRF-based encrypted key
envelopes, replacing the old DPAPI-cache design. The historical findings and
migration advice below still apply to old caches and copied keys. See
[WINDOWS_HELLO.md](Folderlock/WINDOWS_HELLO.md) for the new implementation,
compatibility, and the distinction between automated checks and pending real
biometric/PIN validation. This addition is not an independent security audit.

This implements the priority recommendations from [the original review](SECURITY_REVIEW.md).
The original report describes the pre-fix working tree; it is retained as historical
evidence. The application remains a development prototype, not independently audited.

| Finding | Implemented change | Remaining boundary |
| --- | --- | --- |
| F1: legacy Hello temporary caches | Exact recognition of completed `.key` files and `.key.tmp-<guid>` interrupted writes; unrelated names preserved; failures stop startup | Cannot revoke copied keys or securely erase storage |
| F2: plaintext key copies | Fixed-size 32-byte key unwrap; bounded metadata buffers wiped on disposal/failure; password fields cleared when consumed and async references shortened | Managed strings, OS buffers, prior memory copies and hostile processes remain outside a zeroization guarantee |
| F3/F4: object substitution and header mode | New version-2 domain/context binding for wrapping, manifests, files and folder bindings; strict format matching | Version-1 recovery remains explicitly legacy; complete valid snapshot rollback is still possible |
| F5: cleanup races | Verify plaintext against the committed manifest; verify and hold corresponding ciphertext; pin directory ancestors; deny writers/renames while verifying/deleting each file; remove directories only when empty | Stronger preservation behavior, not an atomic snapshot or complete malicious-race defense |
| F6: inherited broad permissions | Create new vaults/restored staging atomically with owner/SYSTEM ACLs and inheritance blocked; require NTFS/ReFS | Original ACLs are not restored; existing recovery directories are preserved unchanged; administrators and same-account programs are not isolated |
| F7: process-name guardrail | Added cooperative session/user named mutex; retained older-process warning | Renamed or later-started old builds need not cooperate |
| F8: Unicode credentials and selection | Unicode-number rejection, minimum measured in scalar values, optional 24-character cryptographically random password generator | Length does not establish entropy; legacy weak credentials remain readable for migration |

Cleanup also now refuses to consume a recovery file when its encrypted counterpart
is missing or corrupt, even if the plaintext matches the authenticated manifest.
A failed restore can therefore intentionally leave accessible `.cleanup-...` files.
The UI reports recovery plaintext, and documentation explains manual preservation
and merge before retrying. Never assume an encrypted directory alone proves that
its recovery plaintext can be discarded.

**Compatibility and migration**

Existing vaults are not modified on load or rewritten in place. Legacy selection
shows an explicit warning. Their old passwords/PINs remain usable to recover and
relock files. Recover a verified ordinary copy, relock the old vault, then create
new protection using a fresh password and independent data key. Verify the new
vault before retiring old/temporary copies. See [the migration workflow](Folderlock/README.md)
and [format specification](Folderlock/FORMAT.md). Old builds cannot open version 2.

**Verification**

The full executable suite passed 169 checks: 62 core, 44 existing-folder, and 63
security regressions. The new tests assert specific rejection types and preservation
of original/recovery data. They cover metadata and mode attacks, old temporary
caches, owned-buffer cleanup, malformed key lengths, late edits/additions, corruption
immediately before cleanup, private ACL inheritance, mutex exclusion, and legacy
PIN recovery for both vault modes. Tests use synthetic files only.

The crash-simulation fixture has a bounded retry for transient access/sharing errors
while arranging an interrupted directory move. Production lock/restore operations
retain their failure-and-preservation behavior; they do not silently retry deletion.

Private-ACL integration tests require a normal Windows account token. A restricted
sandbox token may not be granted access by the deliberately private ACL. Tests were
run outside that restricted token; production permissions were not weakened.

The [security regressions](Folderlock/Tests/SecurityTests.cs) run in the main test
suite and assert rejection and preservation rather than expecting the original
weaknesses to remain. The redundant standalone review launcher was removed.
No real vault was migrated or unlocked during implementation. No release signing,
full power-loss/disk-full campaign, UI automation, live second-account access test,
or independent audit was performed. Release signing and broader operational testing
remain follow-up work.

**Implementation references**

The cleanup uses Windows' documented [delete-by-handle operation](https://learn.microsoft.com/en-us/windows/win32/api/fileapi/nf-fileapi-setfileinformationbyhandle),
requesting DELETE access and keeping the verified plaintext handle until deletion
is marked. Atomic private directory creation passes a security descriptor to
`CreateDirectoryW` and refuses an already-existing name.
