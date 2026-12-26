; ClipCord – per-user installer. Build with ../build-installer.ps1 (NSIS 3.13).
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

!define NAME "ClipCord 图绳"
!define VERSION "1.0.0"
!define EXE "ClipCord.exe"
!define UNEXE "Uninstall.exe"
!define BIN "..\build"
!define EXEICON "..\build\ClipCord.ico"
!define MUI_ICON "${EXEICON}"
!define MUI_UNICON "${EXEICON}"
!define MUI_ABORTWARNING

; The test build redirects every write (including links / registry) and
; never uses the live application's mutex. Never ship the test binary.
!ifdef QA_DIR
  !define BASE "${QA_DIR}\应用 文件"
  !define MENU "${QA_DIR}\开始菜单.lnk"
  !define DESK "${QA_DIR}\桌面.lnk"
  !define KEY "Software\ClipCord-SetupTests\${QA_ID}\Uninstall"
  !define LOGIN "Software\ClipCord-SetupTests\${QA_ID}\Run"
  !define LOCK "Local\ClipCord.QA.${QA_ID}"
  OutFile "..\build\ClipCord-Setup-QA.exe"
!else
  !define BASE "$LOCALAPPDATA\Programs\ClipCord"
  !define MENU "$SMPROGRAMS\${NAME}.lnk"
  !define DESK "$DESKTOP\${NAME}.lnk"
  !define KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\ClipCord"
  !define LOGIN "Software\Microsoft\Windows\CurrentVersion\Run"
  !define LOCK "Local\ClipCord.SingleInstance"
  OutFile "..\build\ClipCord-v${VERSION}-Setup.exe"
!endif

Name "${NAME}"
Caption "安装 ${NAME} v${VERSION}"
UninstallCaption "卸载 ${NAME}"
InstallDir "${BASE}"
BrandingText "ClipCord  v${VERSION}"
VIProductVersion "${VERSION}.0"
VIAddVersionKey /LANG=2052 "ProductName" "${NAME}"
VIAddVersionKey /LANG=2052 "CompanyName" "ClipCord"
VIAddVersionKey /LANG=2052 "FileDescription" "${NAME} 安装程序"
VIAddVersionKey /LANG=2052 "FileVersion" "${VERSION}"
VIAddVersionKey /LANG=2052 "ProductVersion" "v${VERSION}"
VIAddVersionKey /LANG=2052 "LegalCopyright" "ClipCord · MIT · See LICENSE"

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
!define MUI_FINISHPAGE_TITLE "图绳已安装"
!define MUI_FINISHPAGE_TEXT "从开始菜单打开 ClipCord，托盘里就会出现图绳图标。$\r$\n$\r$\n按 Win + Shift + S 截图，向下拖动照片可交给支持文件拖放的网页或应用。$\r$\n$\r$\n默认按 Ctrl + Alt + T 显示或收起绳子。"
!define MUI_FINISHPAGE_RUN "$INSTDIR\${EXE}"
!define MUI_FINISHPAGE_RUN_TEXT "立即启动图绳"
!define MUI_FINISHPAGE_NOREBOOTSUPPORT
!insertmacro MUI_PAGE_FINISH
!define MUI_UNCONFIRMPAGE_TEXT_TOP "将移除安装版、对应的快捷方式和开机启动项。你的截图、便签、设置和其他位置的便携版都会保留。"
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "SimpChinese"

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
    MessageBox MB_RETRYCANCEL|MB_ICONINFORMATION "图绳正在运行。$\r$\n请先保存标注，右键托盘里的图绳图标，选择「退出 ClipCord」，然后点「重试」。" /SD IDCANCEL IDRETRY retryLock
    SetErrorLevel 32
    Quit
  ${EndIf}
  StrCpy $AppMutex $0
!macroend

Function .onInit
  SetShellVarContext current
  StrCpy $INSTDIR "${BASE}"
  ReadRegDWORD $0 HKLM "SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full" "Release"
  ${IfNot} ${AtLeastWin10}
  ${OrIf} $0 < 528040
    MessageBox MB_OK|MB_ICONSTOP "图绳需要 Windows 10 或更新版本以及 .NET Framework 4.8。请更新系统后重试。" /SD IDOK
    SetErrorLevel 3
    Quit
  ${EndIf}
  ReadRegStr $0 HKCU "${KEY}" "DisplayVersion"
  ${If} $0 != ""
    ${VersionCompare} "$0" "${VERSION}" $1
    ${If} $1 = 1
      MessageBox MB_OK|MB_ICONSTOP "已安装更新版本的图绳。请使用更新的安装包。" /SD IDOK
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
  ReadRegStr $LoginBefore HKCU "${LOGIN}" "ClipCord"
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
  !insertmacro MUI_HEADER_TEXT "安装 ClipCord 图绳 v${VERSION}" "仅为当前用户安装，并在开始菜单中添加图绳。"
  nsDialogs::Create 1018
  Pop $0
  ${If} $0 == error
    Abort
  ${EndIf}
  ${NSD_CreateIcon} 0 3u 24u 24u ""
  Pop $0
  ${NSD_SetIconFromInstaller} $0 $IconHandle
  ${NSD_CreateLabel} 32u 3u -32u 12u "截图后挂在屏幕上沿，随手拖到网页或应用。"
  Pop $0
  ${NSD_CreateLabel} 32u 17u -32u 12u "安装版与便携版共用本机的截图、便签和设置。"
  Pop $0
  ${NSD_CreateLabel} 0 38u 100% 11u "安装位置"
  Pop $0
  ${NSD_CreateText} 0 51u 100% 15u "$INSTDIR"
  Pop $0
  SendMessage $0 ${EM_SETREADONLY} 1 0
  ${NSD_CreateCheckbox} 0 76u 100% 13u "在桌面创建快捷方式"
  Pop $DesktopBox
  ${NSD_SetState} $DesktopBox $DesktopState
  ${NSD_CreateCheckbox} 0 94u 100% 13u "登录 Windows 时启动安装版图绳"
  Pop $LoginBox
  ${NSD_SetState} $LoginBox $LoginState
  ${If} $LoginKnown = 0
    EnableWindow $LoginBox 0
    ${NSD_SetText} $LoginBox "已存在其他同名启动项，将保留原设置"
  ${EndIf}
  ${NSD_CreateLabel} 0 116u 100% 22u "如果图绳正在运行，请先从托盘退出。卸载会保留你的截图和设置。"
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
    CreateShortcut "$LinkPath" "$INSTDIR\${EXE}" "" "$INSTDIR\${EXE}" 0 SW_SHOWNORMAL "" "打开 ClipCord 图绳"
    ${If} ${Errors}
      MessageBox MB_OK|MB_ICONEXCLAMATION "未能创建快捷方式。可从安装目录打开图绳。$\r$\n$LinkPath" /SD IDOK
    ${EndIf}
  ${Else}
    MessageBox MB_OK|MB_ICONINFORMATION "已有同名快捷方式，已为你保留。安装版位于 $INSTDIR。" /SD IDOK
  ${EndIf}
!macroend

Section "ClipCord"
  !insertmacro LockApp
  ReadRegStr $0 HKCU "${KEY}" "InstallLocation"
  ${If} $0 != "$INSTDIR"
    ${If} $0 != ""
    ${OrIf} ${FileExists} "$INSTDIR\${EXE}"
    ${OrIf} ${FileExists} "$INSTDIR\${UNEXE}"
    ${OrIf} ${FileExists} "$INSTDIR\LICENSE"
    ${OrIf} ${FileExists} "$INSTDIR\使用说明.txt"
    ${OrIf} ${FileExists} "$INSTDIR\拖放自测.html"
      MessageBox MB_OK|MB_ICONSTOP "目标中已有同名文件，已停止安装以免覆盖。请先检查 $INSTDIR。" /SD IDOK
      SetErrorLevel 5
      Quit
    ${EndIf}
  ${EndIf}

  SetOutPath "$INSTDIR"
  SetOverwrite on
  ClearErrors
  File "..\LICENSE"
  File "/oname=使用说明.txt" "..\docs\usage.md"
  File "..\拖放自测.html"
  File "${BIN}\${EXE}"
  WriteUninstaller "$INSTDIR\${UNEXE}"
  IfErrors failed
  WriteRegStr HKCU "${KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${KEY}" "DisplayName" "${NAME}"
  WriteRegStr HKCU "${KEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${KEY}" "Publisher" "ClipCord"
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
  ReadRegStr $0 HKCU "${LOGIN}" "ClipCord"
  ${If} $LoginKnown = 1
  ${AndIf} $0 == $LoginBefore
    ${If} $LoginState = ${BST_CHECKED}
      WriteRegStr HKCU "${LOGIN}" "ClipCord" '"$INSTDIR\${EXE}"'
    ${ElseIf} $LoginBefore != ""
      DeleteRegValue HKCU "${LOGIN}" "ClipCord"
    ${EndIf}
  ${EndIf}
  System::Call 'kernel32::CloseHandle(p $AppMutex)'
  Goto success
  failed:
    MessageBox MB_OK|MB_ICONSTOP "未能完成安装。请确认安装位置可写，然后重试。" /SD IDOK
    SetErrorLevel 6
    Quit
  success:
SectionEnd

Function un.onInit
  SetShellVarContext current
  ReadRegStr $0 HKCU "${KEY}" "InstallLocation"
  ${If} $INSTDIR != "${BASE}"
  ${OrIf} $0 != "$INSTDIR"
    MessageBox MB_OK|MB_ICONSTOP "未能核对图绳的安装位置。没有移除任何文件。" /SD IDOK
    SetErrorLevel 5
    Quit
  ${EndIf}
FunctionEnd

Section "Uninstall"
  !insertmacro LockApp
  ClearErrors
  Delete "$INSTDIR\${EXE}"
  IfFileExists "$INSTDIR\${EXE}" failed
  ReadRegStr $0 HKCU "${LOGIN}" "ClipCord"
  ${If} $0 == '"$INSTDIR\${EXE}"'
  ${OrIf} $0 == "$INSTDIR\${EXE}"
    DeleteRegValue HKCU "${LOGIN}" "ClipCord"
  ${EndIf}
  !insertmacro DeleteOwnLink "un." "${MENU}"
  !insertmacro DeleteOwnLink "un." "${DESK}"
  Delete "$INSTDIR\LICENSE"
  Delete "$INSTDIR\使用说明.txt"
  Delete "$INSTDIR\拖放自测.html"
  Delete "$INSTDIR\${UNEXE}"
  DeleteRegKey HKCU "${KEY}"
  ; Never remove a tree or visit the user's ClipCord data paths.
  SetOutPath "$TEMP"
  RMDir "$INSTDIR"
  System::Call 'kernel32::CloseHandle(p $AppMutex)'
  SetAutoClose true
  Goto success
  failed:
    MessageBox MB_OK|MB_ICONSTOP "图绳文件仍被占用。请先退出图绳，然后重试。" /SD IDOK
    SetErrorLevel 6
    Quit
  success:
SectionEnd
