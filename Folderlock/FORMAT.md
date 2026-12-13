# Folderlock formats and migration

New vaults use header version 2. Version 1 is retained for explicit legacy recovery
and relocking; it does not acquire version-2 protections merely by being opened.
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

## Blob framing

Both formats start with a 36-byte header: four ASCII magic bytes (`FLB1` or `FLB2`)
and 32 random bytes. Contextual decoding requires `FLB2`; legacy decoding requires
`FLB1`. There is no fallback on an authentication failure or magic mismatch.

For version 1, the AES key is `HMAC-SHA256(master, header)`.
For version 2, it is `HMAC-SHA256(master, header || expectedContext)`.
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
