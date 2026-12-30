# CordShelf v2.0.0 — Files, folders and a movable knot / 文件、文件夹与可移动绳结

[English](#english) · [简体中文](#简体中文) · [v1.0.1](https://github.com/sweet3655/CordShelf/releases/tag/v1.0.1)

## English

You can now keep a screenshot, a PDF and its project folder together at the top of your desktop. Drag each card down to attach it, or click a file or folder to copy its path.

### New since v1.0.1

- **Files and folders.** Drag existing items to the green knot and wait for **Release to hang**. You can also use **Add** or copy a mixed selection in Explorer and choose **Add copied files and folders**. Double-click a file to locate it in Explorer or a folder to open it.
- **A movable drop zone.** The knot replaces the fixed recycle button. Hover for tools, drag the knot to move it, or right-click **Adjust drop zone** and drag either end to resize. Click **Done** to save. You can still move desktop icons outside the zone.
- **Selective recycling.** Ctrl-click screenshots, then click **×** on a selected card or **Recycle** with the count. Confirm once. Choose **Deselect** to start over. Without a selection, **Recycle** applies to all available screenshots on the line.
- **Offline recovery.** Reconnect the drive, show the line and leave a free slot. CordShelf retries unavailable paths. **Take everything down** also clears pending records.

**Files stay at their original paths.** Manually added images are file cards. Their × only removes the card. Folder cards have no delete button. Batch recycling skips manual files, folders and notes, but can include original screenshots saved by Windows. Check the count and wait for uploads to finish.

### Fixes and safeguards

- **Canceling markup now keeps the original.** v1.0.1 tried to remove its own copy on cancellation. v2.0.0 shows you where the original was saved. Check that folder if the capture contains sensitive information.
- More reliable screenshot pairing and retries for partially written images. If the source changes before markup and cannot be verified, automatic capture pauses for 12 seconds. Other screenshots in that interval may be skipped. Press **Ctrl + Alt + S** to retry immediately.
- Fixed gaps at mosaic edges, undo with unfinished text, and clicks landing on invisible or overlapping cards. Hiding the line cancels a pending long press. Batch recycling plays one sound.
- Improved pinned image transparency and zoom, preview cleanup and recovery after interrupted settings writes. Setup reports startup rollback failures and keeps recovery files when a restore conflicts.

### Install or upgrade

Save your edits and quit ClipCord from the tray. The v1.0.1 downloads may already be labeled CordShelf. The executable changes from `ClipCord.exe` to `CordShelf.exe` in v2.0.0. Setup offers to remove a detected ClipCord installation after success. Uncheck this to keep it. CordShelf imports missing settings and card records. Old screenshots and notes stay in their original folders, so keep those folders.

Choose the installer or extract the portable ZIP and run `CordShelf.exe`. On fresh installs, launch at sign-in is now checked by default. Both editions share your Windows profile. The included **USAGE.txt** covers setup and everyday use.

## 简体中文

现在可以把截图、PDF 和项目文件夹一起挂在屏幕上沿。向下拖出即可交给支持拖放的应用，单击文件或文件夹卡片可以复制完整路径。

### 相比 v1.0.1 新增

- **挂文件和文件夹**　从资源管理器拖到绿色绳结，看到「松手挂上」后松开。也可以点「添加」，或先复制一组文件和文件夹，再选「挂上已复制的文件和文件夹」。双击文件可在资源管理器中定位，双击文件夹直接打开目录。
- **可移动挂载区**　原来固定在右侧的回收按钮收进了绳结。悬停展开工具栏，左键拖动绳结移位，右键选「调整挂载区」，拖两端调宽度，点「完成」保存。挂载区外仍可正常摆放桌面图标。
- **多选回收截图**　按住 Ctrl 逐张单击截图，点已选卡片上的 × 或「回收所选」，一次确认即可。点「取消选择」可重选。没有选中截图时，「回收截图」会处理绳上的全部可回收截图。
- **离线恢复**　磁盘重新连接后，展开绳子并留出空位，程序会尝试恢复卡片。「全部取下」也会清除待恢复记录。

**原文件保留在原路径。** 手动添加的图片属于文件卡片，点 × 只取下。文件夹没有删除按钮。批量回收会跳过手动挂上的文件、文件夹和便签，但可能包括 Windows 保存的截图原件。请等上传完成并核对数量后再确认。

### 修复与保护

- **取消标注后会保留原图。** v1.0.1 会尝试删除程序自己保存的那份副本，v2.0.0 会保留它并提示保存位置。若截图含敏感信息，请检查该目录。
- 改进截图去重，文件未写完时会重试。标注前若来源发生变化且无法核实，会暂停自动挂图 12 秒。期间其他截图也可能被跳过，可立即按 **Ctrl + Alt + S** 重新标注。
- 修复马赛克边缘漏像素、撤销文字误删上一条标注、透明或重叠卡片误接点击等问题。收起绳子时取消待触发的长按，批量回收只播放一次音效。
- 改进置顶贴图透明度与缩放、预览内存释放及设置写入失败后的恢复。安装器会提示自启动项恢复失败，遇到文件恢复冲突时会保留备份。

### 安装与升级

保存标注并从托盘退出 ClipCord。v1.0.1 下载附件可能已经改名为 CordShelf，v2.0.0 才将主程序从 `ClipCord.exe` 改为 `CordShelf.exe`。检测到旧安装版时，安装向导默认在成功安装后卸载旧程序，可取消勾选。新版导入缺少的设置和卡片记录，旧截图和便签仍在原路径，请保留旧数据目录。

选择安装版，或解压便携包后运行 `CordShelf.exe`。全新安装默认勾选开机启动，可取消。两版共用当前 Windows 账户的数据。详细用法见随包的 **USAGE.zh-CN.txt**。

## Downloads / 下载

Windows 10 / 11 · .NET Framework 4.8 · MIT

| Asset / 附件 | Use / 用途 |
| --- | --- |
| `CordShelf-v2.0.0-Setup.exe` | Installer for the current user / 当前用户安装版 |
| `CordShelf-v2.0.0-Portable.zip` | Extract and run / 解压运行的便携版 |
| `CordShelf-v2.0.0-Source.zip` | Source, tests and bilingual guides / 源码、测试和中英文说明 |
| `SHA256SUMS.txt` | SHA-256 checksums for the three files / 以上三个文件的校验清单 |

The app and installer are unsigned. Verify downloads against the matching release manifest.

主程序和安装包未签名，请用同一版本的校验清单核对下载文件。
