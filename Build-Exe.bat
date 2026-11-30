@echo off
cd /d "%~dp0"
echo Compiling standalone AirBridgeAudio.exe...
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /optimize+ /target:winexe /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /out:"%~dp0AirBridgeAudio.exe" "%~dp0AirBridgeAudio.cs"
if errorlevel 1 (
    echo Build failed!
    pause
    exit /b 1
)
echo Built AirBridgeAudio.exe successfully!
echo Note: For public distribution on Windows 11 (Smart App Control), sign AirBridgeAudio.exe with a Code Signing certificate or package as MSIX for Microsoft Store.
pause
