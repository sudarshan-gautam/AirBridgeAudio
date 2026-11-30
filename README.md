# AirBridge Audio

**Author:** Sudarshan Gautam  
**Download Installer & EXE:** [GitHub Releases](https://github.com/sudarshan-gautam/AirBridgeAudio/releases/latest)

Turn any iPhone or Android phone into a **low-latency wireless or USB-C audio receiver** for your Windows PC—ideal when a laptop's built-in Bluetooth is broken or missing and you want to stream PC sound to Bluetooth headphones or speakers.

## Features
- **Windows Desktop & System-Tray App:** Live PC audio level meter, network IP selector (USB-C / Wi-Fi), one-click **Start with Windows**, **Allow Firewall**, and **Play Test Chime**.
- **Built-in Scannable QR Code:** Scan with your phone camera—no typing IP addresses.
- **Studio PCM over USB-C (`< 1 ms` network):** Uncompressed 48 kHz 16-bit stereo PCM via iPhone USB-C Personal Hotspot (`Apple Mobile Device Ethernet`) or LAN.
- **ADPCM Compression for Wi-Fi:** 48 kHz IMA-ADPCM (`~390 kbps`) keeps packets small on 2.4 GHz Wi-Fi.
- **Background Playback Support:** Uses `navigator.audioSession = 'playback'`, native `AudioBufferSourceNode` scheduling, and an optional background keep-alive toggle (`BG: ON/OFF`) + Lock-Screen WAV stream.

## Download & Install
1. Go to **[Releases](https://github.com/sudarshan-gautam/AirBridgeAudio/releases/latest)** and download **`AirBridgeAudio-Setup.exe`** (or `AirBridgeAudio-Portable.zip`).
2. Connect your phone to your Bluetooth speaker or headphones.
3. Connect your phone and PC to the same Wi-Fi, **or** plug in via USB-C with Personal Hotspot enabled.
4. Scan the QR code shown in **AirBridge Audio** on your phone and tap **TAP TO START LIVE AUDIO**.

> **Windows 11 Note:** If Windows Smart App Control blocks an unsigned `.exe` download, run **`AirBridgeAudio.bat`** from the source/portable ZIP instead.

## Building Locally
Run `Build-Exe.bat` to create `dist\AirBridgeAudio.exe`, or compile with Inno Setup (`iscc installer.iss`) to generate `dist\AirBridgeAudio-Setup.exe`.
