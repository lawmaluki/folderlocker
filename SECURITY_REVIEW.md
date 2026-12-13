**Folderlock security review — 13 December 2026**

**Historical review:** the findings below describe the pre-remediation source hashes
at the end of this report. Implementation and verification status are now recorded
in [SECURITY_REMEDIATION.md](SECURITY_REMEDIATION.md). The original probes have been
converted to rejection/preservation regressions in the main test suite; they no
longer expect the original vulnerabilities to reproduce.

**Assessment: keep the approach, but do not treat this build as ready for sensitive production data.** Removing the old DPAPI-based convenience unlock, requiring longer passwords, and explicitly defining the plaintext boundary are worthwhile improvements. The main remaining risks are migration cleanup, secret lifetime, authentication of metadata, and filesystem transactions. Raising the PBKDF2 work factor again would not fix these problems.

This is a source review and targeted verification of the local working tree, based on commit `bde6b518cbb658f36f9f9f8d417b4c1169d7e970` plus the uncommitted security changes. It is not an independent certification, exhaustive penetration test, or review of every installed executable. No product source was changed, no real vault was unlocked, and no changes were committed or pushed during this review. Only this report and isolated synthetic-data probes were added.

**Verified results**

| Check | Result |
| --- | --- |
| Release desktop build | Passed, zero warnings and errors; isolated output `Folderlock/bin/SecurityReview` |
| Existing executable tests | Passed: 62 core checks and 44 existing-folder checks, 106 total |
| Additional review probes | Six observations reproduced across five issues: legacy temporary cache, metadata substitution, header mode tampering, plaintext buffer lifetime, Unicode numeric credentials |
| NuGet vulnerability query | Reported no vulnerable packages from the configured sources, including transitive packages; this is not a complete runtime or supply-chain audit |
| Live desktop interaction, actual crash/power loss, memory dump, other-user ACL access | Not tested |

The app itself was not launched: its startup removes legacy caches, which was unnecessary for a source review. Probe data used a newly created temporary directory and was removed afterward. Existing tests also used their own disposable directories.

**What the security boundary actually provides**

| Situation | Assessment |
| --- | --- |
| Someone obtains only a correctly locked vault, with a strong unique password and no leaked legacy key | The encryption design provides a credible confidentiality foundation. This review did not find a direct cryptographic bypass under these assumptions. |
| Someone modifies ciphertext or metadata | Random corruption is generally rejected, but semantic metadata authentication has gaps described below. Valid old snapshots can also be replayed. |
| Another program runs as the same user while the vault is open | It can read restored files. This is an intentional boundary, clearly documented in the update. |
| A program obtains an old Hello key cache, a copied data key, or memory containing a key | The password work factor does not protect against possession of the data key. |
| A crash, forced termination, failed cleanup, or editor cache leaves plaintext | The encrypted snapshot can remain sound while accessible copies remain. Authentication in Folderlock does not restrict direct filesystem access to those copies. |
| An administrator, compromised OS, or malware controls password entry | Outside this architecture's protection. |

“Locked” should mean that the supported lock transaction completed and its known plaintext locations were checked. It cannot mean that every copy, deleted block, application cache, or previously leaked key has disappeared.

**Evaluation of the update's claims**

- **Windows Hello unlock was removed:** confirmed. The old service is deleted, and the active UI no longer calls it. The former design put a DPAPI-encrypted data key on disk and separately asked for Hello consent. The consent prompt was not a cryptographic prerequisite for decrypting that cache. Microsoft's [DPAPI documentation](https://learn.microsoft.com/en-us/windows/win32/api/dpapi/nf-dpapi-cryptprotectdata) describes the same-logon-credential boundary; it does not provide isolation between ordinary applications running as that user.
- **Recognizable old caches are removed:** partially confirmed. Completed `<vault-id>.key` files are removed. Temporary files from the old atomic writer are missed; see F1.
- **The app refuses to run beside another Folderlock process:** a one-time process-name check exists. It is a useful startup warning, not a durable security boundary; see F7.
- **New passwords must have 16+ characters and not be numeric-only:** length and ASCII-digit rejection are enforced on new vaults. Non-ASCII digits pass, and repeated characters still qualify; see F8. Existing weak credentials intentionally remain usable for migration.
- **New vaults use 1,200,000 PBKDF2-HMAC-SHA256 iterations; 600,000 remains readable:** confirmed in code and tests. The increase approximately doubles derivation work, not password entropy. OWASP currently lists 600,000 for PBKDF2-HMAC-SHA256 and prefers Argon2id for modern password hashing where appropriate. This is useful KDF guidance, not certification of an encryption product. See [OWASP Password Storage](https://cheatsheetseries.owasp.org/cheatsheets/Password_Storage_Cheat_Sheet.html).
- **Build and 106 checks pass:** independently reproduced. Their passing does not cover the additional findings below.

**Findings, ranked by practical impact**

Severity is contextual. Findings involving a readable legacy key or process memory require that additional access; none is a claim that an arbitrary remote attacker can decrypt every vault.

**F1 — High, conditional: interrupted legacy Hello writes survive cleanup**

Evidence: [LegacyHelloKeyStore.cs](Folderlock/LegacyHelloKeyStore.cs), lines 14–20; [Core.cs](Folderlock/Core.cs), `AtomicWrite`, line 345. The previous committed `HelloService.Enroll` called `Vault.AtomicWrite` with the DPAPI-protected data key.

The old writer first created `<vault-id>.key.tmp-<guid>`, flushed its contents, and then renamed it to `<vault-id>.key`. An interruption before rename can leave the entire DPAPI-protected key in the temporary file. `RemoveAll()` enumerates only `*.key`, so that file remains and is not counted in the migration warning.

The probe created a completed cache name and the exact historical temporary-name pattern. Cleanup removed the former and left the latter. The probe used dummy bytes; it did not inspect real caches or claim that this machine has such a leftover.

**Impact:** if the leftover contains a real key, a same-account process can recover the key through the old DPAPI mechanism and decrypt the associated vault without its password. A stronger password or larger PBKDF2 count does not help.

**Fix:** recognize both exact legacy naming schemes, including validated GUID components; fail closed on cleanup errors and report residual recognized files. Do not broadly delete unrelated files. Add interrupted-write migration tests. Continue requiring fresh data keys for previously Hello-enabled vaults: deleting caches cannot revoke copies or securely erase old blocks.

**F2 — Medium: locking does not clear every plaintext key buffer**

Evidence: [Core.cs](Folderlock/Core.cs), `Blob.Open`, line 79; `PasswordKey`, line 177; [Program.cs](Folderlock/Program.cs), lines 159, 176, 195 and 236.

`Blob.Open` decrypts into a `MemoryStream`, then returns `ToArray()`. This creates a second plaintext buffer. The caller clears the returned data key when locking, but the stream's internal copy is never zeroed. Disposing that stream does not erase its contents. Microsoft explicitly documents that [ToArray returns a copy](https://learn.microsoft.com/en-us/dotnet/api/system.io.memorystream.toarray?view=net-10.0).

The buffer-lifetime probe reproduced the same decrypt/ToArray/dispose sequence, cleared the returned array, and verified that the original buffer still held the synthetic key. This demonstrates the lifetime issue, not a completed memory-dump exploit against the desktop app.

Passwords are also held in immutable strings and async locals; clearing a text box is not a guarantee that those copies are erased.

**Impact:** a process memory dump or sufficiently capable same-account program may recover a data key after the UI has returned to a locked state. The existing warning about memory dumps is appropriate, but avoid suggesting that lock completion guarantees all secrets are gone from memory.

**Fix:** add a fixed-size key-unwrapping path that decrypts directly into an owned 32-byte buffer; explicitly clear intermediate buffers on success and failure. Avoid resizable plaintext streams for keys. Minimize credential copies and lifetime. This reduces exposure without promising protection against a hostile OS or live key capture.

**F3 — Medium: encrypted user files can be substituted for metadata**

Evidence: [Core.cs](Folderlock/Core.cs), lines 21, 36, 49 and 196; [ProtectedFolder.cs](Folderlock/ProtectedFolder.cs), lines 55 and 80.

The generic blob format authenticates its random header, record counter and record length, but not the intended object role. Files, manifests and folder bindings use the same master-key domain. The random per-object header gives each blob a different derived key; it does not establish that the blob is a manifest rather than a document.

The probe encrypted an ordinary JSON file whose contents matched a valid empty manifest for the same public vault ID. After locking, it copied that encrypted file over the current `manifest`. This substitution step used no password or data key. The normal password check then accepted it, and unlock restored an empty working folder without an authentication error.

**Prerequisites:** an attacker must be able to replace vault storage and must have a suitable previously encrypted payload in that vault. The demonstration does not allow arbitrary ciphertext forgery or expose plaintext without a password. Existing ciphertext objects remained on disk; this was logical suppression of files, not demonstrated irreversible deletion. Whole-snapshot rollback is separately already possible and documented.

**Fix:** introduce a versioned format that authenticates object purpose and expected context, such as vault ID, snapshot ID and object ID. Use distinct derivation domains for key wrapping, manifests, file objects and folder bindings. Add file-to-manifest and file-to-binding substitution tests. Existing data needs an explicit compatibility/migration strategy.

**F4 — Medium: the vault-mode flag is unauthenticated**

Evidence: [Core.cs](Folderlock/Core.cs), lines 95, 119, 128, 177 and 196; [Program.cs](Folderlock/Program.cs), vault selection and status logic.

`vault.json` contains `ExistingFolder`, which determines the workspace and whether the UI constructs a `ProtectedFolder`. It is not included in the authenticated wrapped-key context or checked against authenticated manifest contents.

The probe changed an existing-folder header to `ExistingFolder: false`, reloaded it, and successfully authenticated with the unchanged password. Workspace selection switched to the separate-vault location. The probe verified core routing; a misleading desktop status was not exercised interactively.

**Impact:** a storage modifier can change recovery/routing behavior without an integrity error. Existing-folder binding and location checks can be skipped by selecting the other workflow. This is an integrity and state-reporting issue, not a demonstrated password bypass or arbitrary external-file deletion.

**Fix:** cryptographically bind canonical format version, vault identity, vault mode and KDF parameters to the wrapped key and/or authenticated manifest. Verify the mode before restoring, cleaning up or claiming a verified lock. Salt and iteration tampering already normally breaks key derivation; this finding specifically concerns the mode field that does not participate in authentication.

**F5 — Medium: locking is not an atomic snapshot against concurrent filesystem changes**

Evidence: [Core.cs](Folderlock/Core.cs), lines 248–298 and 310–337; [ProtectedFolder.cs](Folderlock/ProtectedFolder.cs), lines 119–122 and 218.

Preflight checks and per-file hashes are useful, but handles are released between checks and final directory deletion. A writer can change an already-checked file or add a file after the final enumeration. That new content may be removed during cleanup without having been included in the committed snapshot. Path/reparse validation similarly occurs separately from later path-based operations.

This is an inspection finding, not a reproduced adversarial timing exploit. The README already states that concurrent writers and malicious races are unsupported. That disclosure is accurate, but ordinary editors, background sync or backup tools can also create concurrency.

**Fix:** design a transaction with stable file identities and handles held across the relevant operation, or use a suitable snapshot facility. A mutex for Folderlock alone will not stop editors or malware. Keep the close-editors requirement until stronger guarantees are implemented, and add deterministic late-write, late-create, junction-swap and cleanup-failure tests.

**F6 — Medium in shared locations: restored permissions can be broader than original permissions**

Evidence: [Core.cs](Folderlock/Core.cs), restore staging creation and `new FileStream` at lines 220–239; [ProtectedFolder.cs](Folderlock/ProtectedFolder.cs), lines 99–103. No explicit ACL creation or restoration was found.

New plaintext inherits permissions from its creation location. A restrictive original directory restored through a broadly shared parent/sibling can therefore lose its original access restrictions. The README explicitly disclaims ACL preservation, so this is a security consequence of a documented limitation, not an undocumented promise violation.

Other-user access was not tested. Actual exposure depends on inherited ACLs, filesystem and deployment location. Same-account plaintext accessibility should not accidentally become all-local-users accessibility.

**Fix:** define and enforce a private staging ACL on supported filesystems; validate parent permissions and decide whether to preserve original ACLs or apply a clearly documented private policy. Test with a second ordinary Windows account. Filesystems without enforceable ACLs need an explicit limitation or rejection policy.

**F7 — Low as a security control: startup process-name checking is only a guardrail**

Evidence: [Program.cs](Folderlock/Program.cs), line 21.

The check recognizes processes named `Folderlock` at one point in time. It does not recognize a renamed older executable, prevent an older application from being started later, or distinguish unrelated same-named processes by user/version. It can also deny startup unnecessarily.

**Fix:** use an appropriately scoped named mutex for cooperative new versions, retain per-vault leases, and present the process scan as a migration guardrail. Older software need not honor the mutex. Key migration and cache handling must remain secure independently of this check.

**F8 — Low policy gap, significant password-selection limitation**

Evidence: [Core.cs](Folderlock/Core.cs), line 168; [Tests/CoreTests.cs](Folderlock/Tests/CoreTests.cs), lines 49–50.

The numeric-only check recognizes ASCII `0`–`9`. A 16-character Arabic-Indic digit string passed the probe. The minimum uses UTF-16 code units rather than user-perceived characters. More importantly, `aaaaaaaaaaaaaaaa` is accepted and explicitly appears as an accepted boundary test. Neither length nor rejecting numbers establishes entropy.

**Fix:** define Unicode semantics accurately, consistently reject the intended numeric categories, offer generated passwords/passphrases, and consider a local common-password check. Do not alter normalization of existing credentials silently. Avoid implying that an online attempt counter prevents offline attacks on a copied vault. Benchmark any future Argon2id migration; PBKDF2 itself is not the urgent defect here.

**What is already done well**

- New vaults generate independent random 256-bit data keys and 32-byte salts using the platform cryptographic RNG.
- AES-GCM has 16-byte tags. Random per-object derivation contexts and record counters avoid a simple same-key nonce reuse pattern. The authenticated final empty record and trailing-data rejection address truncation and append attacks. No obvious primitive-level break was found in this review.
- Filenames are inside an encrypted manifest. File objects are decrypted into a hash sink after writing, and source hashes are rechecked before commit.
- The code authenticates before removing pending cleanup directories, retains the previous encrypted snapshot, and preserves recovery state when lock operations fail.
- File and workspace leases prevent cooperating instances from sharing an active vault/workspace. Existing-folder protection adds directory identity checks, location restrictions, and rejection of links, alternate streams, hard links and unsupported file attributes before initial conversion.
- The manifest requests `asInvoker`; the app does not need elevation. The reviewed application code has no upload, telemetry or network feature. Builds and package restore can contact package services.
- Documentation accurately describes imported originals, plaintext while open, lack of secure erasure, retained snapshots, offline guessing and the need for fresh keys after possible compromise.

**Other limits that should remain prominent**

Old snapshots are retained indefinitely, including versions of deleted files. The `current` pointer can select an older valid snapshot, and there is no trusted external freshness state. Authenticating individual snapshots cannot by itself detect replacement of the entire vault with an older valid copy.

Encryption does not hide exact file lengths exposed by record framing, file-object counts, timing, or the original top-level name visible in `YourFolder.folderlock`. Error logs can contain paths and filenames. These are privacy leaks rather than password bypasses.

Power loss, disk-full conditions and partial cleanup have not been comprehensively fault-injected. `Flush(true)` and pointer replacement are useful but are not proof of complete transaction durability across all hardware and filesystems. Unbounded retained or abandoned snapshots increase disk-pressure risk.

There is no idle/session-lock policy, password/data-key rotation workflow, signed distribution, or recovery key. The same-account and administrator limitations remain even after the findings are fixed. A new data key protects future ciphertext; it cannot revoke old plaintext or keys already copied by someone else.

**Recommended order of work**

1. Fix F1 and test interrupted legacy key writes; retain a clear fresh-key migration requirement.
2. Fix F2's avoidable key-buffer copies and define what lock completion promises about secret lifetime.
3. Design a versioned authenticated format addressing F3 and F4 together; add negative substitution and mode-tampering regression tests before migration support.
4. Strengthen lock/recovery transactions and workspace permission policy; test late writes, crashes, disk full, interrupted deletion and access from another user.
5. Improve credential selection, cooperative single-instance behavior, release signing, and operational safeguards.

Do not gate confidence on the number of passing checks alone. The current `Reject` helpers accept any exception as success; security tests should assert the expected failure and that original data, snapshot pointers and plaintext exposure remain correct. Include malformed/null metadata, record reordering/duplication, real legacy short/PIN fixtures, key lengths, reparse/hard-link races and randomized fault-injection tests.

**Reproduce this review**

From the repository root:

```powershell
& 'C:\Program Files\dotnet\dotnet.exe' build Folderlock/Folderlock.csproj -c Release --nologo -o Folderlock/bin/App
& 'C:\Program Files\dotnet\dotnet.exe' run --project Folderlock/Tests/Folderlock.Tests.csproj -c Release
& 'C:\Program Files\dotnet\dotnet.exe' list Folderlock/Folderlock.csproj package --vulnerable --include-transitive --no-restore
```

The historical probes printed `OBSERVED` when they reproduced a weakness. They
have since been replaced by [security regressions](Folderlock/Tests/SecurityTests.cs)
in the main test suite. Exit code zero now means those rejection and preservation
checks passed. The separate review launcher was removed because it duplicated
the main suite.

Reviewed source SHA-256 fingerprints:

```text
Core.cs                 4770D9AA04D44CD1ED87FD62DD0D3D4874F022F7403B45C1B1C7CBD35972B712
ProtectedFolder.cs      C5CB3FCBE5134BC86DF3D8D33E85FE9A36224024D7C044FA7964FF8E1A8671B5
Program.cs              D04455EA330CF51A747FD6A59DA000D351602B942B2623A0B1A03249DB96BFDC
LegacyHelloKeyStore.cs  E07442638C15ACEEB516A6EB8C122079AEBFF6FA9BD37D8413ABF5016697977E
```
