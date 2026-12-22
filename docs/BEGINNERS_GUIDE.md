# Folden: a beginner’s guide

## Read this first

This guide helps you put files away, open them when you need them, and put them away again. You do not need to know technical computer terms. Start with a few unimportant copies and follow the first practice exercise before trying anything valuable.

The app is now called **Folden**. Older versions were called Folderlock. Existing encrypted folders still end in **.folderlock**, and old padlock shortcuts continue to work through a compatibility launcher. You do not need to rename or convert your vaults.

This guide covers **Folden 0.2.0-preview.5** and the new password recovery controls in the development build. The preview.5 installer and its PDF and Word guides predate these controls.

Keep a separate backup, meaning another copy stored outside the folder you are protecting. Save your password somewhere safe. In the development build, you can also save a recovery code before you forget your password. Windows Hello is optional and needs a compatible computer. Testing with a real PIN, face or fingerprint is still outstanding.

## Find the help you need

In the PDF or Word copy, use the links in the right-hand column to jump to a section. Read sections 1 to 5 in order for your first practice session.

| What you want to do | Where to go |
| --- | --- |
| Understand files, folders and the app | 1. The basic idea |
| Install and learn the screen | 2. Get ready and 3. Find your way around |
| Protect a folder you already have | 4. Lock your first folder |
| Open files, change them, then lock again | 5. Open, work and lock again |
| Make a separate private storage space | 6. Create a separate vault |
| Use a Windows PIN, fingerprint or face | 7. Optional Windows Hello |
| Understand the padlocks and warning signs | 8. Read the status indicators |
| Use the right-click menu and shortcuts | 9. Use File Explorer |
| Stop protecting a folder permanently | 10. Remove protection |
| Fix a problem without losing files | 11. If something goes wrong |
| Forgot your password or want to prepare for that day? | [Set up and use recovery](#forgotten-credentials) |
| Update, move, back up or uninstall | 12. Look after your files and the app |
| Practise and look up every control | 13. Practice checklist and 14. Button reference |
| Use hotkeys, including on an HP keyboard | 15. Keyboard shortcuts |

## 1. The basic idea

### A few words you will see

| Word | Plain meaning |
| --- | --- |
| File | One item, such as a photo, a letter, a song or a PDF document. |
| Folder | A container that can hold files and other folders. |
| File Explorer | The Windows window used to find your files. Its usual icon is a yellow folder. |
| App or program | Software you open to do something. Folden is this app. |
| Path or location | The address of a folder. For example, F:\My files\Family photos means Family photos is inside My files on drive F. Your address may be different. |
| Vault | The encrypted storage folder kept by Folden. Its name ends in .folderlock. |
| Encryption | Turning readable file contents into scrambled data that needs an approved unlock method to restore. |
| Backup | A separate copy you keep in case the working copy is lost or damaged. A shortcut is not a backup. |
| Session | The time during which Folden has opened a particular vault for you to work in. |

Think of the app as a lockable box. When locking succeeds, the app saves and checks an encrypted version of the selected files, then removes its known readable working copy. When you unlock, it restores readable files so your usual programs can open them.

The app must read the selected files on your computer to encrypt and check them. The reviewed app code does this locally; it does not upload your files to the developer or provide automatic remote file viewing. Other software, including a sync service you use, has its own behavior.

### What you will see beside your folder

In this guide, the example folder is called **Family photos**. Before protection, you can open that ordinary folder normally. After a successful lock, the ordinary folder disappears from that location. You will instead have **Family photos.folderlock** and usually a nearby **Family photos — Folden** padlock shortcut.

Keep the whole .folderlock folder. Do not delete files inside it, rename its internal parts or try to open those parts as documents. The shortcut only points the app to that storage folder. It contains neither your photos nor your password.

```mermaid
%% diagram:cycle
flowchart LR
    A["Ordinary folder<br/>Family photos<br/>Readable files"] -->|Lock| B["Encrypted storage<br/>Family photos.folderlock<br/>Keep the whole folder"]
    B -->|Unlock| C["Restored Family photos<br/>Readable while open"]
    C -->|Close editors and lock again| B
```

While a folder is open, it contains ordinary readable files. Other programs running under your Windows account can read them. Lock again when you finish. The app does not guarantee protection against malicious software on your computer, nor does it erase other copies you have made elsewhere.

### Two ways to start

| Choose this | What it does |
| --- | --- |
| **Lock existing folder** | Protects the folder you select. After a successful lock, its ordinary readable copy is removed. Unlock restores it to its original location. This is the most direct choice for protecting a folder you already have. |
| **Create vault** | Makes a separate encrypted storage space. You can unlock it and copy folders into it using Import folder. The folders you import from remain accessible in their original locations. |

## 2. Get ready

### Install the current test app

1. Use the preview.5 test installer supplied with this build: **Folden-Setup-0.2.0-preview.5-win-x64.exe**. It is for Windows 11 22H2 or newer on an x64 computer. Ask the person helping you test if you are unsure which computer you have.
2. Double-click the installer. Double-click means press the left mouse button twice quickly on the same item. Follow the setup instructions. The package includes the software it needs; testers do not need a separate .NET installation.
3. On the additional tasks page, leave **Add Folden to File Explorer** selected if you want to use the right-click command. A desktop shortcut is a separate option.
4. Open **Folden** from the Windows Start menu, or double-click its desktop app shortcut if you created one.

The preview.5 installer includes the keyboard shortcuts in section 15 and this beginner guide. Open **Start**, **Folden**, **Folden Beginner Guide** to read the installed PDF. If Shortcuts (F1) is missing, you may be running an older Folderlock copy; close it normally and open Folden from Start.

This preview is unsigned. If Windows or your organization blocks it, stop and show the exact message to the person helping you test. Do not turn off Windows protection to make it run.

### Prepare a safe first folder

1. Make a new ordinary folder containing copies of two or three unimportant files. For example, create a text note and use a spare photo. Call the folder **Practice folder**.
2. Keep another copy outside Practice folder. Keeping the backup inside the folder you are about to protect defeats the purpose of a separate backup.
3. Close any program that has those files open. Saving a document is not the same as closing its editor.
4. Choose a normal local folder you created yourself. Avoid Windows folders, program folders, an entire drive, online-only files and folders managed by a cloud sync service.

### Use the mouse and keyboard

A **click** means press the left mouse button once. A **right-click** means press the right mouse button once to show a menu. A **button** is a labeled action on the screen, such as Unlock. A **field** is a box where you type, such as Password.

When a folder-selection window opens, use its left-hand locations or double-click folders to reach the one you want. Click the target folder once and use the selection button. Read its address before confirming. For **Open vault**, select the whole folder ending in .folderlock, rather than a file inside it.

You can use **Tab** to move between controls, **Shift + Tab** to move back, and **Enter** to activate the focused button. In the main password field, Enter starts Unlock when available. Use the labeled Cancel button if you are unsure about a confirmation.

## 3. Find your way around

The main window is also called the **dashboard**. Buttons may move lower down when the window is small. Scroll down if part of the screen is out of view. A pale or gray button usually means it is not available yet, or the app is busy.

```mermaid
%% diagram:dashboard
flowchart TD
    A["1. Start or select<br/>Lock existing folder / Create vault / Open vault"] --> B["2. Check the selected folder<br/>Read the address and status"]
    B --> C["3. Open it when needed<br/>Password + Unlock / configured Windows Hello"]
    C --> D["4. Work, then finish<br/>Open files / Import folder / Lock folder or Lock vault"]
    D --> E["Read the result or error"]
```

| Area | What to look for |
| --- | --- |
| Starting buttons | Lock existing folder starts new protection. Create vault makes separate storage. Open vault selects storage you already created. |
| Selected folder | The address tells you which folder or vault the app is handling. Read it before acting. The badge shows its current status. |
| Password area | Enter the vault password here to unlock. The eye button shows or hides what you typed. Windows Hello controls appear here when applicable. |
| Folder actions | Open files browses readable files. Import folder copies into a separate open vault. Lock folder or Lock vault finishes a working session. |
| Remove protection | Ends protection and leaves ordinary files accessible, after confirmation and a final encrypted backup. |
| Shortcuts (F1) | Opens a list of keyboard shortcuts for the current window. See section 15 to learn how to press them. |
| Information or last action | Explains the current state, reports the result or keeps the full error message visible. Read this after every action. |

You can have many locked vaults stored on disk. The app manages one open vault at a time. Lock the current one before opening or protecting another. There is no promise of unlimited size or unlimited folders: available storage, supported file types and the amount of work involved still matter.

## 4. Lock your first folder

Use **Lock existing folder** when you want your selected ordinary folder to require an unlock before it becomes available again.

1. Close programs using the files and check your independent backup.
2. In Folden, click **Lock existing folder**.
3. Select Practice folder, or another ordinary local folder containing only disposable test copies. Check the address, then confirm the selection.
4. The app first checks whether the folder can be handled. If it reports a problem, stop and read the message. A failed check does not mean the folder is locked.
5. In **Set your password**, enter a unique password or passphrase of at least 16 characters. Characters include letters, spaces and symbols. A password made only of numbers is not accepted. A passphrase is several words used as one password; use randomly chosen words rather than a familiar saying.
6. Enter the same password in **Confirm password**. Capital and small letters matter. The two entries must match.
7. Alternatively, click **Generate password**. It fills both fields. Use the eye button to view the generated password, record it somewhere safe, then hide it again. Keep the password outside the folder you are protecting.
8. For a recovery code, tick **Create a recovery code in case I forget my password**, choose **Next**, save all eight groups and enter them again. Choose **Continue**. If you skip the code, click **Protect folder**. Check the folder named in the confirmation and click **OK** only if it is the right one.
9. Wait while the app says it is working. Do not rename, move or edit the selected folder, or shut the computer down during the operation.
10. Look for **Folder locked** and the **LOCKED** status. In File Explorer, check that the ordinary folder is absent and its .folderlock folder remains. Keep that entire encrypted folder and your backup.

The app does not preserve every Windows property, such as original file permissions and timestamps. It is intended for ordinary data folders, rather than installed applications or folders whose special settings are important.

The eye button changes visibility only; it does not unlock or save anything. Anyone looking at the screen can see a revealed password. **Cancel** in the picker, password window or final confirmation stops that new protection before it starts. If an operation has already started, wait for its result rather than interrupting it.

### If an encrypted folder already exists

You may see **Preserve existing vault**. This means a .folderlock folder with the expected name is already there. The app offers to keep it and create a different encrypted folder with a unique name and a new password. It does not merge or repair the old encrypted contents.

Choose **No** if you are unsure. Choose **Yes** only after checking that the accessible original contains the files you need and that you have a separate backup. Keep the old vault. When multiple encrypted siblings exist, use the shortcut or select the exact encrypted folder for the version you want.

## 5. Open, work and lock again

### Open your protected folder with its password

1. Open Folden and click **Open vault**. Select the whole matching .folderlock folder. Alternatively, double-click its nearby padlock shortcut to use the smaller window explained in section 9.
2. Check the selected address. A freshly selected vault may say **NOT CHECKED**. This means its protection has not yet been confirmed in this app session.
3. Type your vault password in **Password**. Use the eye button if you need to check for a typing mistake.
4. Click **Unlock**. Wait until the app reports **UNLOCKED** and the ordinary folder has been restored.
5. Click **Open files**. File Explorer opens the readable folder. Double-click a file to use it in its usual program.

The main window’s Unlock restores the files; Open files then takes you to them. The smaller Explorer window combines these actions into **Unlock and open**. Open files alone does not unlock a locked vault.

If **Recover files** or **Recover and open** appears, the app already has an authenticated session but needs to restore its working files. Use the offered recovery action and read the result. This button cannot recreate encrypted data that is missing or damaged.

### Save your changes and lock again

1. Save your work in the usual program.
2. Close the programs editing or viewing files from that folder. This helps the app check and remove its readable working copy safely.
3. Return to Folden and click **Lock folder**. For a separate vault, the button says **Lock vault**. In the smaller window, use **Lock again** and confirm you have closed editors.
4. Wait for the completed, verified lock and **LOCKED** status. Check the result rather than assuming a button click completed the job.

You do not need to type the password again to lock an already-open session. The app already has the information needed for that session. Authentication is needed when opening a locked vault again.

```mermaid
%% diagram:daily
flowchart LR
    A["Unlock<br/>Password or configured Windows Hello"] --> B["Open files<br/>Work, save and close editors"]
    B --> C["Lock again<br/>Wait for LOCKED"]
```

### What closing the window does

| Action | Result |
| --- | --- |
| Minimize the main window | Hides the window to the taskbar. An open folder remains open. |
| Back to dashboard in the small window | Returns to the main window. An open session remains open. |
| X on the small Explorer window | Dismisses the small window and returns to the main app. It does not by itself lock the folder. |
| X on the main window while files are open | Asks you to close editors and confirm a lock before closing the app. Choose OK, then wait for success. Cancel keeps the app open. |
| Main window cannot finish locking | May offer to close without locking. Choose No if you want to keep working on the problem. Files may remain accessible; keep all copies and read the error. |
| Computer crashes, loses power or shuts down unexpectedly | Do not assume the folder was locked. Reopen the app, check its status and preserve any recovery copies. |

There is no automatic lock after a period of inactivity, and locking your Windows screen does not automatically lock this app’s open files. Finish your work with Lock folder or Lock vault and check the result.

## 6. Create a separate vault

Choose this when you want a separate storage space into which you copy folders. If your goal is to remove access to an existing folder, use Lock existing folder instead.

1. Click **Create vault**. Choose a location and a new name, such as Private.folderlock. This creates a storage directory even though the name-selection window looks like a Save window. Do not choose a folder already in use as a vault.
2. Set and confirm a password as described in section 4, or use Generate password and record it safely. Choose **Create vault**, or tick the recovery code option and follow **Next** and **Continue** as in section 4.
3. Select the new vault if necessary, enter its password and click **Unlock**. An empty vault does not yet contain the folders you want to store.
4. Click **Import folder**. Select a folder outside the vault and its working locations. The picker explicitly says it will copy that folder.
5. Wait for **Folder imported**. Click **Open files** to inspect the copy inside the open vault. You can also save new files into this opened location using your usual programs.
6. Save changes, close editors and click **Lock vault**. Wait for a verified lock.

```mermaid
%% diagram:import
flowchart LR
    A["Original folder<br/>Stays readable outside the vault"] -->|Import copies| B["Imported copy<br/>Readable in the open vault"]
    B -->|Lock vault| C["Encrypted vault copy<br/>Original remains unchanged"]
```

**Import folder copies; it does not move or protect the original.** If you imported Family photos, the original Family photos folder outside the vault is still readable after the vault is locked. Do not assume that importing made all copies private.

Keep originals until you have checked the imported copy, tested a lock-and-unlock cycle and kept an independent backup. Deciding what to do with ordinary originals is a separate action; the app does not automatically delete them for you.

You can import more folders while the vault is open, provided their names do not clash with folders already inside it. If the app says a folder with that name is already present, choose another source or deliberately organize the open contents first. It does not automatically merge duplicate folder names. Import folder is unavailable for the existing-folder workflow; there, work directly inside the restored original folder.

## 7. Optional Windows Hello

Windows Hello is Windows’ own way of checking that it is you, using a Windows PIN, a fingerprint or a face scan where supported. The app has no separate short folder PIN. Your **vault password** and your **Windows PIN** are different things.

| Prompt you see | What you enter or do |
| --- | --- |
| Password inside Folden | Enter the vault password you created for that vault. |
| Set up Windows Hello inside Folden | First confirm that same vault password. |
| Windows’ own security prompt | Use the Windows PIN, face or fingerprint method Windows offers. Do not enter a vault password into a Windows PIN box. |

Hello setup is optional, applies to one vault on this PC, and requires both a compatible vault and a compatible Windows provider. A computer having a fingerprint reader or a Windows PIN does not guarantee that this particular feature is supported. Setup is for newly created version-3 vaults; older vaults may need fresh protection with help from the tester or developer.

This is a new test feature. Automated checks have been run, but a real person still needs to complete PIN or biometric setup and unlock testing on supported hardware. Keep and test the vault password independently.

### Set it up

1. Select the vault. If Set up Windows Hello is unavailable, use the vault password and check the guidance instead of changing Windows security settings just for this test.
2. Click **Set up Windows Hello**.
3. Enter the **vault password** in the app’s setup window. Click **Continue**, or **Cancel** to leave the setup.
4. Complete Windows’ own verification prompts. Setup may ask twice. Windows chooses the available method; the app does not promise to display separate face, fingerprint and PIN buttons.
5. Wait for **Windows Hello ready**. Lock the vault, then try the Hello unlock below. Separately check that password unlock still works.

### Unlock with it

1. Select that vault on the PC where you set it up.
2. Click **Unlock with Windows Hello** and complete Windows’ verification.
3. In the main window, click **Open files** after the folder is unlocked. The smaller Explorer window opens the files automatically after successful Hello unlock.

Canceling Hello does not unlock the files. If the method is unavailable or verification fails, use your vault password. Moving to another computer, resetting Windows Hello or losing access to the device can make this convenience method unavailable.

Windows handles the PIN, face and fingerprint information. Folden does not receive the Windows PIN or biometric template. Keep the vault password safely; Hello is not a portable replacement for it or a promise of recovery after a forgotten password.

### Remove the saved Hello option

Click **Forget Windows Hello**, confirm the vault password, then choose **Forget**. Cancel leaves the setup unchanged. This removes this app’s current saved enrollment for the vault; it does not delete your files, change the vault password or lock an already-open session. Windows may still list a passkey, and saved copies of old enrollment records are not globally revoked. You can set up Hello again with the vault password.

## 8. Read the status indicators

Read the words, not just the color. The main window, its title and the smaller Explorer window describe the selected folder’s state. Explorer also changes the encrypted .folderlock folder’s icon and the adjacent padlock shortcut.

| Status | Meaning and next action |
| --- | --- |
| **LOCKED** — green closed padlock | The last lock completed, checked its encrypted snapshot and removed the known readable working copies. Keep the encrypted directory. Use Unlock when needed. |
| **UNLOCKED** — amber open padlock | Files are readable. Work normally, then close editors and lock again. |
| **WORKING** — warning symbol | An action is underway or may have been interrupted. Wait and read the completed result. This does not confirm protection. |
| **CHECK FOLDER** — warning symbol | There is a failure, recovery data, missing information or an unexpected readable original. Preserve copies and read the error. Do not assume a lock succeeded. |
| **NOT CHECKED** — question mark | The app has selected the vault but has not verified it in this session. Authenticate, inspect files as appropriate, then lock when finished. It is not by itself proof of damage. |
| **UNPROTECTED** — gray open padlock on retained backup | Remove protection completed. Ordinary files remain readable. The encrypted directory is a retained backup. |

The ordinary restored folder keeps its usual appearance. The decoration belongs to the encrypted directory and its nearby shortcut; it is not an overlay on every ordinary folder in Windows.

Explorer shows the **last recorded status**, which can be old. Press **F5** in that Explorer window or reopen it if an icon has not refreshed. An icon can be copied or changed and does not prove encryption. Prefer the app’s current result, especially after a crash, move or error.

The selected app view refreshes visible checks about every two seconds. It does not watch every vault, continually recheck every byte or search your whole computer for other copies. Reopening a vault starts at NOT CHECKED even if Explorer still displays an old green padlock.

## 9. Use File Explorer

### Start from a right-click

1. In File Explorer, find the actual folder you want to use. Right-click its name or icon, rather than the empty background inside it.
2. On Windows 11, choose **Show more options** if necessary.
3. Click **Open / protect with Folden**.
4. An ordinary unprotected folder starts the protection steps. A recognized vault or matching protected folder opens the smaller control window. Read the selected address before proceeding.

If the command is missing, open the Windows Start menu, find **Folden**, then choose **Enable Folden in File Explorer**. The installer also includes Enable-ExplorerIntegration.cmd in its installation folder. After enabling, try the folder’s right-click menu again. If your organization blocks registration, report the message.

### Use the small control window

| Control | What happens |
| --- | --- |
| Password and eye button | Enter the vault password; reveal or hide it to check typing. |
| **Unlock and open** | Restores the files after successful password authentication, then opens File Explorer at them. |
| **Recover and open** | Appears in an authenticated recovery state. Attempts to restore working files and then browse them. Read any warning. |
| **Open files** | Browses already-open files. Does not unlock a locked vault by itself. |
| **Lock again** | Asks you to close editors, then saves and checks the encrypted files and removes the readable working copy. |
| **Unlock with Windows Hello** | Uses the previously configured Windows method, then opens the restored files on success. |
| **Set up Windows Hello / Forget Windows Hello** | Adds or removes the current convenience-unlock setup, as explained in section 7. |
| **Remove protection** | Leaves files permanently accessible after confirmation and a final encrypted backup. See section 10 first. |
| **Create shortcut** | Creates or refreshes the padlock shortcut beside the encrypted directory and retries its status decoration. |
| **Shortcuts (F1)** | Shows the keyboard shortcuts for this smaller window. See section 15 for the full list and HP keyboard tips. |
| **Back to dashboard** | Returns to the main window. An open session stays open. The small window’s X has the same important limitation. |

### Know which shortcut you have

The **desktop app shortcut** opens the program. A **folder’s padlock shortcut**, usually named Family photos — Folden, opens that particular encrypted folder in the small control window. Neither is a backup.

If the padlock shortcut is missing or broken, open the app, choose Open vault and select the encrypted folder at its current address. Use the right-click workflow to reach Create shortcut and rebuild the pointer. The app preserves unrelated shortcuts instead of replacing them; if a name is occupied it may use a fallback name or report a problem. A shortcut failure does not by itself mean encryption failed.

## 10. Remove protection

Choose this only when you want the files to stay readable after you close the app. It is different from temporarily unlocking to work.

```mermaid
%% diagram:remove
flowchart TD
    A{"What do you want?"} -->|Work temporarily| B["Unlock<br/>Use files, then lock again"]
    A -->|Leave files accessible| C["Remove protection<br/>Ordinary files stay readable<br/>Session ends<br/>Final encrypted backup retained"]
```

### For an existing protected folder

1. Open its vault or padlock shortcut. Check that it is the correct folder.
2. If it is locked, type the vault password in the Password field. You can choose Remove protection directly, or unlock first. An already-open authenticated session does not need another password entry for this action.
3. Close editors. Click **Remove protection**.
4. Read the warning. It says the original folder will be restored or kept in place and identifies the encrypted backup that will remain. Click **OK** to continue, or **Cancel** to leave protection in place.
5. Wait for **Protection removed**. Check the ordinary folder address shown. Open a sample file to confirm it is the copy you expect.
6. Close the app. The ordinary folder remains accessible without a Folden password. Keep the final encrypted backup and its password.

### For a separate vault

Follow the same idea, but Remove protection first asks for a **new ordinary output folder**. Choose a new name and location. The app does not overwrite an existing destination. It verifies the exported copy and retains the encrypted backup before ending the managed session.

The final encrypted backup includes changes present at removal. **Future changes to the released ordinary folder are not added to that backup automatically.** Removing protection does not automatically make files available to every Windows account; normal Windows permissions still apply.

The old padlock shortcut continues to point to the encrypted backup, not the released ordinary folder. On the success dashboard, Open files opens the released ordinary folder during that app session. The retained backup’s indicator becomes UNPROTECTED.

### If you need the retained backup later

Keep the released ordinary folder and its newer edits. For an existing-folder backup, the app deliberately avoids silently adopting or relocking that released folder. To recover an older snapshot separately, close the app normally, copy the **whole encrypted backup folder** to a different parent folder that has no ordinary folder with the original name, then open and authenticate that backup copy. It restores beside the copy. Ask a trusted helper if this is unfamiliar; do not overwrite or merge your newer files blindly.

A separate vault’s retained backup can be opened into a managed workspace again; its released ordinary output remains independent. To protect released files afresh, deliberately choose Lock existing folder and follow the preserve-existing-vault prompt if shown.

## 11. If something goes wrong

An error window’s **OK** button acknowledges the message; it does not complete a failed lock. The dashboard keeps the error and recovery guidance visible. Keep the original, encrypted directory and any recovery copies until you understand which contains your latest files.

| Message or situation | What it means and what to do |
| --- | --- |
| Password did not work, or data could not be verified | Check the selected vault, capital letters, keyboard layout and accidental spaces. Use the eye button privately. Verification errors can also mean damaged data, not just a wrong password. Keep copies and report persistent errors. |
| A file is in use, busy or inaccessible | Close programs using it, then retry. Another program may still have it open. Do not force-delete working or recovery copies. |
| A readable folder already occupies the restore location | The app avoids overwriting it. Preserve both the ordinary folder and encrypted folder. Get help comparing them before moving or replacing anything. |
| Missing vault.json, current or folder.binding | Required parts of the encrypted folder are missing. Keep all remaining parts and look for a complete backup. A password cannot recreate missing encrypted data. See fresh protection below if the original is intact. |
| Preserve existing vault | An encrypted sibling already exists, possibly from an earlier attempt. No keeps everything as it is. Yes creates new protection under a unique name after you verify the accessible original and keep a backup. It does not repair old contents. |
| Restart protection | After certain failures, the main protection button changes to this label. If the original is accessible and complete, it can preserve the old vault and create fresh protection with a new password. Check the original first. It cannot recover missing historical data or merge versions. |
| Files with alternate data streams are unsupported | Some files contain extra hidden information, such as a Windows download marker. New version-3 vaults preserve supported file streams. Older vaults and special directory streams may still be refused. Keep the file and marker; ask for help creating fresh compatible protection rather than stripping information to bypass the check. |
| Not enough storage space | Locking needs room for a new encrypted version as well as working files and retained versions. Free unrelated storage or get help choosing a supported location. Do not delete internal vault files to make room. |
| Unsupported folder or file type | Choose an ordinary local data folder. System folders, program folders, account roots, network shares, cloud-backed files, links and some special file properties are refused. The app cannot protect every possible folder. |
| Windows Hello unavailable or canceled | Use the vault password. Compatible Windows hardware and enrollment are required. Canceling is not an unlock. |
| Padlock icon missing or out of date | Refresh Explorer with F5 and check the app’s current result. Recreate the shortcut if needed. Icons are status hints. |
| Import worked but the original still opens | This is expected: Import folder copied it. Use Lock existing folder for an existing folder you want protected in place. |
| You cannot select another vault | Lock the current open session first. Finish or cancel any active dialog and wait for operations to complete. |
| The computer crashed or there are recovery/cleanup folders | Read the app’s recovery locations and preserve every copy. Such folders may contain readable files. Do not assume something is disposable because its name sounds temporary. |
| A warning mentions a legacy or older vault | Preserve it and recover/verify the files before creating fresh protection with a new password. Existing vaults are not automatically upgraded in place. Ask for help if the steps are unfamiliar. |

### Forgotten credentials

**Prepare while you still know the password.** The development build offers a recovery code for each version-3 vault. When you create protection, tick the recovery code option in section 4. For an existing vault, select it and click **Forgot password?** or **Password recovery** if already open. If there is no code yet, enter the current vault password and click **Set up code**.

Write down all eight groups with the folder name or save them in a password manager. Keep the code away from the vault. Enter it again from your saved copy and choose **Continue**. Folden shows it only during setup. Anyone with the vault and code can set a new password. Never send the code to another person or include it in a screenshot. Back up the entire .folderlock folder again after setup.

**If you forget the password**

1. Select the right .folderlock folder. Click **Forgot password?** on the dashboard or in the small window opened from File Explorer.
2. Enter the saved code and select **Verify code**. You can leave out spaces and dashes. Or choose **Use Windows Hello** if you previously set it up for this vault on this PC and it still works. Follow the Windows prompt.
3. Choose and confirm a new password of at least 16 characters. Save it somewhere safe. Choose **Reset password**. Canceling before this step leaves the password unchanged.
4. A locked vault stays locked. Enter your new password and choose **Unlock**. Check the contents and lock again. Make a fresh backup. Set up Windows Hello again on each PC where you use it.

Your saved recovery code still works after a reset. Older backup copies keep their previous password. A reset cannot take back access from someone who copied the old vault and credentials. If a code or password may have been shared, make a separate backup and create fresh protection for the files.

**No code and no working Windows Hello?** Check your password manager, another PC where you enabled Hello, or a separate copy of the original files. Keep the whole encrypted folder. If the files are open, make and verify a separate copy before locking again. The developer cannot recover the password. Creating a new vault or reinstalling the app cannot open the old one.

**Still on preview.5?** If you previously enabled Hello, try **Unlock with Windows Hello** on that PC. If it works, make a separate verified backup. Preview.5 has no password reset screen.

### Ask for help without exposing private information

Describe the button you used, what you expected, what happened, and the exact error. Include the app version and Windows version if you know them. Say whether the ordinary folder, encrypted folder and any recovery copies still exist.

A screenshot can help, but cover private names and folder addresses first. Never send your vault password, Windows PIN, keys, biometric images, Hello enrollment records or personal vault files. Local error logs can contain file addresses; review and hide private details before sharing an excerpt. The app does not automatically send these logs to the developer.

## 12. Look after your files and the app

### Back up and move carefully

For a simple vault backup, finish with a verified lock, close the app normally, then copy the **entire .folderlock directory** to another safe location. A shortcut or a few files from inside it are insufficient. Keep the password independently. Also keep an independent backup of important originals; this test app is not a complete backup service.

Do not move, replace or rename the ordinary folder or encrypted directory while a session is open. If you move a locked vault, its shortcut may need rebuilding. On another PC, plan to use the vault password and set up Hello again if supported. A moved icon may look wrong even though the encrypted data is still present.

Earlier encrypted versions may be retained, so the vault can grow. Removing a file while open does not guarantee that its old encrypted versions or copies elsewhere are erased. The app does not promise secure erasure of deleted files or backups.

### Update the app

Close Folden normally first, finishing the lock prompt if files are open. Run the newer installer supplied by your tester or developer. Keep your vaults and backups. A newer app does not automatically convert every older vault to the newest format.

### Uninstall the app

If you want ordinary access to files afterward, use Remove protection successfully first. Then close the app normally and go to Windows **Settings**, **Apps**, **Installed apps**, **Folden**, **Uninstall**.

Uninstalling removes the program; it does not automatically unlock vaults or erase your encrypted directories, working/recovery data or user-created padlock shortcuts. You may need to reinstall a compatible app to open a retained vault. Keep the complete encrypted directory and password.

### Change the appearance

The app uses the Windows light or dark preference when launched. Restart it normally after changing that preference. Smaller windows arrange and scroll the content instead of shrinking its text. There is no separate vault theme setting. Use the visible labels and status words even if colors look different on your screen.

## 13. Practice checklist

Try each task with disposable files. After every action, check both the app’s result and the files you expected to see. Stop if a check fails; keep the evidence and ask for help.

1. Make Practice folder with a note and spare photo, plus an independent copy outside it.
2. Lock existing folder. Confirm LOCKED and that the ordinary Practice folder is absent.
3. Try a deliberately wrong password. It must not restore files. Then use the correct password and inspect both sample files.
4. Edit the note, save it and close the editor. Lock again, unlock again and confirm the edit survived.
5. Try the padlock shortcut and the right-click command. Confirm which folder address each selects.
6. If your PC supports the new Hello option, set it up on this disposable vault. Cancel one unlock attempt and check that no files are restored; then complete one successfully. Test the password separately as fallback.
7. Remove protection. Confirm the ordinary files still open after closing Folden and that the final encrypted backup remains.
8. Separately create a disposable vault, unlock it, import a spare folder and lock it. Confirm the original imported folder outside the vault still opens; this reinforces that importing is copying.
9. Check that you can explain LOCKED, UNLOCKED, NOT CHECKED and CHECK FOLDER before moving on to more valuable material.
10. In the updated app, open Shortcuts (F1). Practise Ctrl+Shift+U, your password and Enter to unlock; Ctrl+E to open files; and Ctrl+Shift+L after closing editors to lock again. Wait for LOCKED. Try this in the main window and in the smaller Explorer window.

### If you were given the prepared testing folders

The project’s test kit has **Folders-to-test**, a **Reference-backup**, a **START-HERE.txt** instruction file and **Verify-restored.cmd**. Begin by reading START-HERE.txt. Protect an individual numbered folder inside Folders-to-test, such as 01 Documents. Do not protect the entire kit, the backup or the checker.

The kit includes ordinary documents, pictures, a quiet audio sample, nested folders, unusual file names and larger files. After restoring the folders, double-click Verify-restored.cmd to compare them with the expected sample contents. Locked or missing folders are reported accordingly. If you deliberately edited a sample, a changed-file result is expected; check that edit yourself. Leave Reference-backup untouched.

## 14. Button reference

This list includes buttons whose wording changes with the selected workflow. A disabled button generally requires a prior step, a different selection or completion of the current action.

| Button or control | When to use it |
| --- | --- |
| **Lock existing folder** | Start protecting a normal folder you already have. |
| **Restart protection** | Create fresh protection for a checked, accessible original after certain failures, preserving the old vault. |
| **Create vault** | Make a separate empty encrypted space; also confirms password setup for that space. |
| **Open vault** | Select an existing whole .folderlock directory. Selecting it alone does not unlock it. |
| **Password / Confirm password** | Type the vault password, and repeat it during creation. |
| **Eye / Show password / Hide password** | Reveal or hide the text you are typing. This is not authentication. |
| **Generate password** | Fill both creation fields with a generated password. Reveal and record it safely. |
| **Protect folder** | Accept the new password for existing-folder protection; read the subsequent path confirmation. |
| **Unlock / Unlock and open** | Authenticate and restore readable files. The second also opens File Explorer. |
| **Recover files / Recover and open** | Attempt restoration of working files in an authenticated recovery state. |
| **Open files** | Browse readable files, including the released folder after successful removal. |
| **Import folder** | Copy another folder into an open separate vault. Original files remain accessible. |
| **Lock folder / Lock vault / Lock again** | Save and verify encrypted changes, then remove known readable working copies. |
| **Set up Windows Hello** | Configure the optional Windows unlock method for this vault on this PC. |
| **Continue** in Hello setup | Proceed after confirming the vault password; then complete Windows prompts. |
| **Unlock with Windows Hello** | Use an available, previously configured Windows verification method. |
| **Forget Windows Hello / Forget** | Remove the app’s current saved enrollment after vault-password confirmation. |
| **Remove protection** | Keep ordinary files accessible and end the managed session after a final verified encrypted backup. |
| **Create shortcut** | Create or refresh a pointer to this vault and its Explorer status decoration. |
| **Back to dashboard** | Return from the smaller window; an open session stays open. |
| **Shortcuts (F1)** | Show the keyboard reference for the current window. On some HP keyboards, use Fn+F1 to send F1. |
| **OK / Yes** | Confirm the specific action described by the dialog. Read it first. OK on an error only dismisses the message. |
| **Cancel / No** | Decline a proposed action. In the main close prompt, Cancel keeps the app open. |
| **Minimize / Maximize / X** | Change or close a window. The small window’s X returns to the app; the main window’s X asks to lock an open session. |

## 15. Keyboard shortcuts

A **keyboard shortcut**, also called a **hotkey**, lets you perform an action by pressing keys instead of clicking a button. It is different from the padlock shortcut icon in File Explorer, which is a pointer you double-click.

Click **Shortcuts (F1)** in the main window or the smaller Explorer window to see the shortcuts available there. These keys work only while Folden is the window you are using. If you are typing in another program, switch back to Folden first. They do not control Folden from the background.

### How to press a key combination

For **Ctrl+Shift+L**, hold down **Ctrl** and **Shift**, press the letter **L** once, then release all three keys. The plus signs mean “press together”; do not type a plus sign. Ctrl is usually near the bottom corners of the keyboard. For **Ctrl+E**, hold Ctrl, press E once, then release both keys.

### The complete hotkey list

“Main” below means the large dashboard. “Both” means the main window and the smaller window opened from a folder’s padlock shortcut or right-click command.

| Keys to press | Action and where it works |
| --- | --- |
| **Ctrl+Shift+O** | **Main:** Lock existing folder, or Restart protection when that button is available. Read the selection and confirmation as usual. |
| **Ctrl+N** | **Main:** Create a new separate vault. |
| **Ctrl+O** | **Main:** Open vault to select an existing encrypted .folderlock directory. Selecting it does not unlock it. |
| **Ctrl+Shift+U** | **Both:** Put the typing cursor in the Password field. This does not reveal the password or unlock anything. |
| **Enter** | After typing in the Password field, unlock when available. The smaller window also opens the restored files. |
| **Ctrl+Shift+H** | **Both:** Unlock with Windows Hello after it has been set up for this vault on a compatible PC. Complete Windows’ own verification. |
| **Ctrl+E** | **Both:** Open files that are already accessible. It does not unlock a locked vault by itself. |
| **Ctrl+I** | **Main:** Import a folder into an open separate vault. This copies it; the original stays accessible. |
| **Ctrl+Shift+L** | **Both:** Lock folder or Lock vault. In the smaller window, this runs Lock again and keeps its usual confirmation. |
| **F1** | **Both:** Show the keyboard shortcut reference. |

### A simple routine to practise

1. Select your disposable test vault and switch to the Folden window.
2. Press **Ctrl+Shift+U**. Type the vault password, release any held keys and press **Enter**. Wait for UNLOCKED.
3. In the main window, press **Ctrl+E** to browse the readable files. The smaller Explorer window already opens them after a successful unlock.
4. Make a small change, save it and close the editor. Switch back to Folden.
5. Press **Ctrl+Shift+L**. In the smaller window, read and accept the Lock again confirmation. Wait for the app to report **LOCKED**.

Close editors before using the lock shortcut, just as you would before clicking Lock folder. A key press starts an action; check the completed result to know it succeeded.

### HP keyboards and Windows 11

On some HP laptops, the top row of keys controls hardware functions by default. If pressing F1 does not open the reference, try **Fn+F1**. You can always click **Shortcuts (F1)** instead. The Ctrl combinations above do not require Fn, and you do not need to change BIOS settings to use them.

**Win+L** locks the Windows screen. It does not lock an open Folden folder. Use **Ctrl+Shift+L** in Folden and check LOCKED before relying on its protection.

### If a shortcut does nothing

Check that you are using the updated app, that the correct Folden window is active, and that the matching button is available. A disabled action stays unavailable from the keyboard. Main-only actions do not run in the smaller window; choose Back to dashboard first.

Finish or cancel any open dialog and wait for the current operation to complete. Hotkeys do not interrupt an operation or act through another dialog. They do not skip passwords, Windows Hello verification or existing confirmations.

Use **Tab** and **Shift+Tab** to reach other controls, including Remove protection and Hello setup or removal. Copy, paste and ordinary text-editing shortcuts still work in the Password field. In the smaller window, **Escape** returns to the dashboard and leaves an open session open.

## About this guide

The diagrams are simplified teaching aids, not screenshots. Labels match the current app; positions and available controls depend on window size, state and version. Based on application source and the project’s status, privacy, Hello, removal, keyboard and tester guides for Folden 0.2.0-preview.5. Project: https://github.com/lawmaluki/folderlocker.
