# Folderlock app walkthrough

[Watch or download the 57-second MP4](https://github.com/lawmaluki/folderlocker/releases/download/v0.2.0-preview.2/Folderlock-Workflow-0.2.0-preview.2.mp4)
· [Download the test preview](https://github.com/lawmaluki/folderlocker/releases/tag/v0.2.0-preview.2)
· [WebVTT captions](media/folderlock-workflow.vtt)

[![Folderlock showing a verified locked folder](media/folderlock-demo-poster.png)](https://github.com/lawmaluki/folderlocker/releases/download/v0.2.0-preview.2/Folderlock-Workflow-0.2.0-preview.2.mp4)

## What the video shows

| Time | Action | Result |
| --- | --- | --- |
| 00:00 | Choose **Lock existing folder** and select a local folder. | Start with disposable files and an independent backup. |
| 00:06 | Set and confirm a unique password of at least 16 characters. Review and accept the encryption prompt. | A forgotten password cannot be reset to recover files. |
| 00:13 | Wait for **Folder locked / verified**. | The encrypted snapshot is verified before the accessible original is removed. Keep the entire sibling `.folderlock` directory. |
| 00:21 | Enter the password and choose **Unlock**. Use **Open folderlock** if selecting a different vault. | Folderlock restores the folder to its original location. |
| 00:27 | Choose **Open files** and edit your files. | Open files are ordinary plaintext, readable by programs running as your Windows user. |
| 00:35 | Close editors and choose **Lock folder**. | Changes are encrypted and verified, then the accessible copy is removed. Check the app's result. |
| 00:42 | Optionally choose **Remove protection** and confirm. | Files remain accessible after Folderlock closes. A final encrypted backup is retained; future edits are not added to it. |
| 00:50 | Download the installer and tester guide from GitHub Releases. | Windows 11 x64, unsigned development preview. Use disposable files and independent backups. |

The app also supports a separate **Create vault → Import folder** workflow.
Importing copies files: the originals remain accessible. That workflow and the
Explorer compact dialog are not demonstrated in this video. See the
[usage guide](../Folderlock/README.md) and [Explorer instructions](../Folderlock/EXPLORER.md).

## How it was made and checked

Created on 15 December 2026 from the application source at
[`b157e06`](https://github.com/lawmaluki/folderlocker/commit/b157e0624bef7ac8f488368ac7709c55c750138e).
The video is a captioned sequence of actual WinForms controls rendered offscreen,
with editorial window chrome, captions, and a filesystem summary. It is not a
live desktop recording or a click-by-click test of the interactive prompts.
Intermediate prompts and processing time are condensed. No private desktop,
real user files, or real credentials were recorded. The sample credential is
disposable and the on-screen password fields remain masked.

The capture tool ran the production encryption and folder-protection code against
a newly created sample folder. It checked that:

- The original folder was absent after the first verified lock, with no working-copy or cleanup remnants.
- SHA-256 hashes of both sample files matched after unlocking through the dashboard's password handler.
- A change made while open survived a second lock/unlock round trip with matching hashes.
- Removing protection left the ordinary files intact and retained the encrypted vault.

These checks validate the sample workflow, not every failure case or the overall
security of the application. This remains an unsigned development preview without
an independent security audit. The build emitted NU1900 because vulnerability
metadata was unavailable; no successful dependency advisory scan is claimed.

The full MP4 is 1600 × 1080 at 24 frames per second, with no audio. Captions are
burned into the picture; a separate WebVTT file and this text transcript are
available. The repository README embeds a smaller looping GIF and links it to the
full MP4 release asset.

Reproduction instructions and source are in [Tools/DemoCapture](../Tools/DemoCapture/README.md).
