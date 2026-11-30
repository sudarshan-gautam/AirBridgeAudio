# AirBridge Audio

**Author:** Sudarshan Gautam  
**Download Installer & ZIP:** [GitHub Releases (`latest`)](https://github.com/sudarshan-gautam/AirBridgeAudio/releases/latest)

Turn any iPhone or Android phone into a **low-latency USB-C or Wi-Fi audio receiver** for your Windows PC—ideal when a laptop's built-in Bluetooth is broken or missing and you want to stream PC sound to Bluetooth headphones or speakers.

---

## Downloads (Under [Releases](https://github.com/sudarshan-gautam/AirBridgeAudio/releases/latest))
| File | Best For |
| :--- | :--- |
| **`AirBridgeAudio-Setup.exe`** | All-in-one Windows installer (app, icon, firewall rule, optional iPhone USB-C driver, Desktop & Startup shortcuts) |
| **`AirBridgeAudio-Complete.zip`** | Complete ZIP bundle containing `AirBridgeAudio-Setup.exe`, portable `AirBridgeAudio.bat`, and `HOW-TO-RUN.txt` guide |
| **`AirBridgeAudio-Portable.zip`** | Lightweight portable ZIP (for Windows 11 PCs with Smart App Control enabled—run `AirBridgeAudio.bat`) |

---

## Step-by-Step Guide to Run

### 1. Start on Windows PC
* **Installer:** Run **`AirBridgeAudio-Setup.exe`** *(if Windows SmartScreen appears, click **More info → Run anyway**).*
* **Portable / Smart App Control:** Unzip **`AirBridgeAudio-Portable.zip`** (or **`AirBridgeAudio-Complete.zip`**) and double-click **`AirBridgeAudio.bat`**.
* A dark **AirBridge Audio** window will open with a scannable **QR code**. Closing (`×`) minimizes it to the System Tray (`^` near the clock).

### 2. Connect Your Phone & Speaker
1. Pair/connect your **Bluetooth speaker or headphones** to your **phone**.
2. Link your phone to your PC using **either**:
   * **USB-C Cable (Best — `< 1 ms` network & Studio PCM):**
     * **iPhone:** Plug USB-C/Lightning cable into PC, tap **Trust**, turn **Personal Hotspot ON** (`AirBridgeAudio-Setup.exe` installs the Apple USB Ethernet driver automatically).
     * **Android:** Plug USB cable into PC and enable **USB Tethering**.
   * **Wi-Fi (Wireless):** Connect both PC and phone to the same Wi-Fi network (and select **Wi-Fi ADPCM** on the phone page if Wi-Fi is congested).

### 3. Scan QR & Listen
1. Point your phone camera at the **QR code** in AirBridge Audio (make sure the browser opens `http://...`, **not** `https://`).
2. Tap **▶ TAP TO START LIVE AUDIO** (and **Play Test Chime** to test).
3. Keep Windows volume unmuted at **90–100%** (control loudness on your speaker/phone; plug spare earphones into the PC jack if you want PC speakers quiet).
4. **iPhone Tips:** Make sure the side **Silent/Ring** switch is off, and in Safari tap **Share → Add to Home Screen** to keep it separate from Chrome.

---

## Building Locally
Run `Build-Exe.bat` to compile `dist\AirBridgeAudio.exe`, or compile with Inno Setup (`iscc installer.iss`) to generate `dist\AirBridgeAudio-Setup.exe`.
