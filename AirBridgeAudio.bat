@echo off
title AirBridge Audio
cd /d "%~dp0"

:: If already running on port 8765, avoid duplicate instance
powershell -NoProfile -Command "try { $c = New-Object System.Net.Sockets.TcpClient; $ar = $c.BeginConnect('127.0.0.1', 8765, $null, $null); if ($ar.AsyncWaitHandle.WaitOne(250) -and $c.Connected) { $c.Close(); exit 0 } $c.Close() } catch {} exit 1"
if %errorlevel%==0 (
    if /i "%~1"=="--minimized" exit /b 0
    start "" "http://localhost:8765"
    exit /b 0
)

:: Ensure firewall rule exists (prompts once only if missing)
netsh advfirewall firewall show rule name="AirBridge Audio" >nul 2>&1
if errorlevel 1 (
    powershell -NoProfile -Command "Start-Process netsh -ArgumentList 'advfirewall firewall add rule name=\"AirBridge Audio\" dir=in action=allow protocol=TCP localport=8765 profile=any' -Verb RunAs -Wait"
)

set "ARG1=%~1"
if "%ARG1%"=="" set "ARG1=8765"
start "" /min powershell -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -Command "Add-Type -Path '%~dp0AirBridgeAudio.cs' -ReferencedAssemblies System.Windows.Forms,System.Drawing; [AirBridgeAudio.Program]::Main(@('8765','%ARG1%','--launch=%~f0'))"
