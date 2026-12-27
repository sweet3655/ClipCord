<div align="center">
  <img src="docs/icon.png" width="84" height="84" alt="CordShelf 图标">
  <h1>CordShelf 图绳</h1>
  <p>把截图、文件和文件夹挂在屏幕上沿。横拖排位，向下拖出，单击文件卡片复制路径。</p>
  <p>Windows 10 / 11 · .NET Framework 4.8 · MIT</p>
  <p><a href="README.md">English</a> · <strong>简体中文</strong></p>
</div>

![三张示例图片挂在屏幕上沿，绳子右端是批量回收按钮](docs/preview.png)

写反馈、发工单时，可以先截好几张图，再按需要把它们拖进附件区。切换窗口、点到别处、清空卡片，绳子都会保持展开。默认按 **Ctrl + Alt + T** 收起或调出。

## 下载 v1.0.1

> 这是历史发布版。三个附件已更名为 CordShelf，内部程序仍叫 ClipCord。挂文件、文件夹和最新内存优化在主分支，尚未发布。可按下方步骤从源码构建。

**v1.0.1 修复**　回收确认框现在会置顶显示，默认仍选「否」，直接按回车会保留截图。

从 [v1.0.1 发布页](https://github.com/sweet3655/CordShelf/releases/tag/v1.0.1) 或下表选择一个版本。两个版本使用同一份主程序，仅运行一个实例，共用当前用户的截图、便签和设置。

| 文件 | 适合 | 使用方法 |
| --- | --- | --- |
| [CordShelf-v1.0.1-Setup.exe](https://github.com/sweet3655/CordShelf/releases/download/v1.0.1/CordShelf-v1.0.1-Setup.exe) | 长期使用 | 自动匹配系统显示语言（支持英文、西班牙语、简体中文，默认英文），安装到当前用户目录，带开始菜单入口，桌面快捷方式和开机启动可选 |
| [CordShelf-v1.0.1-Portable.zip](https://github.com/sweet3655/CordShelf/releases/download/v1.0.1/CordShelf-v1.0.1-Portable.zip) | 先试一下 | 解压到固定目录，双击 `ClipCord.exe` |

安装或更新前，请先右键托盘图标，选择「退出 ClipCord」。当前发布包未进行数字签名，可用同一版本附带的 [SHA256SUMS.txt](https://github.com/sweet3655/CordShelf/releases/download/v1.0.1/SHA256SUMS.txt) 核对下载文件。安装版可从 Windows 设置中卸载，截图和设置会保留。

## 第一次拖图

1. 启动图绳，选择是否接管剪贴板图片。开启后，按 **Win + Shift + S** 截图，图片就会挂在绳上。关闭后仍会接收系统截图文件夹中的新增图片。
2. 横向拖动调整位置。把图片向下拖出绳子，放到网页的附件区、支持文件拖放的应用或资源管理器里。拖动时按 **Esc** 可取消。
3. 想先试试效果，可以在浏览器中打开随包附带的 [drag-and-drop-test-拖放自测.html](drag-and-drop-test-拖放自测.html)。页面在本地显示收到的文件名、尺寸和预览，不会上传图片。

图绳以 Windows 文件拖放格式 `CF_HDROP` 交出原文件，使用复制方式。目标网站或应用必须接受文件拖放。如果只接受粘贴，单击卡片后按 **Ctrl + V**。如果只有「选择文件」，右键卡片复制文件路径，在文件名框粘贴。

## 挂文件和文件夹

从资源管理器把文件和文件夹拖到绳子上，等绳子附近亮起后松手。也可以点右侧的 **＋** 或右键托盘图标，选择「挂文件」「挂文件夹」或「挂上已复制的文件和文件夹」。支持一次拖入多个项目。

| 操作 | 结果 |
| --- | --- |
| 单击卡片或「路径」 | 复制完整路径，方便粘贴到文件选择框或终端 |
| 双击卡片 | 文件会在资源管理器中定位，文件夹会直接打开 |
| 右键 → 复制文件或复制文件夹 | 可在资源管理器中粘贴副本 |
| 横拖或向下拖出 | 横拖排位，向下拖到支持相应类型的应用。接收方需要支持文件夹拖放才能接收文件夹 |
| 点击 × 或选择「取下」 | 移除卡片，保留原件 |

手动挂上的项目只保存路径，包括手动添加的图片。一键回收截图会跳过这些卡片。原件被移动、改名或删除后，失效卡片会自动取下。

首次运行时，CordShelf 会从旧版 ClipCord 导入已有设置和卡片记录，保留原文件路径，不覆盖新版已有配置。请先退出旧版，以免快捷键冲突。

## 快捷操作

| 操作 | 功能 |
| --- | --- |
| Ctrl + Alt + T | 显示或收起绳子。点击托盘图标只会展开 |
| Ctrl + Alt + S | 截图并标注，支持箭头、矩形、文字和马赛克 |
| Ctrl + Alt + N | 把剪贴板中的文字挂成便签 |
| 在截图上悬停 / 单击 / 双击 | 放大预览 / 复制 / 打开原图 |
| 右键 → 置顶贴图 | 独立显示。滚轮缩放，Ctrl + 滚轮调透明度 |
| 外部图片右键 → 取下 | 从绳子上移除，保留文件。托盘菜单的「全部取下」可保留所有文件 |
| 右侧垃圾桶 | 确认后回收绳上截图。便签、手动添加的文件和文件夹会保留 |

## 文件和隐私

- 接管功能开启后，其他应用复制的纯图片也可能被保存到 `%LOCALAPPDATA%\CordShelf\Screenshots`。便签在同级 `Notes` 文件夹，设置和卡片路径在 `%APPDATA%\CordShelf`。便携版同样使用这些位置。
- 图绳本身没有上传服务。文件由接收它的应用处理，有些聊天应用会直接发送。请等上传完成后再回收、移动或改名。
- **取下会保留文件，回收会将对应文件送至系统回收站。** 图绳接管的副本可通过「丢弃」直接回收。批量回收可能包含系统截图文件夹中的原图，确认框会显示数量。超过绳子容量的卡片只会取下。
- 鼠标移开时立即释放预览图像。取下卡片后，程序会在空闲时回收缩略图。置顶贴图按窗口大小加载，取下卡片后仍可查看。

更多用法见 [使用说明](docs/usage.zh-CN.md)（[English](docs/usage.md)）。

## 从源码构建

在 64 位 Windows 上，使用允许执行项目脚本的 PowerShell 进入仓库根目录。主程序使用系统中的 .NET Framework 4.8 编译器，默认生成 x86 版本。

```powershell
.\build.ps1
.\test.ps1
```

输出为 `build\CordShelf.exe`。`.\build.ps1 -Platform x64` 可单独构建 x64 版本。测试会创建临时样图并短暂显示预览窗口，检查图片释放、拖放、排序、显隐和预览。

构建安装版还需要 [NSIS 3.13](https://sourceforge.net/projects/nsis/files/NSIS%203/3.13/)。若 `makensis.exe` 已在 PATH 中，可直接运行下列脚本。也可传入 `-MakeNSIS` 指定完整路径。

```powershell
.\build-installer.ps1
.\test-installer.ps1
```

安装测试使用独立临时目录、测试快捷方式和专用注册表子项，不会注册正式安装版。`CordShelf-Setup-QA.exe` 仅用于测试。

运行 `.\pack-release.ps1` 会先编译并运行测试，再将安装程序、便携压缩包、源码压缩包和 SHA-256 清单输出到 `dist\v1.0.1`。脚本只生成本地文件。

## 来源与许可

CordShelf 基于 [Pegline v1.7.0](https://github.com/2829632740/Pegline/tree/v1.7.0)（`c26706b`）独立修改。Pegline 是 [Tendedero](https://github.com/alejandrobujan/tendedero) 的 Windows 移植版。感谢 Alejandro Buján 和 liuqitao。CordShelf 沿用 [MIT 许可](LICENSE)，与上游项目独立发布。

Pegline 使用独立的名称和图标，未获 Tendedero 作者背书。CordShelf 也使用独立的名称和[图标](src/AppIcon.cs)，与两个上游项目均无隶属关系。
