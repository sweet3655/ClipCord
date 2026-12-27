<div align="center">
  <img src="docs/icon.png" width="84" height="84" alt="ClipCord icon">
  <h1>ClipCord</h1>
  <p>Keep screenshots on a line at the top of your screen. Drag sideways to arrange them or down to attach the original files.</p>
  <p>Windows 10 / 11 · .NET Framework 4.8 · MIT</p>
  <p><strong>English</strong> · <a href="README.zh-CN.md">简体中文</a></p>
</div>

![Three screenshots hanging from the line, with a Recycle Bin button on the right](docs/preview.png)

Writing a bug report? Take a few screenshots, switch to your issue tracker, and drag each one into the attachment area. The line stays open when you switch windows, click elsewhere, or remove the last screenshot. Press **Ctrl + Alt + T** to hide it or bring it back.

## Download v1.0.1

**Fixed in v1.0.1** — The recycle confirmation now opens above other windows. **No** remains the default, so pressing Enter keeps your screenshots.

| Download | Getting started |
| --- | --- |
| [Installer (.exe)](https://github.com/sweet3655/ClipCord/releases/download/v1.0.1/ClipCord-v1.0.1-Setup.exe) | Matches your Windows display language (English, Spanish, or Simplified Chinese; defaults to English), installs ClipCord for your Windows account, and adds a Start menu entry. A desktop shortcut and launch at sign-in are optional. |
| [Portable (.zip)](https://github.com/sweet3655/ClipCord/releases/download/v1.0.1/ClipCord-v1.0.1-Portable.zip) | Extract the ZIP to a folder you plan to keep, then double-click `ClipCord.exe`. No installation required. |

Both downloads contain the same app and share your screenshots, notes, and settings. Only one instance can run at a time. If ClipCord is running, right-click its system tray icon and select **Quit ClipCord** before installing or updating.

The app and installer are unsigned. You can verify your download against [SHA256SUMS.txt](https://github.com/sweet3655/ClipCord/releases/download/v1.0.1/SHA256SUMS.txt) on the [release page](https://github.com/sweet3655/ClipCord/releases/tag/v1.0.1). Uninstalling from Windows Settings keeps your screenshots, notes, and preferences.

## Attach your first screenshot

1. On first launch, enable **Handle screenshots** to capture images from the clipboard. You can change this later in the tray menu. With it turned off, ClipCord still watches the Windows Screenshots folder for new files.
2. Press **Win + Shift + S** and select an area. When the screenshot appears on the line, drag it sideways to position it.
3. Drag the screenshot down and drop it into a website’s attachment area, an app that accepts files, or File Explorer. Press **Esc** during the drag to cancel.

To try this offline, open [drag-and-drop-test-拖放自测.html](drag-and-drop-test-拖放自测.html) in your browser from the installation folder or the extracted ZIP. Drop a screenshot onto the page to see its name, dimensions, and preview. The page keeps the image on your computer.

ClipCord uses the Windows `CF_HDROP` format to offer the original file as a copy. If a destination only accepts pasted images, click the screenshot and press **Ctrl + V** in the destination. For a file picker, right-click the screenshot, choose **Copy file path**, and paste the path into the **File name** field.

## Shortcuts and controls

| Action | Result |
| --- | --- |
| **Ctrl + Alt + T** | Show or hide the line. Clicking the tray icon only shows it. |
| **Ctrl + Alt + S** | Capture and annotate a screenshot with arrows, rectangles, text, or pixelation. |
| **Ctrl + Alt + N** | Hang the text currently on the clipboard as a note. |
| Hover over a screenshot | Preview a larger image. |
| Click or double-click | Click to copy the image. Double-click to open the original file. |
| Right-click → **Pin on screen** | Keep a separate window on top. Scroll to zoom or hold **Ctrl** and scroll to adjust opacity. |
| Right-click an external image → **Take down** | Remove it from the line and keep the file. To clear the entire line without deleting files, choose **Take everything down** from the tray menu. |
| Click the Recycle Bin on the right | Review the count and confirm to recycle the pictures on the line. Notes and files off the line stay where they are. |

## Files and privacy

- **Clipboard capture.** When enabled, ClipCord can also save images copied from other apps. Screenshots go to `%LOCALAPPDATA%\ClipCord\Screenshots` and notes to `%LOCALAPPDATA%\ClipCord\Notes`. Settings and file paths live in `%APPDATA%\ClipCord`. The portable version uses the same locations.
- **Uploads.** The receiving app handles the file. Some chat apps send it immediately. Wait for an upload to finish before moving, renaming, or recycling the file.
- **Removing files.** **Take down** keeps the file. **Discard** sends a ClipCord-managed copy to the Windows Recycle Bin. Batch recycling can include original files from the Windows Screenshots folder. When the line fills up, the oldest cards come off automatically and their files stay on disk.
- **Memory.** ClipCord releases unused image resources when idle after you close a preview or remove a card. A pinned image remains available until you close its window.

See the [user guide](docs/usage.md) ([简体中文](docs/usage.zh-CN.md)) for more details.

## Build from source

On 64-bit Windows, open PowerShell in the repository root. The build uses the .NET Framework 4.8 compiler and targets x86 by default.

```powershell
.\build.ps1
.\test.ps1
```

The executable is `build\ClipCord.exe`. For an x64 build, run `.\build.ps1 -Platform x64`. The tests create temporary images and briefly display preview windows to check image cleanup, file dragging, card placement, visibility, and previews.

To build the installer, add [NSIS 3.13](https://sourceforge.net/projects/nsis/files/NSIS%203/3.13/) to your `PATH` or pass the full path to `makensis.exe` with `-MakeNSIS`.

```powershell
.\build-installer.ps1
.\test-installer.ps1
```

Installer tests use a temporary directory, test shortcuts, and isolated registry keys. The generated `ClipCord-Setup-QA.exe` is for testing only.

Run `.\pack-release.ps1` to build and test the app, then write the installer, portable ZIP, source ZIP, and SHA-256 manifest to `dist\v1.0.1`. Publishing is a separate step.

## Credits and license

ClipCord is an independent adaptation of [Pegline v1.7.0](https://github.com/2829632740/Pegline/tree/v1.7.0) (`c26706b`), the Windows port of [Tendedero](https://github.com/alejandrobujan/tendedero). Thanks to Alejandro Buján and liuqitao for the original projects. ClipCord is available under the [MIT License](LICENSE).

Pegline uses its own name and icon and is not endorsed by the author of Tendedero. ClipCord also has its own name and [icon](src/AppIcon.cs) and is independent of both upstream projects.
