Unicode True
!include "LogicLib.nsh"
!include "FileFunc.nsh"
!include "x64.nsh"
!include "WinVer.nsh"
Name "Rovunet"
!ifndef REVIEW_VERSION
!define REVIEW_VERSION "0.1.1-preview.1"
!endif
OutFile "${OUTPUT}"
RequestExecutionLevel user
SilentInstall silent
; Independent deflate streams avoid replaying the payload for registration.
SetCompressor zlib
Var RegisterOnly
Var DesktopChoice
Var AllUsers
Var TestInstall
Var AppKey
Var AppTitle
Function .onInit
  ${IfNot} ${RunningX64}
    SetErrorLevel 30
    Quit
  ${EndIf}
  ${IfNot} ${AtLeastWin10}
    SetErrorLevel 30
    Quit
  ${EndIf}
  ReadRegStr $0 HKLM "SOFTWARE\Microsoft\Windows NT\CurrentVersion" "CurrentBuildNumber"
  ; Windows 10 1809 (build 17763) is the floor for the bundled .NET 10 runtime,
  ; the same floor the app, the agent and the setup window use.
  IntCmp $0 17763 supported unsupported supported
  unsupported:
    SetErrorLevel 30
    Quit
  supported:
  SetRegView 64
  ${GetParameters} $0
  ${GetOptions} $0 "/REGISTER=" $RegisterOnly
  ${GetOptions} $0 "/DESKTOP=" $DesktopChoice
  ${GetOptions} $0 "/ALLUSERS=" $AllUsers
  ${GetOptions} $0 "/TEST=" $TestInstall
  StrCpy $AppKey "Rovunet"
  StrCpy $AppTitle "Rovunet"
  ${If} $TestInstall == "1"
    StrCpy $AppKey "RovunetInstallerTest"
    StrCpy $AppTitle "Rovunet Installer Test"
  ${EndIf}
  ${If} $RegisterOnly != "1"
    IfFileExists "$INSTDIR\*.*" 0 fresh
    SetErrorLevel 31
    Quit
  ${EndIf}
  fresh:
FunctionEnd
Section
  ${If} $RegisterOnly != "1"
    SetOutPath "$INSTDIR"
    ClearErrors
    !ifdef INDEXED_PAYLOAD
      File "${STAGING}\review-install.marker"
    !else
      File /r "${STAGING}\*"
    !endif
    IfErrors failed
    WriteUninstaller "$INSTDIR\Uninstall.exe"
    IfErrors failed
    SetErrorLevel 0
    Goto done
  ${EndIf}
  FileOpen $0 "$INSTDIR\review-install.marker" r
  IfErrors failed
  FileRead $0 $1
  FileClose $0
  StrCmp $1 "Rovunet-Windows" 0 failed
  ${If} $AllUsers == "1"
    SetShellVarContext all
  ${Else}
    SetShellVarContext current
  ${EndIf}
  ; TUN mode needs the privileged network service. Optional: if policy blocks
  ; the service, the app still installs and can install it later from Settings.
  System::Call 'shell32::IsUserAnAdmin()i.r0'
  ${If} $0 != 0
    IfFileExists "$INSTDIR\Rovunet.NetworkBroker.exe" 0 service_ready
    ExecWait '$\"$INSTDIR\Rovunet.NetworkBroker.exe$\" --install-service' $0
    service_ready:
  ${EndIf}
  ClearErrors
  CreateDirectory "$SMPROGRAMS\$AppTitle"
  CreateShortcut "$SMPROGRAMS\$AppTitle\Rovunet.lnk" "$INSTDIR\Rovunet.exe"
  CreateShortcut "$SMPROGRAMS\$AppTitle\Uninstall.lnk" "$INSTDIR\Uninstall.exe"
  ${If} $DesktopChoice == "1"
    CreateShortcut "$DESKTOP\$AppTitle.lnk" "$INSTDIR\Rovunet.exe"
  ${EndIf}
  ${If} $AllUsers == "1"
    WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\$AppKey" "DisplayName" "$AppTitle"
    WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\$AppKey" "InstallLocation" "$INSTDIR"
    WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\$AppKey" "UninstallString" '$\"$INSTDIR\Uninstall.exe$\"'
    WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\$AppKey" "DisplayVersion" "${REVIEW_VERSION}"
  ${Else}
    WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\$AppKey" "DisplayName" "$AppTitle"
    WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\$AppKey" "InstallLocation" "$INSTDIR"
    WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\$AppKey" "UninstallString" '$\"$INSTDIR\Uninstall.exe$\"'
    WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\$AppKey" "DisplayVersion" "${REVIEW_VERSION}"
  ${EndIf}
  IfErrors failed
  SetErrorLevel 0
  Goto done
  failed:
  SetErrorLevel 32
  done:
SectionEnd
Function un.onInit
  SetRegView 64
  FileOpen $0 "$INSTDIR\review-install.marker" r
  IfErrors refused
  FileRead $0 $1
  FileClose $0
  StrCmp $1 "Rovunet-Windows" 0 refused
  StrCpy $AppKey "Rovunet"
  StrCpy $AppTitle "Rovunet"
  FileOpen $0 "$INSTDIR\.install-id" r
  IfErrors scope
  FileRead $0 $1
  FileClose $0
  ${If} $1 == "1"
    StrCpy $AppKey "RovunetInstallerTest"
    StrCpy $AppTitle "Rovunet Installer Test"
  ${EndIf}
  scope:
  StrCpy $AllUsers "0"
  FileOpen $0 "$INSTDIR\.install-scope" r
  IfErrors scope_ready
  FileRead $0 $AllUsers
  FileClose $0
  scope_ready:
  ${If} $AllUsers == "1"
    System::Call 'shell32::IsUserAnAdmin()i.r0'
    ${If} $0 == 0
      ; Program Files is not writable by the interactive user. Check our
      ; desktop without requesting write access until after elevation.
      IfFileExists "$INSTDIR\Rovunet.exe" 0 user_desktop_closed
      ClearErrors
      ExecWait '$\"$INSTDIR\Rovunet.exe$\" --uninstall-check-desktop' $0
      IfErrors refused
      StrCmp $0 0 user_desktop_closed refused
      user_desktop_closed:
      Call un.RecoverProxy
      IfErrors refused
      ClearErrors
      ExecShellWait "runas" "$EXEPATH" "/S _?=$INSTDIR" SW_SHOWNORMAL $0
      IfErrors refused
      SetErrorLevel $0
      Quit
    ${EndIf}
    SetShellVarContext all
  ${Else}
    SetShellVarContext current
  ${EndIf}
  Return
  refused:
  SetErrorLevel 33
  Quit
FunctionEnd
Function un.CheckDesktopClosed
  ClearErrors
  IfFileExists "$INSTDIR\Rovunet.exe" 0 desktop_closed
  System::Call 'kernel32::CreateFileW(w "$INSTDIR\Rovunet.exe", i 0x40000000, i 0, p 0, i 3, i 128, p 0)p.r0'
  StrCmp $0 -1 desktop_open
  System::Call 'kernel32::CloseHandle(p r0)'
  desktop_closed:
  Return
  desktop_open:
  SetErrors
FunctionEnd
Function un.RecoverProxy
  ClearErrors
  IfFileExists "$LOCALAPPDATA\Rovunet\proxy-recovery.dpapi" 0 recovery_done
    ; This read-only command never starts an Agent or changes the current proxy.
    ; A journal belonging to another installation must remain untouched.
    ExecWait '$\"$INSTDIR\Rovunet.exe$\" --uninstall-recovery-scope' $0
    ${If} $0 == 0
      Goto recovery_done
    ${EndIf}
    ${If} $0 != 10
      Goto refused
    ${EndIf}
    System::Call 'shell32::IsUserAnAdmin()i.r0'
    ${If} $0 != 0
      Goto refused
    ${EndIf}
    ExecWait '$\"$INSTDIR\Rovunet.exe$\" --recover-silent' $0
    ${If} $0 != 0
      Goto refused
    ${EndIf}
  recovery_done:
  ClearErrors
  Return
  refused:
  SetErrors
FunctionEnd
Section "Uninstall"
  ; Release the installation directory before deleting an empty tree.
  SetOutPath "$TEMP"
  ; Refuse before touching the proxy or network service if the desktop is open.
  Call un.CheckDesktopClosed
  IfErrors refused
  Call un.RecoverProxy
  IfErrors refused
  ; Stop the network service and release any live TUN session before its files
  ; are removed; the service refuses to delete itself while protection is active.
  IfFileExists "$INSTDIR\Rovunet.NetworkBroker.exe" 0 service_removed
    ClearErrors
    ExecWait '$\"$INSTDIR\Rovunet.NetworkBroker.exe$\" --remove-service' $0
    IfErrors refused
    ${If} $0 != 0
      Goto refused
    ${EndIf}
  service_removed:
  ; The running service can hold the broker and shared runtime files open.
  ; Check the complete payload only after the broker has released them.
  !include "${PREFLIGHT_MANIFEST}"
  ClearErrors
  Delete "$INSTDIR\Rovunet.exe"
  IfErrors refused
  !include "${DELETE_MANIFEST}"
  Delete "$INSTDIR\.install-scope"
  Delete "$INSTDIR\.install-id"
  Delete "$INSTDIR\review-install.marker"
  Delete "$INSTDIR\Uninstall.exe"
  ; The final antivirus image handle can outlive the just-exited broker.
  ; Retry only an empty directory. Never recurse into user-created files.
  StrCpy $2 10
  retry_empty:
    ClearErrors
    RMDir "$INSTDIR"
    IfFileExists "$INSTDIR\*.*" 0 after_empty
    IntOp $2 $2 - 1
    IntCmp $2 0 after_empty
    Sleep 250
    Goto retry_empty
  after_empty:
  ClearErrors
  Delete "$SMPROGRAMS\$AppTitle\Rovunet.lnk"
  Delete "$SMPROGRAMS\$AppTitle\Uninstall.lnk"
  RMDir "$SMPROGRAMS\$AppTitle"
  Delete "$DESKTOP\$AppTitle.lnk"
  ${If} $AllUsers == "1"
    ReadRegStr $0 HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\$AppKey" "InstallLocation"
    ${If} $0 == $INSTDIR
      DeleteRegKey HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\$AppKey"
    ${EndIf}
  ${Else}
    ReadRegStr $0 HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\$AppKey" "InstallLocation"
    ${If} $0 == $INSTDIR
      DeleteRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\$AppKey"
    ${EndIf}
  ${EndIf}
  SetErrorLevel 0
  Goto done
  refused:
  IfSilent +2
    MessageBox MB_OK "Close Rovunet and use its proxy recovery before uninstalling."
  SetErrorLevel 33
  done:
SectionEnd

