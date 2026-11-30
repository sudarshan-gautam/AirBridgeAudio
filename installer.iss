[Setup]
AppId={{7B2E4C9A-18D4-4E83-A1C9-6F38D24E5B11}
AppName=AirBridge Audio
AppVersion=1.0.3
AppPublisher=Sudarshan Gautam
AppPublisherURL=https://github.com/sudarshan-gautam/AirBridgeAudio
SetupIconFile=app.ico
DefaultDirName={autopf}\AirBridge Audio
DefaultGroupName=AirBridge Audio
AllowNoIcons=yes
LicenseFile=LICENSE
OutputDir=dist
OutputBaseFilename=AirBridgeAudio-Setup
Compression=lzma
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=admin
UninstallDisplayIcon={app}\app.ico

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"
Name: "startup"; Description: "Start AirBridge Audio automatically when Windows starts"; GroupDescription: "Startup:"
Name: "iphonedriver"; Description: "Install Apple iPhone USB-C Ethernet driver (for wired iPhone audio)"; GroupDescription: "Drivers:"

[Files]
Source: "dist\AirBridgeAudio.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "AirBridgeAudio.cs"; DestDir: "{app}"; Flags: ignoreversion
Source: "AirBridgeAudio.bat"; DestDir: "{app}"; Flags: ignoreversion
Source: "Setup-Drivers.ps1"; DestDir: "{app}"; Flags: ignoreversion
Source: "app.ico"; DestDir: "{app}"; Flags: ignoreversion
Source: "README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "HOW-TO-RUN.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "LICENSE"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\AirBridge Audio"; Filename: "{app}\AirBridgeAudio.bat"; IconFilename: "{app}\app.ico"
Name: "{autodesktop}\AirBridge Audio"; Filename: "{app}\AirBridgeAudio.bat"; IconFilename: "{app}\app.ico"; Tasks: desktopicon
Name: "{userstartup}\AirBridge Audio"; Filename: "{app}\AirBridgeAudio.bat"; Parameters: "--minimized"; IconFilename: "{app}\app.ico"; Tasks: startup

[Run]
Filename: "netsh.exe"; Parameters: "advfirewall firewall delete rule name=""AirBridge Audio"""; Flags: runhidden waituntilterminated
Filename: "netsh.exe"; Parameters: "advfirewall firewall add rule name=""AirBridge Audio"" dir=in action=allow protocol=TCP localport=8765 profile=any"; Flags: runhidden waituntilterminated
Filename: "powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\Setup-Drivers.ps1"""; StatusMsg: "Checking and installing iPhone USB-C Ethernet driver..."; Flags: waituntilterminated; Tasks: iphonedriver
Filename: "{app}\AirBridgeAudio.bat"; Description: "{cm:LaunchProgram,AirBridge Audio}"; Flags: nowait postinstall skipifsilent shellexec

[UninstallRun]
Filename: "taskkill.exe"; Parameters: "/f /im AirBridgeAudio.exe"; Flags: runhidden; RunOnceId: "KillAirBridge"
Filename: "netsh.exe"; Parameters: "advfirewall firewall delete rule name=""AirBridge Audio"""; Flags: runhidden; RunOnceId: "DelFwAirBridge"
