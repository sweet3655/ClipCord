**English** · [简体中文](usage.zh-CN.md)

# ClipCord v1.0.0

A screenshot line anchored at the top of your Windows screen. Drag thumbnails sideways to organize them, or drag down to hand the original file to a webpage or app. ClipCord has no online upload service of its own.

## Choose an edition

Both editions run the exact same `ClipCord.exe`, install no background updater, share your screenshots, notes, and settings for the current Windows user, and allow only one running instance at a time.

- **Installer** — Double-click `ClipCord-v1.0.0-Setup.exe` and follow the setup wizard (the prebuilt v1.0.0 wizard is in Simplified Chinese; building from `main` produces an English wizard). ClipCord installs to `%LOCALAPPDATA%\Programs\ClipCord` for your account only and adds a Start menu entry. A desktop shortcut and launch at sign-in are optional and unchecked on first install. Neither installing nor uninstalling requires administrator rights.
- **Portable** — Extract `ClipCord-v1.0.0-Portable.zip` and double-click `ClipCord.exe`. Quit the app before moving its folder. If launch at sign-in is enabled, turn it back on from the new location after moving.
- **Switching and updating** — Save any screenshot you are editing, then right-click the ClipCord tray icon and choose **Quit ClipCord**. If launch at sign-in was enabled, the installer keeps that preference and updates the startup entry to point to the installed copy (you can uncheck it). Run a newer installer over the existing install to update. The installer never removes portable copies in other folders.
- **Uninstalling the installer edition** — Find ClipCord in Windows Settings → **Apps** and uninstall it. Only the installed program files, shortcuts pointing to them, and the installer's startup entry are removed. Screenshots, notes, and personal settings stay intact, and portable copies continue to work.

## Getting started

1. Requires Windows 10 or 11 with .NET Framework 4.8. Both the app and installer are unsigned — verify the download source and follow your local security policy.
2. On first launch, choose whether to handle clipboard images. Choose **Yes** to capture raw images from **Win + Shift + S**. When enabled, images copied from other apps may also be saved locally. You can toggle **Handle screenshots** anytime from the tray icon menu.
3. Press **Win + Shift + S** and select a region. The line expands and stays open — switching windows, moving the mouse away, finishing a drag, or clearing all cards will not auto-hide it. Even with clipboard handling turned off, ClipCord still collects new images saved to the Windows Screenshots folder. You can also press **Ctrl + Alt + S** to capture, annotate, and hang an image directly on the line.
4. Open [drag-and-drop-test-拖放自测.html](../drag-and-drop-test-拖放自测.html) (named `拖放自测.html` in prebuilt v1.0.0 packages) in a browser, then drag a screenshot down from the line and drop it onto the page. Seeing the preview and filename confirms your browser received the file. The page has no upload endpoint and never saves previews. Do not test with sensitive images.

The original Pegline uses separate data folders. Avoid running both at the same time to prevent shortcut conflicts and duplicate captures.

## Everyday controls

| Action | Result |
| --- | --- |
| **Ctrl + Alt + T** | Show or hide the line. This is the only shortcut that hides it; right-click the tray icon → **Show/hide shortcut** to pick another key combo. |
| Click the tray icon or take a screenshot | Expand the line. Clicking the tray icon does not hide an already-open line. New screenshots will not force-expand over a fullscreen foreground app. |
| Drag a thumbnail sideways | Rearrange along the line while other cards make room. Positions are saved as horizontal ratios and adapt across displays or as items are added. |
| Drag a thumbnail down | The line steps aside so you can drop into an attachment box or chat window. Drag back toward the top edge if needed. |
| Press **Esc** while dragging | Cancel the drag and keep the image on the line. |
| **Ctrl + Alt + S** | Capture and annotate a screenshot with arrows, rectangles, text, and mosaic pixelation. |
| **Ctrl + Alt + N** | Hang the text currently on your clipboard as a sticky note. |
| Click / Double-click / Hover | Copy image / Open original file / Enlarge preview. |
| Right-click → **Pin on screen** | Open a standalone floating reference window. Drag to move, scroll to zoom, and **Ctrl + scroll** to adjust opacity. Closing the pin keeps the file. |
| Right-click → **Copy file path** | Click **Choose File** on a website, press **Ctrl + V** in the system dialog's **File name** box, and press Enter. |
| Click **×** on a card | Recycle a ClipCord-managed copy. External originals ask for confirmation first. |
| Click the Recycle Bin on the right | Confirm to recycle only the images currently hanging on the line, including external originals. Notes and off-line files are not included. |
| Right-click tray → **Take everything down** | Clear all cards from the line while keeping every file on disk. |
| Right-click tray → **Open at login** / **Quit ClipCord** | Control whether ClipCord launches when you sign in, or quit background execution completely. |

## Upload tips

- ClipCord offers the original file using Windows `CF_HDROP` with copy semantics. Dragging to File Explorer also copies. Right-click → **Save to Desktop** still moves a ClipCord-managed file.
- The destination must accept file drops as well as the file's extension, size, and privilege level. Dropping onto an empty region of a webpage may open the image as a new tab — aim for the attachment drop zone. Some chat apps send immediately on drop. Only drag to trusted targets, and wait until upload completes before deleting, renaming, moving, or editing the file.
- For paste-only apps, click a card and press **Ctrl + V**. For file-picker-only websites, use **Copy file path** from the context menu instead of pasting a local path into chat text.
- Fullscreen apps may suppress auto-expand; press the show/hide shortcut manually or rebind it in the tray menu if it conflicts with another app. A standard-privilege ClipCord process cannot drag into a window running as Administrator.

## Storage and privacy

- Clipboard captures are saved to `%LOCALAPPDATA%\ClipCord\Screenshots`, notes to the sibling `Notes` folder, and settings and line card paths to `%APPDATA%\ClipCord`.
- Depending on usable screen width, the line typically holds 3 to 12 items. Overflowing cards are taken down automatically without deleting their files. If Windows saves a separate screenshot copy, that file may exist independently. ClipCord favors keeping earlier cards available longer so delayed browser reads do not lose their source path.
- Recycling invokes the Windows Recycle Bin service; recoverability depends on your drive and Windows settings. Back up important originals. Removing an image from the line does not recall a file already delivered to another app.
- Fullscreen flight and drop animations are disabled by default. When open and idle, frame-by-frame animation stops; when hidden, mouse and image-editor polling also pause. The main line is 1.7 logical pixels thick and DPI-aware. Large-image inspection and deduplication run in chunks. Effects and sounds can be toggled in the tray menu.

## Memory management

- Once a removed or taken-down card finishes its exit animation, image references are cleared. Wait about 2 to 6 seconds after stopping interactions before checking Task Manager. Consecutive actions coalesce cleanup, and cleanup pauses while dragging or while a card menu is open. ClipCord does not periodically empty its working set.
- Clipboard PNGs decode on demand, and the annotation editor reuses the same source image. After saving markup, only the image dimensions and up to 48 KiB of color samples stay in memory for about 10 seconds to detect delayed Windows-saved duplicates.
- A pinned photo is an independent window. Taking down its card on the line keeps the pin visible; closing the pin window releases that image. The app, UI, and .NET runtime still consume memory, so an empty line may not return to idle suspended usage.

## License

Adapted from Pegline v1.7.0 (upstream: Tendedero). Released under the MIT License; see [LICENSE](../LICENSE) (included as `LICENSE` in installed and portable builds).
