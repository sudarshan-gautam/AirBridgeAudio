<div align="center">

# AirBridge Audio

**Stream Windows PC audio to any Bluetooth speaker or headphones using your iPhone or Android phone — over USB-C (`< 1 ms`) or Wi-Fi.**

[![Latest Release](https://img.shields.io/github/v/release/sudarshan-gautam/AirBridgeAudio?style=for-the-badge&color=eab308)](https://github.com/sudarshan-gautam/AirBridgeAudio/releases/latest)
[![Platform](https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011-0078D6?style=for-the-badge&logo=windows)](https://github.com/sudarshan-gautam/AirBridgeAudio/releases/latest)
[![License: MIT](https://img.shields.io/badge/License-MIT-34d399?style=for-the-badge)](LICENSE)

[Download Installer (`AirBridgeAudio-Setup.exe`)](https://github.com/sudarshan-gautam/AirBridgeAudio/releases/latest) • [Download Complete ZIP](https://github.com/sudarshan-gautam/AirBridgeAudio/releases/latest) • [Quick Guide (`HOW-TO-RUN.txt`)](HOW-TO-RUN.txt)

</div>

---

## Why AirBridge Audio?

If your **laptop's built-in Bluetooth is broken, missing, or has a cut antenna wire**, or your desktop PC has no Bluetooth adapter, **you don't need to buy extra hardware**—your smartphone already has both Wi-Fi/USB networking and a working Bluetooth radio.

**AirBridge Audio** captures your Windows system audio in real time (WASAPI Loopback at `48 kHz`) and streams it straight to your phone's browser—which then plays it to your **Marshall Emberton, JBL, Sony, Bose, AirPods, or any Bluetooth speaker/headphones**.

* **Zero App Store install on your phone:** Works directly in Safari or Chrome—just scan the QR code.
* **No paid subscriptions or ads:** 100% free, open-source, runs locally on your PC.
* **Lossless Studio PCM over USB-C:** Plug your iPhone or Android phone in via USB-C for `< 1 ms` network latency and crystal-clear `48 kHz` 16-bit stereo sound.
* **Compressed ADPCM for Wi-Fi:** Automatically supports `48 kHz` IMA-ADPCM (`~390 kbps`) for smooth streaming over Wi-Fi.

---

## How It Works

```mermaid
flowchart LR
    PC["Windows PC Audio (WASAPI 48 kHz)"] -->|"USB-C (< 1 ms) or Wi-Fi"| Phone["iPhone / Android Browser (WebSocket + WebAudio)"]
    Phone -->|"Phone Bluetooth"| Speaker["Any Bluetooth Speaker / Headphones"]
```

---

## Features

| Feature | Details |
| :--- | :--- |
| **Windows System-Tray App** | Runs quietly near the Windows clock with a dark QR dashboard, live audio meter, and **Start with Windows** toggle |
| **Scannable QR Code** | Point your phone camera at the screen—no need to type IP addresses |
| **Auto iPhone USB-C Driver** | Installer checks and installs Apple's official USB Ethernet tethering driver automatically |
| **Auto Firewall Rule** | Automatically opens TCP port `8765` during installation |
| **Dual Audio Codecs** | **Studio PCM** (uncompressed 48 kHz stereo over USB-C) & **Wi-Fi ADPCM** (compact packets for 2.4 GHz Wi-Fi) |
| **Latency & Lock-Screen Modes** | Switch between **Min (~14ms)**, **Tight (~45ms)**, **Smooth (~75ms)**, and **Lock-Screen WAV** |

---

## Quick Start

### 1. Install on Windows
* **Recommended:** Download **`AirBridgeAudio-Setup.exe`** (or **`AirBridgeAudio-Complete.zip`**) from **[Releases](https://github.com/sudarshan-gautam/AirBridgeAudio/releases/latest)**.
  * *If Windows SmartScreen shows "Windows protected your PC", click **More info → Run anyway**.*
* **Windows 11 Smart App Control Alternative:** Unzip **`AirBridgeAudio-Portable.zip`** and double-click **`AirBridgeAudio.bat`**.

### 2. Connect Phone & Speaker
1. Connect your **Bluetooth speaker or headphones** to your **phone** via Bluetooth.
2. Connect your phone to your Windows PC:
   * **USB-C Cable (Best Quality & Lowest Latency):**
     * **iPhone:** Plug USB-C/Lightning cable into PC, tap **Trust**, turn **Personal Hotspot ON**.
     * **Android:** Plug USB cable into PC and enable **USB Tethering**.
   * **Wi-Fi:** Connect both PC and phone to the same Wi-Fi network.

### 3. Scan QR & Listen
1. Scan the **QR code** shown in **AirBridge Audio** using your phone's camera *(make sure the address starts with `http://`, not `https://`)*.
2. Tap **▶ TAP TO START LIVE AUDIO** (and **Play Test Chime** on PC to verify).

---

## Helpful Tips & FAQ

* **Windows Volume:** Keep Windows playback volume unmuted at **90–100%** and adjust loudness on your Bluetooth speaker or phone. *(If you mute Windows, WASAPI loopback goes silent too—plug spare earphones into the PC jack if you want laptop speakers silent.)*
* **iPhone Sound Switch:** Make sure the side **Silent/Ring** switch is not muted when using low-latency WebAudio mode.
* **Keep Playing While Browsing on iPhone:** Open the link in **Safari**, tap **Share → Add to Home Screen** so AirBridge runs as its own separate Home Screen app icon independent from Chrome.
* **Video Lip-Sync:** All Bluetooth speakers (such as Marshall Emberton, JBL, etc.) have an unavoidable ~120–180 ms internal Bluetooth audio buffer. For movies in **VLC**, press **`J`** a few times (`-150 ms` to `-200 ms`) to match video and speaker audio cleanly.

---

## Building from Source

Requires Windows 10/11 (.NET Framework 4.x `csc.exe` is already built into Windows):
```bat
Build-Exe.bat
```
To build the Windows installer (`AirBridgeAudio-Setup.exe`), install [Inno Setup 6](https://jrsoftware.org/isinfo.php) and run:
```bat
iscc installer.iss
```

---

## Author & License

Created by **Sudarshan Gautam** — released under the [MIT License](LICENSE).
