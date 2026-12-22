# Folderlock formats and migration

New vaults use header version 3. Version 2 remains supported with its original
cryptographic contexts and ordinary-file-only behavior. Version 1 is retained for
explicit legacy recovery and relocking; it does not acquire newer protections merely by being opened.
Never change the version field to migrate a vault. Create fresh protection with an
independent random data key and verify a copy of the recovered files.

## Key wrapping

The password derives a 32-byte wrapping key with PBKDF2-HMAC-SHA256, the header's
32-byte random salt, and the stored iteration count. New vaults use 1,200,000
iterations; 600,000 remains accepted for existing vaults. The wrapping key seals
an independently random 32-byte data key. Unwrap accepts exactly 32 plaintext
bytes into a fixed-size destination and wipes that destination on failure.

For version 2, key wrapping supplies the following context as compact UTF-8 JSON,
using System.Text.Json's default serialization, property ordering shown here:

```json
{"Domain":"Folderlock/v2/key-wrap","Version":2,"Id":"<vault-id>","ExistingFolder":false,"Kdf":"PBKDF2-HMAC-SHA256","Iterations":1200000,"Salt":"<base64-salt>"}
```

The wrapped ciphertext itself is excluded to avoid a circular dependency. The
version, vault identity, mode, algorithm, work factor and salt are all bound to the
wrapped key. Their modification cannot silently select a different workflow.

Version 3 uses the same property ordering with `Domain` set to
`Folderlock/v3/key-wrap` and `Version` set to `3`. Changing a version-3 header to
version 2 cannot authenticate its wrapped key. Builds that only accept versions
1 and 2 reject version 3 before opening a workspace.

## Optional password recovery in the development build

Version 3 can contain a separate `recovery.key`. It holds a 32-byte data key
sealed using the existing FLB2 format with a separate random 32-byte recovery
credential and the vault's object context for role `recovery-key-v1` with empty
snapshot and object IDs. The user saves the credential as eight groups of
eight hexadecimal digits. Code setup does not modify the password header.

Password reset authenticates the data key against the current manifest, uses
a fresh salt and the current password policy and iteration count, verifies the
replacement wrapper, then replaces `vault.json` atomically. The vault ID, mode,
data key, snapshots, binding and recovery record stay unchanged. Windows Hello
enrollment is bound to the previous header and must be set up again. A copied
old header and its credential may still provide access to the same data key.
Use a new vault with a fresh key if credentials may be compromised.

## Objects

Version-2 file, manifest and folder-binding objects supply this context:

```json
{"Domain":"Folderlock/v2","Version":2,"Id":"<vault-id>","ExistingFolder":false,"Role":"file","Snapshot":"<snapshot-id>","Object":"<object-id>"}
```

The role is `file`, `manifest`, or `folder-binding`. File contexts include snapshot
and object IDs. Manifest contexts include a snapshot ID and an empty object ID.
Folder bindings use empty snapshot/object IDs because they track the open/closed
folder state across snapshot commits. The decoder constructs the expected context;
it does not accept an arbitrary context supplied by the encrypted object.

Version 3 uses `Domain: "Folderlock/v3"` and `Version: 3` for all object contexts.
Its manifest entries additionally carry a `Streams` list for files. Each stream
entry has `Name`, `Object`, `Length`, and `Sha256`; its ciphertext is stored as a
separate GUID-named object. Stream contexts use role `stream`, the snapshot GUID,
and `Object` equal to `fileObjectId + "/" + streamName + "/" + streamObjectId`.
Stream names cannot contain `/`, `\\` or `:`, so this composition is unambiguous.
This binds the bytes to the owning file object, exact stream name, stream object,
snapshot, vault identity and mode. File ciphertext cannot replace stream ciphertext.

Names are unique within a file using an ordinal case-insensitive comparison.
Object IDs are unique across the manifest. Null entries/lists, unsafe names,
invalid hashes/lengths, duplicate objects and streams on directories or version-1/2
entries are rejected. Limits are 128 streams per file, 100,000 streams per vault,
and the existing 30 MiB manifest write limit. Names are nonempty, at most 255 UTF-16
code units, and reject control characters plus `: \\ / " < > | ? *` and `.`/`..`.
These are named `$DATA` streams only; directory streams remain unsupported.

## Blob framing

Both formats start with a 36-byte header: four ASCII magic bytes (`FLB1` or `FLB2`)
and 32 random bytes. Contextual decoding requires `FLB2`; legacy decoding requires
`FLB1`. There is no fallback on an authentication failure or magic mismatch.

For version 1, the AES key is `HMAC-SHA256(master, header)`.
For versions 2 and 3, it is `HMAC-SHA256(master, header || expectedContext)`.
The fixed header length and canonical expected JSON give unambiguous input. The
master is the password-derived wrapping key for key wrapping, otherwise the data
key. This separates object purposes through their derived encryption keys.

Each record has a four-byte little-endian plaintext length, that many ciphertext
bytes (maximum 1 MiB), and a 16-byte AES-GCM tag. The 12-byte nonce is four zero bytes
followed by an eight-byte little-endian record counter starting at zero. Associated
data is `header || nonce || encodedLength`. A final authenticated zero-length
record is required; trailing bytes are rejected. Per-object random headers provide
independent keys; counters separate records within an object.

The encrypted manifest maps relative paths to object IDs, lengths and SHA-256
hashes. Paths reject traversal, rooted paths, alternate streams and unsupported
Windows names. File restoration verifies both authenticated records and the
manifest's length/hash before publishing the working directory.

Version 3 retains `FLB2` record framing with the version-3 contexts above. A
stream is accessed as `filePath:streamName:$DATA`, never by treating a manifest
file path as an arbitrary stream path. Stream bytes are encrypted and hashed with
bounded buffers, including empty and multi-chunk streams. Restoration creates all
streams in private staging and verifies names, lengths and hashes before
publishing that workspace. The original download marker is restored unchanged.

Verified cleanup opens each named stream against writers and holds it while
checking its hash and corresponding encrypted object. Unexpected, missing or
changed streams and missing/corrupt encrypted stream objects stop cleanup.
Stream handles are released only after deletion of the base file has been marked.
Stream-name enumeration is repeated before marking deletion. As with the rest of
the cleanup protocol, this is not an atomic filesystem snapshot: an adversary
creating a new stream between the last enumeration and deletion remains a residual
race; concurrent modification is unsupported.

## Transaction and recovery limits

The unencrypted `current` pointer identifies a snapshot by GUID. Manifest context
binding rejects moving a manifest into another snapshot directory, but changing
the pointer to a complete older valid snapshot still permits rollback. Detecting
replacement of the entire vault with an older valid copy requires trusted state
outside that vault and is not implemented.

Locking writes and verifies a new snapshot before replacing `current`. Cleanup
then checks plaintext against that snapshot and verifies/holds each corresponding
encrypted object before deleting the plaintext through the same verified file
handle. Unexpected, changed, busy or unrecoverable files remain for recovery.
Directories are removed only when empty. Existing snapshots are retained.

This is not a filesystem snapshot, a secure erasure scheme, or an independent
cryptographic review. Memory-mapped writers, hostile kernel software, hardware
failure, application caches, previously copied keys and older snapshots remain
outside these guarantees.
