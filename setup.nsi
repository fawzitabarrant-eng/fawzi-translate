Unicode True
!include "MUI2.nsh"
!include "x64.nsh"
!define KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\FawziTranslate"
Name "Fawzi Translate"
OutFile "Fawzi-Translate-Setup.exe"
RequestExecutionLevel user
InstallDir "$LOCALAPPDATA\Programs\Fawzi Translate"
SetCompressor zlib
SetCompress auto
VIProductVersion "2.0.1.0"
VIAddVersionKey "ProductName" "Fawzi Translate"
VIAddVersionKey "FileDescription" "Installation de Fawzi Translate"
VIAddVersionKey "FileVersion" "2.0.1"
VIAddVersionKey "LegalCopyright" "Fawzi Translate"
!define MUI_ICON "app.ico"
!define MUI_UNICON "app.ico"
!define MUI_WELCOMEPAGE_TEXT "Traduis les conversations vocales sur ton PC.$\r$\n$\r$\nLes modèles inclus occupent environ 1 Go. Ferme l’application avant une mise à jour."
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\Fawzi Translate.exe"
!define MUI_FINISHPAGE_RUN_TEXT "Ouvrir Fawzi Translate"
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
  File /r /x "__pycache__" /x "*.pyc" /x "ggml-large-v3-turbo.bin" "stage20\*"
  WriteUninstaller "$INSTDIR\Desinstaller.exe"
  WriteRegStr HKCU "${KEY}" "DisplayName" "Fawzi Translate"
  WriteRegStr HKCU "${KEY}" "DisplayVersion" "2.0.1"
  WriteRegStr HKCU "${KEY}" "UninstallString" '"$INSTDIR\Desinstaller.exe"'
  WriteRegStr HKCU "${KEY}" "DisplayIcon" "$INSTDIR\Fawzi Translate.exe"
  CreateShortcut "$SMPROGRAMS\Fawzi Translate.lnk" "$INSTDIR\Fawzi Translate.exe"
  CreateShortcut "$DESKTOP\Fawzi Translate.lnk" "$INSTDIR\Fawzi Translate.exe"
SectionEnd
Section "Uninstall"
  Delete "$SMPROGRAMS\Fawzi Translate.lnk"
  Delete "$DESKTOP\Fawzi Translate.lnk"
  Delete "$INSTDIR\Fawzi Translate.exe"
  Delete "$INSTDIR\Fawzi Translate Overlay.exe"
  Delete "$INSTDIR\app.py"
  Delete "$INSTDIR\gpu_engine.py"
  Delete "$INSTDIR\index.html"
  Delete "$INSTDIR\Lisez-moi.txt"
  Delete "$INSTDIR\Desinstaller.exe"
  RMDir /r "$INSTDIR\runtime"
  RMDir /r "$INSTDIR\engine"
  RMDir /r "$INSTDIR\models"
  RMDir "$INSTDIR"
  DeleteRegKey HKCU "${KEY}"
SectionEnd
