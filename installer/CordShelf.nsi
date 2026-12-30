; CordShelf – per-user installer. Build with ../build-installer.ps1 (NSIS 3.13).
Unicode true
RequestExecutionLevel user
ManifestSupportedOS Win10
ManifestDPIAware true
SetCompressor /SOLID lzma
SetCompressorDictSize 8
CRCCheck on
ShowInstDetails nevershow
ShowUninstDetails nevershow

!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "nsDialogs.nsh"
!include "WinVer.nsh"
!include "FileFunc.nsh"
!include "Win\COM.nsh"
!include "WordFunc.nsh"

!define NAME "CordShelf"
!ifndef VERSION
!error "Pass /DVERSION from build-installer.ps1"
!endif
!define EXE "CordShelf.exe"
!define UNEXE "Uninstall.exe"
!define BIN "..\build"
!define EXEICON "..\build\CordShelf.ico"
!define MUI_ICON "${EXEICON}"
!define MUI_UNICON "${EXEICON}"
!define MUI_ABORTWARNING

; The test build redirects every write (including links / registry) and
; never uses the live application's mutex. Never ship the test binary.
!ifdef QA_DIR
  !define APPROVED "Software\CordShelf-SetupTests\${QA_ID}\Approved"
  !define OLD_ZH_DESK "${QA_DIR}\ClipCord 图绳 Desktop.lnk"
  !define OLD_ZH_MENU "${QA_DIR}\ClipCord 图绳 Menu.lnk"
  !define OLD "${QA_DIR}\ClipCord App"
  !define OLD_MENU "${QA_DIR}\ClipCord Menu.lnk"
  !define OLD_DESK "${QA_DIR}\ClipCord Desktop.lnk"
  !define OLD_KEY "Software\CordShelf-SetupTests\${QA_ID}\Legacy"
  !define OLD_LOCK "Local\ClipCord.QA.${QA_ID}"
  !define BASE "${QA_DIR}\CordShelf App"
  !define MENU "${QA_DIR}\Start Menu.lnk"
  !define DESK "${QA_DIR}\Desktop.lnk"
  !define KEY "Software\CordShelf-SetupTests\${QA_ID}\Uninstall"
  !define LOGIN "Software\CordShelf-SetupTests\${QA_ID}\Run"
  !define LOCK "Local\CordShelf.QA.${QA_ID}"
  OutFile "..\build\CordShelf-Setup-QA.exe"
!else
  !define APPROVED "Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run"
  !define OLD_ZH_DESK "$DESKTOP\ClipCord 图绳.lnk"
  !define OLD_ZH_MENU "$SMPROGRAMS\ClipCord 图绳.lnk"
  !define OLD "$LOCALAPPDATA\Programs\ClipCord"
  !define OLD_MENU "$SMPROGRAMS\ClipCord.lnk"
  !define OLD_DESK "$DESKTOP\ClipCord.lnk"
  !define OLD_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\ClipCord"
  !define OLD_LOCK "Local\ClipCord.SingleInstance"
  !define BASE "$LOCALAPPDATA\Programs\CordShelf"
  !define MENU "$SMPROGRAMS\${NAME}.lnk"
  !define DESK "$DESKTOP\${NAME}.lnk"
  !define KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\CordShelf"
  !define LOGIN "Software\Microsoft\Windows\CurrentVersion\Run"
  !define LOCK "Local\CordShelf.SingleInstance"
  OutFile "..\build\CordShelf-v${VERSION}-Setup.exe"
!endif

Name "${NAME}"
InstallDir "${BASE}"
BrandingText "CordShelf  v${VERSION}"
VIProductVersion "${VERSION}.0"
VIAddVersionKey /LANG=1033 "ProductName" "${NAME}"
VIAddVersionKey /LANG=1033 "CompanyName" "CordShelf"
VIAddVersionKey /LANG=1033 "FileDescription" "${NAME} Installer"
VIAddVersionKey /LANG=1033 "FileVersion" "${VERSION}"
VIAddVersionKey /LANG=1033 "ProductVersion" "v${VERSION}"
VIAddVersionKey /LANG=1033 "LegalCopyright" "CordShelf · MIT · See LICENSE"

Var AppMutex
Var OldMutex
Var Staged
Var RestoreFailed
Var StartupDisabled
Var LegacyStartup
Var Upgrade
Var RemoveOld
Var RemoveBox
Var OldLogin
Var Early
Var Retire
Var Switched
!define OLD_APP "${OLD}\ClipCord.exe"
Var DesktopState
Var LoginState
Var LoginBefore
Var LoginKnown
Var DesktopBox
Var LoginBox
Var IconHandle
Var LinkPath
Var LinkTarget

Page custom Options OptionsLeave
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_TITLE "$(STR_FINISH_TITLE)"
!define MUI_FINISHPAGE_TEXT "$(STR_FINISH_TEXT)"
!define MUI_FINISHPAGE_RUN "$INSTDIR\${EXE}"
!define MUI_FINISHPAGE_RUN_TEXT "$(STR_FINISH_RUN)"
!define MUI_FINISHPAGE_NOREBOOTSUPPORT
!insertmacro MUI_PAGE_FINISH
!define MUI_UNCONFIRMPAGE_TEXT_TOP "$(STR_UNINSTALL_CONFIRM)"
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"
!insertmacro MUI_LANGUAGE "Spanish"
!insertmacro MUI_LANGUAGE "SimpChinese"

LangString STR_CAPTION ${LANG_ENGLISH} "Install ${NAME} v${VERSION}"
LangString STR_CAPTION ${LANG_SPANISH} "Instalar ${NAME} v${VERSION}"
LangString STR_CAPTION ${LANG_SIMPCHINESE} "安装 ${NAME} 图绳 v${VERSION}"

LangString STR_UNCAPTION ${LANG_ENGLISH} "Uninstall ${NAME}"
LangString STR_UNCAPTION ${LANG_SPANISH} "Desinstalar ${NAME}"
LangString STR_UNCAPTION ${LANG_SIMPCHINESE} "卸载 ${NAME} 图绳"

Caption "$(STR_CAPTION)"
UninstallCaption "$(STR_UNCAPTION)"

LangString STR_FINISH_TITLE ${LANG_ENGLISH} "CordShelf is installed"
LangString STR_FINISH_TITLE ${LANG_SPANISH} "CordShelf está instalado"
LangString STR_FINISH_TITLE ${LANG_SIMPCHINESE} "图绳已安装"

LangString STR_FINISH_TEXT ${LANG_ENGLISH} "Open CordShelf from the Start menu to show its icon in the notification area.$\r$\n$\r$\nPress Win + Shift + S to take a screenshot, then drag it down into a webpage or app that accepts files.$\r$\n$\r$\nPress Ctrl + Alt + T to show or hide the line."
LangString STR_FINISH_TEXT ${LANG_SPANISH} "Abre CordShelf desde el menú Inicio para ver su icono en el área de notificación.$\r$\n$\r$\nPulsa Win + Mayús + S para hacer una captura y arrástrala hacia abajo a una web o aplicación que acepte archivos.$\r$\n$\r$\nPulsa Ctrl + Alt + T para mostrar u ocultar la cuerda."
LangString STR_FINISH_TEXT ${LANG_SIMPCHINESE} "从开始菜单打开 CordShelf，托盘里就会出现图绳图标。$\r$\n$\r$\n按 Win + Shift + S 截图，向下拖动照片可交给支持文件拖放的网页或应用。$\r$\n$\r$\n默认按 Ctrl + Alt + T 显示或收起绳子。"

LangString STR_FINISH_RUN ${LANG_ENGLISH} "Launch CordShelf now"
LangString STR_FINISH_RUN ${LANG_SPANISH} "Abrir CordShelf ahora"
LangString STR_FINISH_RUN ${LANG_SIMPCHINESE} "立即启动图绳"

LangString STR_UNINSTALL_CONFIRM ${LANG_ENGLISH} "This removes the installed app, its shortcuts, and its startup entry. Your screenshots, notes, settings, and any portable copy elsewhere are kept."
LangString STR_UNINSTALL_CONFIRM ${LANG_SPANISH} "Se quitará la aplicación instalada, sus accesos directos y su entrada de inicio. Tus capturas, notas, ajustes y cualquier copia portátil se conservan."
LangString STR_UNINSTALL_CONFIRM ${LANG_SIMPCHINESE} "将移除安装版、对应的快捷方式和开机启动项。你的截图、便签、设置和其他位置的便携版都会保留。"

LangString STR_LOCK_RUNNING ${LANG_ENGLISH} "Save your work and quit CordShelf or ClipCord from the tray, then click Retry."
LangString STR_LOCK_RUNNING ${LANG_SPANISH} "Guarda tu trabajo, sal de CordShelf o ClipCord desde la bandeja y pulsa Reintentar."
LangString STR_LOCK_RUNNING ${LANG_SIMPCHINESE} "请保存标注，从托盘退出 CordShelf 或旧版 ClipCord，然后点「重试」。"
LangString STR_OPEN_OLD ${LANG_ENGLISH} "Open ClipCord folder"
LangString STR_OPEN_OLD ${LANG_SPANISH} "Abrir carpeta de ClipCord"
LangString STR_OPEN_OLD ${LANG_SIMPCHINESE} "打开旧版文件夹"
LangString STR_UPGRADE ${LANG_ENGLISH} "Uninstall ClipCord after installation (keep personal data)"
LangString STR_UPGRADE ${LANG_SPANISH} "Desinstalar ClipCord después de instalar (conservar datos)"
LangString STR_UPGRADE ${LANG_SIMPCHINESE} "安装成功后卸载旧版 ClipCord（保留个人数据）"
LangString STR_BOTH ${LANG_ENGLISH} "Only one version can run at a time. ClipCord starts at sign-in. Turn off CordShelf startup and continue?"
LangString STR_BOTH ${LANG_SPANISH} "Solo puede ejecutarse una versión a la vez. ClipCord se inicia al entrar. ¿Desactivar el inicio de CordShelf y continuar?"
LangString STR_BOTH ${LANG_SIMPCHINESE} "两个版本不能同时运行。旧版已设置开机启动。是否取消新版开机启动并继续安装？"
LangString STR_PARTIAL ${LANG_ENGLISH} "CordShelf was installed but ClipCord cleanup is incomplete. Check startup and shortcuts, then retry setup."
LangString STR_PARTIAL ${LANG_SPANISH} "CordShelf se instaló pero quedan elementos de ClipCord. Revisa el inicio y los accesos y repite la instalación."
LangString STR_PARTIAL ${LANG_SIMPCHINESE} "CordShelf 已安装，旧版未完全清理。请检查自启项和快捷方式后重新运行安装包。"
LangString STR_LOGIN_RECOVERY ${LANG_ENGLISH} "Setup could not restore the previous startup settings. Check the CordShelf and ClipCord startup entries before retrying."
LangString STR_LOGIN_RECOVERY ${LANG_SPANISH} "No se pudo restaurar la configuración de inicio anterior. Revisa las entradas de inicio de CordShelf y ClipCord antes de volver a intentarlo."
LangString STR_LOGIN_RECOVERY ${LANG_SIMPCHINESE} "安装程序未能恢复原有的开机启动设置。请检查 CordShelf 和 ClipCord 的自启动项后重试。"
LangString STR_RECOVERY ${LANG_ENGLISH} "ClipCord could not be fully restored. Check the startup entries and keep the recovery folder until your files are verified.$\r$\n$Staged"
LangString STR_RECOVERY ${LANG_SPANISH} "No se pudo restaurar ClipCord por completo. Revisa el inicio y conserva la carpeta de recuperación hasta verificar los archivos.$\r$\n$Staged"
LangString STR_RECOVERY ${LANG_SIMPCHINESE} "旧版未完全恢复，请检查自启动项。核对原文件前请保留下列恢复目录。$\r$\n$Staged"

LangString STR_REQ_WIN ${LANG_ENGLISH} "CordShelf requires Windows 10 or later and .NET Framework 4.8. Please update your system and try again."
LangString STR_REQ_WIN ${LANG_SPANISH} "CordShelf requiere Windows 10 o posterior y .NET Framework 4.8. Actualiza tu sistema e inténtalo de nuevo."
LangString STR_REQ_WIN ${LANG_SIMPCHINESE} "图绳需要 Windows 10 或更新版本以及 .NET Framework 4.8。请更新系统后重试。"

LangString STR_NEWER_VER ${LANG_ENGLISH} "A newer version of CordShelf is already installed. Please use a newer installer."
LangString STR_NEWER_VER ${LANG_SPANISH} "Ya hay instalada una versión más reciente de CordShelf. Usa un instalador más nuevo."
LangString STR_NEWER_VER ${LANG_SIMPCHINESE} "已安装更新版本的图绳。请使用更新的安装包。"

LangString STR_OPT_TITLE ${LANG_ENGLISH} "Install CordShelf v${VERSION}"
LangString STR_OPT_TITLE ${LANG_SPANISH} "Instalar CordShelf v${VERSION}"
LangString STR_OPT_TITLE ${LANG_SIMPCHINESE} "安装 CordShelf 图绳 v${VERSION}"

LangString STR_OPT_SUBTITLE ${LANG_ENGLISH} "Installs for your Windows account only and adds a Start menu entry."
LangString STR_OPT_SUBTITLE ${LANG_SPANISH} "Se instala solo para tu cuenta de Windows y añade un acceso en el menú Inicio."
LangString STR_OPT_SUBTITLE ${LANG_SIMPCHINESE} "仅为当前用户安装，并在开始菜单中添加 CordShelf。"

LangString STR_OPT_DESC1 ${LANG_ENGLISH} "Keep screenshots on a top-edge line; drag down to attach."
LangString STR_OPT_DESC1 ${LANG_SPANISH} "Cuelga tus capturas arriba y arrástralas para adjuntar."
LangString STR_OPT_DESC1 ${LANG_SIMPCHINESE} "截图后挂在屏幕上沿，随手拖到网页或应用。"

LangString STR_OPT_DESC2 ${LANG_ENGLISH} "Both editions share your screenshots, notes, and settings."
LangString STR_OPT_DESC2 ${LANG_SPANISH} "Ambas ediciones comparten capturas, notas y ajustes."
LangString STR_OPT_DESC2 ${LANG_SIMPCHINESE} "安装版与便携版共用本机的截图、便签和设置。"

LangString STR_OPT_LOC ${LANG_ENGLISH} "Install location"
LangString STR_OPT_LOC ${LANG_SPANISH} "Ubicación de instalación"
LangString STR_OPT_LOC ${LANG_SIMPCHINESE} "安装位置"

LangString STR_OPT_DESK ${LANG_ENGLISH} "Create a desktop shortcut"
LangString STR_OPT_DESK ${LANG_SPANISH} "Crear acceso directo en el Escritorio"
LangString STR_OPT_DESK ${LANG_SIMPCHINESE} "在桌面创建快捷方式"

LangString STR_OPT_LOGIN ${LANG_ENGLISH} "Launch CordShelf when signing in to Windows"
LangString STR_OPT_LOGIN ${LANG_SPANISH} "Abrir CordShelf al iniciar sesión en Windows"
LangString STR_OPT_LOGIN ${LANG_SIMPCHINESE} "登录 Windows 时启动安装版图绳"

LangString STR_OPT_LOGIN_KEPT ${LANG_ENGLISH} "Another startup entry with the same name already exists and will be kept"
LangString STR_OPT_LOGIN_KEPT ${LANG_SPANISH} "Ya existe otra entrada de inicio con el mismo nombre y se conservará"
LangString STR_OPT_LOGIN_KEPT ${LANG_SIMPCHINESE} "已存在其他同名启动项，将保留原设置"

LangString STR_OPT_NOTE ${LANG_ENGLISH} "If CordShelf is running, quit it from the tray icon first. Uninstalling keeps your screenshots and settings."
LangString STR_OPT_NOTE ${LANG_SPANISH} "Si CordShelf está abierto, sal desde el icono de la bandeja primero. Desinstalar conserva tus capturas y ajustes."
LangString STR_OPT_NOTE ${LANG_SIMPCHINESE} "如果图绳正在运行，请先从托盘退出。卸载会保留你的截图和设置。"

LangString STR_LINK_DESC ${LANG_ENGLISH} "Open CordShelf"
LangString STR_LINK_DESC ${LANG_SPANISH} "Abrir CordShelf"
LangString STR_LINK_DESC ${LANG_SIMPCHINESE} "打开 CordShelf"

LangString STR_LINK_ERR ${LANG_ENGLISH} "Could not create the shortcut. You can open CordShelf from the install folder.$\r$\n$LinkPath"
LangString STR_LINK_ERR ${LANG_SPANISH} "No se pudo crear el acceso directo. Puedes abrir CordShelf desde la carpeta de instalación.$\r$\n$LinkPath"
LangString STR_LINK_ERR ${LANG_SIMPCHINESE} "未能创建快捷方式。可从安装目录打开图绳。$\r$\n$LinkPath"

LangString STR_LINK_EXISTS ${LANG_ENGLISH} "A shortcut with the same name already exists and was kept. The installed app is in $INSTDIR."
LangString STR_LINK_EXISTS ${LANG_SPANISH} "Ya existe un acceso directo con el mismo nombre y se conservó. La app instalada está en $INSTDIR."
LangString STR_LINK_EXISTS ${LANG_SIMPCHINESE} "已有同名快捷方式，已为你保留。安装版位于 $INSTDIR。"

LangString STR_FILE_COLLISION ${LANG_ENGLISH} "A file with the same name already exists in the target folder. Installation stopped to avoid overwriting. Check $INSTDIR."
LangString STR_FILE_COLLISION ${LANG_SPANISH} "Ya existe un archivo con el mismo nombre en la carpeta de destino. Se detuvo la instalación para no sobrescribirlo. Revisa $INSTDIR."
LangString STR_FILE_COLLISION ${LANG_SIMPCHINESE} "目标中已有同名文件，已停止安装以免覆盖。请先检查 $INSTDIR。"

LangString STR_INSTALL_FAIL ${LANG_ENGLISH} "Could not complete installation. Make sure the install location is writable and try again."
LangString STR_INSTALL_FAIL ${LANG_SPANISH} "No se pudo completar la instalación. Asegúrate de tener permisos de escritura e inténtalo de nuevo."
LangString STR_INSTALL_FAIL ${LANG_SIMPCHINESE} "未能完成安装。请确认安装位置可写，然后重试。"

LangString STR_UNINSTALL_VERIFY ${LANG_ENGLISH} "Could not verify CordShelf's install location. No files were removed."
LangString STR_UNINSTALL_VERIFY ${LANG_SPANISH} "No se pudo verificar la ubicación de instalación de CordShelf. No se eliminó ningún archivo."
LangString STR_UNINSTALL_VERIFY ${LANG_SIMPCHINESE} "未能核对图绳的安装位置。没有移除任何文件。"

LangString STR_UNINSTALL_INUSE ${LANG_ENGLISH} "CordShelf files are still in use. Quit CordShelf and try again."
LangString STR_UNINSTALL_INUSE ${LANG_SPANISH} "Los archivos de CordShelf siguen en uso. Sal de CordShelf e inténtalo de nuevo."
LangString STR_UNINSTALL_INUSE ${LANG_SIMPCHINESE} "图绳文件仍被占用。请先退出图绳，然后重试。"

; Match the Windows display language to Simplified Chinese or Spanish, defaulting to English.
!macro SelectSystemLanguage PREFIX
Function ${PREFIX}SelectLanguage
  System::Call 'kernel32::GetUserDefaultUILanguage() i.r0'
  IntOp $1 $0 & 0x3FF
  ${If} $1 = 4
    StrCpy $LANGUAGE ${LANG_SIMPCHINESE}
  ${ElseIf} $1 = 10
    StrCpy $LANGUAGE ${LANG_SPANISH}
  ${Else}
    StrCpy $LANGUAGE ${LANG_ENGLISH}
  ${EndIf}
FunctionEnd
!macroend
!insertmacro SelectSystemLanguage ""
!insertmacro SelectSystemLanguage "un."

; A real IShellLink lookup prevents uninstalling another shortcut that
; happens to have the same name. Never follow or execute a shortcut.
!macro LinkReader PREFIX
Function ${PREFIX}ReadLink
  StrCpy $LinkTarget ""
  IfFileExists "$LinkPath" 0 done
  !insertmacro ComHlpr_CreateInProcInstance ${CLSID_ShellLink} ${IID_IShellLink} r0 ""
  ${If} $0 P<> 0
    ${IUnknown::QueryInterface} $0 '("${IID_IPersistFile}",.r1)'
    ${If} $1 P<> 0
      ${IPersistFile::Load} $1 '("$LinkPath",0).r2'
      ${If} $2 = 0
        ${IShellLink::GetPath} $0 '(.r3,${NSIS_MAX_STRLEN},0,4).r2'
        ${If} $2 = 0
          StrCpy $LinkTarget "$3"
        ${EndIf}
      ${EndIf}
      ${IUnknown::Release} $1 ""
    ${EndIf}
    ${IUnknown::Release} $0 ""
  ${EndIf}
  done:
FunctionEnd
!macroend
!insertmacro LinkReader ""
!insertmacro LinkReader "un."

; Acquire the exact mutex used by the app only while changing its files.
; Retry is explicit. No process termination, auto reboot or forced shutdown.
!macro LockApp LOCKNAME HANDLE
  retry${HANDLE}:
  System::Call 'kernel32::CreateMutexW(p 0,i 0,w "${LOCKNAME}") p.r0 ?e'
  Pop $1
  ${If} $0 P= 0
  ${OrIf} $1 = 183
    ${If} $0 P<> 0
      System::Call 'kernel32::CloseHandle(p r0)'
    ${EndIf}
    MessageBox MB_RETRYCANCEL|MB_ICONINFORMATION "$(STR_LOCK_RUNNING)" /SD IDCANCEL IDRETRY retry${HANDLE}
    SetErrorLevel 32
    Quit
  ${EndIf}
  StrCpy $${HANDLE} $0
!macroend

LangString STR_DISABLED ${LANG_ENGLISH} "Startup is disabled in Task Manager. Keep that setting."
LangString STR_DISABLED ${LANG_SPANISH} "Inicio deshabilitado en el Administrador de tareas. Se conserva el ajuste."
LangString STR_DISABLED ${LANG_SIMPCHINESE} "任务管理器已禁用开机启动，保留此设置"
LangString STR_LEGACY_START ${LANG_ENGLISH} "ClipCord runs at sign-in. Only one version can start automatically."
LangString STR_LEGACY_START ${LANG_SPANISH} "ClipCord ya se inicia al entrar. Solo una versión puede iniciarse."
LangString STR_LEGACY_START ${LANG_SIMPCHINESE} "ClipCord 已设置开机启动，保留现有选择"

Function DetectLegacy
  StrCpy $Upgrade 0
  ReadRegStr $0 HKCU "${OLD_KEY}" "InstallLocation"
  ReadRegStr $1 HKCU "${OLD_KEY}" "UninstallString"
  ReadRegStr $2 HKCU "${OLD_KEY}" "DisplayName"
  StrCpy $Early 0
  ${If} $2 == "ClipCord 图绳"
    StrCpy $Early 1
    StrCpy $2 "ClipCord"
  ${EndIf}
  ${If} $0 == "${OLD}"
  ${AndIf} $1 == '"${OLD}\Uninstall.exe"'
  ${AndIf} $2 == "ClipCord"
    System::Call 'kernel32::GetFileAttributesW(w "${OLD}") i.r0'
    IntOp $0 $0 & 0x410
    ${If} $0 = 0x10
      StrCpy $Upgrade 1
    ${EndIf}
  ${EndIf}
FunctionEnd

Function .onInit
  Call SelectLanguage
  SetShellVarContext current
  StrCpy $INSTDIR "${BASE}"
  ReadRegDWORD $0 HKLM "SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full" "Release"
  ${IfNot} ${AtLeastWin10}
  ${OrIf} $0 < 528040
    MessageBox MB_OK|MB_ICONSTOP "$(STR_REQ_WIN)" /SD IDOK
    SetErrorLevel 3
    Quit
  ${EndIf}
  ReadRegStr $0 HKCU "${KEY}" "DisplayVersion"
  ${If} $0 != ""
    ${VersionCompare} "$0" "${VERSION}" $1
    ${If} $1 = 1
      MessageBox MB_OK|MB_ICONSTOP "$(STR_NEWER_VER)" /SD IDOK
      SetErrorLevel 4
      Quit
    ${EndIf}
  ${EndIf}
  StrCpy $DesktopState ${BST_UNCHECKED}
  StrCpy $LinkPath "${DESK}"
  Call ReadLink
  ${If} $LinkTarget == "$INSTDIR\${EXE}"
    StrCpy $DesktopState ${BST_CHECKED}
  ${EndIf}
  StrCpy $RemoveOld ${BST_CHECKED}
  StrCpy $StartupDisabled 0
  StrCpy $LegacyStartup 0
  ${GetParameters} $0
  ClearErrors
  ${GetOptions} "$0" "/KEEPCLIPCORD" $1
  ${IfNot} ${Errors}
    StrCpy $RemoveOld ${BST_UNCHECKED}
  ${EndIf}
  ClearErrors
  Call DetectLegacy
  ${If} $Upgrade = 0
    StrCpy $RemoveOld ${BST_UNCHECKED}
  ${EndIf}
  ReadRegStr $0 HKCU "${KEY}" "InstallLocation"
  StrCpy $LoginState ${BST_UNCHECKED}
  ${If} $0 == ""
  ${AndIf} $Upgrade = 0
    StrCpy $LoginState ${BST_CHECKED}
  ${EndIf}
  StrCpy $LoginKnown 1
  ReadRegStr $LoginBefore HKCU "${LOGIN}" "CordShelf"
  ${If} $LoginBefore != ""
    StrCpy $0 $LoginBefore
    StrCpy $1 $0 1
    StrCpy $2 $0 1 -1
    ${If} $1 == '"'
    ${AndIf} $2 == '"'
      StrCpy $0 $0 -1 1
    ${EndIf}
    ${GetFileName} "$0" $1
    ${If} $1 == "${EXE}"
      StrCpy $LoginState ${BST_CHECKED}
    ${Else}
      StrCpy $LoginKnown 0
      StrCpy $LoginState ${BST_UNCHECKED}
    ${EndIf}
  ${EndIf}
  ${If} $Upgrade = 1
    StrCpy $LinkPath "${OLD_DESK}"
    Call ReadLink
    ${If} $LinkTarget == "${OLD_APP}"
      StrCpy $DesktopState ${BST_CHECKED}
    ${EndIf}
    StrCpy $LinkPath "${OLD_ZH_DESK}"
    Call ReadLink
    ${If} $LinkTarget == "${OLD_APP}"
      StrCpy $DesktopState ${BST_CHECKED}
    ${EndIf}
  ${EndIf}
  ReadRegStr $OldLogin HKCU "${LOGIN}" "ClipCord"
  ${If} $OldLogin == '"${OLD_APP}"'
  ${OrIf} $OldLogin == "${OLD_APP}"
    ${If} ${FileExists} "${OLD_APP}"
      ; Respect Task Manager's disabled state. Never edit StartupApproved.
      System::Alloc 64
      Pop $3
      StrCpy $4 64
      System::Call 'advapi32::RegGetValueW(p 0x80000001, w "${APPROVED}", w "ClipCord", i 8, p 0, p r3, *i r4r4) i.r5'
      ${If} $5 = 2
        StrCpy $LegacyStartup 1
      ${ElseIf} $5 = 0
      ${AndIf} $4 > 0
      ${AndIf} $3 P<> 0
        System::Call '*$3(&i1 .r6)'
        ${If} $6 = 2
        ${OrIf} $6 = 6
          StrCpy $LegacyStartup 1
        ${EndIf}
      ${EndIf}
      System::Free $3
    ${EndIf}
  ${EndIf}
  ${If} $Upgrade = 1
    ${If} $LegacyStartup = 1
      StrCpy $LoginState ${BST_CHECKED}
    ${EndIf}
  ${ElseIf} $LegacyStartup = 1
    ${If} $LoginBefore == ""
      StrCpy $LoginState ${BST_UNCHECKED}
    ${Else}
      StrCpy $LoginKnown 0
    ${EndIf}
  ${EndIf}
  ; Query only. Do not edit Explorer's StartupApproved binary value.
  System::Alloc 64
  Pop $3
  StrCpy $4 64
  System::Call 'advapi32::RegGetValueW(p 0x80000001, w "${APPROVED}", w "CordShelf", i 8, p 0, p r3, *i r4r4) i.r5'
  ${If} $5 = 0
  ${AndIf} $4 > 0
  ${AndIf} $3 P<> 0
    System::Call '*$3(&i1 .r6)'
    ${If} $6 != 2
    ${AndIf} $6 != 6
      StrCpy $StartupDisabled 1
      StrCpy $LoginState ${BST_UNCHECKED}
    ${EndIf}
  ${EndIf}
  System::Free $3
FunctionEnd

Function OpenLegacyFolder
  Pop $0
  Call DetectLegacy
  ${If} $Upgrade = 1
    ExecShell "open" "${OLD}"
  ${EndIf}
FunctionEnd

Function Options
  !insertmacro MUI_HEADER_TEXT "$(STR_OPT_TITLE)" "$(STR_OPT_SUBTITLE)"
  nsDialogs::Create 1018
  Pop $0
  ${If} $0 == error
    Abort
  ${EndIf}
  ${NSD_CreateIcon} 0 3u 24u 24u ""
  Pop $0
  ${NSD_SetIconFromInstaller} $0 $IconHandle
  ${NSD_CreateLabel} 32u 2u -32u 16u "$(STR_OPT_DESC1)"
  Pop $0
  ${NSD_CreateLabel} 32u 19u -32u 16u "$(STR_OPT_DESC2)"
  Pop $0
  ${NSD_CreateLabel} 0 38u 100% 11u "$(STR_OPT_LOC)"
  Pop $0
  ${NSD_CreateText} 0 51u 100% 15u "$INSTDIR"
  Pop $0
  SendMessage $0 ${EM_SETREADONLY} 1 0
  ${NSD_CreateCheckbox} 0 76u 100% 13u "$(STR_OPT_DESK)"
  Pop $DesktopBox
  ${NSD_SetState} $DesktopBox $DesktopState
  ${NSD_CreateCheckbox} 0 94u 100% 13u "$(STR_OPT_LOGIN)"
  Pop $LoginBox
  ${NSD_SetState} $LoginBox $LoginState
  ${If} $LoginKnown = 0
    EnableWindow $LoginBox 0
    ${NSD_SetText} $LoginBox "$(STR_OPT_LOGIN_KEPT)"
  ${ElseIf} $StartupDisabled = 1
    EnableWindow $LoginBox 0
    ${NSD_SetText} $LoginBox "$(STR_DISABLED)"
  ${ElseIf} $LegacyStartup = 1
  ${AndIf} $Upgrade = 0
    EnableWindow $LoginBox 0
    ${NSD_SetText} $LoginBox "$(STR_LEGACY_START)"
  ${EndIf}
  ${If} $Upgrade = 1
    ${NSD_CreateCheckbox} 0 111u 100% 18u "$(STR_UPGRADE)"
    Pop $RemoveBox
    ${NSD_SetState} $RemoveBox $RemoveOld
    ${NSD_CreateButton} 0 133u 125u 15u "$(STR_OPEN_OLD)"
    Pop $0
    ${NSD_OnClick} $0 OpenLegacyFolder
  ${Else}
    ${NSD_CreateLabel} 0 116u 100% 22u "$(STR_OPT_NOTE)"
    Pop $0
  ${EndIf}
  nsDialogs::Show
  ${NSD_FreeIcon} $IconHandle
FunctionEnd

Function OptionsLeave
  ${NSD_GetState} $DesktopBox $DesktopState
  ${NSD_GetState} $LoginBox $LoginState
  ${If} $Upgrade = 1
    ${NSD_GetState} $RemoveBox $RemoveOld
  ${EndIf}
FunctionEnd

!macro DeleteOwnLink PREFIX DEST
  StrCpy $LinkPath "${DEST}"
  Call ${PREFIX}ReadLink
  ${If} $LinkTarget == "$INSTDIR\${EXE}"
    Delete "$LinkPath"
  ${EndIf}
!macroend

; If another file uses this shortcut's name, keep it intact.
!macro MakeLink DEST
  StrCpy $LinkPath "${DEST}"
  Call ReadLink
  ${IfNot} ${FileExists} "$LinkPath"
  ${OrIf} $LinkTarget == "$INSTDIR\${EXE}"
    ClearErrors
    CreateShortcut "$LinkPath" "$INSTDIR\${EXE}" "" "$INSTDIR\${EXE}" 0 SW_SHOWNORMAL "" "$(STR_LINK_DESC)"
    ${If} ${Errors}
      MessageBox MB_OK|MB_ICONEXCLAMATION "$(STR_LINK_ERR)" /SD IDOK
    ${EndIf}
  ${Else}
    MessageBox MB_OK|MB_ICONINFORMATION "$(STR_LINK_EXISTS)" /SD IDOK
  ${EndIf}
!macroend

!macro StageLegacy NAMEPART
  ${If} ${FileExists} "${OLD}\${NAMEPART}"
    System::Call 'kernel32::GetFileAttributesW(w "${OLD}\${NAMEPART}") i.r0'
    IntOp $0 $0 & 0x411
    ${If} $0 != 0
      Goto restoreLegacy
    ${EndIf}
    System::Call 'kernel32::CreateFileW(w "${OLD}\${NAMEPART}", i 0x10000, i 7, p 0, i 3, i 0, p 0) p.r0'
    ${If} $0 P= -1
      Goto restoreLegacy
    ${EndIf}
    System::Call 'kernel32::CloseHandle(p r0)'
    ClearErrors
    Rename "${OLD}\${NAMEPART}" "$Staged\${NAMEPART}"
    IfErrors restoreLegacy
    ; Preserve a rollback copy until all deletes and registry changes succeed.
    System::Call 'kernel32::CopyFileW(w "$Staged\${NAMEPART}", w "$Staged\legacy-${NAMEPART}", i 1) i.r0'
    StrCmp $0 0 restoreLegacy
  ${EndIf}
!macroend

!macro RestoreLegacy NAMEPART
  ${If} ${FileExists} "$Staged\${NAMEPART}"
    System::Call 'kernel32::MoveFileW(w "$Staged\${NAMEPART}", w "${OLD}\${NAMEPART}") i.r0'
    ${If} $0 = 0
      StrCpy $RestoreFailed 1
    ${EndIf}
  ${ElseIf} ${FileExists} "$Staged\legacy-${NAMEPART}"
    System::Call 'kernel32::CopyFileW(w "$Staged\legacy-${NAMEPART}", w "${OLD}\${NAMEPART}", i 1) i.r0'
    ${If} $0 = 0
      StrCpy $RestoreFailed 1
    ${EndIf}
  ${EndIf}
!macroend

!macro CheckLegacyLink DEST
  StrCpy $LinkPath "${DEST}"
  Call ReadLink
  ${If} $LinkTarget == "${OLD_APP}"
    System::Call 'kernel32::GetFileAttributesW(w "$LinkPath") i.r0'
    IntOp $0 $0 & 0x411
    StrCmp $0 0 +2
      Goto incomplete
    System::Call 'kernel32::CreateFileW(w "$LinkPath", i 0x10000, i 7, p 0, i 3, i 0, p 0) p.r0'
    ${If} $0 P= -1
      Goto incomplete
    ${EndIf}
    System::Call 'kernel32::CloseHandle(p r0)'
  ${EndIf}
!macroend

!macro RemoveLegacyLink DEST ID
  StrCpy $LinkPath "${DEST}"
  Call ReadLink
  ${If} $LinkTarget == "${OLD_APP}"
    System::Call 'kernel32::CopyFileW(w "$LinkPath", w "$Staged\link-${ID}.lnk", i 1) i.r0'
    StrCmp $0 0 restoreLegacy
    ClearErrors
    !ifdef QA_DIR
      ${If} ${FileExists} "${QA_DIR}\simulate-link-delete-failure"
        Goto restoreLegacy
      ${EndIf}
    !endif
    Delete "$LinkPath"
    IfErrors restoreLegacy
  ${EndIf}
!macroend

; A backup can exist even if Delete failed. Only treat an existing
; destination as restored when it is byte-for-byte the original link.
; Inaccessible files and replacement links must keep the recovery copy.
Function CompareLegacyLink
  StrCpy $0 0
  System::Call 'kernel32::GetFileAttributesW(w "$LinkPath") i.r1'
  IntOp $1 $1 & 0x410
  StrCmp $1 0 +2
  Return
  ClearErrors
  FileOpen $1 "$LinkPath" r
  IfErrors linkDone
  FileOpen $2 "$3" r
  IfErrors closeFirst
  FileSeek $1 0 END $4
  FileSeek $2 0 END $5
  IfErrors closeBoth
  StrCmp $4 $5 0 closeBoth
  IntCmp $4 0 closeBoth closeBoth
  IntCmp $4 1048576 0 0 closeBoth
  FileSeek $1 0 SET
  FileSeek $2 0 SET
  IfErrors closeBoth
  compareByte:
    FileReadByte $1 $5
    FileReadByte $2 $6
    IfErrors closeBoth
    StrCmp $5 $6 0 closeBoth
    IntOp $4 $4 - 1
    IntCmp $4 0 0 closeBoth compareByte
    StrCpy $0 1
  closeBoth:
    FileClose $2
  closeFirst:
    FileClose $1
  linkDone:
FunctionEnd

!macro RestoreLegacyLink DEST ID
  ${If} ${FileExists} "$Staged\link-${ID}.lnk"
    System::Call 'kernel32::CopyFileW(w "$Staged\link-${ID}.lnk", w "${DEST}", i 1) i.r0'
    ${If} $0 = 0
      StrCpy $LinkPath "${DEST}"
      StrCpy $3 "$Staged\link-${ID}.lnk"
      Call CompareLegacyLink
      ${If} $0 = 0
        StrCpy $RestoreFailed 1
      ${EndIf}
    ${EndIf}
  ${EndIf}
!macroend

; Keep rollback copies on the original disk. Never rely on the NSIS
; plugin temp directory, which is removed even when restoration fails.
Function ClearRollbackCopies
  Delete "$Staged\legacy-ClipCord.exe"
  Delete "$Staged\legacy-LICENSE"
  Delete "$Staged\legacy-USAGE.txt"
  Delete "$Staged\legacy-USAGE.zh-CN.txt"
  Delete "$Staged\legacy-drag-and-drop-test-拖放自测.html"
  Delete "$Staged\legacy-使用说明.txt"
  Delete "$Staged\legacy-拖放自测.html"
  Delete "$Staged\legacy-Uninstall.exe"
  Delete "$Staged\link-menu.lnk"
  Delete "$Staged\link-desktop.lnk"
  Delete "$Staged\link-zhmenu.lnk"
  Delete "$Staged\link-zhdesktop.lnk"
  ClearErrors
  RMDir "$Staged"
FunctionEnd

Section "CordShelf"
  !insertmacro LockApp "${LOCK}" AppMutex
  ${If} $Upgrade = 1
  ${AndIf} $RemoveOld = ${BST_CHECKED}
    !insertmacro LockApp "${OLD_LOCK}" OldMutex
  ${ElseIf} $Upgrade = 1
    ; Keep the old Run value intact. Never enable two competing startup entries.
    ReadRegStr $0 HKCU "${LOGIN}" "ClipCord"
    ; A portable or unrelated Run command is not ours to disable.
    ${If} $LoginBefore != ""
    ${AndIf} $LoginBefore != '"$INSTDIR\${EXE}"'
    ${AndIf} $LoginBefore != "$INSTDIR\${EXE}"
      StrCpy $LoginKnown 0
    ${EndIf}
    ${If} $LegacyStartup = 1
    ${AndIf} $0 == $OldLogin
    ${AndIf} $LoginState = ${BST_CHECKED}
    ${AndIf} $LoginKnown = 1
      MessageBox MB_OKCANCEL|MB_ICONINFORMATION "$(STR_BOTH)" /SD IDOK IDOK keepOldLogin
      SetErrorLevel 2
      Quit
      keepOldLogin:
      StrCpy $LoginState ${BST_UNCHECKED}
    ${EndIf}
  ${EndIf}
  ReadRegStr $0 HKCU "${KEY}" "InstallLocation"
  StrCpy $1 $0 1 -1
  ${If} $1 == "\"
    StrCpy $0 $0 -1
  ${EndIf}
  ${If} $0 != "$INSTDIR"
    ; A missing previous directory is stale metadata. Preserve real alternate installs.
    ${If} $0 != ""
      System::Call 'kernel32::GetFileAttributesW(w r0) i.r1 ?e'
      Pop $2
      ${If} $1 = -1
      ${AndIf} $2 = 3
        StrCpy $0 ""
      ${ElseIf} $1 = -1
      ${AndIf} $2 = 2
        StrCpy $0 ""
      ${EndIf}
    ${EndIf}
    ${If} $0 != ""
    ${OrIf} ${FileExists} "$INSTDIR\${EXE}"
    ${OrIf} ${FileExists} "$INSTDIR\${UNEXE}"
    ${OrIf} ${FileExists} "$INSTDIR\LICENSE"
    ${OrIf} ${FileExists} "$INSTDIR\USAGE.txt"
    ${OrIf} ${FileExists} "$INSTDIR\USAGE.zh-CN.txt"
    ${OrIf} ${FileExists} "$INSTDIR\drag-and-drop-test-拖放自测.html"
      MessageBox MB_OK|MB_ICONSTOP "$(STR_FILE_COLLISION)" /SD IDOK
      SetErrorLevel 5
      Quit
    ${EndIf}
  ${EndIf}

  SetOutPath "$INSTDIR"
  SetOverwrite on
  ClearErrors
  File "..\LICENSE"
  File "/oname=USAGE.txt" "..\docs\usage.md"
  File "/oname=USAGE.zh-CN.txt" "..\docs\usage.zh-CN.md"
  File "..\drag-and-drop-test-拖放自测.html"
  File "${BIN}\${EXE}"
  WriteUninstaller "$INSTDIR\${UNEXE}"
  IfErrors failed
  WriteRegStr HKCU "${KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${KEY}" "DisplayName" "${NAME}"
  WriteRegStr HKCU "${KEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${KEY}" "Publisher" "CordShelf"
  WriteRegStr HKCU "${KEY}" "UninstallString" '"$INSTDIR\${UNEXE}"'
  WriteRegStr HKCU "${KEY}" "QuietUninstallString" '"$INSTDIR\${UNEXE}" /S'
  WriteRegStr HKCU "${KEY}" "DisplayIcon" '"$INSTDIR\${EXE}",0'
  WriteRegDWORD HKCU "${KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${KEY}" "NoRepair" 1
  IfErrors failed
  ${GetSize} "$INSTDIR" "/S=0K /G=0" $0 $1 $2
  WriteRegDWORD HKCU "${KEY}" "EstimatedSize" $0
  !insertmacro MakeLink "${MENU}"
  ${If} $DesktopState = ${BST_CHECKED}
    !insertmacro MakeLink "${DESK}"
  ${Else}
    !insertmacro DeleteOwnLink "" "${DESK}"
  ${EndIf}
  StrCpy $Retire 0
  StrCpy $Switched 0
  ${If} $Upgrade = 1
  ${AndIf} $RemoveOld = ${BST_CHECKED}
    Call DetectLegacy
    StrCmp $Upgrade 1 0 incomplete
    StrCpy $LinkPath "${MENU}"
    Call ReadLink
    StrCmp $LinkTarget "$INSTDIR\${EXE}" 0 incomplete
    ${If} $DesktopState = ${BST_CHECKED}
      StrCpy $LinkPath "${DESK}"
      Call ReadLink
      StrCmp $LinkTarget "$INSTDIR\${EXE}" 0 incomplete
    ${EndIf}
    ; Preflight before switching login or retiring any legacy entry.
    ReadRegStr $0 HKCU "${LOGIN}" "ClipCord"
    StrCmp $0 $OldLogin 0 incomplete
    ${If} $OldLogin != ""
    ${AndIf} $OldLogin != '"${OLD_APP}"'
    ${AndIf} $OldLogin != "${OLD_APP}"
      Goto incomplete
    ${EndIf}
    !insertmacro CheckLegacyLink "${OLD_MENU}"
    !insertmacro CheckLegacyLink "${OLD_DESK}"
    !insertmacro CheckLegacyLink "${OLD_ZH_MENU}"
    !insertmacro CheckLegacyLink "${OLD_ZH_DESK}"
    StrCpy $Retire 1
  ${EndIf}

  StrCpy $RestoreFailed 0
  ReadRegStr $0 HKCU "${LOGIN}" "CordShelf"
  StrCmp $0 $LoginBefore 0 incomplete
  ${If} $LoginKnown = 1
    ${If} $Retire = 1
    ${AndIf} $OldLogin != ""
      ClearErrors
      DeleteRegValue HKCU "${LOGIN}" "ClipCord"
      IfErrors incomplete
      StrCpy $Switched 1
    ${EndIf}
    ClearErrors
    ${If} $StartupDisabled = 1
      ; Preserve Run and the disabled flag on a same-name reinstall.
      ClearErrors
    ${ElseIf} $LoginState = ${BST_CHECKED}
      WriteRegStr HKCU "${LOGIN}" "CordShelf" '"$INSTDIR\${EXE}"'
      IfErrors undoLogin
      ReadRegStr $0 HKCU "${LOGIN}" "CordShelf"
      StrCmp $0 '"$INSTDIR\${EXE}"' 0 undoLogin
    ${ElseIf} $LoginBefore != ""
      DeleteRegValue HKCU "${LOGIN}" "CordShelf"
      IfErrors undoLogin
    ${EndIf}
  ${ElseIf} $Retire = 1
  ${AndIf} $OldLogin != ""
    Goto incomplete
  ${EndIf}
  ${If} $Retire = 1
    ; Stage each owned file on the same volume. No deletes before all renames succeed.
    !ifdef QA_DIR
      IfFileExists "${QA_DIR}\simulate-login-restore-failure" undoLogin
    !endif
    ClearErrors
    GetTempFileName $Staged "${OLD}"
    IfErrors undoLogin
    Delete "$Staged"
    IfErrors undoLogin
    System::Call 'kernel32::CreateDirectoryW(w "$Staged", p 0) i.r0'
    StrCmp $0 0 undoLogin
    !insertmacro StageLegacy "ClipCord.exe"
    !insertmacro StageLegacy "LICENSE"
    ${If} $Early = 1
      !insertmacro StageLegacy "使用说明.txt"
      !insertmacro StageLegacy "拖放自测.html"
    ${Else}
      !insertmacro StageLegacy "USAGE.txt"
      !insertmacro StageLegacy "USAGE.zh-CN.txt"
      !insertmacro StageLegacy "drag-and-drop-test-拖放自测.html"
    ${EndIf}
    !insertmacro StageLegacy "Uninstall.exe"
    ClearErrors
    Delete "$Staged\ClipCord.exe"
    !ifdef QA_DIR
      ${If} ${FileExists} "${QA_DIR}\simulate-late-failure"
        Goto restoreLegacy
      ${EndIf}
    !endif
    Delete "$Staged\LICENSE"
    Delete "$Staged\USAGE.txt"
    Delete "$Staged\USAGE.zh-CN.txt"
    Delete "$Staged\drag-and-drop-test-拖放自测.html"
    Delete "$Staged\使用说明.txt"
    Delete "$Staged\拖放自测.html"
    Delete "$Staged\Uninstall.exe"
    IfErrors restoreLegacy
    !insertmacro RemoveLegacyLink "${OLD_MENU}" menu
    !insertmacro RemoveLegacyLink "${OLD_DESK}" desktop
    !insertmacro RemoveLegacyLink "${OLD_ZH_MENU}" zhmenu
    !insertmacro RemoveLegacyLink "${OLD_ZH_DESK}" zhdesktop
    !ifdef QA_DIR
      ${If} ${FileExists} "${QA_DIR}\simulate-restore-conflict"
        ; A new file occupies the old path before rollback. Do not replace it.
        System::Call 'kernel32::CopyFileW(w "${QA_DIR}\simulate-restore-conflict", w "${OLD_APP}", i 1) i.r0'
        Goto restoreLegacy
      ${EndIf}
    !endif
    ClearErrors
    DeleteRegKey HKCU "${OLD_KEY}"
    IfErrors restoreLegacy
    Call ClearRollbackCopies
    IfErrors incomplete
    RMDir "${OLD}"
  ${EndIf}
  Goto releaseLocks
  restoreLegacy:
    !insertmacro RestoreLegacyLink "${OLD_MENU}" menu
    !insertmacro RestoreLegacyLink "${OLD_DESK}" desktop
    !insertmacro RestoreLegacyLink "${OLD_ZH_MENU}" zhmenu
    !insertmacro RestoreLegacyLink "${OLD_ZH_DESK}" zhdesktop
    !insertmacro RestoreLegacy "ClipCord.exe"
    !insertmacro RestoreLegacy "LICENSE"
    !insertmacro RestoreLegacy "USAGE.txt"
    !insertmacro RestoreLegacy "USAGE.zh-CN.txt"
    !insertmacro RestoreLegacy "drag-and-drop-test-拖放自测.html"
    !insertmacro RestoreLegacy "使用说明.txt"
    !insertmacro RestoreLegacy "拖放自测.html"
    !insertmacro RestoreLegacy "Uninstall.exe"
    Goto restoreLogin
  undoLogin:
    ; No stage directory was created in this branch.
    StrCpy $Staged ""
  restoreLogin:
    ${If} $LoginBefore == ""
      DeleteRegValue HKCU "${LOGIN}" "CordShelf"
    ${Else}
      WriteRegStr HKCU "${LOGIN}" "CordShelf" "$LoginBefore"
    ${EndIf}
    ${If} $Switched = 1
      WriteRegStr HKCU "${LOGIN}" "ClipCord" "$OldLogin"
      ReadRegStr $0 HKCU "${LOGIN}" "ClipCord"
      ${If} $0 != $OldLogin
        StrCpy $RestoreFailed 1
      ${EndIf}
    ${EndIf}
    !ifdef QA_DIR
      ${If} ${FileExists} "${QA_DIR}\simulate-login-restore-failure"
        WriteRegStr HKCU "${LOGIN}" "CordShelf" "QA mismatch"
      ${EndIf}
    !endif
    ReadRegStr $0 HKCU "${LOGIN}" "CordShelf"
    ${If} $0 != $LoginBefore
      StrCpy $RestoreFailed 1
    ${EndIf}
    ${If} $RestoreFailed = 1
      ${If} $Staged == ""
        MessageBox MB_OK|MB_ICONEXCLAMATION "$(STR_LOGIN_RECOVERY)" /SD IDOK
      ${Else}
        MessageBox MB_OK|MB_ICONEXCLAMATION "$(STR_RECOVERY)" /SD IDOK
      ${EndIf}
      SetErrorLevel 8
      Quit
    ${EndIf}
    ${If} $Staged != ""
      Call ClearRollbackCopies
    ${EndIf}
    Goto incomplete
  releaseLocks:
  ${If} $OldMutex != ""
    System::Call 'kernel32::CloseHandle(p $OldMutex)'
  ${EndIf}
  System::Call 'kernel32::CloseHandle(p $AppMutex)'
  Goto success
  incomplete:
    MessageBox MB_OK|MB_ICONEXCLAMATION "$(STR_PARTIAL)" /SD IDOK
    SetErrorLevel 7
    Quit
  failed:
    MessageBox MB_OK|MB_ICONSTOP "$(STR_INSTALL_FAIL)" /SD IDOK
    SetErrorLevel 6
    Quit
  success:
SectionEnd

Function un.onInit
  Call un.SelectLanguage
  SetShellVarContext current
  ReadRegStr $0 HKCU "${KEY}" "InstallLocation"
  ${If} $INSTDIR != "${BASE}"
  ${OrIf} $0 != "$INSTDIR"
    MessageBox MB_OK|MB_ICONSTOP "$(STR_UNINSTALL_VERIFY)" /SD IDOK
    SetErrorLevel 5
    Quit
  ${EndIf}
FunctionEnd

Section "Uninstall"
  !insertmacro LockApp "${LOCK}" AppMutex
  ClearErrors
  Delete "$INSTDIR\${EXE}"
  IfFileExists "$INSTDIR\${EXE}" failed
  ReadRegStr $0 HKCU "${LOGIN}" "CordShelf"
  ${If} $0 == '"$INSTDIR\${EXE}"'
  ${OrIf} $0 == "$INSTDIR\${EXE}"
    DeleteRegValue HKCU "${LOGIN}" "CordShelf"
  ${EndIf}
  !insertmacro DeleteOwnLink "un." "${MENU}"
  !insertmacro DeleteOwnLink "un." "${DESK}"
  Delete "$INSTDIR\LICENSE"
  Delete "$INSTDIR\USAGE.txt"
  Delete "$INSTDIR\USAGE.zh-CN.txt"
  Delete "$INSTDIR\drag-and-drop-test-拖放自测.html"
  Delete "$INSTDIR\${UNEXE}"
  DeleteRegKey HKCU "${KEY}"
  ; Never remove a tree or visit the user's CordShelf data paths.
  SetOutPath "$TEMP"
  RMDir "$INSTDIR"
  System::Call 'kernel32::CloseHandle(p $AppMutex)'
  SetAutoClose true
  Goto success
  failed:
    MessageBox MB_OK|MB_ICONSTOP "$(STR_UNINSTALL_INUSE)" /SD IDOK
    SetErrorLevel 6
    Quit
  success:
SectionEnd
