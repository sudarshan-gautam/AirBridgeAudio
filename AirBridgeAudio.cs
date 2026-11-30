using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("AirBridge Audio")]
[assembly: AssemblyDescription("Low-latency Windows PC to Phone Bluetooth Audio Bridge")]
[assembly: AssemblyProduct("AirBridge Audio")]
[assembly: AssemblyCompany("Sudarshan Gautam")]
[assembly: AssemblyCopyright("Copyright (c) 2026 Sudarshan Gautam")]
[assembly: AssemblyVersion("1.0.3.0")]
[assembly: AssemblyFileVersion("1.0.3.0")]

namespace AirBridgeAudio
{
    #region WASAPI COM Interop
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    internal class MMDeviceEnumeratorComObject { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDeviceEnumerator
    {
        int EnumAudioEndpoints(int dataFlow, int dwStateMask, out IntPtr ppDevices);
        int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppEndpoint);
        int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string pwstrId, out IMMDevice ppDevice);
        int RegisterEndpointNotificationCallback(IntPtr pClient);
        int UnregisterEndpointNotificationCallback(IntPtr pClient);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDevice
    {
        int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
        int OpenPropertyStore(int stgmAccess, out IntPtr ppProperties);
        int GetId([MarshalAs(UnmanagedType.LPWStr)] out string ppstrId);
        int GetState(out int pdwState);
    }

    [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioClient
    {
        int Initialize(int ShareMode, uint StreamFlags, long hnsBufferDuration, long hnsPeriodicity, IntPtr pFormat, IntPtr AudioSessionGuid);
        int GetBufferSize(out uint pNumBufferFrames);
        int GetStreamLatency(out long phnsLatency);
        int GetCurrentPadding(out uint pNumPaddingFrames);
        int IsFormatSupported(int ShareMode, IntPtr pFormat, out IntPtr ppClosestMatch);
        int GetMixFormat(out IntPtr ppDeviceFormat);
        int GetDevicePeriod(out long phnsDefaultDevicePeriod, out long phnsMinimumDevicePeriod);
        int Start();
        int Stop();
        int Reset();
        int SetEventHandle(IntPtr eventHandle);
        int GetService(ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppv);
    }

    [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioCaptureClient
    {
        int GetBuffer(out IntPtr ppData, out uint pNumFramesToRead, out uint pdwFlags, out ulong pu64DevicePosition, out ulong pu64QPCPosition);
        int ReleaseBuffer(uint NumFramesRead);
        int GetNextPacketSize(out uint pNumFramesInNextPacket);
    }

    [ComImport, Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioRenderClient
    {
        int GetBuffer(uint NumFramesRequested, out IntPtr ppData);
        int ReleaseBuffer(uint NumFramesWritten, uint dwFlags);
    }
    #endregion

    internal class ClientSink
    {
        public int Id;
        public bool IsWebSocket;
        public bool UseAdpcm;
        public NetworkStream Stream;
        public BlockingCollection<byte[]> Queue;
        public volatile bool Alive = true;

        public ClientSink(bool isWebSocket, bool useAdpcm)
        {
            IsWebSocket = isWebSocket;
            UseAdpcm = useAdpcm;
            Queue = new BlockingCollection<byte[]>(isWebSocket ? 8 : 16);
        }
    }

    /// <summary>
    /// Minimal pure-C# QR Code Version 3-L (29x29) encoder for URLs up to 53 ASCII bytes.
    /// </summary>
    internal static class QrCodeGenerator
    {
        private static readonly byte[] GfExp = new byte[512];
        private static readonly byte[] GfLog = new byte[256];

        static QrCodeGenerator()
        {
            int x = 1;
            for (int i = 0; i < 255; i++)
            {
                GfExp[i] = (byte)x;
                GfLog[x] = (byte)i;
                x <<= 1;
                if ((x & 0x100) != 0) x ^= 0x11d;
            }
            for (int i = 255; i < 512; i++) GfExp[i] = GfExp[i - 255];
        }

        private static byte GfMul(byte a, byte b)
        {
            if (a == 0 || b == 0) return 0;
            return GfExp[GfLog[a] + GfLog[b]];
        }

        public static bool[,] EncodeUrl(string text)
        {
            byte[] data = Encoding.ASCII.GetBytes(text);
            if (data.Length > 53) Array.Resize(ref data, 53);

            // Version 3-L: 55 data codewords, 15 EC codewords, 29x29 matrix
            const int size = 29;
            const int dataCodewords = 55;
            const int ecCodewords = 15;

            List<int> bits = new List<int>(dataCodewords * 8);
            AddBits(bits, 0x4, 4); // Byte mode
            AddBits(bits, data.Length, 8);
            foreach (byte b in data) AddBits(bits, b, 8);
            AddBits(bits, 0, Math.Min(4, dataCodewords * 8 - bits.Count));
            while (bits.Count % 8 != 0) bits.Add(0);

            byte[] codewords = new byte[dataCodewords + ecCodewords];
            for (int i = 0; i < bits.Count / 8; i++)
            {
                int val = 0;
                for (int b = 0; b < 8; b++) val = (val << 1) | bits[i * 8 + b];
                codewords[i] = (byte)val;
            }
            for (int i = bits.Count / 8, p = 0; i < dataCodewords; i++, p++)
                codewords[i] = (p % 2 == 0) ? (byte)0xEC : (byte)0x11;

            // Compute Reed-Solomon generator polynomial of degree 15
            byte[] gen = new byte[ecCodewords + 1];
            gen[0] = 1;
            for (int i = 0; i < ecCodewords; i++)
            {
                byte[] next = new byte[ecCodewords + 1];
                for (int j = 0; j <= i; j++)
                {
                    next[j] ^= gen[j];
                    next[j + 1] ^= GfMul(gen[j], GfExp[i]);
                }
                gen = next;
            }

            byte[] rem = new byte[ecCodewords];
            for (int i = 0; i < dataCodewords; i++)
            {
                byte factor = (byte)(codewords[i] ^ rem[0]);
                Array.Copy(rem, 1, rem, 0, ecCodewords - 1);
                rem[ecCodewords - 1] = 0;
                for (int j = 0; j < ecCodewords; j++)
                    rem[j] ^= GfMul(gen[j + 1], factor);
            }
            Array.Copy(rem, 0, codewords, dataCodewords, ecCodewords);

            bool[,] modules = new bool[size, size];
            bool[,] isFunc = new bool[size, size];

            PlaceFinder(modules, isFunc, 0, 0);
            PlaceFinder(modules, isFunc, size - 7, 0);
            PlaceFinder(modules, isFunc, 0, size - 7);
            PlaceAlignment(modules, isFunc, 22, 22);

            for (int i = 8; i < size - 8; i++)
            {
                bool dark = (i % 2 == 0);
                modules[6, i] = dark; isFunc[6, i] = true;
                modules[i, 6] = dark; isFunc[i, 6] = true;
            }
            modules[4 * 3 + 9, 8] = true; isFunc[4 * 3 + 9, 8] = true;

            // Reserve format info areas
            for (int i = 0; i < 9; i++)
            {
                if (i != 6) { isFunc[8, i] = true; isFunc[i, 8] = true; }
            }
            for (int i = size - 8; i < size; i++)
            {
                isFunc[8, i] = true; isFunc[i, 8] = true;
            }

            // Zigzag data placement
            int bitIdx = 0;
            int totalBits = codewords.Length * 8;
            for (int right = size - 1; right >= 1; right -= 2)
            {
                if (right == 6) right = 5;
                for (int vert = 0; vert < size; vert++)
                {
                    int y = ((right + 1) & 2) == 0 ? size - 1 - vert : vert;
                    for (int j = 0; j < 2; j++)
                    {
                        int x = right - j;
                        if (!isFunc[y, x])
                        {
                            bool bit = false;
                            if (bitIdx < totalBits)
                                bit = ((codewords[bitIdx >> 3] >> (7 - (bitIdx & 7))) & 1) != 0;
                            bitIdx++;
                            // Mask 0: (x + y) % 2 == 0
                            if (((x + y) & 1) == 0) bit = !bit;
                            modules[y, x] = bit;
                        }
                    }
                }
            }

            // Format info for EC Level L (01) + Mask 0 (000) -> 0x77C4
            int fmt = 0x77C4;
            for (int i = 0; i <= 5; i++) modules[8, i] = ((fmt >> i) & 1) != 0;
            modules[8, 7] = ((fmt >> 6) & 1) != 0;
            modules[8, 8] = ((fmt >> 7) & 1) != 0;
            modules[7, 8] = ((fmt >> 8) & 1) != 0;
            for (int i = 9; i < 15; i++) modules[14 - i, 8] = ((fmt >> i) & 1) != 0;
            for (int i = 0; i < 8; i++) modules[size - 1 - i, 8] = ((fmt >> i) & 1) != 0;
            for (int i = 8; i < 15; i++) modules[8, size - 15 + i] = ((fmt >> i) & 1) != 0;

            return modules;
        }

        private static void AddBits(List<int> list, int val, int len)
        {
            for (int i = len - 1; i >= 0; i--) list.Add((val >> i) & 1);
        }

        private static void PlaceFinder(bool[,] m, bool[,] f, int r, int c)
        {
            for (int dy = -1; dy <= 7; dy++)
            {
                for (int dx = -1; dx <= 7; dx++)
                {
                    int y = r + dy, x = c + dx;
                    if (y < 0 || y >= m.GetLength(0) || x < 0 || x >= m.GetLength(1)) continue;
                    bool dark = (dy >= 0 && dy <= 6 && dx >= 0 && dx <= 6) &&
                                (dy == 0 || dy == 6 || dx == 0 || dx == 6 || (dy >= 2 && dy <= 4 && dx >= 2 && dx <= 4));
                    m[y, x] = dark;
                    f[y, x] = true;
                }
            }
        }

        private static void PlaceAlignment(bool[,] m, bool[,] f, int cr, int cc)
        {
            for (int dy = -2; dy <= 2; dy++)
                for (int dx = -2; dx <= 2; dx++)
                {
                    m[cr + dy, cc + dx] = (Math.Max(Math.Abs(dy), Math.Abs(dx)) != 1);
                    f[cr + dy, cc + dx] = true;
                }
        }
    }

    internal static class AudioBridgeServer
    {
        [DllImport("winmm.dll")]
        private static extern uint timeBeginPeriod(uint uPeriod);

        public static readonly ConcurrentDictionary<int, ClientSink> Clients = new ConcurrentDictionary<int, ClientSink>();
        private static int NextClientId = 1;
        public static volatile int CurrentSampleRate = 48000;
        public static volatile int CurrentPeakPercent = 0;
        private static volatile int ChimeFramesRemaining = 0;
        private static double ChimePhase = 0.0;
        public static volatile bool Running = false;
        public static int Port = 8765;
        private static TcpListener Listener;

        private static readonly int[] ImaStepTable = new int[] {
            7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 21, 23, 25, 28, 31, 34, 37, 41, 45,
            50, 55, 60, 66, 73, 80, 88, 97, 107, 118, 130, 143, 157, 173, 190, 209, 230,
            253, 279, 307, 337, 371, 408, 449, 494, 544, 598, 658, 724, 796, 876, 963,
            1060, 1166, 1282, 1411, 1552, 1707, 1878, 2066, 2272, 2499, 2749, 3024, 3327,
            3660, 4026, 4428, 4871, 5358, 5894, 6484, 7132, 7845, 8630, 9493, 10442, 11487,
            12635, 13899, 15289, 16818, 18500, 20350, 22385, 24623, 27086, 29794, 32767
        };
        private static readonly int[] ImaIndexTable = new int[] {
            -1, -1, -1, -1, 2, 4, 6, 8, -1, -1, -1, -1, 2, 4, 6, 8
        };
        private static short PrevOutL = 0, PrevOutR = 0;
        private static int AdpcmLastIdxL = 0, AdpcmLastIdxR = 0;

        public static void Start(int port)
        {
            if (Running) return;
            Port = port;
            Running = true;
            timeBeginPeriod(1);

            Thread keepAlive = new Thread(RunKeepAliveAndChimeRenderer) { IsBackground = true, Priority = ThreadPriority.AboveNormal };
            keepAlive.SetApartmentState(ApartmentState.MTA);
            keepAlive.Start();

            Thread capture = new Thread(RunWasapiLoopbackCapture) { IsBackground = true, Priority = ThreadPriority.Highest };
            capture.SetApartmentState(ApartmentState.MTA);
            capture.Start();

            Thread acceptThread = new Thread(RunListener) { IsBackground = true };
            acceptThread.Start();
        }

        public static void Stop()
        {
            Running = false;
            try { if (Listener != null) Listener.Stop(); } catch { }
            foreach (KeyValuePair<int, ClientSink> kv in Clients)
            {
                kv.Value.Alive = false;
                try { kv.Value.Queue.CompleteAdding(); } catch { }
            }
        }

        public static void TriggerTestChime()
        {
            ChimePhase = 0.0;
            ChimeFramesRemaining = CurrentSampleRate;
        }

        public static List<string> GetLocalIPv4Addresses()
        {
            List<string> usbIps = new List<string>();
            List<string> otherIps = new List<string>();
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    bool isAppleUsb = ni.Description.IndexOf("Apple", StringComparison.OrdinalIgnoreCase) >= 0;
                    foreach (UnicastIPAddressInformation addr in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (addr.Address.AddressFamily == AddressFamily.InterNetwork)
                        {
                            string s = addr.Address.ToString();
                            if (s.StartsWith("169.254.")) continue;
                            if (isAppleUsb) usbIps.Add(s); else otherIps.Add(s);
                        }
                    }
                }
            }
            catch { }
            usbIps.AddRange(otherIps);
            if (usbIps.Count == 0) usbIps.Add("127.0.0.1");
            return usbIps;
        }

        private static void RunListener()
        {
            try
            {
                Listener = new TcpListener(IPAddress.Any, Port);
                Listener.Start();
                while (Running)
                {
                    TcpClient tcp = Listener.AcceptTcpClient();
                    tcp.NoDelay = true;
                    Thread t = new Thread(() => HandleClient(tcp)) { IsBackground = true };
                    t.Start();
                }
            }
            catch { }
        }

        private static void RunKeepAliveAndChimeRenderer()
        {
            Guid iidAudioClient = new Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2");
            Guid iidRenderClient = new Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2");

            while (Running)
            {
                IMMDevice device = null; IAudioClient audioClient = null; IAudioRenderClient renderClient = null;
                IntPtr mixFormat = IntPtr.Zero;
                try
                {
                    IMMDeviceEnumerator enumerator = (IMMDeviceEnumerator)(new MMDeviceEnumeratorComObject());
                    if (enumerator.GetDefaultAudioEndpoint(0, 0, out device) != 0 || device == null) { Thread.Sleep(1000); continue; }
                    string activeId; device.GetId(out activeId);

                    object objClient;
                    if (device.Activate(ref iidAudioClient, 0x17, IntPtr.Zero, out objClient) != 0) { Thread.Sleep(1000); continue; }
                    audioClient = (IAudioClient)objClient;
                    audioClient.GetMixFormat(out mixFormat);
                    int channels = Marshal.ReadInt16(mixFormat, 2);
                    int sampleRate = Marshal.ReadInt32(mixFormat, 4);
                    int bitsPerSample = Marshal.ReadInt16(mixFormat, 14);
                    ushort formatTag = (ushort)Marshal.ReadInt16(mixFormat, 0);
                    bool isFloat = (formatTag == 3) || (formatTag == 0xFFFE && ReadSubFormat(mixFormat) == new Guid("00000003-0000-0010-8000-00aa00389b71"));

                    audioClient.Initialize(0, 0, 1000000, 0, mixFormat, IntPtr.Zero);
                    uint bufferFrameCount; audioClient.GetBufferSize(out bufferFrameCount);
                    object objRender; audioClient.GetService(ref iidRenderClient, out objRender);
                    renderClient = (IAudioRenderClient)objRender;
                    audioClient.Start();

                    int checkCounter = 0;
                    while (Running)
                    {
                        Thread.Sleep(20);
                        if (++checkCounter >= 75)
                        {
                            checkCounter = 0;
                            IMMDevice curDev;
                            if (enumerator.GetDefaultAudioEndpoint(0, 0, out curDev) == 0 && curDev != null)
                            {
                                string curId; curDev.GetId(out curId); Marshal.ReleaseComObject(curDev);
                                if (curId != activeId) break;
                            }
                        }

                        uint padding; audioClient.GetCurrentPadding(out padding);
                        uint avail = bufferFrameCount - padding;
                        if (avail == 0) continue;

                        IntPtr pData;
                        if (renderClient.GetBuffer(avail, out pData) == 0)
                        {
                            int chimeRem = ChimeFramesRemaining;
                            if (chimeRem > 0 && isFloat && bitsPerSample == 32)
                            {
                                float[] samples = new float[avail * channels];
                                for (uint i = 0; i < avail; i++)
                                {
                                    float val = 0f;
                                    if (chimeRem > 0)
                                    {
                                        double env = Math.Min(1.0, chimeRem / (sampleRate * 0.25));
                                        double t = ChimePhase / sampleRate;
                                        val = (float)((Math.Sin(2.0 * Math.PI * 440.0 * t) * 0.45
                                                     + Math.Sin(2.0 * Math.PI * 554.37 * t) * 0.35
                                                     + Math.Sin(2.0 * Math.PI * 659.25 * t) * 0.30) * 0.28 * env);
                                        ChimePhase += 1.0; chimeRem--;
                                    }
                                    for (int c = 0; c < channels; c++) samples[i * channels + c] = val;
                                }
                                ChimeFramesRemaining = chimeRem;
                                Marshal.Copy(samples, 0, pData, samples.Length);
                                renderClient.ReleaseBuffer(avail, 0);
                            }
                            else
                            {
                                if (chimeRem > 0) ChimeFramesRemaining = 0;
                                renderClient.ReleaseBuffer(avail, 2);
                            }
                        }
                    }
                    audioClient.Stop();
                }
                catch { Thread.Sleep(1000); }
                finally
                {
                    if (mixFormat != IntPtr.Zero) Marshal.FreeCoTaskMem(mixFormat);
                    if (renderClient != null) Marshal.ReleaseComObject(renderClient);
                    if (audioClient != null) Marshal.ReleaseComObject(audioClient);
                    if (device != null) Marshal.ReleaseComObject(device);
                }
            }
        }

        private static Guid ReadSubFormat(IntPtr mixFormat)
        {
            byte[] b = new byte[16];
            Marshal.Copy(new IntPtr(mixFormat.ToInt64() + 24), b, 0, 16);
            return new Guid(b);
        }

        private static void RunWasapiLoopbackCapture()
        {
            Guid iidAudioClient = new Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2");
            Guid iidCaptureClient = new Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317");

            while (Running)
            {
                IMMDevice device = null; IAudioClient audioClient = null; IAudioCaptureClient captureClient = null;
                IntPtr mixFormat = IntPtr.Zero;
                try
                {
                    IMMDeviceEnumerator enumerator = (IMMDeviceEnumerator)(new MMDeviceEnumeratorComObject());
                    if (enumerator.GetDefaultAudioEndpoint(0, 0, out device) != 0 || device == null) { Thread.Sleep(1000); continue; }
                    string activeId; device.GetId(out activeId);

                    object objClient;
                    if (device.Activate(ref iidAudioClient, 0x17, IntPtr.Zero, out objClient) != 0) { Thread.Sleep(1000); continue; }
                    audioClient = (IAudioClient)objClient;
                    audioClient.GetMixFormat(out mixFormat);

                    ushort formatTag = (ushort)Marshal.ReadInt16(mixFormat, 0);
                    int channels = Marshal.ReadInt16(mixFormat, 2);
                    int sampleRate = Marshal.ReadInt32(mixFormat, 4);
                    int blockAlign = Marshal.ReadInt16(mixFormat, 12);
                    int bitsPerSample = Marshal.ReadInt16(mixFormat, 14);
                    bool isFloat = (formatTag == 3) || (formatTag == 0xFFFE && ReadSubFormat(mixFormat) == new Guid("00000003-0000-0010-8000-00aa00389b71"));

                    CurrentSampleRate = sampleRate;
                    int hr = audioClient.Initialize(0, 0x00020000, 100000, 0, mixFormat, IntPtr.Zero);
                    if (hr != 0) { Thread.Sleep(1000); continue; }

                    object objCapture; audioClient.GetService(ref iidCaptureClient, out objCapture);
                    captureClient = (IAudioCaptureClient)objCapture;
                    audioClient.Start();

                    int chunkFrames = (sampleRate / 100) & ~1;
                    int chunkBytesLen = chunkFrames * 4;
                    byte[] accum = new byte[chunkBytesLen];
                    int accumOffset = 0;
                    float rollingPeak = 0f;
                    int endpointCheckTicks = 0;

                    while (Running)
                    {
                        uint packetSize; captureClient.GetNextPacketSize(out packetSize);
                        if (packetSize == 0)
                        {
                            Thread.Sleep(2);
                            if (++endpointCheckTicks >= 750)
                            {
                                endpointCheckTicks = 0;
                                IMMDevice curDev;
                                if (enumerator.GetDefaultAudioEndpoint(0, 0, out curDev) == 0 && curDev != null)
                                {
                                    string curId; curDev.GetId(out curId); Marshal.ReleaseComObject(curDev);
                                    if (curId != activeId) break;
                                }
                            }
                            continue;
                        }

                        while (packetSize > 0)
                        {
                            IntPtr pData; uint numFrames, flags; ulong devPos, qpcPos;
                            if (captureClient.GetBuffer(out pData, out numFrames, out flags, out devPos, out qpcPos) != 0) break;

                            bool silent = (flags & 0x2) != 0;
                            if (numFrames > 0)
                            {
                                if (silent)
                                {
                                    int framesRemaining = (int)numFrames;
                                    while (framesRemaining > 0)
                                    {
                                        int copyFrames = Math.Min(framesRemaining, (chunkBytesLen - accumOffset) / 4);
                                        Array.Clear(accum, accumOffset, copyFrames * 4);
                                        accumOffset += copyFrames * 4;
                                        framesRemaining -= copyFrames;
                                        if (accumOffset == chunkBytesLen)
                                        {
                                            CurrentPeakPercent = (int)(rollingPeak * 100f);
                                            rollingPeak *= 0.6f;
                                            BroadcastPcmChunk(accum);
                                            accumOffset = 0;
                                        }
                                    }
                                }
                                else if (isFloat && bitsPerSample == 32)
                                {
                                    float[] fbuf = new float[numFrames * channels];
                                    Marshal.Copy(pData, fbuf, 0, fbuf.Length);
                                    for (uint f = 0; f < numFrames; f++)
                                    {
                                        int bIdx = (int)f * channels;
                                        float left = fbuf[bIdx], right = (channels > 1) ? fbuf[bIdx + 1] : left;
                                        float absMax = Math.Max(Math.Abs(left), Math.Abs(right));
                                        if (absMax > rollingPeak) rollingPeak = Math.Min(1.0f, absMax);
                                        short sL = (short)(Math.Max(-1f, Math.Min(1f, left)) * 32767f);
                                        short sR = (short)(Math.Max(-1f, Math.Min(1f, right)) * 32767f);
                                        accum[accumOffset] = (byte)(sL & 0xFF); accum[accumOffset + 1] = (byte)((sL >> 8) & 0xFF);
                                        accum[accumOffset + 2] = (byte)(sR & 0xFF); accum[accumOffset + 3] = (byte)((sR >> 8) & 0xFF);
                                        accumOffset += 4;
                                        if (accumOffset == chunkBytesLen)
                                        {
                                            CurrentPeakPercent = (int)(rollingPeak * 100f);
                                            rollingPeak *= 0.6f;
                                            BroadcastPcmChunk(accum);
                                            accumOffset = 0;
                                        }
                                    }
                                }
                                else if (bitsPerSample == 16)
                                {
                                    byte[] rbuf = new byte[numFrames * blockAlign];
                                    Marshal.Copy(pData, rbuf, 0, rbuf.Length);
                                    for (uint f = 0; f < numFrames; f++)
                                    {
                                        int bIdx = (int)f * blockAlign;
                                        short sL = BitConverter.ToInt16(rbuf, bIdx);
                                        short sR = (channels > 1) ? BitConverter.ToInt16(rbuf, bIdx + 2) : sL;
                                        float absMax = Math.Max(Math.Abs(sL / 32768f), Math.Abs(sR / 32768f));
                                        if (absMax > rollingPeak) rollingPeak = Math.Min(1.0f, absMax);
                                        accum[accumOffset] = (byte)(sL & 0xFF); accum[accumOffset + 1] = (byte)((sL >> 8) & 0xFF);
                                        accum[accumOffset + 2] = (byte)(sR & 0xFF); accum[accumOffset + 3] = (byte)((sR >> 8) & 0xFF);
                                        accumOffset += 4;
                                        if (accumOffset == chunkBytesLen)
                                        {
                                            CurrentPeakPercent = (int)(rollingPeak * 100f);
                                            rollingPeak *= 0.6f;
                                            BroadcastPcmChunk(accum);
                                            accumOffset = 0;
                                        }
                                    }
                                }
                            }
                            captureClient.ReleaseBuffer(numFrames);
                            captureClient.GetNextPacketSize(out packetSize);
                        }
                    }
                    audioClient.Stop();
                }
                catch { Thread.Sleep(1000); }
                finally
                {
                    if (mixFormat != IntPtr.Zero) Marshal.FreeCoTaskMem(mixFormat);
                    if (captureClient != null) Marshal.ReleaseComObject(captureClient);
                    if (audioClient != null) Marshal.ReleaseComObject(audioClient);
                    if (device != null) Marshal.ReleaseComObject(device);
                }
            }
        }

        private static byte[] EncodeAdpcmFull(byte[] pcm)
        {
            int frames = (pcm.Length / 4) & ~1;
            int nibBytes = frames / 2;
            byte[] pkt = new byte[8 + nibBytes * 2];
            int predL = PrevOutL, idxL = AdpcmLastIdxL, predR = PrevOutR, idxR = AdpcmLastIdxR;
            pkt[0] = (byte)(predL & 0xFF); pkt[1] = (byte)((predL >> 8) & 0xFF); pkt[2] = (byte)idxL;
            pkt[4] = (byte)(predR & 0xFF); pkt[5] = (byte)((predR >> 8) & 0xFF); pkt[6] = (byte)idxR;
            int leftOff = 8, rightOff = 8 + nibBytes;
            for (int i = 0; i < frames; i++)
            {
                int b0 = i * 4;
                int codeL = EncodeImaSample((short)(pcm[b0] | (pcm[b0 + 1] << 8)), ref predL, ref idxL);
                int codeR = EncodeImaSample((short)(pcm[b0 + 2] | (pcm[b0 + 3] << 8)), ref predR, ref idxR);
                int bi = i >> 1;
                if ((i & 1) == 0) { pkt[leftOff + bi] = (byte)codeL; pkt[rightOff + bi] = (byte)codeR; }
                else { pkt[leftOff + bi] |= (byte)(codeL << 4); pkt[rightOff + bi] |= (byte)(codeR << 4); }
            }
            PrevOutL = (short)predL; PrevOutR = (short)predR; AdpcmLastIdxL = idxL; AdpcmLastIdxR = idxR;
            return pkt;
        }

        private static int EncodeImaSample(int sample, ref int pred, ref int idx)
        {
            int step = ImaStepTable[idx], diff = sample - pred, code = 0;
            if (diff < 0) { code = 8; diff = -diff; }
            int vp = step >> 3;
            if (diff >= step) { code |= 4; diff -= step; vp += step; }
            step >>= 1; if (diff >= step) { code |= 2; diff -= step; vp += step; }
            step >>= 1; if (diff >= step) { code |= 1; vp += step; }
            pred = Math.Max(-32768, Math.Min(32767, pred + ((code & 8) != 0 ? -vp : vp)));
            idx = Math.Max(0, Math.Min(88, idx + ImaIndexTable[code]));
            return code;
        }

        private static void BroadcastPcmChunk(byte[] pcmBuffer)
        {
            if (Clients.IsEmpty) return;
            byte[] pcmCopy = null, adpcmCopy = null;
            foreach (KeyValuePair<int, ClientSink> kv in Clients)
            {
                ClientSink sink = kv.Value;
                if (!sink.Alive) continue;
                byte[] payload;
                if (sink.IsWebSocket && sink.UseAdpcm)
                {
                    if (adpcmCopy == null) adpcmCopy = EncodeAdpcmFull(pcmBuffer);
                    payload = adpcmCopy;
                }
                else
                {
                    if (pcmCopy == null) { pcmCopy = new byte[pcmBuffer.Length]; Buffer.BlockCopy(pcmBuffer, 0, pcmCopy, 0, pcmBuffer.Length); }
                    payload = pcmCopy;
                }
                if (!sink.Queue.TryAdd(payload)) { byte[] d; sink.Queue.TryTake(out d); sink.Queue.TryAdd(payload); }
            }
        }

        private static void HandleClient(TcpClient tcp)
        {
            try
            {
                using (tcp)
                using (NetworkStream ns = tcp.GetStream())
                {
                    byte[] reqBuf = new byte[4096];
                    int read = ns.Read(reqBuf, 0, reqBuf.Length);
                    if (read <= 0) return;
                    string[] lines = Encoding.ASCII.GetString(reqBuf, 0, read).Split(new string[] { "\r\n" }, StringSplitOptions.None);
                    if (lines.Length == 0) return;
                    string[] first = lines[0].Split(' ');
                    if (first.Length < 2) return;
                    string method = first[0].ToUpperInvariant();
                    string[] tp = first[1].Split('?');
                    string path = tp[0], query = tp.Length > 1 ? tp[1] : "";
                    string wsKey = null;
                    foreach (string line in lines)
                        if (line.StartsWith("Sec-WebSocket-Key:", StringComparison.OrdinalIgnoreCase)) wsKey = line.Substring(18).Trim();

                    if (path == "/ws" && !string.IsNullOrEmpty(wsKey))
                        ServeWebSocketAudio(ns, wsKey, !query.Contains("codec=pcm"));
                    else if (path.StartsWith("/stream.wav"))
                        ServeHttpWavStream(ns);
                    else if (path == "/test-tone" && method == "POST")
                    {
                        TriggerTestChime();
                        WriteResponse(ns, "application/json; charset=utf-8", "{\"ok\":true}");
                    }
                    else if (path == "/status")
                    {
                        List<string> ips = GetLocalIPv4Addresses();
                        string json = string.Format("{{\"sampleRate\":{0},\"peak\":{1},\"clients\":{2},\"port\":{3},\"ips\":[\"{4}\"]}}",
                            CurrentSampleRate, CurrentPeakPercent, Clients.Count, Port, string.Join("\",\"", ips.ToArray()));
                        WriteResponse(ns, "application/json; charset=utf-8", json);
                    }
                    else
                        WriteResponse(ns, "text/html; charset=utf-8", GetHtmlUi());
                }
            }
            catch { }
        }

        private static void ServeWebSocketAudio(NetworkStream ns, string wsKey, bool useAdpcm)
        {
            string acceptKey;
            using (SHA1 sha1 = SHA1.Create())
                acceptKey = Convert.ToBase64String(sha1.ComputeHash(Encoding.ASCII.GetBytes(wsKey + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));

            byte[] hs = Encoding.ASCII.GetBytes("HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: " + acceptKey + "\r\n\r\n");
            ns.Write(hs, 0, hs.Length);

            string codecName = useAdpcm ? "adpcm" : "pcm";
            SendWsFrame(ns, 0x81, Encoding.UTF8.GetBytes(string.Format("{{\"type\":\"config\",\"codec\":\"{0}\",\"sampleRate\":{1},\"channels\":2}}", codecName, CurrentSampleRate)));

            int id = Interlocked.Increment(ref NextClientId);
            ClientSink sink = new ClientSink(true, useAdpcm) { Id = id, Stream = ns };
            Clients[id] = sink;

            Thread reader = new Thread(() =>
            {
                byte[] rbuf = new byte[512];
                try { while (sink.Alive) { int n = ns.Read(rbuf, 0, rbuf.Length); if (n <= 0 || (rbuf[0] & 0x0F) == 0x8) break; } } catch { }
                sink.Alive = false; sink.Queue.CompleteAdding();
            }) { IsBackground = true };
            reader.Start();

            try
            {
                int sentSr = CurrentSampleRate;
                foreach (byte[] chunk in sink.Queue.GetConsumingEnumerable())
                {
                    if (!sink.Alive) break;
                    if (CurrentSampleRate != sentSr)
                    {
                        sentSr = CurrentSampleRate;
                        SendWsFrame(ns, 0x81, Encoding.UTF8.GetBytes(string.Format("{{\"type\":\"config\",\"codec\":\"{0}\",\"sampleRate\":{1},\"channels\":2}}", codecName, sentSr)));
                    }
                    SendWsFrame(ns, 0x82, chunk);
                }
            }
            catch { }
            finally { sink.Alive = false; ClientSink r; Clients.TryRemove(id, out r); }
        }

        private static void SendWsFrame(NetworkStream ns, byte op, byte[] payload)
        {
            int len = payload.Length;
            byte[] hdr = len < 126
                ? new byte[] { op, (byte)len }
                : new byte[] { op, 126, (byte)((len >> 8) & 0xFF), (byte)(len & 0xFF) };
            ns.Write(hdr, 0, hdr.Length);
            ns.Write(payload, 0, payload.Length);
        }

        private static void ServeHttpWavStream(NetworkStream ns)
        {
            int sr = CurrentSampleRate;
            byte[] h = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: audio/wav\r\nCache-Control: no-cache, no-store\r\nConnection: close\r\nAccess-Control-Allow-Origin: *\r\n\r\n");
            ns.Write(h, 0, h.Length);
            using (MemoryStream ms = new MemoryStream(44))
            using (BinaryWriter bw = new BinaryWriter(ms))
            {
                bw.Write(Encoding.ASCII.GetBytes("RIFF")); bw.Write((uint)0x7FFFFFFF);
                bw.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); bw.Write((uint)16);
                bw.Write((ushort)1); bw.Write((ushort)2); bw.Write((uint)sr);
                bw.Write((uint)(sr * 4)); bw.Write((ushort)4); bw.Write((ushort)16);
                bw.Write(Encoding.ASCII.GetBytes("data")); bw.Write((uint)0x7FFFFFDB);
                byte[] wh = ms.ToArray(); ns.Write(wh, 0, wh.Length);
            }
            int id = Interlocked.Increment(ref NextClientId);
            ClientSink sink = new ClientSink(false, false) { Id = id, Stream = ns };
            Clients[id] = sink;
            try { foreach (byte[] c in sink.Queue.GetConsumingEnumerable()) { if (!sink.Alive) break; ns.Write(c, 0, c.Length); } }
            catch { }
            finally { sink.Alive = false; ClientSink r; Clients.TryRemove(id, out r); }
        }

        private static void WriteResponse(NetworkStream ns, string ctype, string bodyText)
        {
            byte[] body = Encoding.UTF8.GetBytes(bodyText);
            byte[] hdr = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: " + ctype + "\r\nCache-Control: no-cache\r\nAccess-Control-Allow-Origin: *\r\nContent-Length: " + body.Length + "\r\nConnection: close\r\n\r\n");
            ns.Write(hdr, 0, hdr.Length);
            ns.Write(body, 0, body.Length);
            ns.Flush();
        }

        private static string GetHtmlUi()
        {
            return @"<!DOCTYPE html>
<html lang=""en"">
<head>
<meta charset=""utf-8"">
<meta name=""apple-mobile-web-app-capable"" content=""yes"">
<meta name=""apple-mobile-web-app-title"" content=""AirBridge Audio"">
<meta name=""viewport"" content=""width=device-width, initial-scale=1, maximum-scale=1, user-scalable=no"">
<title>AirBridge Audio</title>
<style>
  :root { --gold: #eab308; --bg: #101114; --card: #181a20; --border: #2c2f38; --text: #f5f5f5; --muted: #9ca3af; --green: #34d399; }
  * { box-sizing: border-box; font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif; }
  body { margin: 0; padding: 20px 16px; background: radial-gradient(circle at top, #1f222d 0%, var(--bg) 65%); color: var(--text); min-height: 100vh; display: flex; justify-content: center; }
  .shell { width: 100%; max-width: 440px; background: var(--card); border: 1px solid var(--border); border-radius: 22px; padding: 24px 20px; box-shadow: 0 20px 50px rgba(0,0,0,0.55); height: fit-content; }
  .badge { display: inline-flex; align-items: center; gap: 8px; font-size: 12px; font-weight: 700; letter-spacing: 0.06em; text-transform: uppercase; color: var(--gold); background: rgba(234,179,8,0.12); border: 1px solid rgba(234,179,8,0.3); padding: 6px 12px; border-radius: 999px; margin-bottom: 14px; }
  .dot { width: 8px; height: 8px; border-radius: 50%; background: var(--muted); }
  .dot.live { background: var(--green); box-shadow: 0 0 10px var(--green); }
  h1 { margin: 0 0 6px; font-size: 23px; font-weight: 800; }
  p.sub { margin: 0 0 18px; color: var(--muted); font-size: 14px; line-height: 1.45; }
  .play-btn { width: 100%; border: none; border-radius: 16px; padding: 18px; font-size: 17px; font-weight: 800; cursor: pointer; color: #111; background: linear-gradient(135deg, #facc15, #ca8a04); }
  .play-btn.active { background: linear-gradient(135deg, #ef4444, #b91c1c); color: #fff; }
  .modes { display: flex; gap: 8px; margin-top: 10px; }
  .mode-btn { flex: 1; padding: 10px 6px; border-radius: 11px; border: 1px solid var(--border); background: #121318; color: var(--muted); font-size: 12px; font-weight: 600; cursor: pointer; }
  .mode-btn.sel { border-color: var(--gold); color: var(--gold); background: rgba(234,179,8,0.09); }
  .meter-box { margin-top: 16px; background: #121318; border: 1px solid #262932; border-radius: 14px; padding: 14px; }
  .meter-row { display: flex; justify-content: space-between; font-size: 12px; color: var(--muted); margin-bottom: 8px; }
  .meter-track { width: 100%; height: 10px; background: #22252e; border-radius: 999px; overflow: hidden; }
  .meter-fill { height: 100%; width: 0%; background: linear-gradient(90deg, #34d399, #facc15, #ef4444); transition: width 0.08s linear; border-radius: 999px; }
  .vol-wrap { margin-top: 14px; display: flex; align-items: center; gap: 10px; font-size: 13px; color: var(--muted); }
  input[type=range] { flex: 1; accent-color: var(--gold); }
  .sec-btn { width: 100%; margin-top: 12px; padding: 11px; border-radius: 12px; border: 1px solid var(--border); background: #232631; color: var(--text); font-size: 13px; font-weight: 600; cursor: pointer; }
  .url-pill { margin-top: 14px; padding: 10px 12px; border-radius: 10px; background: #121318; border: 1px dashed rgba(234,179,8,0.4); color: var(--gold); font-weight: 700; font-size: 13px; text-align: center; user-select: all; }
</style>
</head>
<body>
<div class=""shell"">
  <div class=""badge""><span id=""dot"" class=""dot""></span> <span id=""statusTxt"">Ready</span></div>
  <h1>AirBridge Audio</h1>
  <p class=""sub"">Use any phone as a low-latency wireless audio receiver for your Windows PC.</p>
  <button id=""mainBtn"" class=""play-btn"" onclick=""toggleBridge()"">&#9654; TAP TO START LIVE AUDIO</button>
  <div class=""modes"">
    <button id=""mMax"" class=""mode-btn sel"" onclick=""setMode('max')"">&#128293; Min (~14ms)</button>
    <button id=""mTight"" class=""mode-btn"" onclick=""setMode('tight')"">&#9889; Smooth (~45ms)</button>
    <button id=""mSmooth"" class=""mode-btn"" onclick=""setMode('smooth')"">&#127911; Stable (~75ms)</button>
    <button id=""mBg"" class=""mode-btn"" onclick=""setMode('wav')"">&#128274; Lock</button>
  </div>
  <div class=""modes"">
    <button id=""qPcm"" class=""mode-btn"" onclick=""setQuality('pcm')"">&#128142; Studio PCM</button>
    <button id=""qAdpcm"" class=""mode-btn"" onclick=""setQuality('adpcm')"">&#128225; Wi-Fi ADPCM</button>
    <button id=""bgKeepBtn"" class=""mode-btn"" onclick=""toggleBgKeep()"">&#128241; BG: OFF</button>
  </div>
  <div class=""meter-box"">
    <div class=""meter-row""><span>PC Audio Signal</span><span id=""statsLbl"">-- kHz</span></div>
    <div class=""meter-track""><div id=""meterFill"" class=""meter-fill""></div></div>
  </div>
  <div class=""vol-wrap""><span>Boost</span><input id=""gainSlider"" type=""range"" min=""0"" max=""200"" value=""100"" oninput=""updateGain(this.value)""><span id=""gainLbl"">100%</span></div>
  <button class=""sec-btn"" onclick=""fetch('/test-tone',{method:'POST'})"">&#128276; Play Test Chime on PC</button>
  <audio id=""bgAudio"" playsinline style=""display:none""></audio>
  <div id=""phoneUrl"" class=""url-pill"">Connecting...</div>
</div>
<script>
let playing=false, mode='max', audioCtx=null, gainNode=null, scriptNode=null, ws=null, sampleRate=48000, bgKeepEnabled=false;
let wantCodec=(location.hostname.startsWith('172.20.10.')||location.hostname==='localhost'||location.hostname==='127.0.0.1')?'pcm':'adpcm';
let codec=wantCodec, silentWavUrl=null, cbTicks=0, startEpochMs=0, useSched=false, nextPlayTime=0, lastUiMs=0;
const RING_CAP=32768, RING_MASK=RING_CAP-1, ringL=new Float32Array(RING_CAP), ringR=new Float32Array(RING_CAP);
let ringRead=0, ringWrite=0, buffering=true, lastOutL=0, lastOutR=0, fadeIn=0;
const IMA_STEP=[7,8,9,10,11,12,13,14,16,17,19,21,23,25,28,31,34,37,41,45,50,55,60,66,73,80,88,97,107,118,130,143,157,173,190,209,230,253,279,307,337,371,408,449,494,544,598,658,724,796,876,963,1060,1166,1282,1411,1552,1707,1878,2066,2272,2499,2749,3024,3327,3660,4026,4428,4871,5358,5894,6484,7132,7845,8630,9493,10442,11487,12635,13899,15289,16818,18500,20350,22385,24623,27086,29794,32767];
const IMA_IDX=[-1,-1,-1,-1,2,4,6,8,-1,-1,-1,-1,2,4,6,8];
function decodeIma(c,s){let t=IMA_STEP[s.idx],d=t>>3;if(c&4)d+=t;if(c&2)d+=t>>1;if(c&1)d+=t>>2;s.pred+=(c&8)?-d:d;if(s.pred>32767)s.pred=32767;else if(s.pred<-32768)s.pred=-32768;s.idx=Math.max(0,Math.min(88,s.idx+IMA_IDX[c]));return s.pred*0.000030517578125;}
function ringAvail(){let w=ringWrite,r=Math.floor(ringRead);return((w-r)&RING_MASK)-(ringRead-r);}
function resetRing(){ringRead=0;ringWrite=0;buffering=true;lastOutL=0;lastOutR=0;fadeIn=0;}
function updateBtns(){document.getElementById('qPcm').className='mode-btn'+(wantCodec==='pcm'?' sel':'');document.getElementById('qAdpcm').className='mode-btn'+(wantCodec==='adpcm'?' sel':'');}
updateBtns();
function setQuality(q){wantCodec=q;updateBtns();if(playing&&mode!=='wav'){stopBridge();startBridge();}}
function setMode(m){let p=mode;mode=m;['mMax','mTight','mSmooth','mBg'].forEach(id=>document.getElementById(id).className='mode-btn');document.getElementById(m==='max'?'mMax':m==='tight'?'mTight':m==='smooth'?'mSmooth':'mBg').className='mode-btn sel';if(playing){if(p==='wav'||m==='wav'){stopBridge();startBridge();}else resetRing();}}
function updateGain(v){document.getElementById('gainLbl').textContent=v+'%';if(gainNode)gainNode.gain.value=v/100;const bg=document.getElementById('bgAudio');if(bg&&mode==='wav')bg.volume=Math.min(1,v/100);}
function getSilentWav(){if(silentWavUrl)return silentWavUrl;const bytes=192000,b=new ArrayBuffer(44+bytes),dv=new DataView(b),w=(o,s)=>{for(let i=0;i<s.length;i++)dv.setUint8(o+i,s.charCodeAt(i));};w(0,'RIFF');dv.setUint32(4,36+bytes,true);w(8,'WAVEfmt ');dv.setUint32(16,16,true);dv.setUint16(20,1,true);dv.setUint16(22,2,true);dv.setUint32(24,48000,true);dv.setUint32(28,192000,true);dv.setUint16(32,4,true);dv.setUint16(34,16,true);w(36,'data');dv.setUint32(40,bytes,true);return(silentWavUrl=URL.createObjectURL(new Blob([b],{type:'audio/wav'})));}
function toggleBgKeep(){bgKeepEnabled=!bgKeepEnabled;const b=document.getElementById('bgKeepBtn');b.textContent=bgKeepEnabled?'📱 BG: ON':'📱 BG: OFF';b.className='mode-btn'+(bgKeepEnabled?' sel':'');if(playing&&mode!=='wav'){stopBridge();startBridge();}}
function toggleBridge(){if(playing)stopBridge();else startBridge();}
function startBridge(){
  playing=true;resetRing();
  const btn=document.getElementById('mainBtn');btn.textContent='■ STOP LIVE AUDIO';btn.classList.add('active');document.getElementById('dot').classList.add('live');
  const bg=document.getElementById('bgAudio');
  if(mode==='wav'){bg.loop=false;bg.volume=Math.min(1,document.getElementById('gainSlider').value/100);bg.src='/stream.wav?t='+Date.now();bg.play().catch(()=>{});document.getElementById('statusTxt').textContent='Lock-Screen Stream';return;}
  const AC=window.AudioContext||window.webkitAudioContext;
  if(!audioCtx){
    if('audioSession'in navigator){try{navigator.audioSession.type='playback';}catch(e){}}
    try{audioCtx=new AC({latencyHint:'interactive',sampleRate:48000});}catch(e){audioCtx=new AC({latencyHint:'interactive'});}
    audioCtx.onstatechange=()=>{if(playing&&audioCtx&&audioCtx.state!=='running')audioCtx.resume().catch(()=>{});};
    gainNode=audioCtx.createGain();gainNode.gain.value=document.getElementById('gainSlider').value/100;gainNode.connect(audioCtx.destination);
  }
  if(audioCtx.state==='suspended')audioCtx.resume();
  cbTicks=0;useSched=true;nextPlayTime=0;startEpochMs=performance.now();
  const ub=audioCtx.createBuffer(1,1,22050),us=audioCtx.createBufferSource();us.buffer=ub;us.connect(audioCtx.destination);us.start(0);
  if(bgKeepEnabled){bg.loop=true;bg.volume=0.001;bg.src=getSilentWav();bg.play().catch(()=>{});}
  if('mediaSession'in navigator){try{navigator.mediaSession.metadata=new MediaMetadata({title:'PC Live Audio',artist:'AirBridge Audio'});navigator.mediaSession.setActionHandler('play',()=>{if(!playing)startBridge();});navigator.mediaSession.setActionHandler('pause',()=>{if(playing)stopBridge();});}catch(e){}}
  connectWs();
}
function connectWs(){
  if(!playing||mode==='wav')return;
  ws=new WebSocket((location.protocol==='https:'?'wss://':'ws://')+location.host+'/ws?codec='+wantCodec);ws.binaryType='arraybuffer';
  ws.onmessage=(ev)=>{
    if(typeof ev.data==='string'){try{const c=JSON.parse(ev.data);if(c.sampleRate)sampleRate=c.sampleRate;if(c.codec)codec=c.codec;}catch(e){}return;}
    if(!audioCtx)return;
    if(!useSched&&cbTicks===0&&(performance.now()-startEpochMs)>350){useSched=true;nextPlayTime=0;}
    if(codec==='pcm'){
      const i16=new Int16Array(ev.data),fr=i16.length>>1;
      if(useSched){const ab=audioCtx.createBuffer(2,fr,sampleRate),cL=ab.getChannelData(0),cR=ab.getChannelData(1);for(let i=0,j=0;i<fr;i++,j+=2){cL[i]=i16[j]*0.000030517578125;cR[i]=i16[j+1]*0.000030517578125;}const n=audioCtx.currentTime,t=(mode==='smooth'?0.075:mode==='tight'?0.045:0.014);if(nextPlayTime<n+0.004||nextPlayTime>n+t+0.05)nextPlayTime=n+t;const s=audioCtx.createBufferSource();s.buffer=ab;s.connect(gainNode);s.start(nextPlayTime);nextPlayTime+=ab.duration;}
      else{for(let i=0,j=0;i<fr;i++,j+=2){ringL[ringWrite]=i16[j]*0.000030517578125;ringR[ringWrite]=i16[j+1]*0.000030517578125;ringWrite=(ringWrite+1)&RING_MASK;}}
    }else{
      const u8=new Uint8Array(ev.data);if(u8.length<=8)return;const dv=new DataView(ev.data),sL={pred:dv.getInt16(0,true),idx:Math.min(88,u8[2])},sR={pred:dv.getInt16(4,true),idx:Math.min(88,u8[6])},nb=(u8.length-8)>>1,lo=8,ro=8+nb;
      if(useSched){const ab=audioCtx.createBuffer(2,nb<<1,sampleRate),cL=ab.getChannelData(0),cR=ab.getChannelData(1);for(let i=0;i<nb;i++){const a=u8[lo+i],b=u8[ro+i];cL[i<<1]=decodeIma(a&15,sL);cL[(i<<1)+1]=decodeIma((a>>4)&15,sL);cR[i<<1]=decodeIma(b&15,sR);cR[(i<<1)+1]=decodeIma((b>>4)&15,sR);}const n=audioCtx.currentTime,t=(mode==='smooth'?0.075:mode==='tight'?0.045:0.014);if(nextPlayTime<n+0.004||nextPlayTime>n+t+0.05)nextPlayTime=n+t;const s=audioCtx.createBufferSource();s.buffer=ab;s.connect(gainNode);s.start(nextPlayTime);nextPlayTime+=ab.duration;}
      else{for(let i=0;i<nb;i++){const a=u8[lo+i],b=u8[ro+i];ringL[ringWrite]=decodeIma(a&15,sL);ringR[ringWrite]=decodeIma(b&15,sR);ringWrite=(ringWrite+1)&RING_MASK;ringL[ringWrite]=decodeIma((a>>4)&15,sL);ringR[ringWrite]=decodeIma((b>>4)&15,sR);ringWrite=(ringWrite+1)&RING_MASK;}}
    }
    const nm=performance.now();if(nm-lastUiMs>400){lastUiMs=nm;const ms=useSched?Math.max(0,Math.round((nextPlayTime-audioCtx.currentTime)*1000)):Math.max(0,Math.round((ringAvail()/sampleRate)*1000));document.getElementById('statusTxt').textContent=(codec==='pcm'?'Studio PCM ':'ADPCM ')+ms+'ms';}
  };
  ws.onclose=()=>{if(playing&&mode!=='wav')setTimeout(connectWs,500);};
}
function stopBridge(){playing=false;if(ws){try{ws.close();}catch(e){}ws=null;}resetRing();const bg=document.getElementById('bgAudio');bg.pause();bg.removeAttribute('src');bg.load();const btn=document.getElementById('mainBtn');btn.textContent='▶ TAP TO START LIVE AUDIO';btn.classList.remove('active');document.getElementById('dot').classList.remove('live');document.getElementById('statusTxt').textContent='Paused';}
document.addEventListener('visibilitychange',()=>{if(!document.hidden&&playing&&audioCtx&&audioCtx.state!=='running')audioCtx.resume().catch(()=>{});});
setInterval(async()=>{try{const r=await fetch('/status'),d=await r.json();document.getElementById('meterFill').style.width=Math.min(100,d.peak)+'%';document.getElementById('statsLbl').textContent=(d.sampleRate/1000).toFixed(1)+' kHz • '+d.clients+' Connected';if(d.ips&&d.ips.length)document.getElementById('phoneUrl').textContent=d.ips.map(ip=>'http://'+ip+':'+d.port).join('  |  ');}catch(e){}},500);
</script></body></html>";
        }
    }

    internal class DashboardForm : Form
    {
        private readonly PictureBox qrBox = new PictureBox();
        private readonly ComboBox ipSelect = new ComboBox();
        private readonly Label statusLbl = new Label();
        private readonly Panel vuTrack = new Panel();
        private readonly Panel vuFill = new Panel();
        private readonly CheckBox autoStartChk = new CheckBox();
        private readonly Button fwBtn = new Button();
        private readonly System.Windows.Forms.Timer uiTimer = new System.Windows.Forms.Timer();
        private string currentQrUrl = "";
        private string lastIpKey = "";

        public DashboardForm(Icon appIcon)
        {
            Text = "AirBridge Audio v1.0.3";
            Icon = appIcon;
            Size = new Size(410, 585);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(16, 17, 22);
            ForeColor = Color.WhiteSmoke;

            Label title = new Label
            {
                Text = "AirBridge Audio",
                Font = new Font("Segoe UI", 17, FontStyle.Bold),
                ForeColor = Color.FromArgb(250, 204, 21),
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleCenter,
                Location = new Point(16, 12),
                Size = new Size(362, 34)
            };

            Label sub = new Label
            {
                Text = "1) Connect phone to Bluetooth speaker   2) Scan QR on phone:",
                Font = new Font("Segoe UI", 9f),
                ForeColor = Color.Silver,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleCenter,
                Location = new Point(16, 48),
                Size = new Size(362, 20)
            };

            Panel qrCard = new Panel
            {
                Location = new Point(85, 76),
                Size = new Size(224, 224),
                BackColor = Color.White,
                Padding = new Padding(6)
            };
            qrBox.Dock = DockStyle.Fill;
            qrBox.SizeMode = PictureBoxSizeMode.Zoom;
            qrCard.Controls.Add(qrBox);

            ipSelect.Location = new Point(28, 314);
            ipSelect.Size = new Size(248, 28);
            ipSelect.DropDownStyle = ComboBoxStyle.DropDownList;
            ipSelect.Font = new Font("Consolas", 10f, FontStyle.Bold);
            ipSelect.BackColor = Color.FromArgb(26, 29, 38);
            ipSelect.ForeColor = Color.FromArgb(250, 204, 21);
            ipSelect.SelectedIndexChanged += (s, e) => UpdateQrFromSelection();

            Button copyBtn = new Button
            {
                Text = "Copy URL",
                Location = new Point(284, 313),
                Size = new Size(82, 27),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(38, 42, 54),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            copyBtn.FlatAppearance.BorderColor = Color.FromArgb(60, 66, 82);
            copyBtn.Click += (s, e) =>
            {
                if (!string.IsNullOrEmpty(currentQrUrl))
                {
                    Clipboard.SetText(currentQrUrl);
                    statusLbl.Text = "Copied " + currentQrUrl;
                }
            };

            Label vuLbl = new Label
            {
                Text = "Live PC Audio Output:",
                Location = new Point(28, 352),
                Size = new Size(160, 18),
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = Color.DarkGray
            };

            vuTrack.Location = new Point(28, 374);
            vuTrack.Size = new Size(338, 10);
            vuTrack.BackColor = Color.FromArgb(32, 35, 44);
            vuFill.Location = new Point(0, 0);
            vuFill.Size = new Size(0, 10);
            vuFill.BackColor = Color.FromArgb(52, 211, 153);
            vuTrack.Controls.Add(vuFill);

            statusLbl.Location = new Point(28, 392);
            statusLbl.Size = new Size(338, 22);
            statusLbl.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            statusLbl.ForeColor = Color.FromArgb(52, 211, 153);
            statusLbl.TextAlign = ContentAlignment.MiddleCenter;

            autoStartChk.Text = "Start automatically when Windows starts";
            autoStartChk.Location = new Point(28, 424);
            autoStartChk.Size = new Size(338, 24);
            autoStartChk.Font = new Font("Segoe UI", 9.5f);
            autoStartChk.ForeColor = Color.Gainsboro;
            autoStartChk.Checked = AirBridgeTrayContext.IsAutoStartEnabled();
            autoStartChk.CheckedChanged += (s, e) => AirBridgeTrayContext.SetAutoStart(autoStartChk.Checked);

            fwBtn.Text = "Allow Firewall (8765)";
            fwBtn.Location = new Point(28, 460);
            fwBtn.Size = new Size(164, 36);
            fwBtn.FlatStyle = FlatStyle.Flat;
            fwBtn.BackColor = Color.FromArgb(38, 42, 54);
            fwBtn.ForeColor = Color.White;
            fwBtn.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            fwBtn.Cursor = Cursors.Hand;
            fwBtn.FlatAppearance.BorderColor = Color.FromArgb(60, 66, 82);
            fwBtn.Click += (s, e) => AirBridgeTrayContext.AddFirewallRule();

            Button testBtn = new Button
            {
                Text = "Play Test Chime",
                Location = new Point(202, 460),
                Size = new Size(164, 36),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(234, 179, 8),
                ForeColor = Color.Black,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            testBtn.FlatAppearance.BorderSize = 0;
            testBtn.Click += (s, e) => AudioBridgeServer.TriggerTestChime();

            Label hintLbl = new Label
            {
                Text = "Closing keeps AirBridge in the tray  •  by Sudarshan Gautam",
                Location = new Point(16, 510),
                Size = new Size(362, 24),
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = Color.Gray,
                TextAlign = ContentAlignment.MiddleCenter
            };

            Controls.AddRange(new Control[] { title, sub, qrCard, ipSelect, copyBtn, vuLbl, vuTrack, statusLbl, autoStartChk, fwBtn, testBtn, hintLbl });

            uiTimer.Interval = 180;
            uiTimer.Tick += (s, e) => RefreshUi();
            uiTimer.Start();
            RefreshUi();
        }

        private void UpdateQrFromSelection()
        {
            if (ipSelect.SelectedItem == null) return;
            string url = ipSelect.SelectedItem.ToString();
            if (url != currentQrUrl)
            {
                currentQrUrl = url;
                qrBox.Image = RenderQrBitmap(url, 212);
            }
        }

        private void RefreshUi()
        {
            List<string> ips = AudioBridgeServer.GetLocalIPv4Addresses();
            string key = string.Join("|", ips.ToArray());
            if (key != lastIpKey)
            {
                lastIpKey = key;
                ipSelect.Items.Clear();
                foreach (string ip in ips)
                    ipSelect.Items.Add("http://" + ip + ":" + AudioBridgeServer.Port);
                if (ipSelect.Items.Count > 0) ipSelect.SelectedIndex = 0;
                UpdateQrFromSelection();
            }

            int peak = Math.Max(0, Math.Min(100, AudioBridgeServer.CurrentPeakPercent));
            vuFill.Width = (int)(vuTrack.Width * (peak / 100.0));
            vuFill.BackColor = peak > 82 ? Color.FromArgb(239, 68, 68) : Color.FromArgb(52, 211, 153);

            statusLbl.Text = string.Format("{0:0.0} kHz  •  {1} Phone(s) Connected",
                AudioBridgeServer.CurrentSampleRate / 1000.0, AudioBridgeServer.Clients.Count);
        }

        private static Bitmap RenderQrBitmap(string url, int pxSize)
        {
            bool[,] m = QrCodeGenerator.EncodeUrl(url);
            int n = m.GetLength(0);
            int quiet = 2;
            int total = n + quiet * 2;
            Bitmap bmp = new Bitmap(pxSize, pxSize);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.White);
                float cell = (float)pxSize / total;
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                        if (m[y, x]) g.FillRectangle(Brushes.Black, (x + quiet) * cell, (y + quiet) * cell, cell + 0.5f, cell + 0.5f);
            }
            return bmp;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); return; }
            base.OnFormClosing(e);
        }
    }

    internal class AirBridgeTrayContext : ApplicationContext
    {
        private readonly NotifyIcon trayIcon;
        private readonly Icon appIcon;
        private DashboardForm dashboard;
        private readonly ToolStripMenuItem autoStartItem;
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppName = "AirBridgeAudio";

        public AirBridgeTrayContext(int port, bool showWindow)
        {
            AudioBridgeServer.Start(port);
            appIcon = CreateTrayIcon();

            autoStartItem = new ToolStripMenuItem("Start with Windows") { Checked = IsAutoStartEnabled() };
            autoStartItem.Click += (s, e) => { SetAutoStart(!IsAutoStartEnabled()); autoStartItem.Checked = IsAutoStartEnabled(); };

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("Open AirBridge Audio", null, (s, e) => ShowDashboard());
            menu.Items.Add("Allow Firewall (Port " + port + ")", null, (s, e) => AddFirewallRule());
            menu.Items.Add(autoStartItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Exit AirBridge Audio", null, (s, e) => ExitApp());

            trayIcon = new NotifyIcon
            {
                Icon = appIcon,
                Text = "AirBridge Audio (Port " + port + ")",
                ContextMenuStrip = menu,
                Visible = true
            };
            trayIcon.DoubleClick += (s, e) => ShowDashboard();

            if (showWindow) ShowDashboard();
        }

        private void ShowDashboard()
        {
            if (dashboard == null || dashboard.IsDisposed) dashboard = new DashboardForm(appIcon);
            dashboard.Show();
            dashboard.BringToFront();
        }

        public static bool IsAutoStartEnabled()
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, false))
                return k != null && k.GetValue(AppName) != null;
        }

        public static void SetAutoStart(bool enable)
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                if (k == null) return;
                if (!enable)
                {
                    k.DeleteValue(AppName, false);
                }
                else
                {
                    string exe = Process.GetCurrentProcess().MainModule.FileName;
                    string cmd = exe.EndsWith("powershell.exe", StringComparison.OrdinalIgnoreCase)
                        ? ("\"" + Program.LaunchScriptPath + "\"")
                        : ("\"" + exe + "\" --minimized");
                    k.SetValue(AppName, cmd);
                }
            }
        }

        public static void AddFirewallRule()
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "netsh",
                    Arguments = "advfirewall firewall add rule name=\"AirBridge Audio\" dir=in action=allow protocol=TCP localport=" + AudioBridgeServer.Port + " profile=any",
                    Verb = "runas",
                    UseShellExecute = true
                });
            }
            catch { }
        }

        private static Icon CreateTrayIcon()
        {
            try
            {
                string exe = Process.GetCurrentProcess().MainModule.FileName;
                if (!exe.EndsWith("powershell.exe", StringComparison.OrdinalIgnoreCase) && File.Exists(exe))
                {
                    Icon ex = Icon.ExtractAssociatedIcon(exe);
                    if (ex != null) return ex;
                }
                string dir = string.IsNullOrEmpty(Program.LaunchScriptPath) ? AppDomain.CurrentDomain.BaseDirectory : Path.GetDirectoryName(Program.LaunchScriptPath);
                string icoFile = Path.Combine(dir, "app.ico");
                if (File.Exists(icoFile)) return new Icon(icoFile, 32, 32);
            }
            catch { }

            Bitmap bmp = new Bitmap(32, 32);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.Clear(Color.Transparent);
                using (Brush bg = new SolidBrush(Color.FromArgb(20, 23, 32)))
                    g.FillEllipse(bg, 1, 1, 30, 30);
                using (Pen ring = new Pen(Color.FromArgb(234, 179, 8), 2f))
                    g.DrawEllipse(ring, 2, 2, 28, 28);
                PointF[] spk = new PointF[] {
                    new PointF(7, 13), new PointF(11, 13), new PointF(15, 9),
                    new PointF(15, 23), new PointF(11, 19), new PointF(7, 19)
                };
                g.FillPolygon(new SolidBrush(Color.FromArgb(250, 204, 21)), spk);
                using (Pen w = new Pen(Color.FromArgb(52, 211, 153), 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    g.DrawArc(w, 13, 11, 9, 10, -50, 100);
                    g.DrawArc(w, 15, 8, 12, 16, -50, 100);
                }
            }
            return Icon.FromHandle(bmp.GetHicon());
        }

        private void ExitApp()
        {
            trayIcon.Visible = false;
            AudioBridgeServer.Stop();
            Application.Exit();
        }
    }

    public static class Program
    {
        public static string LaunchScriptPath = "";

        [STAThread]
        public static void Main(string[] args)
        {
            int port = 8765;
            bool showUi = true;
            foreach (string a in args)
            {
                int p;
                if (a == "--minimized") showUi = false;
                else if (a.StartsWith("--launch=")) LaunchScriptPath = a.Substring(9);
                else if (int.TryParse(a, out p) && p > 0 && p < 65536) port = p;
            }
            if (string.IsNullOrEmpty(LaunchScriptPath))
                LaunchScriptPath = Process.GetCurrentProcess().MainModule.FileName;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new AirBridgeTrayContext(port, showUi));
        }
    }
}
