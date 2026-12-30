<div align="center">
  <img src="docs/icon.png" width="84" height="84" alt="CordShelf icon">
  <h1>CordShelf</h1>
  <p>Keep screenshots, files and folders at the top of your Windows desktop. Drag sideways to arrange them or down to attach them.</p>
  <p>Windows 10 / 11 · .NET Framework 4.8 · MIT</p>
  <p><strong>English</strong> · <a href="README.zh-CN.md">简体中文</a></p>
</div>

![A screenshot, an itinerary PDF and a trip photos folder hang on the line. The green knot reveals Add and Recycle.](docs/preview.png)

Filing a bug report? Take a few screenshots, add a log file, then switch back to your browser and drag each attachment into the form. The line stays open when you switch apps, click the desktop or clear the cards. Press **Ctrl + Alt + T** to hide or show it.

[Downloads](https://github.com/sweet3655/CordShelf/releases) · [Customize shortcuts](#customize-shortcuts) · [User guide](docs/usage.md) · [Release notes](RELEASE.md)

## What changed since v1.0.1

| Task | v1.0.1 | v2.0.0 |
| --- | --- | --- |
| Gather attachments | Screenshots and text notes | Add existing files, folders and images too. Click a file or folder card to copy its full path |
| Find tools | Recycle button at the right end | Hover over the green knot for **Add** and **Recycle**. Move the knot and resize its drop zone |
| Clear screenshots | Recycle one or all | Ctrl-click a subset and confirm once |
| Protect an unmarked capture | Check for matching images during editing and for 10 seconds after saving | Continue protection for 12 seconds after saving or canceling. Pause automatic capture for 12 seconds if the source cannot be verified |
| Cancel markup | Tried to delete ClipCord’s copy | Keep the original and show its location |
| Upgrade | `ClipCord.exe` | `CordShelf.exe` imports missing settings and card records from ClipCord |

## Download and upgrade

Find **v2.0.0** on [GitHub Releases](https://github.com/sweet3655/CordShelf/releases) and choose an asset. Both editions share data for your Windows account. Only one instance runs at a time.

| File | How to use it |
| --- | --- |
| `CordShelf-v2.0.0-Setup.exe` | Install for your account with a Start menu entry. On a fresh install, launch at sign-in is checked by default. You can turn it off |
| `CordShelf-v2.0.0-Portable.zip` | Extract to a permanent folder and run `CordShelf.exe`. Personal data still lives in your Windows profile |
| `CordShelf-v2.0.0-Source.zip` | Source, build scripts, tests and documentation in English and Simplified Chinese |

**Upgrading from v1.0.1?** Save your edits and quit ClipCord from the tray. If setup detects the old installation, it offers to remove it after a successful install. Uncheck that option to keep it. CordShelf imports missing settings and card records on first launch. Keep the old data folders because screenshots and notes stay at their original paths. See the [migration guide](docs/usage.md).

The app and installer are unsigned. Compare the download with `SHA256SUMS.txt` from the same release.

## First attachment

1. Choose whether to enable **Handle screenshots**. With it on, press **Win + Shift + S** and select a region. With it off, CordShelf still picks up new images saved in the Windows Screenshots folder.
2. Drag a file or folder from Explorer toward the green knot. Wait for **Release to hang**, then let go. Outside the drop zone you can still rearrange the first row of desktop icons.
3. Drag a card down into a website or app that accepts file drops. To try this locally, open the [drag-and-drop test page](drag-and-drop-test-拖放自测.html) and drop a non-sensitive screenshot. The page previews it locally without uploading.
4. If the website only offers a file picker, click the file card to copy its path. Paste it into the **File name** field with **Ctrl + V**. For a screenshot, right-click the card and choose **Copy file path**.

## The knot and the cards

- **Add several items.** Hover over the knot and select **Add → Add files…** or **Add an existing folder…**. For a mix of files and folders, select them in Explorer, press **Ctrl + C** and choose **Add copied files and folders**.
- **Move or resize the drop zone.** Drag the knot along the line and release to save. Right-click it and choose **Adjust drop zone**. Drag the middle to move it or either end to resize. Choose **Done** to save or press **Esc** to cancel.
- **Recycle a selection.** Hold **Ctrl** and click screenshots. Click **×** on a selected screenshot or **Recycle** with the count on the knot toolbar. Review the count and confirm once. Use **Deselect** or hide the line to clear the selection. Selection applies to recycling. A drag still transfers one card.
- **Keep your files.** Manually added images count as files. Their **×** takes the card down. Folder cards have no **×** and offer only **Open in File Explorer** and **Take down** on right-click. The tray’s **Take everything down** keeps files and clears pending offline records.

| Card | Click | Double-click |
| --- | --- | --- |
| Captured or annotated screenshot | Copy the image | Open the image |
| Manually added file, including an image | Copy the path | Locate the file in Explorer |
| Folder | Copy the path | Open the folder |
| Note | Copy the text | Open the note file |

**Wait for uploads to finish before recycling.** Recycling can include the original screenshots saved by Windows. Batch recycling skips notes and manually added files and folders. Clicking **×** on an unselected screenshot still acts on that one card.

## Customize shortcuts

Right-click the **CordShelf** icon near the taskbar clock. If you don’t see it, click **∧** to show hidden tray icons. Each shortcut entry shows its current assignment.

| Tray menu entry | Default | Can I disable it? |
| --- | --- | --- |
| Show/hide shortcut | Ctrl + Alt + T | Keep one shortcut assigned so you can hide the line |
| Screenshot shortcut | Ctrl + Alt + S | Yes. Capture and mark up with arrows, rectangles, text or mosaic masks |
| Note shortcut | Ctrl + Alt + N | Yes. This hangs copied text as a note |

### Change show/hide to Ctrl + Alt + G

1. Choose **Show/hide shortcut**. The dialog displays your current keys.
2. Hold **Ctrl** and **Alt**, press **G**, then release all keys. Check that the dialog shows `Ctrl+Alt+G`. To correct a mistake, press a different combination.
3. Click **OK** or press **Enter** after releasing all keys. The change takes effect immediately. Click **Cancel** or press **Esc** to keep the previous setting.
4. Once the dialog closes, press the new shortcut twice to check that the line hides and reappears. To restore the default, reopen the same entry, press **Ctrl + Alt + T** and confirm.

Letters and numbers need at least one of **Ctrl, Alt, Shift or Win**. You can try **F1–F24** or **PrtScn** alone. If a shortcut is in use, try a different combination. For screenshots and notes, **No shortcut** disables the keys immediately. Both commands remain in the tray menu. Changing CordShelf’s screenshot shortcut leaves **Win + Shift + S** unchanged.

[See troubleshooting, reactivation and testing steps](docs/usage.md#7-customize-shortcuts)

## Other controls and privacy

- Right-click a screenshot and choose **Pin on screen**. Scroll to zoom or **Ctrl-scroll** to adjust opacity.
- Press **Esc** during a drag to cancel it.

With clipboard handling enabled, plain images copied from other apps may also be saved locally. CordShelf has no upload service. The destination handles each file you drop. If the source of a snip cannot be verified before editing, CordShelf warns you and pauses automatic capture for 12 seconds. Other screenshots during that pause are skipped too. Press **Ctrl + Alt + S** to retry immediately. Windows may save a separate unmarked original, so check the attachment before sending.

## Build from source

On 64-bit Windows, open PowerShell in the repository root. The build uses the .NET Framework 4.8 compiler and targets x86 by default.

```powershell
.\build.ps1
.\test.ps1
```

The executable is `build\CordShelf.exe`. For an x64 build, run `.\build.ps1 -Platform x64`. The tests create temporary images and briefly display preview windows to check image cleanup, file dragging, card placement, visibility, and previews.

To build the installer, add [NSIS 3.13](https://sourceforge.net/projects/nsis/files/NSIS%203/3.13/) to your `PATH` or pass the full path to `makensis.exe` with `-MakeNSIS`.

```powershell
.\build-installer.ps1
.\test-installer.ps1
```

Installer tests use a temporary directory, test shortcuts, and isolated registry keys. The generated `CordShelf-Setup-QA.exe` is for testing only.

Run `.\pack-release.ps1` to build and test the app, then write the installer, portable ZIP, source ZIP, and SHA-256 manifest to `dist\v2.0.0`. Publishing is a separate step.

## Credits and license

CordShelf is an independent adaptation of [Pegline v1.7.0](https://github.com/2829632740/Pegline/tree/v1.7.0) (`c26706b`), the Windows port of [Tendedero](https://github.com/alejandrobujan/tendedero). Thanks to Alejandro Buján and liuqitao for the original projects. CordShelf is available under the [MIT License](LICENSE).

Pegline uses its own name and icon and is not endorsed by the author of Tendedero. CordShelf also has its own name and [icon](src/AppIcon.cs) and is independent of both upstream projects.
