; Grapple Mod Pack — NSIS Installer
; Packages the full game + mod pre-installed as standalone (no Steam needed)

!include "MUI2.nsh"

; ============ CONFIG ============
Name "Grapple Mod Pack"
OutFile "C:\grapple-mod\GrappleModSetup.exe"
InstallDir "$PROGRAMFILES\GrappleMod"
RequestExecutionLevel admin
SetCompressor /SOLID lzma
SetCompressorDictSize 64

; ============ UI ============
!define MUI_ICON "${NSISDIR}\Contrib\Graphics\Icons\modern-install.ico"
!define MUI_UNICON "${NSISDIR}\Contrib\Graphics\Icons\modern-uninstall.ico"
!define MUI_ABORTWARNING
!define MUI_WELCOMEPAGE_TITLE "Grapple Mod Pack Installer"
!define MUI_WELCOMEPAGE_TEXT "This will install Grapple with the full mod pack:$\r$\n$\r$\n- Mod Menu (F2) — Graphics, shaders, lighting, gameplay tweaks$\r$\n- City Mode — Open world city with buildings$\r$\n- Triple Grapple — LMB / RMB / Middle Click$\r$\n- Arm & Fist Models with animations$\r$\n- Speed HUD & more$\r$\n$\r$\nClick Next to continue."

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "English"

; ============ INSTALL ============
Section "Install"
    SetOutPath "$INSTDIR"

    ; Copy all game + mod files from staged folder
    File /r "C:\grapple-mod\installer-stage\*.*"

    ; Create uninstaller
    WriteUninstaller "$INSTDIR\Uninstall.exe"

    ; Start Menu shortcuts
    CreateDirectory "$SMPROGRAMS\Grapple Mod Pack"
    CreateShortcut "$SMPROGRAMS\Grapple Mod Pack\Grapple.lnk" "$INSTDIR\Grapple.exe"
    CreateShortcut "$SMPROGRAMS\Grapple Mod Pack\Uninstall.lnk" "$INSTDIR\Uninstall.exe"

    ; Desktop shortcut
    CreateShortcut "$DESKTOP\Grapple Mod.lnk" "$INSTDIR\Grapple.exe"

    ; Registry for Add/Remove Programs
    WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\GrappleModPack" "DisplayName" "Grapple Mod Pack"
    WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\GrappleModPack" "UninstallString" '"$INSTDIR\Uninstall.exe"'
    WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\GrappleModPack" "InstallLocation" "$INSTDIR"
    WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\GrappleModPack" "Publisher" "Grapple Mod"
    WriteRegDWORD HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\GrappleModPack" "NoModify" 1
    WriteRegDWORD HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\GrappleModPack" "NoRepair" 1
SectionEnd

; ============ UNINSTALL ============
Section "Uninstall"
    ; Remove files
    RMDir /r "$INSTDIR"

    ; Remove shortcuts
    Delete "$DESKTOP\Grapple Mod.lnk"
    RMDir /r "$SMPROGRAMS\Grapple Mod Pack"

    ; Remove registry
    DeleteRegKey HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\GrappleModPack"
SectionEnd
