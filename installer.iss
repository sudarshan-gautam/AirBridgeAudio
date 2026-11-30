[Setup]
AppId={{7B2E4C9A-18D4-4E83-A1C9-6F38D24E5B11}
AppName=AirBridge Audio
AppVersion=1.0.1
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
UninstallDisplayIcon={app}\AirBridgeAudio.exe

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"
Name: "startup"; Description: "Start AirBridge Audio automatically with Windows"; GroupDescription: "Startup:"

[Files]
Source: "dist\AirBridgeAudio.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "LICENSE"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\AirBridge Audio"; Filename: "{app}\AirBridgeAudio.exe"
Name: "{autodesktop}\AirBridge Audio"; Filename: "{app}\AirBridgeAudio.exe"; Tasks: desktopicon
Name: "{userstartup}\AirBridge Audio"; Filename: "{app}\AirBridgeAudio.exe"; Parameters: "--minimized"; Tasks: startup

[Run]
Filename: "netsh.exe"; Parameters: "advfirewall firewall delete rule name=""AirBridge Audio"""; Flags: runhidden waituntilterminated
Filename: "netsh.exe"; Parameters: "advfirewall firewall add rule name=""AirBridge Audio"" dir=in action=allow protocol=TCP localport=8765 profile=any"; Flags: runhidden waituntilterminated
Filename: "{app}\AirBridgeAudio.exe"; Description: "{cm:LaunchProgram,AirBridge Audio}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "taskkill.exe"; Parameters: "/f /im AirBridgeAudio.exe"; Flags: runhidden; RunOnceId: "KillAirBridge"
Filename: "netsh.exe"; Parameters: "advfirewall firewall delete rule name=""AirBridge Audio"""; Flags: runhidden; RunOnceId: "DelFwAirBridge"
