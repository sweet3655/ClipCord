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
!define VERSION "1.0.1"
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
  !define BASE "${QA_DIR}\CordShelf App"
  !define MENU "${QA_DIR}\Start Menu.lnk"
  !define DESK "${QA_DIR}\Desktop.lnk"
  !define KEY "Software\CordShelf-SetupTests\${QA_ID}\Uninstall"
  !define LOGIN "Software\CordShelf-SetupTests\${QA_ID}\Run"
  !define LOCK "Local\CordShelf.QA.${QA_ID}"
  OutFile "..\build\CordShelf-Setup-QA.exe"
!else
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

LangString STR_LOCK_RUNNING ${LANG_ENGLISH} "CordShelf is running.$\r$\nSave any annotations, right-click the CordShelf tray icon, choose 'Quit CordShelf', and click Retry."
LangString STR_LOCK_RUNNING ${LANG_SPANISH} "CordShelf está en ejecución.$\r$\nGuarda tus anotaciones, haz clic derecho en el icono de CordShelf en la bandeja, elige 'Salir de CordShelf' y pulsa Reintentar."
LangString STR_LOCK_RUNNING ${LANG_SIMPCHINESE} "图绳正在运行。$\r$\n请先保存标注，右键托盘里的图绳图标，选择「退出 CordShelf」，然后点「重试」。"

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
  IntOp $2 $0 >> 10
  ${If} $1 = 4
  ${AndIf} $2 = 2
    StrCpy $LANGUAGE ${LANG_SIMPCHINESE}
  ${ElseIf} $1 = 4
  ${AndIf} $2 = 4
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
!macro LockApp
  retryLock:
  System::Call 'kernel32::CreateMutexW(p 0,i 0,w "${LOCK}") p.r0 ?e'
  Pop $1
  ${If} $0 P= 0
  ${OrIf} $1 = 183
    ${If} $0 P<> 0
      System::Call 'kernel32::CloseHandle(p r0)'
    ${EndIf}
    MessageBox MB_RETRYCANCEL|MB_ICONINFORMATION "$(STR_LOCK_RUNNING)" /SD IDCANCEL IDRETRY retryLock
    SetErrorLevel 32
    Quit
  ${EndIf}
  StrCpy $AppMutex $0
!macroend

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
  StrCpy $LoginState ${BST_UNCHECKED}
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
    ${EndIf}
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
  ${EndIf}
  ${NSD_CreateLabel} 0 116u 100% 22u "$(STR_OPT_NOTE)"
  Pop $0
  nsDialogs::Show
  ${NSD_FreeIcon} $IconHandle
FunctionEnd

Function OptionsLeave
  ${NSD_GetState} $DesktopBox $DesktopState
  ${NSD_GetState} $LoginBox $LoginState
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

Section "CordShelf"
  !insertmacro LockApp
  ReadRegStr $0 HKCU "${KEY}" "InstallLocation"
  ${If} $0 != "$INSTDIR"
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
  ReadRegStr $0 HKCU "${LOGIN}" "CordShelf"
  ${If} $LoginKnown = 1
  ${AndIf} $0 == $LoginBefore
    ${If} $LoginState = ${BST_CHECKED}
      WriteRegStr HKCU "${LOGIN}" "CordShelf" '"$INSTDIR\${EXE}"'
    ${ElseIf} $LoginBefore != ""
      DeleteRegValue HKCU "${LOGIN}" "CordShelf"
    ${EndIf}
  ${EndIf}
  System::Call 'kernel32::CloseHandle(p $AppMutex)'
  Goto success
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
  !insertmacro LockApp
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
