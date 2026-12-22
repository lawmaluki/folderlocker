# Windows Hello unlock

This source build adds optional **Unlock with Windows Hello** to the dashboard
and the compact File Explorer dialog. Windows selects the available Windows PIN,
fingerprint or face method. A separate PIN for each vault is not implemented.
The vault password is always retained as an independent fallback.

## Enable and test it

Use a disposable version-3 vault and an independent backup for the first test.
The previously published preview.2 and local preview.3 do not contain this feature.

1. Run this updated build or its new installer and select your vault.
2. Choose **Set up Windows Hello** in the dashboard or compact dialog.
3. Enter the **vault password**, not your Windows sign-in PIN. This confirms the
   password before any new credential or enrollment record is created.
4. Complete Windows' own prompts. Registration and encryption-secret verification
   can require two approvals. The app does not receive your Windows PIN or
   biometric template.
5. Lock the folder if it is open. Choose **Unlock with Windows Hello** and
   complete Windows verification. Confirm the original files are restored.
6. Close editors and lock again. Locking an already-open session still needs no
   second password or Hello prompt.
7. Verify password fallback separately. Cancel a Hello prompt, then unlock with
   the original vault password and check the file bytes or supplied hash checker.

If you change to another PC, lose/reset Windows Hello, or encounter an incompatible
provider, use the vault password. A forgotten vault password is not recoverable
by the developer. Hello may continue working on its enrolled device while its
credential remains intact, but it is not a portable recovery key.

The development build also offers **Forgot password? → Use Windows Hello**.
This requires a fresh verification for the selected vault. A reset changes the
password header, so set up Hello again on each PC. Old local enrollments remain
associated with the old header. See [password recovery](../docs/BEGINNERS_GUIDE.md#forgotten-credentials).

## Compatibility

- The app checks for a user-verifying platform authenticator and Windows WebAuthn
  API version 8 or later. API presence alone does not prove that the provider
  supports the needed encryption secret.
- Setup requires the authenticator's **PRF extension** and user verification.
  Unsupported PRF output, wrong-sized secrets, missing verification, non-platform
  responses, or backup-eligible/synchronized credentials are rejected.
- Fingerprint and face require compatible, configured hardware. Windows controls
  available methods and PIN fallback; the app does not force a particular sensor.
- Only version-3 vaults can enroll. Older vaults keep password recovery; migrate
  to fresh version-3 protection before enabling Hello.
- The feature does not silently change vault formats, password policy, or data
  keys. Existing password-only vaults continue to work.

## Protection and storage

The previous implementation used a DPAPI-protected key cache and was removed.
This implementation uses the documented Windows WebAuthn API through
`DSInternals.Win32.WebAuthn` and the standard PRF extension. A fresh request asks
Windows for user verification; the returned secret opens an authenticated envelope
containing the vault data key. The app validates the response's platform type,
user-presence and verification flags, device-bound flags, challenge, origin and
relying-party hash. The resulting data key must also authenticate the existing
vault manifest before restoration begins. There is no DPAPI or consent-dialog-only
fallback when a provider cannot release the protected secret.

The active enrollment record is stored locally at:

`%LOCALAPPDATA%\Folderlock\HelloPasskeys\<vault-id>-<header-fingerprint>.json`

It contains the credential identifier, a random PRF input, the vault/header
binding and an **encrypted** vault data-key envelope. It contains no vault
password, Windows PIN, biometric template, plaintext file contents, or plaintext
data key. Successful enrollment does not restore a locked folder or rewrite its
password-wrapped key. Re-enrollment preserves a prior record under a `.previous-`
name; interrupted writes can leave an encrypted temporary record.

Enrollment needs the vault password even if the folder is already open. Selecting
a folder, startup, and cancellation never enroll or authenticate automatically.
The app's owned PRF and intermediate key buffers are cleared when no longer
needed. Managed strings and SDK/OS copies cannot be guaranteed erased. Files are
still ordinary plaintext while open; same-account programs and a compromised OS
remain outside the app's isolation boundary.

The relying-party identifier is `folden.local`, used as a native-app namespace.
The app runs no authentication server and makes no DNS/HTTP request to that name.
Credential display names use an abbreviated vault identifier, not file contents
or folder paths. Windows manages its authenticator and credential services under
the computer's own settings. See [privacy details](PRIVACY_AND_DATA_HANDLING.md).

## Forget or repair enrollment

Choose **Forget Windows Hello** and confirm the vault password to remove the active local enrollment.
The vault password, encrypted files and any currently open session are unchanged.
You can then choose **Set up Windows Hello** and confirm the password again.
Damaged or mismatched enrollment fails closed; it never releases a guessed key.

Forgetting is not cryptographic revocation of previously copied enrollment
records or archived `.previous-` records. The OS passkey may remain in Windows
Settings, where the user can remove it. The app deliberately does not delete OS
credentials using identifiers read from an editable local file. A canceled or
unsupported setup can also leave an unused OS credential; no usable app envelope
is saved unless setup completes. Changing Windows Hello or removing the OS
credential can invalidate this convenience unlock; keep the vault password.

Recognized **old** DPAPI caches under `Hello\` are still removed at startup.
The new `HelloPasskeys\` envelopes are separate and are preserved by that cleanup.
Removing old caches cannot revoke previously copied keys or erase old plaintext.

## Verification limits

Automated checks use a fake authenticator to test real envelope encryption,
production vault/folder restoration, password fallback, malformed records,
cancellation, buffer cleanup and policy validation. A noninteractive capability
probe confirms that Windows Hello is available on the development PC. These are
not substitutes for a real PIN/fingerprint/face enrollment-and-unlock test, which
requires the user's participation. No biometric success or independent security
audit is claimed by the automated tests.

References: [Microsoft Windows Hello](https://learn.microsoft.com/en-us/windows/apps/develop/security/windows-hello),
[Microsoft WebAuthn API](https://learn.microsoft.com/en-us/windows/win32/api/webauthn/),
[WebAuthn wrapper](https://github.com/MichaelGrafnetter/webauthn-interop),
and [PRF extension overview](https://developers.yubico.com/WebAuthn/Concepts/PRF_Extension/).
