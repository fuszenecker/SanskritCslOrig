; NSIS installer for SanskritDictionaries (Windows x64).
;
;   makensis -DVERSION=0.1.0 -DSTAGE=<dir> -DOUTFILE=<file.exe> installer.nsi
;
; STAGE must contain SanskritDictionaries.exe, ds.cmd, v02\ and docs\
; (build-nsis.sh prepares it). Installs to Program Files\SanskritDictionaries,
; puts that folder on the system PATH, so `ds` (ds.cmd) works in any console.
; Silent install: installer.exe /S   (optionally /D=C:\path as the LAST argument)

Unicode true
SetCompressor /SOLID lzma
SetCompressorDictSize 64
RequestExecutionLevel admin
ManifestDPIAware true

!ifndef VERSION
  !error "pass -DVERSION=x.y.z"
!endif
!ifndef STAGE
  !error "pass -DSTAGE=<staging dir>"
!endif
!ifndef OUTFILE
  !define OUTFILE "SanskritDictionaries-${VERSION}-win-x64-setup.exe"
!endif

!define APPNAME "SanskritDictionaries"
!define DISPLAYNAME "Sanskrit Dictionaries (ds)"
!define UNINSTKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\${APPNAME}"

!include "MUI2.nsh"
!include "x64.nsh"

Name "${DISPLAYNAME} ${VERSION}"
OutFile "${OUTFILE}"
InstallDir "$PROGRAMFILES64\${APPNAME}"
InstallDirRegKey HKLM "${UNINSTKEY}" "InstallLocation"

; VIProductVersion needs four numeric parts; strip any pre-release suffix upstream.
!ifdef NUMVERSION
  VIProductVersion "${NUMVERSION}.0"
  VIAddVersionKey "ProductName" "${DISPLAYNAME}"
  VIAddVersionKey "ProductVersion" "${VERSION}"
  VIAddVersionKey "FileVersion" "${VERSION}"
  VIAddVersionKey "FileDescription" "${DISPLAYNAME} installer"
  VIAddVersionKey "LegalCopyright" "See docs\copyright.txt"
!endif

!define MUI_ABORTWARNING
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_LICENSE "${STAGE}\docs\copyright.txt"
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_SHOWREADME "$INSTDIR\docs\README.md"
!define MUI_FINISHPAGE_SHOWREADME_NOTCHECKED
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_ICONSTOP "This program requires 64-bit Windows." /SD IDOK
    Abort
  ${EndIf}
  SetRegView 64
FunctionEnd

Function un.onInit
  SetRegView 64
FunctionEnd

; PATH is edited through PowerShell: NSIS strings are limited to 1024
; characters and would truncate a long system PATH.
!macro EditPath MODE DIR
  ; backtick-delimited NSIS string: the PowerShell code uses both ' and "
  nsExec::ExecToLog `powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -Command "$$d = '${DIR}'; $$p = [Environment]::GetEnvironmentVariable('Path', 'Machine'); $$parts = @($$p -split ';' | Where-Object { $$_ -and ($$_.TrimEnd('\') -ine $$d.TrimEnd('\')) }); if ('${MODE}' -eq 'add') { $$parts += $$d }; [Environment]::SetEnvironmentVariable('Path', ($$parts -join ';'), 'Machine')"`
  Pop $0
  DetailPrint "PATH ${MODE}: exit code $0"
!macroend

Section "Install"
  SetOutPath "$INSTDIR"
  File "${STAGE}\SanskritDictionaries.exe"
  File "${STAGE}\ds.cmd"
  SetOutPath "$INSTDIR\docs"
  File /r "${STAGE}\docs\*.*"
  SetOutPath "$INSTDIR\v02"
  File /r "${STAGE}\v02\*.*"
  SetOutPath "$INSTDIR"

  WriteUninstaller "$INSTDIR\uninstall.exe"
  WriteRegStr HKLM "${UNINSTKEY}" "DisplayName" "${DISPLAYNAME}"
  WriteRegStr HKLM "${UNINSTKEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKLM "${UNINSTKEY}" "Publisher" "csl-orig contributors"
  WriteRegStr HKLM "${UNINSTKEY}" "URLInfoAbout" "https://github.com/sanskrit-lexicon/csl-orig"
  WriteRegStr HKLM "${UNINSTKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKLM "${UNINSTKEY}" "UninstallString" '"$INSTDIR\uninstall.exe"'
  WriteRegStr HKLM "${UNINSTKEY}" "QuietUninstallString" '"$INSTDIR\uninstall.exe" /S'
  WriteRegDWORD HKLM "${UNINSTKEY}" "NoModify" 1
  WriteRegDWORD HKLM "${UNINSTKEY}" "NoRepair" 1

  !insertmacro EditPath "add" "$INSTDIR"
  ; tell running Explorer / consoles that the environment changed
  SendMessage ${HWND_BROADCAST} ${WM_SETTINGCHANGE} 0 "STR:Environment" /TIMEOUT=5000
SectionEnd

Section "Uninstall"
  !insertmacro EditPath "remove" "$INSTDIR"
  SendMessage ${HWND_BROADCAST} ${WM_SETTINGCHANGE} 0 "STR:Environment" /TIMEOUT=5000
  Delete "$INSTDIR\SanskritDictionaries.exe"
  Delete "$INSTDIR\ds.cmd"
  Delete "$INSTDIR\uninstall.exe"
  RMDir /r "$INSTDIR\v02"
  RMDir /r "$INSTDIR\docs"
  RMDir "$INSTDIR"
  DeleteRegKey HKLM "${UNINSTKEY}"
  ; the user's config (%APPDATA%\ds) and index (%LOCALAPPDATA%\ds) are left in place
SectionEnd
