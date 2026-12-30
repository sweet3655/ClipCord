# CordShelf v2.0.0 user guide

English · 简体中文见同目录的 USAGE.zh-CN.txt（源码中为 usage.zh-CN.md）

CordShelf keeps screenshots, files and folders on a line at the top of your Windows desktop. For example, take screenshots and add a log file while reproducing a bug. When the report form is ready, drag each card down into its attachment area.

## 1. Install or upgrade from v1.0.1

CordShelf requires Windows 10 or 11 and .NET Framework 4.8. The app and installer are unsigned. Download the installer or portable ZIP and SHA256SUMS.txt from the same GitHub release. Open PowerShell in the download folder and **run only the command for your download**. Compare the Hash value with the entry for that file in SHA256SUMS.txt. If they differ, do not run the file.

**Verify the installer**

```powershell
Get-FileHash .\CordShelf-v2.0.0-Setup.exe -Algorithm SHA256
```

**Verify the portable ZIP before extracting it**

```powershell
Get-FileHash .\CordShelf-v2.0.0-Portable.zip -Algorithm SHA256
```

### Choose one edition

- **Installer** — Run CordShelf-v2.0.0-Setup.exe. Setup uses your Windows display language for English, Spanish or Simplified Chinese, with English as the fallback. It installs to `%LOCALAPPDATA%\Programs\CordShelf` for your account and adds a Start menu entry. On a fresh install, launch at sign-in is checked and the desktop shortcut is unchecked. You can change both.
- **Portable** — Extract CordShelf-v2.0.0-Portable.zip to a permanent folder and run CordShelf.exe. Quit before moving it. If you use launch at sign-in, enable it again from the new location. Both editions use the same executable and share your Windows profile. Only one instance can run at a time.

### If you used ClipCord

1. The v1.0.1 downloads may already say CordShelf, but the app inside is ClipCord.exe. Save unfinished edits and choose **Quit ClipCord** from the tray. Quitting closes independent pins.
2. **Choose one upgrade path based on the edition you downloaded.**
   - **Installer** — Run setup. If it detects an installed copy of ClipCord, review the desktop shortcut and startup settings. Removing ClipCord after a successful installation is checked by default. Uncheck it to keep the old program and shortcuts. Setup respects startup entries disabled in Task Manager.
   - **Portable** — Skip setup. Extract the ZIP to a separate folder, start CordShelf.exe and check any old shortcuts or startup entries that still point to ClipCord.exe.
3. Keep only one version set to start at sign-in. On first launch, CordShelf imports missing settings.ini and pegged.txt files from `%APPDATA%\ClipCord`. **Old screenshots and notes stay at their original paths.** Imported cards may still point into `%LOCALAPPDATA%\ClipCord` or other folders. Keep those folders until you have checked the files and backed them up.

Quit from the tray before switching editions or updating. To uninstall the installed edition, go to Windows Settings → **Apps**. Screenshots, notes, personal settings and portable copies in other locations are retained.

## 2. Try a drop

1. At first launch, choose whether to enable **Handle screenshots**. With it on, press **Win + Shift + S** and select a non-sensitive region. Plain images copied from other apps may also be saved locally. With it off, CordShelf still picks up new images saved to the Windows Screenshots folder.
2. Open the included `drag-and-drop-test-拖放自测.html` in your browser. Drag the screenshot card down into the drop area and release it. A file name and preview mean the browser received the file. This page previews files locally.
3. Drag sideways to rearrange cards. Press **Esc** to cancel a drag. The line stays open when you switch windows, click elsewhere or clear the cards. Press **Ctrl + Alt + T** to hide or show it. Clicking the tray icon only shows it. A new capture will not force the line open over a foreground full-screen app.

## 3. New in v2.0.0 — the knot and file cards

The green knot marks the **drop zone**, initially just right of center. Automatically captured screenshots do not need to go through it.

- Drag files, existing folders or images from Explorer or the desktop. Wait for **Release to hang** before dropping. You can drag several items together. Outside the zone, desktop icons can still be moved back to the first row. Virtual items such as This PC and Recycle Bin have no regular file path and cannot be added.
- Hover over or click the knot, then choose **Add**. Use **Add files…** for one or more files, or **Add an existing folder…** for one folder. These commands are also in the tray menu.
- For a mixed selection, select files and folders in Explorer, press **Ctrl + C**, then choose **Add copied files and folders**.
- Hold the left mouse button and drag the knot along the line. Release to save the position. To resize the zone, right-click the knot or tray icon and choose **Adjust drop zone**. Drag the middle to move it or either end to change the width. Select **Done** to save or press **Esc** to cancel. **Restore default** followed by **Done** puts the center at 70% of the screen width with a width of 220 logical pixels.

### How you add an image determines how its card works

| Card | Click | Double-click | Remove or recycle |
| --- | --- | --- | --- |
| Captured or annotated screenshot | Copy the image | Open the image | × may recycle the original file |
| Manually added file, including PNG or JPG | Copy the full path | Locate it in Explorer without running it | × or **Take down** removes only the card |
| Existing folder | Copy the full path | Open it in Explorer | No ×. Right-click and choose **Take down** |
| Text note | Copy its text | Open the note file | × or **Discard** recycles the note file |

File and folder cards store paths without duplicating the contents. To paste a file copy into Explorer, right-click the file and choose **Copy file**. The folder menu offers only **Open in File Explorer** and **Take down**. To delete a folder or anything inside, use Explorer.

## 4. Attach, copy or send

- **Drag and drop** — Drag a card down to transfer one file or folder at a time. CordShelf provides the path using the Windows CF_HDROP format and requests a copy. Dropping into Explorer copies the item. The separate **Save to Desktop** command moves the file. The destination must accept the item type. Some sites accept files but reject folders.
- **File picker only** — Click a manually added file card or right-click a screenshot and choose **Copy file path**. In the system dialog, paste into **File name** with **Ctrl + V** and press Enter. Avoid pasting a private path into a chat message.
- **Paste only** — Click a screenshot to copy the image and press **Ctrl + V** in the destination.
- **Drop refused** — Try the local test page. Check the attachment area, file type, size and permissions. Windows may block a drop from a regular app into an elevated one. Some chat apps send files immediately on drop.

CordShelf has no upload service. The destination handles the file. Wait until the transfer finishes before moving, renaming, editing or recycling it. Recycling cannot retract a sent attachment.

## 5. Select screenshots or clear the line

**To clear the line and keep the files, right-click the tray icon and choose Take everything down.** This also clears pending records for offline items.

1. Hold **Ctrl** and click each screenshot. Ctrl-click again to deselect one. Selection is for recycling. Dragging still transfers one card.
2. Click **×** on a selected screenshot, use **Recycle** with the count on the knot toolbar, or choose **Recycle selected screenshots…** in the tray menu. Review the total and the number of external originals, then confirm once. Use the knot if a narrow screenshot has no visible ×.
3. Choose **Deselect** on the toolbar or tray menu, or hide the line to clear the selection. Pressing Esc in another app leaves it intact.

With no selection, **Recycle** targets all available screenshots on the line. Batch recycling skips notes and manually added files and folders. Clicking × on an unselected screenshot affects only that card. CordShelf's own copies can be recycled directly. External originals prompt first, with **No** selected by default. Choose **Take down** on an external screenshot to keep the original.

Recycling requires a local fixed drive that supports hard links and the Windows Recycle Bin. Use Explorer for read-only files, network paths or unsupported drives. If a batch stops on an error, earlier items may already be in the Recycle Bin. Check the original path and the bin before removing any backup link mentioned in a warning.

## 6. Annotate, pin and take notes

- **Ctrl + Alt + S** opens Windows snipping. Select a region, then add arrows, rectangles, text or mosaic masks. Press **Esc** to cancel the mark being drawn. The **Undo** button dismisses an unfinished text box first. Outside text entry, **Ctrl + Z / Ctrl + Y** undo or redo a mark. If a drawing is interrupted, check the masked area before saving.
- Saving puts the edited image on the line. Canceling preserves the original and reports its location. Windows may keep a separate unmarked original. Check the attachment before sending.
- CordShelf pairs clipboard copies with Windows auto-saves by pixel content for 12 seconds. It suppresses matching unmarked originals during editing and for 12 seconds afterwards.
- **If the source cannot be verified before editing**, CordShelf warns you and pauses automatic capture for 12 seconds. Other automatic captures during that time may be skipped and will not be added later. Press **Ctrl + Alt + S** to retry immediately or drag in the image you want from the Screenshots folder.
- Right-click a screenshot and choose **Pin on screen**. Drag the independent window to move it, scroll to zoom or **Ctrl-scroll** to adjust opacity. Closing a pin keeps the file. Taking the card down leaves the pin open.
- Copy text and press **Ctrl + Alt + N** to create a note. Hover to change its color or hold down the mouse button to edit it.

## 7. Customize shortcuts

These global shortcuts work while CordShelf runs in the background, even when you’re using another app. The guide uses the defaults below. If you change a shortcut, use your new keys for that action throughout the guide.

| Tray menu entry | Default | How to test it |
| --- | --- | --- |
| Show/hide shortcut | Ctrl + Alt + T | Press it twice to hide and show the line |
| Screenshot shortcut | Ctrl + Alt + S | Select a small, non-sensitive area and check that the markup window opens |
| Note shortcut | Ctrl + Alt + N | Copy a line of sample text, press the new keys and look for a note on the line |

### Change a shortcut for the first time

This example assigns Ctrl + Alt + G to show or hide the line. Choose a different combination if it’s already taken.

1. Find the CordShelf icon beside the Windows taskbar clock. Click the up arrow to show hidden tray icons if necessary. You can reach these settings even when the line is hidden.
2. **Right-click the CordShelf icon** and choose **Show/hide shortcut**. For the other two actions, choose **Screenshot shortcut** or **Note shortcut**. The separate **Take a screenshot** and **Hang copied text as a note** commands run those actions immediately.
3. The dialog shows the current shortcut. Hold **Ctrl** and **Alt**, press **G** once and release all keys. Press the physical keys together without typing the plus signs. If an ellipsis appears while you hold the modifiers, press the main key to complete the combination.
4. Check that the dialog shows `Ctrl+Alt+G`. To correct a mistake, press the desired combination again. Click **OK** or release all keys and press **Enter** to save. Before saving, click **Cancel** or press **Esc** alone to keep the previous setting.
5. Changes take effect immediately without restarting. Test the action using the table above, then reopen the tray menu to check the assignment. If you forget the show/hide shortcut, click the tray icon to reveal the line.

### Choose a valid combination

- Letters, digits and most other keys require at least one modifier from Ctrl, Alt, Shift and Win. For example, hold Ctrl and Shift, then press 8. A letter alone or modifiers alone cannot form a new shortcut.
- CordShelf accepts F1 through F24 and PrtScn on their own if the system and other apps leave them available. Release PrtScn before checking the displayed value.
- Each action needs a different shortcut. To swap two shortcuts, assign a temporary combination to one action and save it, then set the two desired combinations in turn.
- The screenshot shortcut opens snipping followed by markup. Changing or disabling it leaves the Windows Win + Shift + S shortcut and **Handle screenshots** setting unchanged. These three settings do not remap mouse gestures such as Ctrl-click to select or Ctrl-scroll to adjust opacity.

### Disable, re-enable or restore defaults

- **Disable the screenshot or note shortcut.** Open its shortcut dialog and click **No shortcut**. This takes effect immediately. The tray menu shows **none**. You can still choose **Take a screenshot** or **Hang copied text as a note** there.
- **Re-enable it.** Open the shortcut entry marked **none**, press your preferred keys and click **OK**.
- **Restore defaults.** Enter the default combinations from the table one at a time and confirm each change. You can change the show/hide shortcut, but you must keep one assigned so you can hide the line.

### If a shortcut does not work

| What you see | What to do |
| --- | --- |
| **OK** is grayed out | Press the full combination first. The initial display only shows the saved value |
| **Add Ctrl, Alt, Shift or Win** | Hold a modifier while pressing a letter or digit |
| CordShelf already uses the combination | Check all three assignments in the tray menu. Change the existing assignment first or choose another combination |
| **In use by another app** or the shortcut will not save | Choose an unused combination. If you free it in the other app, press it again in CordShelf and confirm |
| The note command reports no text | Copy plain text and try again. For copied files, choose **Add copied files and folders** |

## 8. Storage and troubleshooting

| Data | Location in your Windows profile |
| --- | --- |
| Screenshots saved by CordShelf | `%LOCALAPPDATA%\CordShelf\Screenshots` |
| New notes | `%LOCALAPPDATA%\CordShelf\Notes` |
| Settings and card paths | settings.ini and pegged.txt in `%APPDATA%\CordShelf` |

- The line usually fits 3 to 12 items depending on available width. When a card is displaced, the file stays on disk. After reconnecting a drive, show the line and leave a free slot for recovery. A missing path on a fixed drive needs at least six checks over about 55 seconds before the record expires. Add moved or renamed files again from the new path.
- CordShelf replaces settings and card records atomically and keeps .bak backups when updating existing files. Failed writes are retried. If quitting warns of unsaved changes, choose **No**, release any file lock or fix permissions, then quit again.
- If setup reports an incomplete rollback, check both startup entries. Keep any recovery folder named in the message until you verify the files. Silent exit code 8 can also indicate a startup-only recovery failure. Use `/S /KEEPCLIPCORD` to retain ClipCord during silent installation.
- Leaving a card releases its preview. Cleanup runs during idle time after card removal. Wait a few seconds before checking memory. An independent pin keeps its current view and may reload the original when zooming. Toggle sounds and full-screen flight effects in the tray menu.

Based on Pegline v1.7.0 and Tendedero. Released under the MIT License. See the included LICENSE for copyright notices.
