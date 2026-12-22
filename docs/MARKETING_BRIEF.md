# Folden marketing brief

Draft — 16 December 2026. This is a proposed direction, not an approved campaign.
The owner has selected **Folden** as the marketing brand. Audience and launch
goal are awaiting the owner's choice. Nothing in this brief
has been published as an advertisement or sent to potential users.

## Brand direction

**Brand:** Folden

**Tagline:** Your folders. Private while locked.

**Short description:** Password-protected folders for Windows.

The app, installer, Start menu and current walkthrough use Folden. The repository
URL and compatibility identifiers retain Folderlock so existing vaults, local data
and shortcuts continue to work. Domain, social-handle and trademark availability
have not been verified.

## Proposed positioning

**Your folders. Private while locked.**

Folden is a Windows app that encrypts supported local folders with a password and restores
them when you need them. File encryption and restoration happen on your computer.

Keep the opening message focused on one demonstrable workflow:
**Select a folder → set a password → lock → unlock when needed.**

The current build is a Windows 11 x64 test preview. Choose the audience before
writing use-case examples. Possible starting audiences are individual Windows
users, freelancers, or small businesses. The app currently has no team access
management or enterprise administration features.

## Starter landing-page copy

**Brand name:** Folden

**Headline:** Your folders. Private while locked.

**Description:** Password-protect supported local folders on Windows. Encrypt
their contents when you lock, and restore your files when you unlock.

**Primary action:** Try the Windows test preview

**Secondary action:** Watch the walkthrough

**Near the download:** Windows 11 x64 · Unsigned development preview. Test with
disposable files and keep an independent backup.

**How it works:** Choose a supported folder and a long, unique password. Folden
encrypts and verifies its contents before removing the accessible original.
Unlock to restore the folder to its original location. Close editors and lock
again when finished.

**Privacy explanation:** The app processes selected file contents locally to
encrypt, restore and verify them. The reviewed application workflow has no file
upload or automatic analytics feature. Files are ordinary, accessible plaintext
while open. A forgotten password cannot be reset to recover encrypted files.

Use the [privacy documentation](../Folderlock/PRIVACY_AND_DATA_HANDLING.md) for the
full explanation and the [walkthrough](APP_WALKTHROUGH.md) as the product proof.

## Campaign deliverables, in order

1. Confirm availability for the selected Folden name, choose a first audience and
   one campaign goal, and coordinate the app and release branding.
2. Build a focused landing page with the walkthrough, screenshots, download,
   preview status, privacy explanation and feedback route.
3. Adapt the existing demo into short clips about choosing a folder, unlocking,
   and the difference between locking again and removing protection.
4. Prepare a launch announcement and a small set of audience-specific posts.
   Choose distribution channels after the audience is settled. Publishing and
   outreach are separate actions requiring the owner's instruction.
5. Run a small initial campaign, collect feedback, and revise the message before
   committing to paid promotion.

## Measure the initial campaign

Track page visits and download-link clicks only if website measurement is chosen
and disclosed. A download click does not establish an installation or active use.
Ask volunteers whether they completed a disposable-folder lock/unlock test, what
was confusing, and whether they would return. Record actual replies; do not infer
active users from downloads or invent testimonials.

## Claims supported by the current build

- Password-based encryption for supported local folders.
- Verified encrypted snapshots before successful removal of managed plaintext.
- Restoration to the original folder location in the existing-folder workflow.
- Local file processing, with the scope explained in the privacy documentation.
- A Windows interface and an available demonstration and testing installer.

Public copy must retain the distinction between locked and open files and the
current preview status. Claims such as “unhackable,” “protects every folder,”
“malware-proof,” “independently audited,” or “guaranteed recovery” are unsupported.
The updated test source adds optional Windows Hello PIN/face/fingerprint unlock
for compatible providers after password-confirmed enrollment on that PC. Real
hardware verification is still pending; do not present it as available on every
Windows computer or in earlier installers. See [the Hello implementation and
test scope](../Folderlock/WINDOWS_HELLO.md). Separate PIN-only vault protection,
automatic locking, cloud backup and team features are not implemented.
