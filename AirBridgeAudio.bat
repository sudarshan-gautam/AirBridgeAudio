@echo off
title AirBridge Audio
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -Command "Add-Type -Path '%~dp0AirBridgeAudio.cs' -ReferencedAssemblies System.Windows.Forms,System.Drawing; [AirBridgeAudio.Program]::Main(@('8765','--launch=%~f0'))"
