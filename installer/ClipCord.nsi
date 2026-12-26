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

!define NAME "ClipCord"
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
  !define BASE "${QA_DIR}\ClipCord App"
  !define MENU "${QA_DIR}\Start Menu.lnk"
  !define DESK "${QA_DIR}\Desktop.lnk"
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
Caption "Install ${NAME} v${VERSION}"
UninstallCaption "Uninstall ${NAME}"
InstallDir "${BASE}"
BrandingText "ClipCord  v${VERSION}"
VIProductVersion "${VERSION}.0"
VIAddVersionKey /LANG=1033 "ProductName" "${NAME}"
VIAddVersionKey /LANG=1033 "CompanyName" "ClipCord"
VIAddVersionKey /LANG=1033 "FileDescription" "${NAME} Installer"
VIAddVersionKey /LANG=1033 "FileVersion" "${VERSION}"
VIAddVersionKey /LANG=1033 "ProductVersion" "v${VERSION}"
VIAddVersionKey /LANG=1033 "LegalCopyright" "ClipCord · MIT · See LICENSE"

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
!define MUI_FINISHPAGE_TITLE "ClipCord is installed"
!define MUI_FINISHPAGE_TEXT "Open ClipCord from the Start menu to show its icon in the notification area.$\r$\n$\r$\nPress Win + Shift + S to take a screenshot, then drag it down into a webpage or app that accepts files.$\r$\n$\r$\nPress Ctrl + Alt + T to show or hide the line."
!define MUI_FINISHPAGE_RUN "$INSTDIR\${EXE}"
!define MUI_FINISHPAGE_RUN_TEXT "Launch ClipCord now"
!define MUI_FINISHPAGE_NOREBOOTSUPPORT
!insertmacro MUI_PAGE_FINISH
!define MUI_UNCONFIRMPAGE_TEXT_TOP "This removes the installed app, its shortcuts, and its startup entry. Your screenshots, notes, settings, and any portable copy elsewhere are kept."
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"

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
    MessageBox MB_RETRYCANCEL|MB_ICONINFORMATION "ClipCord is running.$\r$\nSave any annotations, right-click the ClipCord tray icon, choose 'Quit ClipCord', and click Retry." /SD IDCANCEL IDRETRY retryLock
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
    MessageBox MB_OK|MB_ICONSTOP "ClipCord requires Windows 10 or later and .NET Framework 4.8. Please update your system and try again." /SD IDOK
    SetErrorLevel 3
    Quit
  ${EndIf}
  ReadRegStr $0 HKCU "${KEY}" "DisplayVersion"
  ${If} $0 != ""
    ${VersionCompare} "$0" "${VERSION}" $1
    ${If} $1 = 1
      MessageBox MB_OK|MB_ICONSTOP "A newer version of ClipCord is already installed. Please use a newer installer." /SD IDOK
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
  !insertmacro MUI_HEADER_TEXT "Install ClipCord v${VERSION}" "Installs for your Windows account only and adds a Start menu entry."
  nsDialogs::Create 1018
  Pop $0
  ${If} $0 == error
    Abort
  ${EndIf}
  ${NSD_CreateIcon} 0 3u 24u 24u ""
  Pop $0
  ${NSD_SetIconFromInstaller} $0 $IconHandle
  ${NSD_CreateLabel} 32u 3u -32u 12u "Keep screenshots on a top-edge line; drag down to attach."
  Pop $0
  ${NSD_CreateLabel} 32u 17u -32u 12u "Both editions share your screenshots, notes, and settings."
  Pop $0
  ${NSD_CreateLabel} 0 38u 100% 11u "Install location"
  Pop $0
  ${NSD_CreateText} 0 51u 100% 15u "$INSTDIR"
  Pop $0
  SendMessage $0 ${EM_SETREADONLY} 1 0
  ${NSD_CreateCheckbox} 0 76u 100% 13u "Create a desktop shortcut"
  Pop $DesktopBox
  ${NSD_SetState} $DesktopBox $DesktopState
  ${NSD_CreateCheckbox} 0 94u 100% 13u "Launch ClipCord when signing in to Windows"
  Pop $LoginBox
  ${NSD_SetState} $LoginBox $LoginState
  ${If} $LoginKnown = 0
    EnableWindow $LoginBox 0
    ${NSD_SetText} $LoginBox "Another startup entry with the same name already exists and will be kept"
  ${EndIf}
  ${NSD_CreateLabel} 0 116u 100% 22u "If ClipCord is running, quit it from the tray icon first. Uninstalling keeps your screenshots and settings."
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
    CreateShortcut "$LinkPath" "$INSTDIR\${EXE}" "" "$INSTDIR\${EXE}" 0 SW_SHOWNORMAL "" "Open ClipCord"
    ${If} ${Errors}
      MessageBox MB_OK|MB_ICONEXCLAMATION "Could not create the shortcut. You can open ClipCord from the install folder.$\r$\n$LinkPath" /SD IDOK
    ${EndIf}
  ${Else}
    MessageBox MB_OK|MB_ICONINFORMATION "A shortcut with the same name already exists and was kept. The installed app is in $INSTDIR." /SD IDOK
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
    ${OrIf} ${FileExists} "$INSTDIR\USAGE.txt"
    ${OrIf} ${FileExists} "$INSTDIR\USAGE.zh-CN.txt"
    ${OrIf} ${FileExists} "$INSTDIR\drag-and-drop-test-拖放自测.html"
      MessageBox MB_OK|MB_ICONSTOP "A file with the same name already exists in the target folder. Installation stopped to avoid overwriting. Check $INSTDIR." /SD IDOK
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
    MessageBox MB_OK|MB_ICONSTOP "Could not complete installation. Make sure the install location is writable and try again." /SD IDOK
    SetErrorLevel 6
    Quit
  success:
SectionEnd

Function un.onInit
  SetShellVarContext current
  ReadRegStr $0 HKCU "${KEY}" "InstallLocation"
  ${If} $INSTDIR != "${BASE}"
  ${OrIf} $0 != "$INSTDIR"
    MessageBox MB_OK|MB_ICONSTOP "Could not verify ClipCord's install location. No files were removed." /SD IDOK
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
  Delete "$INSTDIR\USAGE.txt"
  Delete "$INSTDIR\USAGE.zh-CN.txt"
  Delete "$INSTDIR\drag-and-drop-test-拖放自测.html"
  Delete "$INSTDIR\${UNEXE}"
  DeleteRegKey HKCU "${KEY}"
  ; Never remove a tree or visit the user's ClipCord data paths.
  SetOutPath "$TEMP"
  RMDir "$INSTDIR"
  System::Call 'kernel32::CloseHandle(p $AppMutex)'
  SetAutoClose true
  Goto success
  failed:
    MessageBox MB_OK|MB_ICONSTOP "ClipCord files are still in use. Quit ClipCord and try again." /SD IDOK
    SetErrorLevel 6
    Quit
  success:
SectionEnd
