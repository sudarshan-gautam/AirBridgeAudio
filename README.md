# AirBridge Audio

Turn any iPhone or Android phone into a **low-latency wireless (or USB-C) audio receiver** for your Windows PC—ideal when a laptop's built-in Bluetooth is broken or missing and you want to stream PC sound to Bluetooth headphones or speakers.

## Features
- **System-Tray App + Built-in QR Code:** Scan the QR code with your phone camera—no typing IP addresses.
- **Studio PCM over USB-C (`< 1 ms` network):** Uncompressed 48 kHz 16-bit stereo PCM via iPhone USB-C Personal Hotspot (`Apple Mobile Device Ethernet`) or local LAN.
- **ADPCM Compression for Wi-Fi:** 48 kHz IMA-ADPCM (`~390 kbps`) keeps packets small on slower 2.4 GHz Wi-Fi.
- **iOS Background Audio Keep-Alive:** Keeps playback running on iPhone when switching apps or locking the screen (as long as the browser app isn't force-closed).
- **Zero External Dependencies:** Pure C# (.NET Framework 4.x) + WASAPI Loopback + WebSocket/WebAudio.

## Quick Run (Windows 11 Safe Mode)
Double-click `AirBridgeAudio.bat` (runs via signed Windows PowerShell so Windows 11 Smart App Control won't block an unsigned binary).

1. Click **Allow Firewall (Port 8765)** inside the tray window (one-time).
2. Connect your phone to your Bluetooth speaker/headphones.
3. Connect your phone to the same Wi-Fi (or plug in via USB-C with Personal Hotspot enabled).
4. Scan the QR code shown in AirBridge Audio and tap **TAP TO START LIVE AUDIO**.

## Building & Publishing Online for Anyone to Install
Run `Build-Exe.bat` to compile `AirBridgeAudio.exe`.

> **Important for public release:** Windows 11 Smart App Control and SmartScreen block unsigned `.exe` downloads. Before publishing online for general users:
> 1. Sign `AirBridgeAudio.exe` using a **Windows Code Signing** certificate (e.g., Azure Trusted Signing), **or**
> 2. Package it as an **MSIX** and publish to the **Microsoft Store** (Microsoft signs it automatically).
