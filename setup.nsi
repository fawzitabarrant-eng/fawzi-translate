Unicode True
!include "MUI2.nsh"
!include "x64.nsh"
!define KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\FawziTranslateAuto"
Name "Fawzi Translate Auto"
OutFile "Fawzi-Translate-Setup.exe"
RequestExecutionLevel user
InstallDir "$LOCALAPPDATA\Programs\Fawzi Translate Auto"
SetCompressor zlib
SetCompress auto
VIProductVersion "1.2.0.0"
VIAddVersionKey "ProductName" "Fawzi Translate Auto"
VIAddVersionKey "FileDescription" "Installation de Fawzi Translate Auto"
VIAddVersionKey "FileVersion" "1.2.0"
VIAddVersionKey "LegalCopyright" "Fawzi Translate Auto"
!define MUI_ICON "app.ico"
!define MUI_UNICON "app.ico"
!define MUI_WELCOMEPAGE_TEXT "Traduis les conversations vocales sur ton PC.$\r$\n$\r$\nLes modèles inclus occupent environ 1 Go. Ferme l’application avant une mise à jour."
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\Fawzi Translate.exe"
!define MUI_FINISHPAGE_RUN_TEXT "Ouvrir Fawzi Translate Auto"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "French"
Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_ICONSTOP "Windows 64 bits est nécessaire."
    Abort
  ${EndIf}
FunctionEnd
Section
  SetOutPath "$INSTDIR"
  SetOverwrite on
  File /r /x "__pycache__" /x "*.pyc" "stage12\*"
  WriteUninstaller "$INSTDIR\Desinstaller.exe"
  WriteRegStr HKCU "${KEY}" "DisplayName" "Fawzi Translate Auto"
  WriteRegStr HKCU "${KEY}" "DisplayVersion" "1.2.0"
  WriteRegStr HKCU "${KEY}" "UninstallString" '"$INSTDIR\Desinstaller.exe"'
  WriteRegStr HKCU "${KEY}" "DisplayIcon" "$INSTDIR\Fawzi Translate.exe"
  CreateShortcut "$SMPROGRAMS\Fawzi Translate Auto.lnk" "$INSTDIR\Fawzi Translate.exe"
  CreateShortcut "$DESKTOP\Fawzi Translate Auto.lnk" "$INSTDIR\Fawzi Translate.exe"
SectionEnd
Section "Uninstall"
  Delete "$SMPROGRAMS\Fawzi Translate Auto.lnk"
  Delete "$DESKTOP\Fawzi Translate Auto.lnk"
  Delete "$INSTDIR\Fawzi Translate.exe"
  Delete "$INSTDIR\app.py"
  Delete "$INSTDIR\index.html"
  Delete "$INSTDIR\Lisez-moi.txt"
  Delete "$INSTDIR\Desinstaller.exe"
  RMDir /r "$INSTDIR\runtime"
  RMDir /r "$INSTDIR\models"
  RMDir "$INSTDIR"
  DeleteRegKey HKCU "${KEY}"
SectionEnd



