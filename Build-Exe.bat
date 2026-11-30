@echo off
cd /d "%~dp0"
if not exist dist mkdir dist
echo Compiling AirBridgeAudio.exe with icon...
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /optimize+ /target:winexe /win32icon:"%~dp0app.ico" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /out:"%~dp0dist\AirBridgeAudio.exe" "%~dp0AirBridgeAudio.cs"
if errorlevel 1 (
    echo Build failed!
    pause
    exit /b 1
)
echo Built dist\AirBridgeAudio.exe successfully!
pause
