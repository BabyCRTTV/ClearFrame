Unicode true
!include "MUI2.nsh"
!include "x64.nsh"
!include "LogicLib.nsh"
Name "ClearFrame"
OutFile "..\build\ClearFrame-Setup-x64.exe"
InstallDir "$LOCALAPPDATA\Programs\ClearFrame"
RequestExecutionLevel user
SetCompressor /SOLID lzma
ShowInstDetails nevershow
VIProductVersion "1.0.0.0"
VIAddVersionKey /LANG=1033 "ProductName" "ClearFrame"
VIAddVersionKey /LANG=1033 "FileDescription" "ClearFrame installer"
VIAddVersionKey /LANG=1033 "FileVersion" "1.0.0"
VIAddVersionKey /LANG=1033 "CompanyName" "8BitTrade"
VIAddVersionKey /LANG=1033 "LegalCopyright" "8BitTrade"
!define MUI_ICON "..\src\ClearFrame.ico"
!define MUI_UNICON "..\src\ClearFrame.ico"
!define MUI_ABORTWARNING
!define MUI_COMPONENTSPAGE_NODESC
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\ClearFrame.exe"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"
!define KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\ClearFrame"

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_OK|MB_ICONSTOP "ClearFrame requires 64-bit Windows."
    Abort
  ${EndIf}
FunctionEnd

Section "ClearFrame" App
  SectionIn RO
  SetShellVarContext current
  SetOutPath "$INSTDIR"
  File "..\build\ClearFrame.exe"
  SetOutPath "$INSTDIR\engine"
  File /r "..\build\engine\*"
  SetOutPath "$INSTDIR"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateShortcut "$SMPROGRAMS\ClearFrame.lnk" "$INSTDIR\ClearFrame.exe"
  WriteRegStr HKCU "${KEY}" "DisplayName" "ClearFrame"
  WriteRegStr HKCU "${KEY}" "DisplayVersion" "1.0.0"
  WriteRegStr HKCU "${KEY}" "Publisher" "8BitTrade"
  WriteRegStr HKCU "${KEY}" "DisplayIcon" "$INSTDIR\ClearFrame.exe"
  WriteRegStr HKCU "${KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegDWORD HKCU "${KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${KEY}" "NoRepair" 1
SectionEnd
Section /o "Desktop shortcut" Desktop
  CreateShortcut "$DESKTOP\ClearFrame.lnk" "$INSTDIR\ClearFrame.exe"
SectionEnd

Section "Uninstall"
  SetShellVarContext current
  Delete "$SMPROGRAMS\ClearFrame.lnk"
  Delete "$DESKTOP\ClearFrame.lnk"
  DeleteRegKey HKCU "${KEY}"
  Delete "$INSTDIR\ClearFrame.exe"
  !include "..\build\engine-uninstall.nsh"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
SectionEnd
