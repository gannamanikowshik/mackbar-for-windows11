// MacBar 2 - macOS-style top menu bar + dock for Windows 11.
//  * Transparent top bar with working Wi-Fi, Bluetooth, volume, battery, clock
//  * Click an icon -> Control Center panel (Wi-Fi, Bluetooth toggle, volume, brightness, battery)
//  * Hides the real Windows taskbar (and its tray icons) and replaces it with a magnifying dock
// Written for the .NET Framework C# 5 compiler that ships with Windows (csc.exe).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Management;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;
using WTimer = System.Windows.Forms.Timer;

// =====================================================================
//  Native
// =====================================================================
static class N
{
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int left, top, right, bottom; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int x, y; public POINT(int a, int b) { x = a; y = b; } }
    [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int cx, cy; public SIZE(int a, int b) { cx = a; cy = b; } }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLEND { public byte Op, Flags, Alpha, Format; }
    [StructLayout(LayoutKind.Sequential)]
    public struct APPBARDATA
    {
        public int cbSize; public IntPtr hWnd; public uint uCallbackMessage; public uint uEdge;
        public RECT rc; public IntPtr lParam;
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    public struct SHFILEINFO
    {
        public IntPtr hIcon; public int iIcon; public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string szTypeName;
    }
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [StructLayout(LayoutKind.Sequential, Pack = 4)] public struct PROPERTYKEY { public Guid fmtid; public uint pid; }
    [StructLayout(LayoutKind.Explicit, Size = 24)] public struct PROPVARIANT { [FieldOffset(0)] public ushort vt; [FieldOffset(8)] public IntPtr p; }
    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint c);
        [PreserveSig] int GetAt(uint i, out PROPERTYKEY k);
        [PreserveSig] int GetValue(ref PROPERTYKEY k, out PROPVARIANT v);
        [PreserveSig] int SetValue(ref PROPERTYKEY k, ref PROPVARIANT v);
        [PreserveSig] int Commit();
    }
    [DllImport("shell32.dll")] public static extern int SHGetPropertyStoreForWindow(IntPtr hwnd, ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out IPropertyStore ppv);
    [DllImport("ole32.dll")] public static extern int PropVariantClear(ref PROPVARIANT pv);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern int SHEmptyRecycleBin(IntPtr hwnd, string root, uint flags);
    [ComImport, Guid("BCC18B79-BA16-442F-80C4-8A59C30C463B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr phbm); }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    public static extern void SHCreateItemFromParsingName(string path, IntPtr pbc, ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory ppv);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern int GetApplicationUserModelId(IntPtr hProcess, ref uint len, StringBuilder id);
    [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr parent, EnumProc cb, IntPtr l);
    public delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int idObj, int idChild, uint thread, uint time);
    [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint evMin, uint evMax, IntPtr mod, WinEventProc cb, uint pid, uint tid, uint flags);
    [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr hook);

    [ComImport, Guid("46EB5926-582E-4017-9FDF-E8998DAA0950"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IImageList
    {
        int Add(IntPtr a, IntPtr b, ref int c);
        int ReplaceIcon(int i, IntPtr h, ref int pi);
        int SetOverlayImage(int a, int b);
        int Replace(int i, IntPtr a, IntPtr b);
        int AddMasked(IntPtr a, int c, ref int pi);
        int Draw(IntPtr p);
        int Remove(int i);
        int GetIcon(int i, int flags, ref IntPtr picon);
    }

    [DllImport("shell32.dll")] public static extern UIntPtr SHAppBarMessage(uint msg, ref APPBARDATA d);
    [DllImport("shell32.dll", CharSet = CharSet.Auto)] public static extern IntPtr SHGetFileInfo(string path, uint attrs, ref SHFILEINFO fi, uint cb, uint flags);
    [DllImport("shell32.dll", EntryPoint = "#727")] public static extern int SHGetImageList(int iImageList, ref Guid riid, out IImageList ppv);
    [DllImport("user32.dll")] public static extern uint RegisterWindowMessage(string s);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Auto)] public static extern IntPtr FindWindow(string cls, string title);
    [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] public static extern int GetDeviceCaps(IntPtr dc, int idx);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateRoundRectRgn(int a, int b, int c, int d, int e, int f);
    [DllImport("user32.dll")] public static extern int SetWindowRgn(IntPtr h, IntPtr rgn, bool redraw);
    [DllImport("user32.dll")]
    public static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dstDc, ref POINT dst, ref SIZE sz, IntPtr srcDc, ref POINT src, int key, ref BLEND bf, int flags);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, int cmd);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] public static extern int GetWindowLong(IntPtr h, int idx);
    [DllImport("user32.dll", CharSet = CharSet.Auto)] public static extern int GetWindowText(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll", CharSet = CharSet.Auto)] public static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll")] public static extern IntPtr SendMessageTimeout(IntPtr h, int msg, IntPtr w, IntPtr l, int flags, int timeout, out IntPtr result);
    [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int val, int size);
    [DllImport("kernel32.dll")] public static extern IntPtr OpenProcess(int access, bool inherit, uint pid);
    [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Auto)]
    public static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder sb, ref int size);
}

// =====================================================================
//  Settings (simple key=value file)
// =====================================================================
static class Cfg
{
    public static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MacBar");
    static Dictionary<string, string> d = new Dictionary<string, string>();
    static Cfg()
    {
        try { Directory.CreateDirectory(Dir); } catch { }
        try
        {
            foreach (var l in File.ReadAllLines(Path.Combine(Dir, "settings.txt")))
            {
                int i = l.IndexOf('=');
                if (i > 0) d[l.Substring(0, i)] = l.Substring(i + 1);
            }
        }
        catch { }
    }
    public static bool Bool(string k, bool def) { string v; return d.TryGetValue(k, out v) ? v == "1" : def; }
    public static void Set(string k, bool v) { d[k] = v ? "1" : "0"; Save(); }
    public static string Str(string k, string def) { string v; return d.TryGetValue(k, out v) ? v : def; }
    public static void SetStr(string k, string v) { d[k] = v; Save(); }
    public static void Remove(string k) { d.Remove(k); Save(); }
    static void Save()
    {
        try
        {
            var lines = new List<string>();
            foreach (var kv in d) lines.Add(kv.Key + "=" + kv.Value);
            File.WriteAllLines(Path.Combine(Dir, "settings.txt"), lines.ToArray());
        }
        catch { }
    }
}

// =====================================================================
//  System services: audio, brightness, Wi-Fi, Bluetooth
// =====================================================================
static class Audio
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumeratorCom { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator { int EnumAudioEndpoints(int f, int m, out IntPtr d); int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice dev); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice { int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        int RegisterControlChangeNotify(IntPtr p); int UnregisterControlChangeNotify(IntPtr p); int GetChannelCount(out uint c);
        int SetMasterVolumeLevel(float l, ref Guid g); int SetMasterVolumeLevelScalar(float l, ref Guid g);
        int GetMasterVolumeLevel(out float l); int GetMasterVolumeLevelScalar(out float l);
        int SetChannelVolumeLevel(uint c, float l, ref Guid g); int SetChannelVolumeLevelScalar(uint c, float l, ref Guid g);
        int GetChannelVolumeLevel(uint c, out float l); int GetChannelVolumeLevelScalar(uint c, out float l);
        int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, ref Guid g); int GetMute([MarshalAs(UnmanagedType.Bool)] out bool m);
    }

    static IAudioEndpointVolume ep;
    static IAudioEndpointVolume Ep()
    {
        if (ep == null)
        {
            var en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
            IMMDevice dev; en.GetDefaultAudioEndpoint(0, 1, out dev);
            Guid iid = typeof(IAudioEndpointVolume).GUID; object o;
            dev.Activate(ref iid, 23, IntPtr.Zero, out o);
            ep = (IAudioEndpointVolume)o;
        }
        return ep;
    }
    public static void Refresh() { ep = null; }
    public static int Get()
    {
        try { float f; Ep().GetMasterVolumeLevelScalar(out f); return (int)Math.Round(f * 100); }
        catch { ep = null; return -1; }
    }
    public static void Set(float v)
    {
        try { Guid g = Guid.Empty; Ep().SetMasterVolumeLevelScalar(Math.Max(0f, Math.Min(1f, v)), ref g); }
        catch (Exception ex) { ep = null; Program.Trace("volume failed: " + ex.Message); }
    }
    public static bool GetMute()
    {
        try { bool m; Ep().GetMute(out m); return m; } catch { ep = null; return false; }
    }
    public static void SetMute(bool m)
    {
        try { Guid g = Guid.Empty; Ep().SetMute(m, ref g); } catch { ep = null; }
    }
}

static class Sys
{
    public static int GetBrightness()
    {
        try
        {
            using (var s = new ManagementObjectSearcher("root\\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness"))
                foreach (ManagementObject o in s.Get()) return Convert.ToInt32(o["CurrentBrightness"]);
        }
        catch { }
        return -1;
    }
    static int want = -1; static bool running; static readonly object bl = new object();
    public static void SetBrightnessAsync(int v)
    {
        lock (bl) { want = v; if (running) return; running = true; }
        System.Threading.ThreadPool.QueueUserWorkItem(delegate
        {
            while (true)
            {
                int n; lock (bl) { n = want; want = -1; if (n < 0) { running = false; return; } }
                SetBrightness(n);
            }
        });
    }
    public static void SetBrightness(int v)
    {
        try
        {
            using (var s = new ManagementObjectSearcher("root\\WMI", "SELECT * FROM WmiMonitorBrightnessMethods"))
                foreach (ManagementObject o in s.Get())
                    o.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)Math.Max(0, Math.Min(100, v)) });
        }
        catch (Exception ex) { Program.Trace("brightness failed: " + ex.Message); }
    }
}

static class Net
{
    public static bool WifiUp, Wired; public static string Ssid = ""; public static int Signal;
    public static string Key() { return WifiUp + Ssid + (Signal / 10) + Wired; }
    public static void Poll()
    {
        bool up = false, wired = false; string ssid = ""; int sig = 0;
        try
        {
            var psi = new ProcessStartInfo("netsh", "wlan show interfaces");
            psi.UseShellExecute = false; psi.CreateNoWindow = true; psi.RedirectStandardOutput = true;
            using (var p = Process.Start(psi))
            {
                string o = p.StandardOutput.ReadToEnd(); p.WaitForExit(4000);
                foreach (var raw in o.Split('\n'))
                {
                    string l = raw.Trim(); int i = l.IndexOf(':'); if (i < 0) continue;
                    string k = l.Substring(0, i).Trim(), v = l.Substring(i + 1).Trim();
                    if (k == "State") up = v.Equals("connected", StringComparison.OrdinalIgnoreCase);
                    else if (k == "SSID") ssid = v;
                    else if (k == "Signal") int.TryParse(v.TrimEnd('%'), out sig);
                }
            }
        }
        catch { }
        if (!up)
        {
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                    if (ni.OperationalStatus == OperationalStatus.Up && ni.NetworkInterfaceType == NetworkInterfaceType.Ethernet) wired = true;
            }
            catch { }
        }
        WifiUp = up; Wired = wired; Ssid = ssid; Signal = sig;
    }
}

static class NetExt
{
    public static List<string> Scan()
    {
        var l = new List<string>();
        try
        {
            var psi = new ProcessStartInfo("netsh", "wlan show networks");
            psi.UseShellExecute = false; psi.CreateNoWindow = true; psi.RedirectStandardOutput = true;
            using (var p = Process.Start(psi))
            {
                string o = p.StandardOutput.ReadToEnd(); p.WaitForExit(6000);
                foreach (var raw in o.Split('\n'))
                {
                    string tt = raw.Trim(); int i = tt.IndexOf(':');
                    if (tt.StartsWith("SSID ") && i > 0) { string nm = tt.Substring(i + 1).Trim(); if (nm.Length > 0 && !l.Contains(nm)) l.Add(nm); }
                }
            }
        }
        catch { }
        return l;
    }
    public static void Connect(string ssid)
    {
        try
        {
            var psi = new ProcessStartInfo("netsh", "wlan connect name=\"" + ssid + "\"");
            psi.UseShellExecute = false; psi.CreateNoWindow = true; psi.RedirectStandardOutput = true;
            using (var p = Process.Start(psi))
            {
                string o = p.StandardOutput.ReadToEnd(); p.WaitForExit(10000);
                if (o.IndexOf("success", StringComparison.OrdinalIgnoreCase) < 0) App.Open("ms-settings:network-wifi");   // no saved profile: let Windows ask for the password
            }
        }
        catch { }
        Net.Poll();
    }
}

static class BT
{
    public static string State = "?", WifiState = "?";   // On, Off, NoRadio, ?
    public static bool Busy, WifiBusy;
    static readonly object gate = new object(); static bool written;
    const string Script = @"param([string]$k='Bluetooth',[string]$a='status')
Add-Type -AssemblyName System.Runtime.WindowsRuntime
$t=([System.WindowsRuntimeSystemExtensions].GetMethods()|?{$_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1'})[0]
function Aw($o,$r){$x=$t.MakeGenericMethod($r).Invoke($null,@($o));$x.Wait(-1)|Out-Null;$x.Result}
[Windows.Devices.Radios.Radio,Windows.System.Devices,ContentType=WindowsRuntime]|Out-Null
[Windows.Devices.Radios.RadioAccessStatus,Windows.System.Devices,ContentType=WindowsRuntime]|Out-Null
[Windows.Devices.Radios.RadioState,Windows.System.Devices,ContentType=WindowsRuntime]|Out-Null
Aw ([Windows.Devices.Radios.Radio]::RequestAccessAsync()) ([Windows.Devices.Radios.RadioAccessStatus])|Out-Null
$rs=Aw ([Windows.Devices.Radios.Radio]::GetRadiosAsync()) ([System.Collections.Generic.IReadOnlyList[Windows.Devices.Radios.Radio]])
$b=$rs|?{$_.Kind -eq $k}
if(-not $b){'NoRadio';exit}
if($a -eq 'on'){Aw ($b.SetStateAsync('On')) ([Windows.Devices.Radios.RadioAccessStatus])|Out-Null}
if($a -eq 'off'){Aw ($b.SetStateAsync('Off')) ([Windows.Devices.Radios.RadioAccessStatus])|Out-Null}
$b.State
";
    public static void Run(string action) { RunKind("Bluetooth", action); }

    // Blocking: call from a background thread. kind = Bluetooth or WiFi
    public static bool RunKind(string kind, string action)
    {
        lock (gate)
        {
            try
            {
                string f = Path.Combine(Cfg.Dir, "radio.ps1");
                if (!written) { File.WriteAllText(f, Script); written = true; }
                var psi = new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -File \"" + f + "\" " + kind + " " + action);
                psi.UseShellExecute = false; psi.CreateNoWindow = true; psi.RedirectStandardOutput = true;
                using (var p = Process.Start(psi))
                {
                    string o = p.StandardOutput.ReadToEnd(); p.WaitForExit(15000);
                    string last = "";
                    foreach (var l in o.Split('\n')) if (l.Trim().Length > 0) last = l.Trim();
                    if (last == "On" || last == "Off" || last == "NoRadio") { if (kind == "Bluetooth") State = last; else WifiState = last; return true; }
                }
            }
            catch { }
            return false;
        }
    }

    // flip a radio in the background; done() runs afterwards
    public static void Toggle(string kind, Action done)
    {
        bool bt = kind == "Bluetooth";
        if (bt ? Busy : WifiBusy) return;
        string cur = bt ? State : WifiState;
        if (cur == "NoRadio") return;
        if (bt) Busy = true; else WifiBusy = true;
        if (bt) State = cur == "On" ? "Off" : "On"; else WifiState = cur == "On" ? "Off" : "On";
        System.Threading.ThreadPool.QueueUserWorkItem(delegate
        {
            if (!RunKind(kind, cur == "On" ? "off" : "on"))
            {   // Windows refused: undo and show the real switch
                if (bt) State = cur; else WifiState = cur;
                Program.Trace(kind + " switch failed");
                App.Open(bt ? "ms-settings:bluetooth" : "ms-settings:network-wifi");
            }
            if (bt) Busy = false; else WifiBusy = false;
            if (done != null) done();
        });
    }
}

// =====================================================================
//  Drawing helpers (macOS-style symbols)
// =====================================================================
static class Ui
{
    public static GraphicsPath Round(RectangleF r, float rad)
    {
        float d = Math.Max(1f, Math.Min(rad * 2, Math.Min(r.Width, r.Height)));
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
    // smooth start and stop, like the Mac dock
    public static double Ease(double p)
    {
        p = Math.Max(0, Math.Min(1, p));
        return p < 0.5 ? 4 * p * p * p : 1 - Math.Pow(-2 * p + 2, 3) / 2;
    }
    public static double EaseOutCubic(double p) { p = Math.Max(0, Math.Min(1, p)); return 1 - Math.Pow(1 - p, 3); }
    public static double EaseInCubic(double p) { p = Math.Max(0, Math.Min(1, p)); return p * p * p; }
    // overshoots a little then settles: the "pop" of the Mac dock coming up
    public static double EaseOutBack(double p)
    {
        p = Math.Max(0, Math.Min(1, p)); double c1 = 1.45, c3 = c1 + 1;
        return 1 + c3 * Math.Pow(p - 1, 3) + c1 * Math.Pow(p - 1, 2);
    }
    // Spotlight-style magnifier, about 14*s square
    public static void Search(Graphics g, float cx, float cy, float s, Color c)
    {
        using (var p = RPen(c, 1.5f * s))
        {
            g.DrawEllipse(p, cx - 6f * s, cy - 6.4f * s, 9.6f * s, 9.6f * s);
            g.DrawLine(p, cx + 2.2f * s, cy + 2.4f * s, cx + 6.2f * s, cy + 6.4f * s);
        }
    }
    public static int Lit(int sig, bool up) { if (!up) return 0; return sig >= 70 ? 3 : (sig >= 40 ? 2 : 1); }
    public static Pen RPen(Color c, float w)
    {
        var p = new Pen(c, w); p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round; return p;
    }
    static Color Dim(Color c) { return Color.FromArgb(Math.Min((int)c.A, 78), c.R, c.G, c.B); }

    // macOS Wi-Fi symbol: a wedge and two bands, each a 90-degree sector. About 20*s wide, 14*s tall.
    public static void Wifi(Graphics g, float x, float cy, float s, int lit, Color c)
    {
        float cx = x + 10f * s, by = cy + 6.6f * s;
        float[] r0 = { 0f, 6.5f * s, 11.4f * s }, r1 = { 4.7f * s, 9.5f * s, 14.3f * s };
        for (int i = 0; i < 3; i++)
        {
            Color col = (i + 1 <= lit) ? c : Dim(c);
            using (var p = new GraphicsPath())
            {
                if (r0[i] <= 0f) p.AddPie(cx - r1[i], by - r1[i], 2 * r1[i], 2 * r1[i], 225, 90);
                else
                {
                    p.AddArc(cx - r1[i], by - r1[i], 2 * r1[i], 2 * r1[i], 225, 90);
                    p.AddArc(cx - r0[i], by - r0[i], 2 * r0[i], 2 * r0[i], 315, -90);
                    p.CloseFigure();
                }
                using (var b = new SolidBrush(col)) g.FillPath(b, p);
                using (var pen = new Pen(col, 0.9f * s)) { pen.LineJoin = LineJoin.Round; g.DrawPath(pen, p); }
            }
        }
    }

    // macOS battery: outline, rounded fill, nub, lightning bolt when charging. About 27*s wide.
    public static void Battery(Graphics g, float x, float cy, float s, int pct, bool charging)
    {
        float w = 24.5f * s, h = 12f * s, y = cy - h / 2;
        using (var path = Round(new RectangleF(x, y, w, h), 3.6f * s))
        using (var pen = new Pen(Color.FromArgb(125, 255, 255, 255), 1.15f * s))
            g.DrawPath(pen, path);
        using (var b = new SolidBrush(Color.FromArgb(125, 255, 255, 255)))
        using (var nub = Round(new RectangleF(x + w + 1.3f * s, cy - 2.4f * s, 2f * s, 4.8f * s), 1f * s))
            g.FillPath(b, nub);
        Color fill = charging ? Color.FromArgb(50, 215, 90) : (pct <= 20 ? Color.FromArgb(255, 69, 58) : Color.White);
        float inner = Math.Max(2.6f * s, (w - 3.6f * s) * Math.Max(0, Math.Min(100, pct)) / 100f);
        using (var path = Round(new RectangleF(x + 1.8f * s, y + 1.8f * s, inner, h - 3.6f * s), 2f * s))
        using (var b = new SolidBrush(fill))
            g.FillPath(b, path);
        if (charging)
        {
            float bh = 9.2f * s, bw = bh * 0.62f, bx = x + w / 2 - bw / 2, by = cy - bh / 2;
            PointF[] P = { new PointF(.64f, 0f), new PointF(.08f, .58f), new PointF(.46f, .58f), new PointF(.34f, 1f), new PointF(.94f, .36f), new PointF(.54f, .36f) };
            for (int i = 0; i < P.Length; i++) P[i] = new PointF(bx + P[i].X * bw, by + P[i].Y * bh);
            using (var b = new SolidBrush(Color.White)) g.FillPolygon(b, P);
            using (var pen = new Pen(Color.FromArgb(110, 0, 0, 0), 0.8f * s)) { pen.LineJoin = LineJoin.Round; g.DrawPolygon(pen, P); }
        }
    }

    // Bluetooth rune, height h, centred on (cx, cy)
    public static void Bluetooth(Graphics g, float cx, float cy, float h, Color c, float pw)
    {
        float k = h / 16f;
        PointF[] P = { new PointF(1.6f, 4.6f), new PointF(8.4f, 11.4f), new PointF(5f, 15f), new PointF(5f, 1f), new PointF(8.4f, 4.6f), new PointF(1.6f, 11.4f) };
        for (int i = 0; i < P.Length; i++) P[i] = new PointF(cx + (P[i].X - 5f) * k, cy + (P[i].Y - 8f) * k);
        using (var p = RPen(c, pw)) g.DrawLines(p, P);
    }

    public static float SpeakerW(float h) { return h * 1.02f; }
    public static void Speaker(Graphics g, float x, float cy, float h, int level, bool mute, Color c, float pw)
    {
        float k = h / 14f, oy = cy - 7f * k;
        PointF[] B = { new PointF(0.6f, 4.8f), new PointF(3f, 4.8f), new PointF(6.8f, 1.4f), new PointF(6.8f, 12.6f), new PointF(3f, 9.2f), new PointF(0.6f, 9.2f) };
        for (int i = 0; i < B.Length; i++) B[i] = new PointF(x + B[i].X * k, oy + B[i].Y * k);
        using (var b = new SolidBrush(c)) g.FillPolygon(b, B);
        using (var p = RPen(c, pw * 0.8f)) g.DrawPolygon(p, B);
        using (var p = RPen(c, pw))
        {
            if (mute)
            {
                g.DrawLine(p, x + 9.4f * k, oy + 4.6f * k, x + 13.2f * k, oy + 9.4f * k);
                g.DrawLine(p, x + 13.2f * k, oy + 4.6f * k, x + 9.4f * k, oy + 9.4f * k);
            }
            else
            {
                if (level > 0) g.DrawArc(p, x + 7f * k - 3.2f * k, oy + 7f * k - 3.2f * k, 6.4f * k, 6.4f * k, -48, 96);
                if (level > 1) g.DrawArc(p, x + 7f * k - 6f * k, oy + 7f * k - 6f * k, 12f * k, 12f * k, -48, 96);
            }
        }
    }

    public static void Sun(Graphics g, float cx, float cy, float r, Color c, float pw)
    {
        using (var p = RPen(c, pw))
        {
            g.DrawEllipse(p, cx - r * 0.38f, cy - r * 0.38f, r * 0.76f, r * 0.76f);
            for (int i = 0; i < 8; i++)
            {
                double a = i * Math.PI / 4;
                g.DrawLine(p, (float)(cx + Math.Cos(a) * r * 0.66), (float)(cy + Math.Sin(a) * r * 0.66),
                              (float)(cx + Math.Cos(a) * r * 0.96), (float)(cy + Math.Sin(a) * r * 0.96));
            }
        }
    }

    // crescent moon (Focus)
    public static void Moon(Graphics g, float cx, float cy, float r, Color c)
    {
        using (var outer = new GraphicsPath()) using (var cut = new GraphicsPath())
        {
            outer.AddEllipse(cx - r, cy - r, 2 * r, 2 * r);
            cut.AddEllipse(cx - r * 0.25f, cy - r * 1.15f, r * 1.7f, r * 1.7f);
            using (var rg = new Region(outer))
            {
                rg.Exclude(cut);
                using (var b = new SolidBrush(c)) g.FillRegion(b, rg);
            }
        }
    }

    // Control Center symbol: two small switches
    public static void ControlCenter(Graphics g, float cx, float cy, float s, Color c)
    {
        float w = 15f * s, h = 6.6f * s, k = 3.6f * s, x = cx - w / 2;
        using (var path = Round(new RectangleF(x, cy - 7.3f * s, w, h), h / 2))
        using (var pen = new Pen(c, 1.2f * s)) g.DrawPath(pen, path);
        using (var b = new SolidBrush(c)) g.FillEllipse(b, x + 1.6f * s, cy - 7.3f * s + (h - k) / 2, k, k);
        using (var path = Round(new RectangleF(x, cy + 0.9f * s, w, h), h / 2))
        {
            path.AddEllipse(x + w - k - 1.6f * s, cy + 0.9f * s + (h - k) / 2, k, k);   // knob is a hole
            using (var b = new SolidBrush(c)) g.FillPath(b, path);
        }
    }

    // macOS toggle switch
    public static void Switch(Graphics g, float x, float cy, float s, bool on)
    {
        float w = 36f * s, h = 21f * s, kd = 17f * s;
        using (var p = Round(new RectangleF(x, cy - h / 2, w, h), h / 2))
        using (var b = new SolidBrush(on ? Color.FromArgb(10, 132, 255) : Color.FromArgb(255, 99, 99, 106))) g.FillPath(b, p);
        float kx = on ? x + w - kd - 2 * s : x + 2 * s;
        using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, kx, cy - kd / 2, kd, kd);
    }

    public static void Check(Graphics g, float x, float cy, float s, Color c)
    {
        using (var p = RPen(c, 1.8f * s))
            g.DrawLines(p, new PointF[] { new PointF(x, cy), new PointF(x + 3.6f * s, cy + 3.8f * s), new PointF(x + 10f * s, cy - 4.6f * s) });
    }

    public static void Play(Graphics g, float cx, float cy, float h, Color c)
    {
        PointF[] P = { new PointF(cx - h * 0.32f, cy - h / 2), new PointF(cx + h * 0.48f, cy), new PointF(cx - h * 0.32f, cy + h / 2) };
        using (var b = new SolidBrush(c)) g.FillPolygon(b, P);
        using (var p = RPen(c, h * 0.12f)) g.DrawPolygon(p, P);
    }
    public static void Pause(Graphics g, float cx, float cy, float h, Color c)
    {
        float w = h * 0.26f;
        using (var b = new SolidBrush(c))
            for (int i = 0; i < 2; i++)
                using (var p = Round(new RectangleF(cx - h * 0.34f + i * h * 0.42f, cy - h / 2, w, h), w * 0.3f)) g.FillPath(b, p);
    }
    public static void Forward(Graphics g, float cx, float cy, float h, Color c)
    {
        for (int i = 0; i < 2; i++) Play(g, cx - h * 0.28f + i * h * 0.62f, cy, h * 0.9f, c);
    }
    // Nearby sharing (AirDrop-style rings)
    public static void NearShare(Graphics g, float cx, float cy, float r, Color c, float pw)
    {
        using (var p = RPen(c, pw))
        {
            g.DrawArc(p, cx - r, cy - r, 2 * r, 2 * r, 132, 276);
            g.DrawArc(p, cx - r * 0.55f, cy - r * 0.55f, r * 1.1f, r * 1.1f, 132, 276);
        }
        using (var b = new SolidBrush(c)) g.FillEllipse(b, cx - r * 0.16f, cy - r * 0.16f, r * 0.32f, r * 0.32f);
    }
    // Screen mirroring: two overlapping screens
    public static void Mirror(Graphics g, float cx, float cy, float r, Color c, float pw)
    {
        using (var p = RPen(c, pw))
        {
            using (var path = Round(new RectangleF(cx - r * 0.95f, cy - r * 0.7f, r * 1.4f, r * 1.0f), 2f * pw)) g.DrawPath(p, path);
            using (var path = Round(new RectangleF(cx - r * 0.45f, cy - r * 0.25f, r * 1.4f, r * 1.0f), 2f * pw))
            {
                using (var b = new SolidBrush(Color.FromArgb(60, c))) g.FillPath(b, path);
                g.DrawPath(p, path);
            }
        }
    }
    public static void Monitor(Graphics g, float cx, float cy, float r, Color c, float pw)
    {
        using (var p = RPen(c, pw))
        {
            using (var path = Round(new RectangleF(cx - r, cy - r * 0.78f, 2 * r, r * 1.3f), 2f * pw)) g.DrawPath(p, path);
            g.DrawLine(p, cx, cy + r * 0.52f, cx, cy + r * 0.88f);
            g.DrawLine(p, cx - r * 0.45f, cy + r * 0.9f, cx + r * 0.45f, cy + r * 0.9f);
        }
    }
    // AirPlay-style audio output symbol
    public static void AirPlay(Graphics g, float cx, float cy, float r, Color c, float pw)
    {
        using (var p = RPen(c, pw))
        {
            g.DrawArc(p, cx - r, cy - r * 1.05f, 2 * r, 2 * r, 150, 240);
            g.DrawArc(p, cx - r * 0.55f, cy - r * 0.6f, r * 1.1f, r * 1.1f, 150, 240);
        }
        PointF[] P = { new PointF(cx - r * 0.5f, cy + r * 0.9f), new PointF(cx + r * 0.5f, cy + r * 0.9f), new PointF(cx, cy + r * 0.25f) };
        using (var b = new SolidBrush(c)) g.FillPolygon(b, P);
    }

    // four-pane Windows logo, about 12*s wide
    public static void WinLogo(Graphics g, float x, float cy, float s, Color c)
    {
        float a = 5.3f * s, gp = 1.3f * s, y = cy - a - gp / 2;
        using (var b = new SolidBrush(c))
            for (int i = 0; i < 4; i++)
            {
                float px = x + (i % 2) * (a + gp), py = y + (i / 2) * (a + gp);
                using (var p = Round(new RectangleF(px, py, a, a), 1.1f * s)) g.FillPath(b, p);
            }
    }
}

// =====================================================================
//  Windows taskbar control
// =====================================================================
static class Taskbar
{
    static IntPtr Tray() { return N.FindWindow("Shell_TrayWnd", null); }

    static bool GetAuto()
    {
        var d = new N.APPBARDATA(); d.cbSize = Marshal.SizeOf(typeof(N.APPBARDATA)); d.hWnd = Tray();
        return ((int)N.SHAppBarMessage(4, ref d) & 1) != 0;
    }
    static void SetAuto(bool on)
    {
        var d = new N.APPBARDATA(); d.cbSize = Marshal.SizeOf(typeof(N.APPBARDATA)); d.hWnd = Tray();
        d.lParam = (IntPtr)(on ? 1 : 0);
        N.SHAppBarMessage(10, ref d);
    }
    static void ShowAll(bool vis)
    {
        int cmd = vis ? 5 : 0;
        N.ShowWindow(Tray(), cmd);
        N.EnumProc cb = delegate(IntPtr h, IntPtr l)
        {
            var sb = new StringBuilder(64); N.GetClassName(h, sb, 64);
            if (sb.ToString() == "Shell_SecondaryTrayWnd") N.ShowWindow(h, cmd);
            return true;
        };
        N.EnumWindows(cb, IntPtr.Zero); GC.KeepAlive(cb);
    }
    // Explorer re-shows the taskbar when you press the Win key, touch the screen edge, or restart.
    // This hook runs the moment that happens and hides it again, so it never visibly appears.
    static N.WinEventProc proc; static IntPtr hook = IntPtr.Zero;
    static void StopGuard() { if (hook != IntPtr.Zero) { N.UnhookWinEvent(hook); hook = IntPtr.Zero; } }
    static uint guardTid;
    static void StartGuard()
    {
        IntPtr tray = Tray(); if (tray == IntPtr.Zero) return;
        uint pid; uint tid = N.GetWindowThreadProcessId(tray, out pid);
        if (hook != IntPtr.Zero && tid == guardTid) return;   // already guarding this Explorer
        StopGuard(); guardTid = tid;
        proc = delegate(IntPtr hk, uint ev, IntPtr hwnd, int idObj, int idChild, uint th, uint tm)
        {
            if (idObj != 0 || hwnd == IntPtr.Zero) return;
            var sb = new StringBuilder(40); N.GetClassName(hwnd, sb, 40); string c = sb.ToString();
            if ((c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd") && N.IsWindowVisible(hwnd) && Cfg.Bool("hideTaskbar", true)) N.ShowWindow(hwnd, 0);
        };
        hook = N.SetWinEventHook(0x8002, 0x800B, IntPtr.Zero, proc, pid, tid, 0);   // show .. location change, taskbar thread only
    }

    // hide=true: taskbar (and its tray icons) disappear; false: original taskbar comes back
    public static void Apply(bool hide)
    {
        if (!hide) StopGuard();
        if (hide)
        {
            string o = Cfg.Str("origAuto", null);
            if (o == null) { o = GetAuto() ? "1" : "0"; Cfg.SetStr("origAuto", o); }
            if (!GetAuto()) SetAuto(true);
            ShowAll(false);
            StartGuard();
        }
        else
        {
            ShowAll(true);
            string o = Cfg.Str("origAuto", null);
            if (o != null) { SetAuto(o == "1"); Cfg.Remove("origAuto"); }
        }
    }
    public static void Watchdog()
    {
        if (Cfg.Bool("hideTaskbar", true) && N.IsWindowVisible(Tray())) ShowAll(false);
    }
}

// =====================================================================
//  App-wide helpers
// =====================================================================
static class App
{
    public static MenuBar Bar; public static DockForm Dock; public static bool Restarting;
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    static string face;

    // Windows 11 ships "Segoe UI Variable", the closest thing to the Mac system font
    public static string Face
    {
        get
        {
            if (face == null)
            {
                face = "Segoe UI";
                try { foreach (var f in FontFamily.Families) if (f.Name == "Segoe UI Variable Text") face = f.Name; } catch { }
            }
            return face;
        }
    }

    static System.Drawing.Text.PrivateFontCollection pfc; static FontFamily reg, semi;
    static void LoadFonts()
    {
        if (pfc != null) return;
        pfc = new System.Drawing.Text.PrivateFontCollection();
        foreach (var n in new string[] { "Inter-Regular.ttf", "Inter-SemiBold.ttf" })
            try { string f = Path.Combine(Application.StartupPath, n); if (File.Exists(f)) pfc.AddFontFile(f); } catch { }
        foreach (var f in pfc.Families) { if (f.Name.IndexOf("Semi", StringComparison.OrdinalIgnoreCase) >= 0) semi = f; else reg = f; }
    }
    // Inter (bundled) is a close free match for the Mac system font; Segoe is the fallback
    public static Font UiFont(float px, bool bold)
    {
        LoadFonts();
        FontFamily f = bold ? semi : reg;
        if (f != null) return new Font(f, px, FontStyle.Regular, GraphicsUnit.Pixel);
        return new Font(Face, px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
    }

    public static float Dpi()
    {
        IntPtr dc = N.GetDC(IntPtr.Zero); int d = N.GetDeviceCaps(dc, 88); N.ReleaseDC(IntPtr.Zero, dc);
        return d <= 0 ? 1f : d / 96f;
    }
    public static void Open(string uri) { try { Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }); } catch { } }
    public static void KeyCombo(byte mod, byte key)
    {
        N.keybd_event(mod, 0, 0, UIntPtr.Zero); N.keybd_event(key, 0, 0, UIntPtr.Zero);
        N.keybd_event(key, 0, 2, UIntPtr.Zero); N.keybd_event(mod, 0, 2, UIntPtr.Zero);
    }
    public static void Key(byte vk) { N.keybd_event(vk, 0, 0, UIntPtr.Zero); N.keybd_event(vk, 0, 2, UIntPtr.Zero); }

    const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    const string SerializeKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize";
    public static bool AutoStartOn()
    {
        using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("MacBar") != null;
    }
    public static void SetAutoStart(bool on)
    {
        try
        {
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on) k.SetValue("MacBar", "\"" + Application.ExecutablePath + "\"");
                else k.DeleteValue("MacBar", false);
            }
        }
        catch { }
        try
        {
            string lnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "MacBar.lnk");
            if (on)
            {
                Type wt = Type.GetTypeFromProgID("WScript.Shell"); object sh = Activator.CreateInstance(wt);
                object sc = wt.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
                Type st = sc.GetType();
                st.InvokeMember("TargetPath", System.Reflection.BindingFlags.SetProperty, null, sc, new object[] { Application.ExecutablePath });
                st.InvokeMember("WorkingDirectory", System.Reflection.BindingFlags.SetProperty, null, sc, new object[] { Path.GetDirectoryName(Application.ExecutablePath) });
                st.InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, sc, null);
            }
            else if (File.Exists(lnk)) File.Delete(lnk);
            using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder"))
            {
                if (on) k.SetValue("MacBar.lnk", new byte[] { 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, RegistryValueKind.Binary);
                else k.DeleteValue("MacBar.lnk", false);
            }
        }
        catch { }
        try
        {
            // Windows 11 "Startup apps" switch: make sure MacBar is switched ON there
            using (var k = Registry.CurrentUser.CreateSubKey(ApprovedKey))
            {
                if (on) k.SetValue("MacBar", new byte[] { 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, RegistryValueKind.Binary);
                else k.DeleteValue("MacBar", false);
            }
            // remove Windows' built-in ~10 second delay before startup apps run
            if (on) using (var k = Registry.CurrentUser.CreateSubKey(SerializeKey)) k.SetValue("StartupDelayInMSec", 0, RegistryValueKind.DWord);
        }
        catch { }
    }

    public static ContextMenuStrip BuildMenu() { var m = new ContextMenuStrip(); FillMenu(m); return m; }

    public static void FillMenu(ContextMenuStrip m)
    {
        var dark = new ToolStripMenuItem("Dark top bar (instead of clear)");
        var ccl = new ToolStripMenuItem("Light Control Center and menus");
        var auto = new ToolStripMenuItem("Hide dock while an app is open");
        var tb = new ToolStripMenuItem("Show the Windows taskbar");
        var st = new ToolStripMenuItem("Start with Windows");
        var edge = new ToolStripMenuItem("Reveal dock at screen bottom while apps are open");
        var logs = new ToolStripMenuItem("Open MacBar log folder");
        logs.Click += delegate { try { Process.Start(Cfg.Dir); } catch { } };
        var restore = new ToolStripMenuItem("Restore Windows defaults and quit");
        var quit = new ToolStripMenuItem("Quit MacBar");
        Action sync = delegate
        {
            dark.Checked = Cfg.Bool("barDark", false);
            ccl.Checked = Cfg.Bool("ccLight", true);
            auto.Checked = Cfg.Bool("dockSmart", true);
            edge.Checked = Cfg.Bool("dockEdge", false);
            tb.Checked = !Cfg.Bool("hideTaskbar", true);
            st.Checked = AutoStartOn();
        };
        sync();
        m.Opening += delegate { sync(); };
        dark.Click += delegate { Cfg.Set("barDark", !Cfg.Bool("barDark", false)); if (Bar != null) Bar.Draw(); };
        auto.Click += delegate { Cfg.Set("dockSmart", !Cfg.Bool("dockSmart", true)); };
        tb.Click += delegate
        {
            bool hide = Cfg.Bool("hideTaskbar", true);
            Cfg.Set("hideTaskbar", !hide);
            Taskbar.Apply(!hide);
            if (Bar != null) Bar.RegisterBar();
        };
        ccl.Click += delegate { Cfg.Set("ccLight", !Cfg.Bool("ccLight", true)); };
        edge.Click += delegate { Cfg.Set("dockEdge", !Cfg.Bool("dockEdge", false)); };
        st.Click += delegate { bool on = AutoStartOn(); SetAutoStart(!on); Cfg.Set("noAutoStart", on); };
        restore.Click += delegate
        {
            SetAutoStart(false); Cfg.Set("noAutoStart", true); Cfg.Set("hideTaskbar", false); Taskbar.Apply(false);
            Cfg.SetStr("quitAt", DateTime.UtcNow.Ticks.ToString());
            if (Bar != null) Bar.Close();
        };
        quit.Click += delegate { Cfg.SetStr("quitAt", DateTime.UtcNow.Ticks.ToString()); if (Bar != null) Bar.Close(); };
        if (m.Items.Count > 0) m.Items.Add(new ToolStripSeparator());
        m.Items.AddRange(new ToolStripItem[] { dark, ccl, auto, edge, tb, st, logs, new ToolStripSeparator(), restore, quit });
    }
}

// =====================================================================
//  Frame clock: one animation step per screen refresh
// =====================================================================
static class Frame
{
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")] static extern int DwmFlush();
    static readonly List<Action> list = new List<Action>(); static Control ui; static volatile bool pending;
    static readonly System.Threading.AutoResetEvent wake = new System.Threading.AutoResetEvent(false);
    static volatile int count;
    public static bool Busy { get { return count > 0; } }
    [System.Runtime.InteropServices.DllImport("winmm.dll")] static extern int timeBeginPeriod(int ms);
    static readonly Stopwatch clock = Stopwatch.StartNew(); static double last, total, worst; static int frames;
    static void Measure()
    {
        double now = clock.Elapsed.TotalMilliseconds, gap = now - last; last = now;
        if (gap > 150) { frames = 0; total = worst = 0; return; }   // a new animation
        frames++; total += gap; worst = Math.Max(worst, gap);
        if (frames == 40) Program.Trace("frames: average " + (total / frames).ToString("0.0") + " ms, worst " + worst.ToString("0.0") + " ms");
    }
    public static void Start(Action a)     // UI thread only
    {
        if (ui == null)
        {
            ui = new Control(); ui.CreateControl(); var h = ui.Handle;
            timeBeginPeriod(1);
            try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.AboveNormal; } catch { }
            var t = new System.Threading.Thread(Loop); t.IsBackground = true; t.Priority = System.Threading.ThreadPriority.AboveNormal; t.Start();
        }
        if (!list.Contains(a)) list.Add(a);
        count = list.Count; wake.Set();
    }
    public static void Stop(Action a) { list.Remove(a); count = list.Count; }
    static void Loop()
    {
        var sw = new Stopwatch();
        while (true)
        {
            if (count == 0) wake.WaitOne();
            sw.Restart(); DwmFlush();
            if (sw.ElapsedMilliseconds < 4) System.Threading.Thread.Sleep(6);
            if (pending) continue;
            pending = true;
            try { ui.BeginInvoke(new Action(Run)); } catch { pending = false; }
        }
    }
    static void Run()
    {
        pending = false; Measure();
        foreach (var a in list.ToArray()) try { a(); } catch { }
    }
}

// =====================================================================
//  App open / close animations (a click-through picture drawn over the screen)
// =====================================================================
class Ghost : Layered
{
    // the picture is prepared once; each frame is only a fast GDI stretch (no per-frame bitmaps)
    IntPtr screen, srcDc, dstDc, srcBmp, dstBmp, oldSrc, oldDst; int sw0, sh0;
    RectangleF from, to; double ms; bool closing; Stopwatch sw; Action step;
    protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ExStyle |= 0x20; return cp; } }
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, int sw, int sh, int rop);
    [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int w, int h);

    static void Play(Bitmap b, RectangleF from, RectangleF to, double ms, bool closing)
    {
        var g = new Ghost(); g.from = from; g.to = to; g.ms = ms; g.closing = closing; g.sw0 = b.Width; g.sh0 = b.Height;
        g.screen = N.GetDC(IntPtr.Zero); g.srcDc = N.CreateCompatibleDC(g.screen); g.dstDc = N.CreateCompatibleDC(g.screen);
        g.srcBmp = b.GetHbitmap(Color.FromArgb(0)); b.Dispose();
        g.dstBmp = CreateCompatibleBitmap(g.screen, (int)Math.Max(from.Width, to.Width) + 1, (int)Math.Max(from.Height, to.Height) + 1);
        g.oldSrc = N.SelectObject(g.srcDc, g.srcBmp); g.oldDst = N.SelectObject(g.dstDc, g.dstBmp);
        g.Show(); g.sw = Stopwatch.StartNew(); g.step = g.Step; Frame.Start(g.step); g.Step();
    }
    void Step()
    {
        double p = Math.Min(1.0, sw.Elapsed.TotalMilliseconds / ms);
        float e = (float)(1 - Math.Pow(1 - p, closing ? 3 : 5));   // fast start, long soft landing
        int x = (int)Math.Round(from.X + (to.X - from.X) * e), y = (int)Math.Round(from.Y + (to.Y - from.Y) * e);
        int w = Math.Max(1, (int)Math.Round(from.Width + (to.Width - from.Width) * e)), h = Math.Max(1, (int)Math.Round(from.Height + (to.Height - from.Height) * e));
        double al = closing ? 1 - Ui.Ease(p) : (p < 0.65 ? 1 : 1 - Ui.Ease((p - 0.65) / 0.35));
        StretchBlt(dstDc, 0, 0, w, h, srcDc, 0, 0, sw0, sh0, 0x00CC0020);
        var sz = new N.SIZE(w, h); var zero = new N.POINT(0, 0); var at = new N.POINT(x, y);
        var bf = new N.BLEND(); bf.Op = 0; bf.Flags = 0; bf.Alpha = (byte)Math.Round(255 * al); bf.Format = 1;
        N.UpdateLayeredWindow(Handle, screen, ref at, ref sz, dstDc, ref zero, 0, ref bf, 2);
        if (p >= 1)
        {
            Frame.Stop(step);
            N.SelectObject(srcDc, oldSrc); N.SelectObject(dstDc, oldDst); N.DeleteObject(srcBmp); N.DeleteObject(dstBmp);
            N.DeleteDC(srcDc); N.DeleteDC(dstDc); N.ReleaseDC(IntPtr.Zero, screen); Close();
        }
    }

    // opening: the dock icon unfolds into a window-shaped card, which then melts into the real app
    public static void Open(Bitmap icon, Rectangle start)
    {
        Rectangle sc = Screen.PrimaryScreen.Bounds;
        float w = sc.Width * 0.6f, h = sc.Height * 0.64f;
        var card = new Bitmap(640, (int)(640 * h / w), PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(card))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            using (var path = Ui.Round(new RectangleF(0, 0, card.Width, card.Height), 16))
            using (var br = new SolidBrush(Color.FromArgb(235, 244, 244, 246))) g.FillPath(br, path);
            g.DrawImage(icon, (card.Width - 112) / 2, (card.Height - 112) / 2, 112, 112);
        }
        Play(card, start, new RectangleF(sc.X + (sc.Width - w) / 2, sc.Y + (sc.Height - h) / 2, w, h), 520, false);
    }

    // minimise from the dock: the window shrinks down into its icon
    public static void Minimise(IntPtr h, Rectangle target)
    {
        if (h != tracked || shot == null) return;
        var b = shot; shot = null; tracked = IntPtr.Zero;
        Play(b, shotRect, target, 340, true);
    }

    // closing: keep a recent picture of the front window, then shrink and fade it when it goes away
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out N.RECT r);
    static IntPtr tracked; static Bitmap shot; static Rectangle shotRect; static volatile bool busy;
    static N.WinEventProc proc; static WTimer watch;
    public static void Watch()
    {
        if (watch != null) return;
        watch = new WTimer(); watch.Interval = 600; watch.Tick += delegate { Snap(); }; watch.Start();
        proc = delegate(IntPtr hk, uint ev, IntPtr h, int idObj, int idChild, uint th, uint tm)
        {
            if (idObj != 0 || h != tracked || shot == null) return;
            if (ev != 0x8001 && ev != 0x8003) return;          // destroyed or hidden
            var b = shot; shot = null; tracked = IntPtr.Zero;
            var r = (RectangleF)shotRect;
            var end = r; end.Inflate(-r.Width * 0.07f, -r.Height * 0.07f);
            Play(b, r, end, 240, true);
        };
        N.SetWinEventHook(0x8001, 0x8003, IntPtr.Zero, proc, 0, 0, 2);   // skip our own process
    }
    static void Snap()
    {
        if (busy || Frame.Busy) return;
        IntPtr h = N.GetForegroundWindow();
        if (h == IntPtr.Zero || !N.IsWindowVisible(h) || N.IsIconic(h)) return;
        uint pid; N.GetWindowThreadProcessId(h, out pid); if (pid == (uint)Process.GetCurrentProcess().Id) return;
        var cn = new StringBuilder(64); N.GetClassName(h, cn, 64); string c = cn.ToString();
        if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd") return;
        N.RECT wr; if (!GetWindowRect(h, out wr)) return;
        var rect = Rectangle.Intersect(Rectangle.FromLTRB(wr.left, wr.top, wr.right, wr.bottom), Screen.PrimaryScreen.Bounds);
        if (rect.Width < 200 || rect.Height < 150) return;
        busy = true; var ui = watch;
        var ctx = System.Threading.SynchronizationContext.Current;
        System.Threading.ThreadPool.QueueUserWorkItem(delegate
        {
            try
            {
                var b = new Bitmap(rect.Width, rect.Height, PixelFormat.Format32bppPArgb);
                using (var g = Graphics.FromImage(b)) g.CopyFromScreen(rect.Location, Point.Empty, rect.Size);
                ctx.Post(delegate
                {
                    if (N.GetForegroundWindow() != h) { b.Dispose(); return; }
                    if (shot != null) shot.Dispose();
                    shot = b; shotRect = rect; tracked = h;
                }, null);
            }
            catch { }
            finally { busy = false; }
        });
    }
}

// =====================================================================
//  Per-pixel-alpha window base (true transparency)
// =====================================================================
abstract class Layered : Form
{
    protected int PX, PY, PW, PH;
    protected Layered()
    {
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true;
        StartPosition = FormStartPosition.Manual;
    }
    protected virtual bool NoAct { get { return true; } }
    protected override CreateParams CreateParams
    {
        get { var cp = base.CreateParams; cp.ExStyle |= 0x80000 | 0x80; if (NoAct) cp.ExStyle |= 0x08000000; return cp; }
    }
    protected override bool ShowWithoutActivation { get { return NoAct; } }

    // ---- smooth pop-up / fade-away for the panels ----
    protected bool openAnim; Bitmap lastShown; int popBX, popBY, popMode; DateTime popStart; Action popStep;
    protected void Present(Bitmap bmp, int x, int y)
    {
        if (popMode == 2 && !openAnim) return;          // already fading away
        if (lastShown != null) lastShown.Dispose();
        lastShown = (Bitmap)bmp.Clone(); popBX = x; popBY = y;
        if (openAnim) { openAnim = false; StartPop(1); }
        else if (popMode != 1) Push(bmp, x, y, 255);
    }
    public void Dismiss()
    {
        if (!Visible || popMode == 2) return;
        if (lastShown == null) { Hide(); return; }
        StartPop(2);
    }
    void StartPop(int mode)
    {
        popMode = mode; popStart = DateTime.UtcNow;
        if (popStep == null) popStep = PopTick;
        Frame.Start(popStep); PopTick();
    }
    void StopPop() { if (popStep != null) Frame.Stop(popStep); popMode = 0; }
    void PopTick()
    {
        if (lastShown == null) { StopPop(); return; }
        double p = Math.Min(1.0, (DateTime.UtcNow - popStart).TotalMilliseconds / (popMode == 1 ? 300.0 : 180.0));
        try
        {
            if (popMode == 2) Push(lastShown, popBX, popBY, (byte)Math.Round(255 * (1 - Ui.Ease(p))));
            else if (p >= 1) Push(lastShown, popBX, popBY, 255);
            else
            {
                float k = 0.94f + 0.06f * (float)(1 - Math.Pow(1 - p, 4));
                using (var f = new Bitmap(lastShown.Width, lastShown.Height, PixelFormat.Format32bppPArgb))
                using (var g = Graphics.FromImage(f))
                {
                    g.InterpolationMode = InterpolationMode.Bilinear;
                    g.DrawImage(lastShown, new RectangleF(f.Width * (1 - k) / 2f, 0, f.Width * k, f.Height * k));
                    Push(f, popBX, popBY, (byte)Math.Round(255 * Math.Min(1.0, p * 2.2)));
                }
            }
        }
        catch { }
        if (p >= 1) { int m = popMode; StopPop(); if (m == 2) Hide(); }
    }

    protected void Push(Bitmap bmp, int x, int y) { Push(bmp, x, y, 255); }
    protected void Push(Bitmap bmp, int x, int y, byte alpha)
    {
        if (!IsHandleCreated) return;
        PX = x; PY = y; PW = bmp.Width; PH = bmp.Height;
        IntPtr scr = N.GetDC(IntPtr.Zero), mem = N.CreateCompatibleDC(scr), hb = IntPtr.Zero, old = IntPtr.Zero;
        try
        {
            hb = bmp.GetHbitmap(Color.FromArgb(0));
            old = N.SelectObject(mem, hb);
            var sz = new N.SIZE(bmp.Width, bmp.Height); var src = new N.POINT(0, 0); var dst = new N.POINT(x, y);
            var bf = new N.BLEND(); bf.Op = 0; bf.Flags = 0; bf.Alpha = alpha; bf.Format = 1;
            N.UpdateLayeredWindow(Handle, scr, ref dst, ref sz, mem, ref src, 0, ref bf, 2);
        }
        finally
        {
            N.ReleaseDC(IntPtr.Zero, scr);
            if (hb != IntPtr.Zero) { N.SelectObject(mem, old); N.DeleteObject(hb); }
            N.DeleteDC(mem);
        }
    }
}

// =====================================================================
//  macOS-style dropdown menu (Wi-Fi, Bluetooth, Battery)
// =====================================================================
class MItem
{
    public string Text; public bool Header, Sep, Check, Switch, On, Disabled; public Action Click; public Rectangle R;
}

class MacMenu : Layered
{
    float s; int M, bw, bh, px, py; Rectangle panel; List<MItem> items = new List<MItem>(); int hover = -1;
    Font fN, fB; Bitmap shadow; StringFormat sf = new StringFormat();
    public string Kind = ""; DateTime hiddenAt = DateTime.MinValue;
    protected override bool NoAct { get { return false; } }

    public MacMenu()
    {
        s = App.Dpi(); M = (int)(22 * s);
        fN = App.UiFont(13.5f * s, false);
        fB = App.UiFont(13.5f * s, true);
        sf.Trimming = StringTrimming.EllipsisCharacter; sf.FormatFlags = StringFormatFlags.NoWrap;
        Deactivate += delegate { Dismiss(); };
    }
    protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); if (!Visible) hiddenAt = DateTime.UtcNow; }

    public void Open(string kind, List<MItem> its, int screenX, int screenY)
    {
        if (Visible && Kind == kind) { Dismiss(); return; }
        if (!Visible && Kind == kind && (DateTime.UtcNow - hiddenAt).TotalMilliseconds < 300) return;
        Kind = kind; Build(its);
        Rectangle sb = Screen.PrimaryScreen.Bounds;
        px = Math.Min(screenX, sb.Right - panel.Width - (int)(8 * s)) - M; py = screenY - M;
        hover = -1; Show(); openAnim = true; Render(); Activate();
    }

    // replace the rows while the menu is open (for example when a Wi-Fi scan finishes)
    public void Refresh(string kind, List<MItem> its)
    {
        if (!Visible || Kind != kind) return;
        Build(its); Render();
    }

    void Build(List<MItem> its)
    {
        items = its;
        int w = (int)(272 * s), pad = (int)(6 * s), y = M + pad;
        foreach (var it in items)
        {
            int h = it.Sep ? (int)(11 * s) : (it.Header ? (int)(32 * s) : (int)(27 * s));
            it.R = new Rectangle(M + pad, y, w - 2 * pad, h); y += h;
        }
        panel = new Rectangle(M, M, w, y + pad - M);
        bw = w + 2 * M; bh = panel.Height + 2 * M;
        if (shadow != null) shadow.Dispose();
        shadow = new Bitmap(bw, bh, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(shadow))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            for (int i = M - 4; i >= 1; i--)
            {
                var r = new RectangleF(panel.X - i, panel.Y - i + 6 * s, panel.Width + 2 * i, panel.Height + 2 * i);
                using (var p = Ui.Round(r, 12 * s + i)) using (var b = new SolidBrush(Color.FromArgb(3, 0, 0, 0))) g.FillPath(b, p);
            }
        }
    }

    bool Clickable(MItem it) { return it.Click != null && !it.Disabled && !it.Sep; }

    void Render()
    {
        if (!IsHandleCreated || bw == 0) return;
        using (var bmp = new Bitmap(bw, bh, PixelFormat.Format32bppArgb))
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.DrawImageUnscaled(shadow, 0, 0);
            using (var p = Ui.Round(panel, 13 * s))
            {
                using (var br = new LinearGradientBrush(panel, Pal.PanelTop, Pal.PanelBot, 90f)) g.FillPath(br, p);
                using (var pen = new Pen(Pal.Border, 1.2f)) g.DrawPath(pen, p);
            }
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i]; var r = it.R;
                if (it.Sep)
                {
                    using (var pen = new Pen(Pal.Sep, 1f))
                        g.DrawLine(pen, r.X + 6 * s, r.Y + r.Height / 2, r.Right - 6 * s, r.Y + r.Height / 2);
                    continue;
                }
                bool hot = i == hover && Clickable(it) && !it.Switch;
                if (hot)
                    using (var p = Ui.Round(r, 6 * s)) using (var b = new SolidBrush(Color.FromArgb(10, 132, 255))) g.FillPath(b, p);
                Color tc = hot ? Color.White : (it.Disabled ? Pal.TextDim : Pal.Text);
                float cy = r.Y + r.Height / 2f;
                if (it.Check) Ui.Check(g, r.X + 8 * s, cy, s, tc);
                float tx = r.X + (it.Check || it.Header ? (it.Header ? 8 : 26) : 26) * s;
                using (var b = new SolidBrush(tc))
                {
                    var f = it.Header ? fB : fN;
                    float ty = cy - f.GetHeight(g) / 2f;
                    g.DrawString(it.Text ?? "", f, b, new RectangleF(tx, ty, r.Right - tx - (it.Switch ? 50 * s : 8 * s), f.GetHeight(g) + 2), sf);
                }
                if (it.Switch) Ui.Switch(g, r.Right - 44 * s, cy, s, it.On);
            }
            Present(bmp, px, py);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int h = -1;
        for (int i = 0; i < items.Count; i++) if (items[i].R.Contains(e.Location) && Clickable(items[i])) h = i;
        if (h != hover) { hover = h; Render(); }
        Cursor = h >= 0 ? Cursors.Hand : Cursors.Default;
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left) return;
        for (int i = 0; i < items.Count; i++)
        {
            var it = items[i];
            if (!it.R.Contains(e.Location) || !Clickable(it)) continue;
            var act = it.Click;
            if (!it.Switch) Dismiss();
            act();
            return;
        }
    }
}

// =====================================================================
//  Control Center panel (macOS Big Sur layout)
// =====================================================================
static class Pal
{
    static bool L { get { return Cfg.Bool("ccLight", true); } }
    public static Color PanelTop { get { return L ? Color.FromArgb(238, 242, 242, 247) : Color.FromArgb(240, 56, 56, 64); } }
    public static Color PanelBot { get { return L ? Color.FromArgb(238, 224, 224, 232) : Color.FromArgb(240, 36, 36, 42); } }
    public static Color Border { get { return L ? Color.FromArgb(150, 255, 255, 255) : Color.FromArgb(50, 255, 255, 255); } }
    public static Color Tile { get { return L ? Color.FromArgb(175, 255, 255, 255) : Color.FromArgb(34, 255, 255, 255); } }
    public static Color Text { get { return L ? Color.FromArgb(255, 28, 28, 30) : Color.White; } }
    public static Color Sub { get { return L ? Color.FromArgb(255, 108, 108, 114) : Color.FromArgb(165, 255, 255, 255); } }
    public static Color TextDim { get { return L ? Color.FromArgb(150, 28, 28, 30) : Color.FromArgb(135, 255, 255, 255); } }
    public static Color Sep { get { return L ? Color.FromArgb(40, 0, 0, 0) : Color.FromArgb(40, 255, 255, 255); } }
    public static Color DiscOff { get { return L ? Color.FromArgb(255, 164, 164, 172) : Color.FromArgb(255, 96, 96, 104); } }
    public static Color DiscSoft { get { return L ? Color.FromArgb(255, 214, 214, 220) : Color.FromArgb(255, 84, 84, 92); } }
    public static Color IconSoft { get { return L ? Color.FromArgb(255, 70, 70, 78) : Color.White; } }
    public static Color Track { get { return L ? Color.FromArgb(255, 203, 203, 211) : Color.FromArgb(62, 255, 255, 255); } }
    public static Color Button { get { return L ? Color.FromArgb(255, 92, 92, 100) : Color.FromArgb(255, 84, 84, 92); } }
}

static class Dnd
{
    const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings";
    public static bool On
    {
        get
        {
            try { using (var k = Registry.CurrentUser.OpenSubKey(KeyPath)) { object v = k == null ? null : k.GetValue("NOC_GLOBAL_SETTING_TOASTS_ENABLED"); return v != null && Convert.ToInt32(v) == 0; } }
            catch { return false; }
        }
    }
    public static void Set(bool on)
    {
        try { using (var k = Registry.CurrentUser.CreateSubKey(KeyPath)) k.SetValue("NOC_GLOBAL_SETTING_TOASTS_ENABLED", on ? 0 : 1, RegistryValueKind.DWord); }
        catch { }
    }
    public static string NearShare()
    {
        try
        {
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\CDP"))
            {
                object v = k == null ? null : k.GetValue("NearShareChannelUserAuthzPolicy");
                if (v != null) { int i = Convert.ToInt32(v); return i == 0 ? "Off" : (i == 1 ? "My devices only" : "Everyone nearby"); }
            }
        }
        catch { }
        return "Nearby sharing";
    }
}

// paired Bluetooth devices (classic and low energy) and whether each is connected
static class BTDev
{
    public static List<KeyValuePair<string, bool>> List;    // name, connected
    [StructLayout(LayoutKind.Sequential)] struct PKey { public Guid fmt; public uint pid; }
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Locate_DevNodeW(out uint dev, string id, int flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_DevNode_PropertyW(uint dev, ref PKey key, out uint type, byte[] buf, ref uint size, uint flags);
    static bool Connected(string id)
    {
        uint dev, type, size = 4; var buf = new byte[4];
        var k = new PKey(); k.fmt = new Guid("83DA6326-97A6-4088-9453-A1923F573B29"); k.pid = 15;
        return CM_Locate_DevNodeW(out dev, id, 0) == 0 && CM_Get_DevNode_PropertyW(dev, ref k, out type, buf, ref size, 0) == 0 && buf[0] != 0;
    }
    // blocking: call from a background thread
    public static void Poll()
    {
        var l = new List<KeyValuePair<string, bool>>();
        try
        {
            using (var s = new ManagementObjectSearcher(@"SELECT Name, PNPDeviceID FROM Win32_PnPEntity WHERE PNPDeviceID LIKE 'BTHENUM\\DEV%' OR PNPDeviceID LIKE 'BTHLE\\DEV%'"))
                foreach (ManagementObject o in s.Get())
                {
                    string name = o["Name"] as string, id = o["PNPDeviceID"] as string;
                    if (name != null && id != null) l.Add(new KeyValuePair<string, bool>(name, Connected(id)));
                }
            l.Sort(delegate(KeyValuePair<string, bool> a, KeyValuePair<string, bool> b) { return b.Value.CompareTo(a.Value); });
        }
        catch (Exception ex) { Program.Trace("bluetooth list failed: " + ex.Message); }
        List = l;
    }
}

// what is playing right now (any app that reports to Windows media controls)
static class Media
{
    public static string State = "none", Title = "", Artist = "";
    static bool written;
    const string Script = @"Add-Type -AssemblyName System.Runtime.WindowsRuntime
$t=([System.WindowsRuntimeSystemExtensions].GetMethods()|?{$_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1'})[0]
function Aw($o,$r){$x=$t.MakeGenericMethod($r).Invoke($null,@($o));$x.Wait(-1)|Out-Null;$x.Result}
[Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager,Windows.Media.Control,ContentType=WindowsRuntime]|Out-Null
[Windows.Media.Control.GlobalSystemMediaTransportControlsSessionMediaProperties,Windows.Media.Control,ContentType=WindowsRuntime]|Out-Null
$m=Aw ([Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager]::RequestAsync()) ([Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager])
$s=$m.GetCurrentSession()
if(-not $s){'none||';exit}
$p=Aw ($s.TryGetMediaPropertiesAsync()) ([Windows.Media.Control.GlobalSystemMediaTransportControlsSessionMediaProperties])
$st=$s.GetPlaybackInfo().PlaybackStatus
""$st|$($p.Title)|$($p.Artist)""
";
    // blocking: call from a background thread
    public static void Poll()
    {
        try
        {
            string f = Path.Combine(Cfg.Dir, "media.ps1");
            if (!written) { File.WriteAllText(f, Script); written = true; }
            var psi = new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -File \"" + f + "\"");
            psi.UseShellExecute = false; psi.CreateNoWindow = true; psi.RedirectStandardOutput = true;
            using (var p = Process.Start(psi))
            {
                string o = p.StandardOutput.ReadToEnd(); p.WaitForExit(10000);
                string last = ""; foreach (var l in o.Split('\n')) if (l.Trim().Length > 0) last = l.Trim();
                var parts = last.Split(new char[] { '|' }, 3);
                if (parts.Length == 3) { State = parts[0]; Title = parts[1]; Artist = parts[2]; }
            }
        }
        catch { }
    }
}

class CC : Layered
{
    float s; int M, bw, bh, px, py;
    Rectangle panel, rMod, rWifi, rBt, rAir, rDnd, rNight, rMirror, tBri, sBri, bBri, tVol, sVol, bVol, tMusic, rPlay, rNext;
    bool briOk; int vol, bri = 50; bool mute; int drag;
    DateTime hiddenAt = DateTime.MinValue; Stopwatch briSw = Stopwatch.StartNew();
    Font fT, fS, fH, fSB, fNote; Bitmap shadow;
    StringFormat sf = new StringFormat(), sfC = new StringFormat();
    protected override bool NoAct { get { return false; } }

    public CC()
    {
        s = App.Dpi(); M = (int)(26 * s); string f = App.Face;
        fT = App.UiFont(13.5f * s, true);
        fS = App.UiFont(11.5f * s, false);
        fSB = App.UiFont(11.5f * s, true);
        fH = App.UiFont(13f * s, true);
        fNote = new Font("Segoe UI Symbol", 22f * s, FontStyle.Regular, GraphicsUnit.Pixel);
        sf.Trimming = StringTrimming.EllipsisCharacter; sf.FormatFlags = StringFormatFlags.NoWrap;
        sfC.Alignment = StringAlignment.Center; sfC.Trimming = StringTrimming.None;
        Deactivate += delegate { Dismiss(); };
    }
    protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); if (!Visible) hiddenAt = DateTime.UtcNow; }

    public void Toggle()
    {
        if (Visible) { Dismiss(); return; }
        if ((DateTime.UtcNow - hiddenAt).TotalMilliseconds < 300) return;
        Audio.Refresh(); vol = Audio.Get(); mute = Audio.GetMute();
        int b = Sys.GetBrightness(); briOk = b >= 0; if (briOk) bri = b;
        Lay();
        Rectangle sb = Screen.PrimaryScreen.Bounds;
        px = sb.Right - (int)(10 * s) - panel.Width - M; py = sb.Top + App.Bar.BarH + (int)(6 * s) - M;
        MakeGlass(); if (back != null) { back.Dispose(); back = null; }
        Show(); openAnim = true; Render(); Activate();
        System.Threading.ThreadPool.QueueUserWorkItem(delegate
        {
            Net.Poll();
            if ((DateTime.UtcNow - polled).TotalSeconds > 30 && !BT.Busy && !BT.WifiBusy) { polled = DateTime.UtcNow; BT.Run("status"); BT.RunKind("WiFi", "status"); }
            Media.Poll();
            try { BeginInvoke(new Action(delegate { Render(); App.Bar.Draw(); })); } catch { }
        });
    }

    Bitmap glass;
    // blurred, more saturated picture of what is behind the panel (taken just before it opens)
    void MakeGlass()
    {
        if (glass != null) { glass.Dispose(); glass = null; }
        try
        {
            int w = panel.Width, h = panel.Height;
            using (var shot = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
            using (var tiny = new Bitmap(Math.Max(2, w / 14), Math.Max(2, h / 14), PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(shot)) g.CopyFromScreen(px + M, py + M, 0, 0, new Size(w, h));
                using (var g = Graphics.FromImage(tiny)) { g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.DrawImage(shot, 0, 0, tiny.Width, tiny.Height); }
                glass = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                using (var g = Graphics.FromImage(glass)) using (var ia = new ImageAttributes())
                {
                    float sat = 1.6f, r = 0.3086f * (1 - sat), gr = 0.6094f * (1 - sat), bl = 0.082f * (1 - sat);
                    ia.SetColorMatrix(new ColorMatrix(new float[][] {
                        new float[] { r + sat, r, r, 0, 0 }, new float[] { gr, gr + sat, gr, 0, 0 }, new float[] { bl, bl, bl + sat, 0, 0 },
                        new float[] { 0, 0, 0, 1, 0 }, new float[] { 0, 0, 0, 0, 1 } }));
                    ia.SetWrapMode(WrapMode.TileFlipXY);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(tiny, new Rectangle(0, 0, w, h), 0, 0, tiny.Width, tiny.Height, GraphicsUnit.Pixel, ia);
                }
            }
        }
        catch { glass = null; }
    }
    // bright rim, strongest at the top left and bottom right, like light caught in a glass edge
    void Rim(Graphics g, GraphicsPath p, Rectangle r)
    {
        using (var br = new LinearGradientBrush(r, Color.White, Color.White, 55f))
        {
            var cb = new ColorBlend(3); cb.Positions = new float[] { 0f, 0.5f, 1f };
            cb.Colors = new Color[] { Color.FromArgb(230, 255, 255, 255), Color.FromArgb(35, 255, 255, 255), Color.FromArgb(160, 255, 255, 255) };
            br.InterpolationColors = cb;
            using (var pen = new Pen(br, 1.4f * s)) g.DrawPath(pen, p);
        }
    }

    void Lay()
    {
        int pad = (int)(14 * s), pw = (int)(344 * s), gap = (int)(10 * s), inner = pw - 2 * pad;
        int x = M + pad, y = M + pad;
        int wL = (int)((inner - gap) * 0.575f), wR = inner - gap - wL, rowH = (int)(52 * s), modH = rowH * 3;
        rMod = new Rectangle(x, y, wL, modH);
        rWifi = new Rectangle(x, y, wL, rowH); rBt = new Rectangle(x, y + rowH, wL, rowH); rAir = new Rectangle(x, y + 2 * rowH, wL, rowH);
        int dh = (int)(62 * s); rDnd = new Rectangle(x + wL + gap, y, wR, dh);
        int sh = modH - dh - gap, sw = (wR - gap) / 2;
        rNight = new Rectangle(x + wL + gap, y + dh + gap, sw, sh); rMirror = new Rectangle(x + wL + gap + sw + gap, y + dh + gap, sw, sh);
        y += modH + gap;
        int tileH = (int)(76 * s), bd = (int)(30 * s), sx = (int)(14 * s);
        if (briOk)
        {
            tBri = new Rectangle(x, y, inner, tileH);
            bBri = new Rectangle(tBri.Right - sx - bd, y + (int)(36 * s), bd, bd);
            sBri = new Rectangle(x + sx, y + (int)(36 * s), bBri.Left - (int)(8 * s) - (x + sx), bd);
            y += tileH + gap;
        }
        else { tBri = sBri = bBri = Rectangle.Empty; }
        tVol = new Rectangle(x, y, inner, tileH);
        bVol = new Rectangle(tVol.Right - sx - bd, y + (int)(36 * s), bd, bd);
        sVol = new Rectangle(x + sx, y + (int)(36 * s), bVol.Left - (int)(8 * s) - (x + sx), bd);
        y += tileH + gap;
        tMusic = new Rectangle(x, y, inner, (int)(66 * s));
        rNext = new Rectangle(tMusic.Right - (int)(44 * s), tMusic.Y, (int)(44 * s), tMusic.Height);
        rPlay = new Rectangle(rNext.X - (int)(44 * s), tMusic.Y, (int)(44 * s), tMusic.Height);
        y += tMusic.Height;
        panel = new Rectangle(M, M, pw, y + pad - M);
        bw = pw + 2 * M; bh = panel.Height + 2 * M;
        if (shadow != null) shadow.Dispose();
        shadow = new Bitmap(bw, bh, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(shadow))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            for (int i = M - 4; i >= 1; i--)
            {
                var r = new RectangleF(panel.X - i, panel.Y - i + 7 * s, panel.Width + 2 * i, panel.Height + 2 * i);
                using (var p = Ui.Round(r, 20 * s + i)) using (var b = new SolidBrush(Color.FromArgb(3, 0, 0, 0))) g.FillPath(b, p);
            }
        }
    }

    void Txt(Graphics g, string t, Font f, Color c, float x, float y, float w)
    {
        using (var b = new SolidBrush(c)) g.DrawString(t, f, b, new RectangleF(x, y, w, f.GetHeight(g) + 2), sf);
    }
    void TxtC(Graphics g, string t, Font f, Color c, RectangleF r)
    {
        using (var b = new SolidBrush(c)) g.DrawString(t, f, b, r, sfC);
    }
    void Fill(Graphics g, Rectangle r, float rad)
    {
        using (var p = Ui.Round(r, rad)) using (var b = new SolidBrush(Color.FromArgb(Cfg.Bool("ccLight", true) ? 105 : 30, 255, 255, 255))) { g.FillPath(b, p); Rim(g, p, r); }
    }
    void Disc(Graphics g, float cx, float cy, float d, Color c)
    {
        using (var b = new SolidBrush(c)) g.FillEllipse(b, cx - d / 2, cy - d / 2, d, d);
    }
    static readonly Color Blue = Color.FromArgb(10, 132, 255);

    // one line of the Wi-Fi / Bluetooth / sharing block
    void Row(Graphics g, Rectangle r, bool on, string title, string sub, int kind)
    {
        float d = 32 * s, cx = r.X + 10 * s + d / 2, cy = r.Y + r.Height / 2f;
        Disc(g, cx, cy, d, on ? Blue : Pal.DiscOff);
        Color ic = Color.White;
        if (kind == 0) Ui.Wifi(g, cx - 10 * s * 0.9f, cy - 0.5f * s, s * 0.9f, !on ? 0 : (Net.WifiUp ? Ui.Lit(Net.Signal, true) : (Net.Wired ? 3 : 0)), ic);
        else if (kind == 1) Ui.Bluetooth(g, cx, cy, 16 * s, ic, 1.7f * s);
        else Ui.NearShare(g, cx, cy + 1 * s, 8.5f * s, ic, 1.5f * s);
        float tx = r.X + 10 * s + d + 9 * s, w = r.Right - tx - 4 * s;
        Txt(g, title, fT, Pal.Text, tx, cy - 17 * s, w);
        Txt(g, sub, fS, Pal.Sub, tx, cy + 0.5f * s, w);
    }

    // small tile: icon on top, label below
    void Small(Graphics g, Rectangle r, int kind, string label)
    {
        Fill(g, r, 14 * s);
        float cx = r.X + r.Width / 2f, cy = r.Y + r.Height * 0.36f;
        Color ic = Pal.IconSoft;
        if (kind == 0) Ui.Sun(g, cx, cy, 9 * s, ic, 1.5f * s); else Ui.Mirror(g, cx, cy, 10 * s, ic, 1.4f * s);
        TxtC(g, label, fSB, Pal.Text, new RectangleF(r.X + 2 * s, r.Y + r.Height * 0.58f, r.Width - 4 * s, r.Height * 0.4f));
    }

    void SliderTile(Graphics g, Rectangle tile, Rectangle r, Rectangle btn, string title, float v, int kind)
    {
        Fill(g, tile, 16 * s);
        Txt(g, title, fH, Pal.Text, tile.X + 15 * s, tile.Y + 11 * s, tile.Width - 30 * s);
        using (var p = Ui.Round(r, r.Height / 2f)) using (var b = new SolidBrush(Pal.Track)) g.FillPath(b, p);
        float fw = Math.Max(r.Height, v * r.Width);
        using (var p = Ui.Round(new RectangleF(r.X, r.Y, fw, r.Height), r.Height / 2f))
        {
            using (var b = new SolidBrush(Color.FromArgb(255, 255, 255, 255))) g.FillPath(b, p);
            using (var pen = new Pen(Color.FromArgb(34, 0, 0, 0), 1f)) g.DrawPath(pen, p);
        }
        Color ic = Color.FromArgb(255, 88, 88, 96); float cx = r.X + r.Height / 2f, cy = r.Y + r.Height / 2f;
        if (kind == 0) { float h = 13 * s; Ui.Speaker(g, cx - Ui.SpeakerW(h) / 2f, cy, h, vol > 50 ? 2 : (vol > 0 ? 1 : 0), mute || vol == 0, ic, 1.3f * s); }
        else Ui.Sun(g, cx, cy, 8f * s, ic, 1.3f * s);
        // round button on the right: display settings / sound output
        Disc(g, btn.X + btn.Width / 2f, btn.Y + btn.Height / 2f, btn.Width, Pal.Button);
        if (kind == 0) Ui.AirPlay(g, btn.X + btn.Width / 2f, btn.Y + btn.Height / 2f, 8.5f * s, Color.White, 1.3f * s);
        else Ui.Monitor(g, btn.X + btn.Width / 2f, btn.Y + btn.Height / 2f, 8.5f * s, Color.White, 1.3f * s);
    }

    Bitmap back; Action paint;
    void DrawBack(Graphics g)
    {
            g.DrawImageUnscaled(shadow, 0, 0);
            using (var p = Ui.Round(panel, 26 * s))
            {
                if (glass != null)
                {
                    using (var tb = new TextureBrush(glass)) { tb.TranslateTransform(panel.X, panel.Y); g.FillPath(tb, p); }
                    Color tint = Cfg.Bool("ccLight", true) ? Color.FromArgb(105, 245, 245, 250) : Color.FromArgb(135, 28, 28, 34);
                    using (var b = new SolidBrush(tint)) g.FillPath(b, p);
                }
                else using (var br = new LinearGradientBrush(panel, Pal.PanelTop, Pal.PanelBot, 90f)) g.FillPath(br, p);
                Rim(g, p, panel);
            }
    }
    // many mouse moves, one redraw per screen refresh
    void Dirty()
    {
        if (paint == null) paint = delegate { Frame.Stop(paint); if (Visible) Render(); };
        Frame.Start(paint);
    }

    void Render()
    {
        if (!IsHandleCreated || bw == 0) return;
        using (var bmp = new Bitmap(bw, bh, PixelFormat.Format32bppArgb))
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            if (back == null)
            {
                back = new Bitmap(bw, bh, PixelFormat.Format32bppPArgb);
                using (var bg = Graphics.FromImage(back)) { bg.SmoothingMode = SmoothingMode.AntiAlias; DrawBack(bg); }
            }
            g.DrawImageUnscaled(back, 0, 0);

            // Wi-Fi / Bluetooth / nearby sharing
            Fill(g, rMod, 16 * s);
            bool wOn = BT.WifiState == "On" || (BT.WifiState == "?" && (Net.WifiUp || Net.Wired));
            string ws = (BT.WifiState == "Off" ? "Off" : (BT.WifiState == "NoRadio" ? "Not available" :
                (Net.WifiUp ? (Net.Ssid.Length > 0 ? Net.Ssid : "Connected") : (Net.Wired ? "Ethernet" : "Not connected"))));
            Row(g, rWifi, wOn, "Wi-Fi", ws, 0);
            string bs = (BT.State == "On" ? "On" : (BT.State == "Off" ? "Off" : (BT.State == "NoRadio" ? "Not available" : "...")));
            Row(g, rBt, BT.State == "On", "Bluetooth", bs, 1);
            string ns = Dnd.NearShare();
            Row(g, rAir, ns != "Off", "Nearby Share", ns, 2);

            // Do Not Disturb
            Fill(g, rDnd, 16 * s);
            bool dnd = Dnd.On; float dd = 30 * s, dcx = rDnd.X + 10 * s + dd / 2, dcy = rDnd.Y + rDnd.Height / 2f;
            Disc(g, dcx, dcy, dd, dnd ? Blue : Pal.DiscSoft);
            Ui.Moon(g, dcx, dcy, 7.5f * s, dnd ? Color.White : Pal.IconSoft);
            float dtx = dcx + dd / 2 + 8 * s, dw = rDnd.Right - dtx - 2 * s;
            Txt(g, "Do Not", fT, Pal.Text, dtx, dcy - 17 * s, dw);
            Txt(g, "Disturb", fT, Pal.Text, dtx, dcy - 2 * s, dw);

            Small(g, rNight, 0, "Night Light");
            Small(g, rMirror, 1, "Screen\nMirroring");

            if (briOk) SliderTile(g, tBri, sBri, bBri, "Display", bri / 100f, 1);
            SliderTile(g, tVol, sVol, bVol, "Sound", mute ? 0f : Math.Max(0, vol) / 100f, 0);

            // music
            Fill(g, tMusic, 16 * s);
            float ad = 40 * s, ax = tMusic.X + 14 * s, ay = tMusic.Y + (tMusic.Height - ad) / 2f;
            using (var p = Ui.Round(new RectangleF(ax, ay, ad, ad), 9 * s))
            using (var br = new LinearGradientBrush(new RectangleF(ax, ay, ad, ad), Color.FromArgb(255, 252, 92, 101), Color.FromArgb(255, 250, 36, 59), 90f)) g.FillPath(br, p);
            using (var b = new SolidBrush(Color.White))
            { var sz = g.MeasureString("\u266B", fNote); g.DrawString("\u266B", fNote, b, ax + (ad - sz.Width) / 2f + 1 * s, ay + (ad - sz.Height) / 2f); }
            bool playing = Media.State == "Playing";
            string mt = Media.State == "none" || Media.Title.Length == 0 ? "Music" : Media.Title;
            string ms = Media.State == "none" || Media.Title.Length == 0 ? "Not Playing" : Media.Artist;
            float mtx = ax + ad + 11 * s, mw = rPlay.X - mtx - 2 * s, mcy = tMusic.Y + tMusic.Height / 2f;
            if (ms.Length > 0) { Txt(g, mt, fT, Pal.Text, mtx, mcy - 17 * s, mw); Txt(g, ms, fS, Pal.Sub, mtx, mcy + 0.5f * s, mw); }
            else Txt(g, mt, fT, Pal.Text, mtx, mcy - 9 * s, mw);
            float pcx = rPlay.X + rPlay.Width / 2f, ncx = rNext.X + rNext.Width / 2f;
            if (playing) Ui.Pause(g, pcx, mcy, 13 * s, Pal.Text); else Ui.Play(g, pcx, mcy, 13 * s, Pal.Text);
            Ui.Forward(g, ncx, mcy, 13 * s, Pal.Text);
            Present(bmp, px, py);
        }
    }

    int downX; DateTime polled;
    float FromX(Rectangle r, int x) { return Math.Max(0f, Math.Min(1f, (x - r.Left - r.Height / 2f) / (float)(r.Width - r.Height))); }
    void SetVol(int x)
    {
        float v = FromX(sVol, x); vol = (int)Math.Round(v * 100);
        if (mute && v > 0) { Audio.SetMute(false); mute = false; }
        Audio.Set(v); Dirty();
    }
    void SetBri(int x, bool force)
    {
        int v = (int)Math.Round(FromX(sBri, x) * 100);
        if (v == bri && !force) return;
        bri = v; Sys.SetBrightnessAsync(v); Dirty();
    }
    void CheckVolume()
    {
        int now = Audio.Get();
        Program.Trace("volume check: asked " + vol + ", Windows reports " + now);
        if (now >= 0 && Math.Abs(now - vol) <= 3) return;
        // fallback: press the keyboard volume keys (each step is 2%)
        for (int i = 0; i < 50; i++) App.Key(0xAE);
        for (int i = 0; i < vol / 2; i++) App.Key(0xAF);
    }
    void CheckBrightness(int asked)
    {
        System.Threading.ThreadPool.QueueUserWorkItem(delegate
        {
            System.Threading.Thread.Sleep(700);
            Program.Trace("brightness check: asked " + asked + ", Windows reports " + Sys.GetBrightness());
        });
    }
    void ToggleRadio(string kind)
    {
        BT.Toggle(kind, delegate { try { BeginInvoke(new Action(delegate { Render(); App.Bar.Draw(); })); } catch { } });
        Render();
    }
    void MediaKey(byte vk)
    {
        App.Key(vk);
        if (vk == 0xB3) { Media.State = Media.State == "Playing" ? "Paused" : "Playing"; Render(); }
        System.Threading.ThreadPool.QueueUserWorkItem(delegate
        {
            System.Threading.Thread.Sleep(900); Media.Poll();
            try { BeginInvoke(new Action(delegate { if (Visible) Render(); })); } catch { }
        });
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Point pt = e.Location; float discEnd = 10 * s + 32 * s + 6 * s;
        if (rWifi.Contains(pt)) { if (e.X < rWifi.X + discEnd) ToggleRadio("WiFi"); else { App.Open("ms-settings:network-wifi"); Dismiss(); } return; }
        if (rBt.Contains(pt)) { if (e.X < rBt.X + discEnd) ToggleRadio("Bluetooth"); else { App.Open("ms-settings:bluetooth"); Dismiss(); } return; }
        if (rAir.Contains(pt)) { App.Open("ms-settings:crossdevice"); Dismiss(); return; }
        if (rDnd.Contains(pt)) { Dnd.Set(!Dnd.On); Render(); return; }
        if (rNight.Contains(pt)) { App.Open("ms-settings:nightlight"); Dismiss(); return; }
        if (rMirror.Contains(pt)) { Dismiss(); App.KeyCombo(0x5B, 0x4B); return; }   // Win+K: cast to a screen
        if (rPlay.Contains(pt)) { MediaKey(0xB3); return; }
        if (rNext.Contains(pt)) { MediaKey(0xB0); return; }
        if (briOk && bBri.Contains(pt)) { App.Open("ms-settings:display"); Dismiss(); return; }
        if (bVol.Contains(pt)) { App.Open("ms-settings:sound"); Dismiss(); return; }
        if (sVol.Contains(pt))
        {
            if (e.X < sVol.Left + sVol.Height) { drag = 3; downX = e.X; }
            else { drag = 1; SetVol(e.X); }
        }
        else if (briOk && sBri.Contains(pt)) { drag = 2; SetBri(e.X, false); }
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (drag == 3 && Math.Abs(e.X - downX) > 4) drag = 1;
        if (drag == 1) SetVol(e.X); else if (drag == 2) SetBri(e.X, false);
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (drag == 1) CheckVolume();
        if (drag == 2) { SetBri(e.X, true); CheckBrightness(bri); }
        if (drag == 3) { mute = !mute; Audio.SetMute(mute); Render(); }
        drag = 0;
    }
}

// =====================================================================
//  Top menu bar (transparent, per-pixel alpha, reserves screen space)
// =====================================================================
class BItem { public string Kind; public Rectangle R; }

class MenuBar : Layered
{
    float s; int barH, bx, by; Font fText, fBold;
    StringFormat sf = new StringFormat(StringFormat.GenericTypographic);
    List<BItem> hits = new List<BItem>();
    string appName = "Desktop", sig = "";
    WTimer timer = new WTimer(); int n; uint tbMsg, cbMsg; CC panel;
    int vol = -1; bool mute; MacMenu menu;
    bool barHidden; int fullStreak, notFullStreak; WTimer fsTimer = new WTimer(); uint myPid = (uint)Process.GetCurrentProcess().Id;
    public int BarH { get { return barH; } }

    public MenuBar()
    {
        s = Screen.PrimaryScreen.Bounds.Width / 1610f; barH = (int)Math.Round(34 * s);
        fText = App.UiFont(14f * s, false);
        fBold = App.UiFont(14f * s, true);
        sf.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces;
        tbMsg = N.RegisterWindowMessage("TaskbarCreated"); cbMsg = N.RegisterWindowMessage("MacBarCallback");
        ContextMenuStrip = App.BuildMenu();
        timer.Interval = 1000; timer.Tick += delegate { Tick(); };
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        App.Bar = this; panel = new CC(); menu = new MacMenu();
        Taskbar.Apply(Cfg.Bool("hideTaskbar", true));
        RegisterBar();
        App.Dock = new DockForm(); App.Dock.Show();
        Program.Trace("bar and dock shown");
        Ghost.Watch();
        System.Threading.ThreadPool.QueueUserWorkItem(delegate { Net.Poll(); BT.Run("status"); BT.RunKind("WiFi", "status"); });
        SystemEvents.DisplaySettingsChanged += OnSysChange;
        SystemEvents.PowerModeChanged += OnPower;
        SystemEvents.SessionSwitch += OnSession;
        fsTimer.Interval = 100; fsTimer.Tick += delegate { Taskbar.Watchdog(); CheckFull(); }; fsTimer.Start();
        timer.Start(); Tick(); Draw();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        timer.Stop(); fsTimer.Stop();
        SystemEvents.DisplaySettingsChanged -= OnSysChange;
        SystemEvents.PowerModeChanged -= OnPower;
        SystemEvents.SessionSwitch -= OnSession;
        try { if (App.Dock != null) App.Dock.Close(); } catch { }
        if (!App.Restarting) Taskbar.Apply(false);   // when restarting, the old taskbar must not flash back
        var d = NewData(); N.SHAppBarMessage(1, ref d);
        base.OnFormClosing(e);
    }

    // ---- keep everything working after startup, sleep, unlock, display or Explorer changes ----
    void OnSysChange(object o, EventArgs e) { Later(); }
    void OnPower(object o, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Suspend) suspendAt = DateTime.UtcNow;
        if (e.Mode == PowerModes.Resume)
        {
            double mins = suspendAt == DateTime.MinValue ? 0 : (DateTime.UtcNow - suspendAt).TotalMinutes;
            if (mins >= 20) { try { BeginInvoke(new Action(delegate { RestartSelf("resume after " + (int)mins + " min"); })); } catch { } }
            else Later();
        }
    }
    void OnSession(object o, SessionSwitchEventArgs e)
    {
        if (e.Reason == SessionSwitchReason.SessionUnlock || e.Reason == SessionSwitchReason.ConsoleConnect || e.Reason == SessionSwitchReason.RemoteConnect) Later();
    }
    void Later() { try { BeginInvoke(new Action(delegate { HealLater(2500); })); } catch { } }
    void HealLater(int ms)
    {
        var t = new WTimer(); t.Interval = ms;
        t.Tick += delegate { t.Stop(); t.Dispose(); Heal(true); };
        t.Start();
    }
    void Heal() { Heal(false); }
    void Heal(bool force)
    {
        try
        {
            Taskbar.Apply(Cfg.Bool("hideTaskbar", true));
            RegisterBar(force);
            if (force) RebuildDock("refresh after wake/unlock/display/Explorer change");
            else if (App.Dock != null) App.Dock.Reset();
        }
        catch { }
    }

    // Throw the dock window away and make a brand new one: fresh window, fresh picture, fresh animation state.
    DateTime lastRebuild = DateTime.MinValue;
    void RebuildDock(string why)
    {
        if ((DateTime.UtcNow - lastRebuild).TotalSeconds < 8) { if (App.Dock != null) App.Dock.Reset(); return; }   // several events at once: do it once
        lastRebuild = DateTime.UtcNow;
        try { var old = App.Dock; App.Dock = null; if (old != null) { old.Close(); old.Dispose(); } }
        catch (Exception ex) { Program.Trace("closing old dock: " + ex.Message); }
        try { App.Dock = new DockForm(); App.Dock.Show(); Program.Trace("dock rebuilt (" + why + ")"); }
        catch (Exception ex) { Program.Trace("dock rebuild failed: " + ex.Message); }
    }

    protected override void WndProc(ref Message m)
    {
        if (tbMsg != 0 && (uint)m.Msg == tbMsg) HealLater(1500);   // Explorer restarted
        base.WndProc(ref m);
    }

    N.APPBARDATA NewData() { var d = new N.APPBARDATA(); d.cbSize = Marshal.SizeOf(typeof(N.APPBARDATA)); d.hWnd = Handle; return d; }

    // Re-registering used to remove and add the bar every time, which made the desktop icons jump twice.
    // Now the work area is only touched when something actually changed.
    bool abReg; Rectangle abRect = Rectangle.Empty;
    public void RegisterBar() { RegisterBar(false); }
    public void RegisterBar(bool force)
    {
        if (barHidden) return;
        Rectangle sb = Screen.PrimaryScreen.Bounds;
        var want = new Rectangle(sb.Left, sb.Top, sb.Width, barH);
        var d = NewData();
        if (force && abReg) { N.SHAppBarMessage(1, ref d); abReg = false; }
        if (!abReg) { d = NewData(); d.uCallbackMessage = cbMsg; N.SHAppBarMessage(0, ref d); abReg = true; abRect = Rectangle.Empty; }
        if (abRect != want)
        {
            d = NewData();
            d.uEdge = 1; d.rc.left = sb.Left; d.rc.right = sb.Right; d.rc.top = sb.Top; d.rc.bottom = sb.Top + barH;
            N.SHAppBarMessage(2, ref d);
            d.rc.bottom = d.rc.top + barH;
            N.SHAppBarMessage(3, ref d);
            bx = d.rc.left; by = d.rc.top; abRect = want;
        }
        sig = ""; Draw();
    }

    // After a long sleep, start MacBar over completely: the surest way to clear any stale window, graphics or hook state.
    bool restarting; DateTime suspendAt = DateTime.MinValue;
    void RestartSelf(string why)
    {
        if (restarting) return;
        long last = 0; long.TryParse(Cfg.Str("lastRestart", "0"), out last);
        if (DateTime.UtcNow.Ticks - last < TimeSpan.FromMinutes(5).Ticks) { HealLater(2000); return; }   // never restart in a loop
        restarting = true; App.Restarting = true; Cfg.SetStr("lastRestart", DateTime.UtcNow.Ticks.ToString());
        Program.Trace("restarting MacBar: " + why);
        try { Process.Start(Application.ExecutablePath, "--restarted"); }
        catch (Exception ex) { Program.Trace("restart failed: " + ex.Message); restarting = false; App.Restarting = false; HealLater(2000); return; }
        Close();
    }
    DateTime lastTickUtc = DateTime.MinValue;
    void Tick()
    {
        n++;
        DateTime nu = DateTime.UtcNow;
        if (lastTickUtc != DateTime.MinValue && (nu - lastTickUtc).TotalSeconds > 25)
        {
            // this timer ticks every second: a big gap means the laptop was asleep or hibernating
            int mins = (int)(nu - lastTickUtc).TotalMinutes;
            Program.Trace("woke up after about " + mins + " min asleep");
            if (mins >= 20) RestartSelf("woke after " + mins + " min asleep"); else HealLater(2000);
        }
        lastTickUtc = nu;
        if (!barHidden && (N.GetWindowLong(Handle, -20) & 8) == 0) N.SetWindowPos(Handle, (IntPtr)(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
        // extra self-heal passes right after login, when Explorer may still be settling
        if (n == 3 || n == 8 || n == 20 || n == 45) Heal();
        if (n % 30 == 0)
        {
            // long-running safety net: make sure both windows still exist and are on screen
            try
            {
                if (!barHidden && !N.IsWindowVisible(Handle)) { N.ShowWindow(Handle, 4); sig = ""; }
                if (App.Dock == null || App.Dock.IsDisposed) { App.Dock = new DockForm(); App.Dock.Show(); Program.Trace("dock re-created"); }
            }
            catch (Exception ex) { Program.Trace("safety net: " + ex.Message); }
        }
        UpdateApp();
        if (n % 10 == 1) System.Threading.ThreadPool.QueueUserWorkItem(delegate { Net.Poll(); });
        Audio.Refresh(); vol = Audio.Get(); mute = Audio.GetMute();
        var ps = SystemInformation.PowerStatus;
        string k = DateTime.Now.ToString("yyyyMMddHHmm") + appName + Net.Key() + vol + mute + ps.BatteryLifePercent + ps.PowerLineStatus + BT.State + BT.WifiState + Cfg.Bool("barDark", false);
        if (k != sig) { sig = k; Draw(); }
    }

    Dictionary<string, string> appCache = new Dictionary<string, string>();
    void UpdateApp()
    {
        try
        {
            IntPtr h = N.GetForegroundWindow(); if (h == IntPtr.Zero) return;
            uint pid; N.GetWindowThreadProcessId(h, out pid);
            if (pid == 0 || pid == myPid) return;
            var sb = new StringBuilder(128); N.GetClassName(h, sb, 128); string cls = sb.ToString();
            if (cls == "Progman" || cls == "WorkerW") { appName = "Desktop"; return; }
            IntPtr hp = N.OpenProcess(0x1000, false, pid); if (hp == IntPtr.Zero) return;
            string path = null;
            try { var pb = new StringBuilder(1024); int sz = pb.Capacity; if (N.QueryFullProcessImageName(hp, 0, pb, ref sz)) path = pb.ToString(); }
            finally { N.CloseHandle(hp); }
            if (path == null) return;
            string nm;
            if (path.EndsWith("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase))
            { sb.Length = 0; N.GetWindowText(h, sb, 128); nm = sb.ToString(); if (nm.Length == 0) return; }
            else if (!appCache.TryGetValue(path, out nm))
            {
                if (path.EndsWith("\\explorer.exe", StringComparison.OrdinalIgnoreCase)) nm = "File Explorer";
                else
                {
                    nm = null;
                    try { var vi = FileVersionInfo.GetVersionInfo(path); nm = vi.FileDescription; if (string.IsNullOrEmpty(nm)) nm = vi.ProductName; } catch { }
                    if (string.IsNullOrEmpty(nm)) nm = Path.GetFileNameWithoutExtension(path);
                }
                if (nm.Length > 28) nm = nm.Substring(0, 27) + "...";
                appCache[path] = nm;
            }
            appName = nm;
        }
        catch { }
    }

    // Hide the top bar (and give the screen back to the app) while a window is maximized or full screen
    static readonly string[] KeepState = { "Windows.UI.Core.CoreWindow", "XamlExplorerHostIslandWindow", "ForegroundStaging",
        "MultitaskingViewFrame", "TaskSwitcherWnd", "TopLevelWindowForOverflowXamlIsland", "NotifyIconOverflowWindow", "Shell_InputSwitchTopLevelWindow" };
    void CheckFull()
    {
        IntPtr h = N.GetForegroundWindow(); if (h == IntPtr.Zero) return;
        uint pid; N.GetWindowThreadProcessId(h, out pid); if (pid == myPid) return;
        var sb = new StringBuilder(80); N.GetClassName(h, sb, 80); string cls = sb.ToString();
        foreach (var k in KeepState) if (cls == k) return;
        bool full = false;
        if (cls != "Progman" && cls != "WorkerW" && cls != "Shell_TrayWnd" && cls != "Shell_SecondaryTrayWnd" && N.IsWindowVisible(h) && !N.IsIconic(h))
        {
            Rectangle scr = Screen.PrimaryScreen.Bounds; N.RECT r; N.GetWindowRect(h, out r);
            int cx = (r.left + r.right) / 2, cy = (r.top + r.bottom) / 2;
            bool onPrimary = scr.Contains(cx, cy);
            bool covers = r.left <= scr.Left && r.top <= scr.Top && r.right >= scr.Right && r.bottom >= scr.Bottom;
            full = onPrimary && (N.IsZoomed(h) || covers);
        }
        if (full) { notFullStreak = 0; fullStreak++; if (!barHidden && fullStreak >= 1) SetBarHidden(true); }
        else { fullStreak = 0; notFullStreak++; if (barHidden && notFullStreak >= 2) SetBarHidden(false); }
    }
    // slide animation for the top bar
    int barYOff; int barFrom, barTo; DateTime barStart; bool barHideAtEnd; Bitmap lastBar; Action barStep;
    void StartBarAnim(int to, bool hideAtEnd)
    {
        if (barStep == null) barStep = BarAnimTick;
        barFrom = barYOff; barTo = to; barStart = DateTime.UtcNow; barHideAtEnd = hideAtEnd; Frame.Start(barStep);
    }
    void BarAnimTick()
    {
        double p = (DateTime.UtcNow - barStart).TotalMilliseconds / 260.0;
        barYOff = (int)Math.Round(barFrom + (barTo - barFrom) * Ui.Ease(p));
        if (lastBar != null) { try { Push(lastBar, bx, by + barYOff); } catch { } }
        if (p >= 1) { Frame.Stop(barStep); barYOff = barTo; if (barHideAtEnd) N.ShowWindow(Handle, 0); }
    }

    void SetBarHidden(bool hide)
    {
        barHidden = hide;
        if (hide)
        {
            try { panel.Hide(); menu.Hide(); } catch { }
            var d = NewData(); N.SHAppBarMessage(1, ref d); abReg = false;   // release the reserved strip so the app can use the whole screen
            StartBarAnim(-barH, true);                                        // glide up out of sight
        }
        else
        {
            if (barStep != null) Frame.Stop(barStep);
            barYOff = -barH; N.ShowWindow(Handle, 4);
            sig = ""; RegisterBar(false);
            StartBarAnim(0, false);                                           // glide back down
        }
    }

    float TW(Graphics g, string t, Font f) { return g.MeasureString(t, f, new PointF(0, 0), sf).Width; }
    void T(Graphics g, string t, Font f, Color c, float x, float cy)
    {
        float y = cy - f.GetHeight(g) / 2f;
        using (var sh = new SolidBrush(Color.FromArgb(105, 0, 0, 0))) g.DrawString(t, f, sh, x, y + 1f * s, sf);
        using (var b = new SolidBrush(c)) g.DrawString(t, f, b, x, y, sf);
    }
    // draw an icon twice: soft shadow first, then white, so it stays readable on any wallpaper
    void Sh(Action<float, Color> draw, Color main)
    {
        draw(1f * s, Color.FromArgb(70, 0, 0, 0));
        draw(0f, main);
    }

    public void Draw()
    {
        if (!IsHandleCreated || barH == 0 || barHidden) return;
        try { DrawBar(); } catch { }
    }

    void DrawBar()
    {
        Rectangle sb = Screen.PrimaryScreen.Bounds;
        using (var big = new Bitmap(sb.Width * 3, barH * 3, PixelFormat.Format32bppPArgb))
        using (var g = Graphics.FromImage(big))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.FromArgb(Cfg.Bool("barDark", false) ? 120 : 12, 0, 0, 0));
            g.ScaleTransform(3f, 3f);
            hits.Clear();
            float cy = barH / 2f, pad = 22 * s, gap = 22 * s;
            Color W = Color.White;

            // left: Windows logo + active app name
            float lx = pad, logoW = 11.9f * s;
            Sh(delegate(float dy, Color c) { Ui.WinLogo(g, lx, cy + dy, s, c); }, W);
            hits.Add(new BItem { Kind = "logo", R = new Rectangle(0, 0, (int)(lx + logoW + gap / 2), barH) });
            lx += logoW + gap;
            T(g, appName, fBold, W, lx, cy);

            // right side, from the right edge: clock, Control Center, Wi-Fi, battery, sound, Bluetooth
            float x = sb.Width - pad;
            string clock = DateTime.Now.ToString("ddd MMM d  h:mm tt", System.Globalization.CultureInfo.InvariantCulture);
            float w = TW(g, clock, fText); x -= w; T(g, clock, fText, W, x, cy);
            hits.Add(new BItem { Kind = "clock", R = new Rectangle((int)(x - gap / 2), 0, (int)(w + gap), barH) });
            x -= gap;

            float ccw = 15f * s; x -= ccw; float ccx = x + ccw / 2;
            Sh(delegate(float dy, Color c) { Ui.ControlCenter(g, ccx, cy + dy, s, c); }, W);
            hits.Add(new BItem { Kind = "cc", R = new Rectangle((int)(x - gap / 2), 0, (int)(ccw + gap), barH) });
            x -= gap;

            float scw = 15f * s; x -= scw; float scx = x + scw / 2;
            Sh(delegate(float dy, Color c) { Ui.Search(g, scx, cy + dy, s, c); }, W);
            hits.Add(new BItem { Kind = "search", R = new Rectangle((int)(x - gap / 2), 0, (int)(scw + gap), barH) });
            x -= gap;

            bool radioOff = BT.WifiState == "Off" || BT.WifiState == "NoRadio";
            if (Net.Wired && !Net.WifiUp && !radioOff)
            {
                float ew = 16 * s; x -= ew; float ex = x;
                Sh(delegate(float dy, Color c)
                {
                    using (var p = Ui.RPen(c, 1.4f * s)) g.DrawRectangle(p, ex + 1 * s, cy - 5 * s + dy, 14 * s, 8 * s);
                    using (var p = Ui.RPen(c, 1.4f * s)) g.DrawLine(p, ex + 8 * s, cy + 3 * s + dy, ex + 8 * s, cy + 6 * s + dy);
                }, W);
                hits.Add(new BItem { Kind = "wifi", R = new Rectangle((int)(x - gap / 2), 0, (int)(ew + gap), barH) });
            }
            else
            {
                float ww = 18 * s; x -= ww; float wx = x; int lit = radioOff ? 0 : Ui.Lit(Net.Signal, Net.WifiUp);
                Sh(delegate(float dy, Color c) { Ui.Wifi(g, wx, cy + dy, s * 0.9f, lit, c); }, W);
                hits.Add(new BItem { Kind = "wifi", R = new Rectangle((int)(x - gap / 2), 0, (int)(ww + gap), barH) });
            }
            x -= gap;

            var ps = SystemInformation.PowerStatus;
            if ((ps.BatteryChargeStatus & BatteryChargeStatus.NoSystemBattery) == 0 && ps.BatteryLifePercent <= 1f)
            {
                int pct = (int)Math.Round(ps.BatteryLifePercent * 100);
                float bw = 27 * s; x -= bw; Ui.Battery(g, x, cy, s, pct, ps.PowerLineStatus == PowerLineStatus.Online);
                hits.Add(new BItem { Kind = "bat", R = new Rectangle((int)(x - gap / 2), 0, (int)(bw + gap), barH) });
                x -= gap;
            }

            float bw2 = 9 * s; x -= bw2; float bxx = x; bool btOff = BT.State == "Off";
            Sh(delegate(float dy, Color c) { Ui.Bluetooth(g, bxx + bw2 / 2, cy + dy, 17.5f * s, c, 1.6f * s); },
               btOff ? Color.FromArgb(120, 255, 255, 255) : W);
            hits.Add(new BItem { Kind = "bt", R = new Rectangle((int)(x - gap / 2), 0, (int)(bw2 + gap), barH) });

            var bmp = new Bitmap(sb.Width, barH, PixelFormat.Format32bppArgb);
            using (var dg = Graphics.FromImage(bmp))
            {
                dg.InterpolationMode = InterpolationMode.HighQualityBicubic; dg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                dg.CompositingMode = CompositingMode.SourceCopy;
                dg.DrawImage(big, new Rectangle(0, 0, sb.Width, barH), 0, 0, big.Width, big.Height, GraphicsUnit.Pixel);
            }
            if (lastBar != null) lastBar.Dispose();
            lastBar = bmp;
            Push(bmp, bx, by + barYOff);
        }
    }

    // ---- Mac-style dropdown menus under the bar icons ----
    MItem Row(string text, Action click) { var m = new MItem(); m.Text = text; m.Click = click; return m; }
    MItem Sepr() { var m = new MItem(); m.Sep = true; return m; }

    void OpenMenuFor(BItem h)
    {
        int mx = h.R.Left + bx, my = by + barH + (int)(4 * s);
        if (h.Kind == "bt")
        {
            menu.Open("bt", BtItems(), mx, my);
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                BTDev.Poll();
                try { BeginInvoke(new Action(delegate { menu.Refresh("bt", BtItems()); })); } catch { }
            });
        }
        else if (h.Kind == "wifi")
        {
            menu.Open("wifi", WifiItems(null, true), mx, my);
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                var nets = NetExt.Scan();
                try { BeginInvoke(new Action(delegate { menu.Refresh("wifi", WifiItems(nets, false)); })); } catch { }
            });
        }
        else if (h.Kind == "bat") menu.Open("bat", BatItems(), mx, my);
    }

    List<MItem> BtItems() { return BtItems(BT.State == "On"); }
    List<MItem> BtItems(bool on)
    {
        var l = new List<MItem>();
        var sw = new MItem(); sw.Text = "Bluetooth"; sw.Header = true; sw.Switch = true; sw.On = on;
        sw.Click = delegate
        {
            BT.Toggle("Bluetooth", delegate { try { BeginInvoke(new Action(delegate { Draw(); menu.Refresh("bt", BtItems()); })); } catch { } });
            menu.Refresh("bt", BtItems(!on));
        };
        if (BT.State == "NoRadio") { sw.Click = null; }
        l.Add(sw); l.Add(Sepr());
        if (BT.State != "Off")
        {
            var hd = new MItem(); hd.Text = "Devices"; hd.Disabled = true; l.Add(hd);
            var devs = BTDev.List;
            if (devs == null) { var m = new MItem(); m.Text = "Searching..."; m.Disabled = true; l.Add(m); }
            else if (devs.Count == 0) { var m = new MItem(); m.Text = "No paired devices"; m.Disabled = true; l.Add(m); }
            else foreach (var d in devs)
            {
                if (l.Count > 12) break;
                var m = Row(d.Key + (d.Value ? "  (Connected)" : ""), delegate { App.Open("ms-settings:bluetooth"); });
                m.Check = d.Value; l.Add(m);
            }
            l.Add(Sepr());
        }
        l.Add(Row("Bluetooth Settings...", delegate { App.Open("ms-settings:bluetooth"); }));
        return l;
    }

    List<MItem> WifiItems(List<string> nets, bool scanning)
    {
        var l = new List<MItem>();
        bool on = BT.WifiState != "Off";
        var sw = new MItem(); sw.Text = "Wi-Fi"; sw.Header = true; sw.Switch = true; sw.On = on;
        sw.Click = delegate
        {
            BT.Toggle("WiFi", delegate { try { BeginInvoke(new Action(delegate { Draw(); menu.Refresh("wifi", WifiItems(nets, false)); })); } catch { } });
            menu.Refresh("wifi", WifiItems(nets, scanning));
        };
        l.Add(sw);
        if (!on) { l.Add(Sepr()); l.Add(Row("Wi-Fi Settings...", delegate { App.Open("ms-settings:network-wifi"); })); return l; }
        l.Add(Sepr());
        var hd = new MItem(); hd.Text = "Networks"; hd.Disabled = true; l.Add(hd);
        if (scanning) { var m = new MItem(); m.Text = "Searching..."; m.Disabled = true; l.Add(m); }
        else if (nets != null)
        {
            if (nets.Count == 0) { var m = new MItem(); m.Text = "No networks found"; m.Disabled = true; l.Add(m); }
            int c = 0;
            foreach (var nm in nets)
            {
                if (c++ >= 8) break; string name = nm;
                var m = new MItem(); m.Text = name; m.Check = Net.WifiUp && name == Net.Ssid;
                m.Click = delegate { System.Threading.ThreadPool.QueueUserWorkItem(delegate { NetExt.Connect(name); try { BeginInvoke(new Action(delegate { sig = ""; Tick(); })); } catch { } }); };
                l.Add(m);
            }
        }
        l.Add(Sepr());
        l.Add(Row("Wi-Fi Settings...", delegate { App.Open("ms-settings:network-wifi"); }));
        return l;
    }

    List<MItem> BatItems()
    {
        var ps = SystemInformation.PowerStatus; var l = new List<MItem>();
        int pct = (int)Math.Round(ps.BatteryLifePercent * 100); bool chg = ps.PowerLineStatus == PowerLineStatus.Online;
        var hd = new MItem(); hd.Text = "Battery"; hd.Header = true; l.Add(hd);
        var a = new MItem(); a.Text = "Power Source: " + (chg ? "Power Adapter" : "Battery"); a.Disabled = true; l.Add(a);
        string st = pct + "%" + (chg ? ", charging" : (ps.BatteryLifeRemaining > 0 ? ", " + (ps.BatteryLifeRemaining / 3600) + ":" + ((ps.BatteryLifeRemaining % 3600) / 60).ToString("00") + " remaining" : ""));
        var b = new MItem(); b.Text = st; b.Disabled = true; l.Add(b);
        l.Add(Sepr());
        l.Add(Row("Battery Settings...", delegate { App.Open("ms-settings:batterysaver"); }));
        return l;
    }

    BItem Hit(Point p) { foreach (var h in hits) if (h.R.Contains(p)) return h; return null; }

    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Cursor = Hit(e.Location) != null ? Cursors.Hand : Cursors.Default; }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left) return;
        var h = Hit(e.Location); if (h == null) return;
        switch (h.Kind)
        {
            case "logo": App.Key(0x5B); break;
            case "clock": App.Open("ms-settings:dateandtime"); break;
            case "search": App.KeyCombo(0x5B, 0x53); break;   // Win+S, Windows search
            case "bt": case "wifi": case "bat": OpenMenuFor(h); break;
            default: panel.Toggle(); break;
        }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        var h = Hit(e.Location);
        if (h != null && h.Kind == "vol")
        {
            int v = Audio.Get(); if (v < 0) return;
            Audio.Set((v + (e.Delta > 0 ? 5 : -5)) / 100f); Tick();
        }
    }
}

// =====================================================================
//  Dock
// =====================================================================
class DItem
{
    public string Key, Name, Special, Pin, Launch, Cmd; public Bitmap Icon; public bool Pinned, Sep;
    public List<IntPtr> Wins = new List<IntPtr>();
    public float Scale = 1f, Target = 1f, X, W, Pres = 1f; public bool Leaving;
    public DateTime Bounce = DateTime.MinValue;
}
class RunWin { public string Path, Key, Title, Aumid, Relaunch; public IntPtr H; public bool Uwp, Pwa; }

class DockForm : Layered
{
    float s; int baseSz, gap, pad, glassH, winW, winH; const float MaxScale = 1.7f;
    List<DItem> items = new List<DItem>();
    Dictionary<string, Bitmap> icons = new Dictionary<string, Bitmap>();
    Dictionary<string, string> names = new Dictionary<string, string>();
    List<string> pins = new List<string>();
    string sig = "#"; WTimer timer = new WTimer(); Action frameStep; float slide = 0f; bool hovering, menuOpen, firstDraw = true;
    DateTime lastIn = DateTime.UtcNow, lastModel = DateTime.MinValue; int hoverIdx = -1; uint myPid;
    Font fLabel;

    public DockForm()
    {
        s = App.Dpi(); baseSz = (int)(52 * s); gap = (int)(8 * s); pad = (int)(12 * s); glassH = baseSz + (int)(22 * s);
        fLabel = App.UiFont(13f * s, false);
        myPid = (uint)Process.GetCurrentProcess().Id;
        timer.Interval = 16; timer.Tick += delegate { OnTick(); };
    }

    protected override void OnShown(EventArgs e) { base.OnShown(e); RefreshModel(true); timer.Start(); }
    protected override void OnFormClosing(FormClosingEventArgs e) { timer.Stop(); if (frameStep != null) Frame.Stop(frameStep); try { SetReserve(false); } catch { } base.OnFormClosing(e); }

    // ---------- pins: the Windows taskbar pins, plus anything kept in the dock by hand ----------
    static string TaskbarDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar"); } }
    Dictionary<string, string[]> lnkCache = new Dictionary<string, string[]>();
    DateTime showUntil = DateTime.UtcNow.AddSeconds(6);

    static List<string> SplitCfg(string k, bool lower)
    {
        var l = new List<string>();
        string v = Cfg.Str(k, "");
        foreach (var p in v.Split(v.IndexOf('\t') >= 0 ? '\t' : '|')) if (p.Length > 0) l.Add(lower ? p.ToLower() : p);
        return l;
    }
    static void AddCfg(string k, string v) { var l = SplitCfg(k, false); if (!l.Contains(v)) l.Add(v); Cfg.SetStr(k, string.Join("\t", l.ToArray())); }
    static void RemoveCfg(string k, string v)
    {
        var l = SplitCfg(k, false); l.RemoveAll(delegate(string x) { return x.ToLower() == v.ToLower(); });
        Cfg.SetStr(k, string.Join("\t", l.ToArray()));
    }

    List<string> BuildPins()
    {
        var list = new List<string>(); var hidden = SplitCfg("dockHidden", true); var extras = SplitCfg("dockExtras", false);
        if (!hidden.Contains("special:start")) list.Add("special:start");
        var tp = new List<string>();
        try
        {
            if (Directory.Exists(TaskbarDir))
            {
                var files = Directory.GetFiles(TaskbarDir, "*.lnk");
                Array.Sort(files, delegate(string x, string y) { return File.GetCreationTime(x).CompareTo(File.GetCreationTime(y)); });
                tp.AddRange(files);
            }
        }
        catch { }
        if (tp.Count == 0 && extras.Count == 0)
        {
            tp.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"));
            string[] cand = {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Microsoft\Edge\Application\msedge.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Google\Chrome\Application\chrome.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Google\Chrome\Application\chrome.exe") };
            foreach (var c in cand) if (File.Exists(c)) tp.Add(c);
        }
        // Windows keeps the real taskbar order, and the Store apps pinned there (Netflix, Microsoft Store...), in the registry
        var ordered = new List<string>(); var seen = new HashSet<string>();
        Action<string> add = delegate(string pin)
        {
            string key = pin.ToLower();
            if (key.EndsWith(".lnk")) { var rr = Resolve(pin); if (rr[0].Length > 0 && File.Exists(rr[0]) && rr[1].Length == 0) key = rr[0].ToLower(); }
            if (seen.Add(key)) ordered.Add(pin);
        };
        var byTarget = new Dictionary<string, string>();
        foreach (var f in tp) { var rr = Resolve(f); if (rr[0].Length > 0 && rr[1].Length == 0) byTarget[rr[0].ToLower()] = f; }
        foreach (var tok in RegistryTokens())
        {
            string kind = tok.Substring(0, 1), v = tok.Substring(2);
            if (kind == "A") add(@"shell:AppsFolder\" + v);
            else if (kind == "E") { string l; if (byTarget.TryGetValue(v.ToLower(), out l)) add(l); else if (File.Exists(v)) add(v); }
            else if (File.Exists(v)) add(v);
            else foreach (var f in tp) if (Path.GetFileName(f).Equals(Path.GetFileName(v), StringComparison.OrdinalIgnoreCase)) add(f);
        }
        foreach (var f in tp) add(f);
        foreach (var f in ordered) if (!hidden.Contains(f.ToLower())) list.Add(f);
        foreach (var e in extras) if (!hidden.Contains(e.ToLower()) && !list.Contains(e)) list.Add(e);
        if (!hidden.Contains("special:settings")) list.Add("special:settings");
        if (!hidden.Contains("special:downloads")) list.Add("special:downloads");
        if (!hidden.Contains("special:recycle")) list.Add("special:recycle");
        return list;
    }

    // Read the taskbar's pinned items (in order) out of the Taskband registry data:
    // "A:" Store app id, "E:" program path, "L:" shortcut path
    static List<string> RegistryTokens()
    {
        var res = new List<string>(); var seen = new HashSet<string>();
        try
        {
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Taskband"))
            {
                if (k == null) return res;
                foreach (var name in new string[] { "FavoritesResolve", "Favorites" })
                {
                    var data = k.GetValue(name) as byte[]; if (data == null) continue;
                    var runs = new List<string>(); var sb = new StringBuilder(); int i = 0;
                    while (i < data.Length - 1)
                    {
                        if (data[i] >= 0x20 && data[i] < 0x7F && data[i + 1] == 0) { sb.Append((char)data[i]); i += 2; }
                        else { if (sb.Length >= 6) runs.Add(sb.ToString()); sb.Length = 0; i += 1; }
                    }
                    if (sb.Length >= 6) runs.Add(sb.ToString());
                    foreach (var r in runs)
                    {
                        string tok = null;
                        if (r.IndexOf('!') > 0 && r.IndexOf('_') > 0 && r.IndexOf(' ') < 0 && r.IndexOf('\\') < 0 && r.IndexOf(':') < 0) tok = "A:" + r;
                        else if ((r.Length > 5) && (r[1] == ':' || r[0] == '%'))
                        {
                            string ex = Environment.ExpandEnvironmentVariables(r);
                            if (ex.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) tok = "E:" + ex;
                            else if (ex.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) tok = "L:" + ex;
                        }
                        if (tok != null && seen.Add(tok.ToLower())) res.Add(tok);
                    }
                    if (res.Count > 0) break;
                }
            }
        }
        catch { }
        return res;
    }

    // resolve a .lnk to {target, arguments}
    string[] Resolve(string lnk)
    {
        string[] r;
        if (lnkCache.TryGetValue(lnk, out r)) return r;
        r = new string[] { "", "" };
        try
        {
            Type t = Type.GetTypeFromProgID("WScript.Shell"); object sh = Activator.CreateInstance(t);
            object sc = t.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
            Type st = sc.GetType();
            r[0] = (string)st.InvokeMember("TargetPath", System.Reflection.BindingFlags.GetProperty, null, sc, null) ?? "";
            r[1] = (string)st.InvokeMember("Arguments", System.Reflection.BindingFlags.GetProperty, null, sc, null) ?? "";
        }
        catch { }
        lnkCache[lnk] = r; return r;
    }

    public void Reset() { showUntil = DateTime.UtcNow.AddSeconds(4); sig = "#"; RecalcSize(); firstDraw = true; needReserve = true; }

    // When the dock is always visible it reserves a strip at the bottom of the screen, so maximized
    // apps stop above it instead of covering it (this is how the Mac dock behaves).
    bool reserved, needReserve = true; DateTime lastTop = DateTime.MinValue;
    // hide immediately, with no slide animation
    void Hush(int ms)
    {
        suppressUntil = DateTime.UtcNow.AddMilliseconds(ms); lastIn = DateTime.MinValue;
        hovering = false; hoverIdx = -1;      // the dock now glides away (see the slide animation)
    }
    int closedStreak; bool appOpen, prevOpen; DateTime lastOpenCheck = DateTime.MinValue, suppressUntil = DateTime.MinValue;

    // true when at least one normal, non-minimized app window is open
    DateTime deskSince = DateTime.MinValue; bool phantomLogged; DateTime lastHealth = DateTime.UtcNow;
    static bool ForegroundIsDesktop()
    {
        IntPtr fg = N.GetForegroundWindow(); if (fg == IntPtr.Zero) return true;
        var b = new StringBuilder(64); N.GetClassName(fg, b, 64); string c = b.ToString();
        return c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd";
    }
    string openWhy = "";
    static string sb2(IntPtr h) { var b = new StringBuilder(80); N.GetWindowText(h, b, 80); return b.ToString(); }
    bool AnyAppOpen()
    {
        bool found = false;
        N.EnumProc cb = delegate(IntPtr h, IntPtr l)
        {
            if (found) return true;
            if (!N.IsWindowVisible(h) || N.IsIconic(h) || N.GetWindow(h, 4) != IntPtr.Zero) return true;
            int ex = N.GetWindowLong(h, -20);
            if ((ex & 0x80) != 0 && (ex & 0x40000) == 0) return true;
            if ((ex & 0x08000000) != 0 && (ex & 0x40000) == 0) return true;
            int cloaked; N.DwmGetWindowAttribute(h, 14, out cloaked, 4); if (cloaked != 0) return true;
            var sb = new StringBuilder(256); N.GetWindowText(h, sb, 256); if (sb.Length == 0) return true;
            sb.Length = 0; N.GetClassName(h, sb, 256); string cls = sb.ToString();
            if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd") return true;
            uint pid; N.GetWindowThreadProcessId(h, out pid); if (pid == myPid) return true;
            N.RECT r; N.GetWindowRect(h, out r);
            if (r.right - r.left < 120 || r.bottom - r.top < 60) return true;
            Rectangle scr = Screen.PrimaryScreen.Bounds;
            if ((long)(r.right - r.left) * (r.bottom - r.top) < (long)scr.Width * scr.Height / 16) return true;   // ignore small pop-ups
            // must really be on the primary screen (not parked off-screen)
            int iw = Math.Min(r.right, scr.Right) - Math.Max(r.left, scr.Left), ih = Math.Min(r.bottom, scr.Bottom) - Math.Max(r.top, scr.Top);
            if (iw <= 0 || ih <= 0 || (long)iw * ih < (long)scr.Width * scr.Height / 16) return true;
            openWhy = cls + " / " + sb2(h);
            found = true; return true;
        };
        N.EnumWindows(cb, IntPtr.Zero); GC.KeepAlive(cb);
        return found;
    }
    void SetReserve(bool on)
    {
        if (!IsHandleCreated) return;
        var d = new N.APPBARDATA(); d.cbSize = Marshal.SizeOf(typeof(N.APPBARDATA)); d.hWnd = Handle;
        N.SHAppBarMessage(1, ref d); reserved = false;
        if (!on) return;
        d = new N.APPBARDATA(); d.cbSize = Marshal.SizeOf(typeof(N.APPBARDATA)); d.hWnd = Handle;
        d.uCallbackMessage = N.RegisterWindowMessage("MacDockCallback");
        N.SHAppBarMessage(0, ref d);
        Rectangle sb = Screen.PrimaryScreen.Bounds;
        d.uEdge = 3; d.rc.left = sb.Left; d.rc.right = sb.Right; d.rc.top = sb.Top; d.rc.bottom = sb.Bottom;
        N.SHAppBarMessage(2, ref d);
        d.rc.top = d.rc.bottom - (glassH + (int)(22 * s));
        N.SHAppBarMessage(3, ref d);
        reserved = true;
    }

    // ---------- model ----------
    static string PathOf(uint pid)
    {
        IntPtr h = N.OpenProcess(0x1000, false, pid); if (h == IntPtr.Zero) return null;
        try { var sb = new StringBuilder(1024); int sz = sb.Capacity; return N.QueryFullProcessImageName(h, 0, sb, ref sz) ? sb.ToString() : null; }
        finally { N.CloseHandle(h); }
    }

    List<RunWin> Running()
    {
        var list = new List<RunWin>();
        N.EnumProc cb = delegate(IntPtr h, IntPtr l)
        {
            if (!N.IsWindowVisible(h) || N.GetWindow(h, 4) != IntPtr.Zero) return true;
            int ex = N.GetWindowLong(h, -20);
            if ((ex & 0x80) != 0 && (ex & 0x40000) == 0) return true;
            int cloaked; N.DwmGetWindowAttribute(h, 14, out cloaked, 4); if (cloaked != 0) return true;
            var sb = new StringBuilder(256); N.GetWindowText(h, sb, 256); string title = sb.ToString(); if (title.Length == 0) return true;
            sb.Length = 0; N.GetClassName(h, sb, 256); string cls = sb.ToString();
            if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd") return true;
            uint pid; N.GetWindowThreadProcessId(h, out pid); if (pid == myPid) return true;
            string path = PathOf(pid); if (path == null) return true;
            var rw = new RunWin(); rw.Path = path; rw.H = h; rw.Title = title;
            rw.Uwp = path.EndsWith("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase);
            rw.Key = rw.Uwp ? path.ToLower() + "|" + h.ToInt64() : path.ToLower();
            if (rw.Uwp)
            {
                string id = WinProp(h, 5); if (string.IsNullOrEmpty(id)) id = AumidOf(h, pid);
                if (string.IsNullOrEmpty(id) && title == "Settings") id = "windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel";
                rw.Aumid = id; if (id != null) rw.Key = "uwp:" + id.ToLower();
            }
            else if (PackageId(pid) != null) { rw.Aumid = PackageId(pid); rw.Key = "uwp:" + rw.Aumid.ToLower(); }
            else if (IsBrowser(path))
            {
                // a web page installed as an app runs inside the browser but has its own relaunch command
                // installed web apps have their own app id, e.g. "Chrome._crx_<id>" or "<site>_<hash>!App"
                string rc = WinProp(h, 2), own = WinProp(h, 5), aid = PwaId(rc);
                if (own != null)
                {
                    var m = System.Text.RegularExpressions.Regex.Match(own, @"_crx_+([a-p]+)");
                    if (m.Success) aid = aid ?? m.Groups[1].Value;
                    else if (own.IndexOf('!') > 0) { rw.Aumid = own; rw.Pwa = true; rw.Key = "uwp:" + own.ToLower(); }
                }
                if (aid != null) { rw.Pwa = true; rw.Key = "pwa:" + aid; rw.Aumid = own; }
                if (rw.Pwa) rw.Relaunch = !string.IsNullOrEmpty(rc) ? rc : (own != null ? "explorer.exe shell:AppsFolder\\" + own : "\"" + path + "\" --app-id=" + aid);
            }
            list.Add(rw); return true;
        };
        N.EnumWindows(cb, IntPtr.Zero); GC.KeepAlive(cb);
        return list;
    }

    static string PackageId(uint pid)
    {
        IntPtr hp = N.OpenProcess(0x1000, false, pid); if (hp == IntPtr.Zero) return null;
        try { uint len = 256; var sb = new StringBuilder(256); return N.GetApplicationUserModelId(hp, ref len, sb) == 0 ? sb.ToString() : null; }
        finally { N.CloseHandle(hp); }
    }
    static bool IsBrowser(string path)
    {
        string n = Path.GetFileName(path).ToLower();
        return n == "chrome.exe" || n == "msedge.exe" || n == "brave.exe" || n == "vivaldi.exe" || n == "opera.exe" || n == "chromium.exe";
    }
    static string PwaId(string cmd)
    {
        if (string.IsNullOrEmpty(cmd)) return null;
        var m = System.Text.RegularExpressions.Regex.Match(cmd, @"--app-id=([a-z0-9]+)");
        if (m.Success) return m.Groups[1].Value;
        m = System.Text.RegularExpressions.Regex.Match(cmd, @"--app=(\S+)");
        if (m.Success) return "url" + m.Groups[1].Value.GetHashCode().ToString("x");
        return null;
    }
    // read a window property (2 = relaunch command, 5 = app id)
    static string WinProp(IntPtr h, uint pid)
    {
        try
        {
            Guid iid = new Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"); N.IPropertyStore ps;
            if (N.SHGetPropertyStoreForWindow(h, ref iid, out ps) != 0 || ps == null) return null;
            var key = new N.PROPERTYKEY(); key.fmtid = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"); key.pid = pid;
            N.PROPVARIANT v;
            if (ps.GetValue(ref key, out v) != 0) return null;
            try { if (v.vt == 31 && v.p != IntPtr.Zero) return Marshal.PtrToStringUni(v.p); }
            finally { N.PropVariantClear(ref v); }
        }
        catch { }
        return null;
    }
    static void SplitCmd(string cmd, out string exe, out string args)
    {
        cmd = (cmd ?? "").Trim(); exe = cmd; args = "";
        if (cmd.StartsWith("\""))
        {
            int e = cmd.IndexOf('"', 1);
            if (e > 0) { exe = cmd.Substring(1, e - 1); args = cmd.Substring(e + 1).Trim(); }
        }
        else { int sp = cmd.IndexOf(' '); if (sp > 0) { exe = cmd.Substring(0, sp); args = cmd.Substring(sp + 1).Trim(); } }
    }
    Dictionary<string, Bitmap> fileIcons = new Dictionary<string, Bitmap>();
    Bitmap LoadIconFile(string file)
    {
        Bitmap b;
        if (fileIcons.TryGetValue(file, out b)) return b;
        try { using (var x = new Bitmap(file)) b = new Bitmap(x); } catch { b = null; }
        fileIcons[file] = b; return b;
    }
    string MakePwaPin(DItem it)
    {
        string file = "";
        try
        {
            string dir = Path.Combine(Cfg.Dir, "pwa"); Directory.CreateDirectory(dir);
            file = Path.Combine(dir, it.Key.Replace(":", "_") + ".png");
            if (it.Icon != null) it.Icon.Save(file, ImageFormat.Png);
        }
        catch { }
        return "pwa\u001F" + it.Key + "\u001F" + file + "\u001F" + it.Name + "\u001F" + it.Cmd;
    }

    // Store apps (Netflix, Microsoft Store, Settings...) live inside ApplicationFrameHost; the real app is in a child window
    static string AumidOf(IntPtr frame, uint framePid)
    {
        string res = null;
        N.EnumProc cb = delegate(IntPtr c, IntPtr l)
        {
            uint pid; N.GetWindowThreadProcessId(c, out pid);
            if (pid == framePid) return true;
            IntPtr hp = N.OpenProcess(0x1000, false, pid);
            if (hp != IntPtr.Zero)
            {
                try { uint len = 256; var sb = new StringBuilder(256); if (N.GetApplicationUserModelId(hp, ref len, sb) == 0) res = sb.ToString(); }
                finally { N.CloseHandle(hp); }
            }
            return false;
        };
        N.EnumChildWindows(frame, cb, IntPtr.Zero); GC.KeepAlive(cb);
        return res;
    }

    // The same icon Windows shows for any app, including Store apps: ask the shell for the picture of an item
    Bitmap ShellImage(string parsingName)
    {
        string ck = "shell:" + parsingName; Bitmap cached;
        if (icons.TryGetValue(ck, out cached)) return cached;
        Bitmap res = null;
        try
        {
            Guid iid = typeof(N.IShellItemImageFactory).GUID; N.IShellItemImageFactory f;
            N.SHCreateItemFromParsingName(parsingName, IntPtr.Zero, ref iid, out f);
            IntPtr hbm;
            if (f.GetImage(new N.SIZE(256, 256), 0x1 | 0x4, out hbm) == 0 && hbm != IntPtr.Zero)
            {
                try { res = FromHbm(hbm); } finally { N.DeleteObject(hbm); }
            }
        }
        catch { }
        if (Blank(res)) res = null;
        icons[ck] = res; return res;
    }

    static Bitmap FromHbm(IntPtr hbm)
    {
        using (var b0 = Bitmap.FromHbitmap(hbm))
        {
            var rect = new Rectangle(0, 0, b0.Width, b0.Height);
            if (Image.GetPixelFormatSize(b0.PixelFormat) < 32) return new Bitmap(b0);
            var bd = b0.LockBits(rect, ImageLockMode.ReadOnly, b0.PixelFormat);
            try
            {
                var r = new Bitmap(bd.Width, bd.Height, PixelFormat.Format32bppArgb);
                using (var p = new Bitmap(bd.Width, bd.Height, bd.Stride, PixelFormat.Format32bppPArgb, bd.Scan0))
                using (var g = Graphics.FromImage(r)) g.DrawImageUnscaled(p, 0, 0);
                // some shell images carry no alpha at all: then keep them as opaque pictures
                var rd = r.LockBits(new Rectangle(0, 0, r.Width, r.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                bool any = false;
                try
                {
                    var buf = new byte[Math.Abs(rd.Stride) * rd.Height]; Marshal.Copy(rd.Scan0, buf, 0, buf.Length);
                    for (int i = 3; i < buf.Length; i += 4) if (buf[i] != 0) { any = true; break; }
                }
                finally { r.UnlockBits(rd); }
                if (any) return r;
                r.Dispose(); return new Bitmap(b0);
            }
            finally { b0.UnlockBits(bd); }
        }
    }

    Bitmap IconFor(string path)
    {
        Bitmap bmp;
        if (icons.TryGetValue(path, out bmp)) return bmp;
        bmp = null;
        try
        {
            var fi = new N.SHFILEINFO(); N.SHGetFileInfo(path, 0, ref fi, (uint)Marshal.SizeOf(fi), 0x4000);
            Guid iid = new Guid("46EB5926-582E-4017-9FDF-E8998DAA0950"); N.IImageList il;
            if (N.SHGetImageList(4, ref iid, out il) == 0)
            {
                IntPtr h = IntPtr.Zero; il.GetIcon(fi.iIcon, 1, ref h);
                if (h != IntPtr.Zero) { using (var ic = Icon.FromHandle(h)) bmp = new Bitmap(ic.ToBitmap()); N.DestroyIcon(h); }
            }
        }
        catch { }
        if (bmp == null) { try { using (var ic = Icon.ExtractAssociatedIcon(path)) bmp = ic.ToBitmap(); } catch { } }
        if (Blank(bmp)) bmp = null;
        icons[path] = bmp; return bmp;
    }

    static bool Blank(Bitmap b)
    {
        if (b == null) return true;
        try
        {
            using (var th = new Bitmap(b, new Size(8, 8)))
            {
                int a = 0;
                for (int x = 0; x < 8; x++) for (int y = 0; y < 8; y++) a += th.GetPixel(x, y).A;
                return a < 64 * 25;
            }
        }
        catch { return false; }
    }

    Bitmap WindowIcon(IntPtr h)
    {
        try
        {
            IntPtr r; N.SendMessageTimeout(h, 0x7F, (IntPtr)1, IntPtr.Zero, 2, 150, out r);
            if (r == IntPtr.Zero) N.SendMessageTimeout(h, 0x7F, (IntPtr)2, IntPtr.Zero, 2, 150, out r);
            if (r == IntPtr.Zero) N.SendMessageTimeout(h, 0x7F, (IntPtr)0, IntPtr.Zero, 2, 150, out r);
            if (r != IntPtr.Zero) using (var ic = Icon.FromHandle(r)) return new Bitmap(ic.ToBitmap());
        }
        catch { }
        return null;
    }

    static Color Hsv(double h, double s, double v)
    {
        double c = v * s, x = c * (1 - Math.Abs((h / 60) % 2 - 1)), m = v - c, r = 0, g = 0, b = 0;
        if (h < 60) { r = c; g = x; } else if (h < 120) { r = x; g = c; } else if (h < 180) { g = c; b = x; }
        else if (h < 240) { g = x; b = c; } else if (h < 300) { r = x; b = c; } else { r = c; b = x; }
        return Color.FromArgb((int)((r + m) * 255), (int)((g + m) * 255), (int)((b + m) * 255));
    }
    Bitmap Tile(string kind, string letter)
    {
        var b = new Bitmap(256, 256, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(b))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            var r = new RectangleF(6, 6, 244, 244);
            Color c1 = kind == "start" ? Color.FromArgb(60, 170, 255) : Color.FromArgb(170, 170, 178);
            Color c2 = kind == "start" ? Color.FromArgb(0, 90, 220) : Color.FromArgb(95, 95, 104);
            if (kind == "app" && letter != null && letter.Length > 0)
            {
                int hue = (letter[0] * 47) % 360;
                c1 = Hsv(hue, 0.55, 0.95); c2 = Hsv(hue, 0.85, 0.62);
            }
            using (var p = Ui.Round(r, 56)) using (var br = new LinearGradientBrush(r, c1, c2, 90f)) g.FillPath(br, p);
            using (var wb = new SolidBrush(Color.White))
            {
                if (kind == "start")
                {
                    float a = 40, gp = 8, x0 = 128 - a - gp / 2, y0 = 128 - a - gp / 2;
                    g.FillRectangle(wb, x0, y0, a, a); g.FillRectangle(wb, x0 + a + gp, y0, a, a);
                    g.FillRectangle(wb, x0, y0 + a + gp, a, a); g.FillRectangle(wb, x0 + a + gp, y0 + a + gp, a, a);
                }
                else
                {
                    string glyph = kind == "settings" ? "\uE713" : letter;
                    string face = kind == "settings" ? "Segoe MDL2 Assets" : "Segoe UI Semibold";
                    using (var f = new Font(face, 120f, FontStyle.Regular, GraphicsUnit.Pixel))
                    {
                        var sz = g.MeasureString(glyph, f);
                        g.DrawString(glyph, f, wb, 128 - sz.Width / 2, 128 - sz.Height / 2);
                    }
                }
            }
        }
        return b;
    }

    string NameOf(string path)
    {
        string nm;
        if (names.TryGetValue(path, out nm)) return nm;
        try { nm = FileVersionInfo.GetVersionInfo(path).FileDescription; } catch { }
        if (string.IsNullOrEmpty(nm)) nm = Path.GetFileNameWithoutExtension(path);
        names[path] = nm; return nm;
    }

    void RefreshModel(bool force)
    {
        lastModel = DateTime.UtcNow;
        pins = BuildPins();
        if (pins.Contains("special:settings")) pins.RemoveAll(delegate(string x) { return x.IndexOf("immersivecontrolpanel", StringComparison.OrdinalIgnoreCase) >= 0; });
        var run = Running();
        var order = new List<string>(); var groups = new Dictionary<string, List<RunWin>>();
        foreach (var rw in run)
        {
            if (!groups.ContainsKey(rw.Key)) { groups[rw.Key] = new List<RunWin>(); order.Add(rw.Key); }
            groups[rw.Key].Add(rw);
        }
        var sb = new StringBuilder();
        foreach (var p in pins) sb.Append(p).Append(';');
        foreach (var k in order) { sb.Append('|').Append(k); foreach (var rw in groups[k]) sb.Append(rw.H.ToInt64()).Append(','); }
        string ns = sb.ToString();
        if (!force && ns == sig) return;
        sig = ns;

        var old = new Dictionary<string, DItem>();
        foreach (var it in items) if (it.Key != null) old[it.Key] = it; else if (it.Special != null) old["special:" + it.Special] = it;

        var used = new HashSet<string>(); var fresh = new List<DItem>();
        foreach (var p in pins)
        {
            if (p == "special:downloads" || p == "special:recycle") continue;   // these go after the running apps
            var it = new DItem();
            if (p.StartsWith("special:"))
            {
                it.Special = p.Substring(8); it.Pin = p; it.Pinned = true; it.Name = it.Special == "start" ? "Start" : "Settings";
                string ck = "tile:" + it.Special; Bitmap tb; if (!icons.TryGetValue(ck, out tb)) { tb = Tile(it.Special, ""); icons[ck] = tb; }
                it.Icon = tb;
                if (it.Special == "settings")
                {
                    // the real Settings icon, and its open window
                    it.Icon = ShellImage(@"shell:AppsFolder\windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel") ?? tb;
                    foreach (var k in order)
                        if (!used.Contains(k) && groups[k][0].Aumid != null && groups[k][0].Aumid.ToLower().IndexOf("immersivecontrolpanel") >= 0)
                        { used.Add(k); foreach (var rw in groups[k]) it.Wins.Add(rw.H); }
                }
            }
            else
            {
                it.Pin = p; it.Launch = p; it.Pinned = true;
                if (p.StartsWith("pwa\u001F"))
                {
                    var parts = p.Split(new char[] { '\u001F' }, 5);   // pwa, key, icon file, name, command
                    it.Key = parts[1]; it.Name = parts.Length > 3 ? parts[3] : "App"; it.Cmd = parts.Length > 4 ? parts[4] : null;
                    it.Launch = it.Cmd != null ? "cmd:" + it.Cmd : null;
                    it.Icon = LoadIconFile(parts[2]) ?? Tile("app", it.Name.Substring(0, 1).ToUpper());
                    List<RunWin> gp; if (groups.TryGetValue(it.Key, out gp)) { used.Add(it.Key); it.Name = gp[0].Title; foreach (var rw in gp) it.Wins.Add(rw.H); }
                }
                else if (p.StartsWith(@"shell:AppsFolder\", StringComparison.OrdinalIgnoreCase))
                {
                    // Store app pinned by its id
                    string aumid = p.Substring(17); it.Key = "uwp:" + aumid.ToLower();
                    string nm = aumid.Split('!')[0].Split('_')[0]; int dot = nm.LastIndexOf('.'); it.Name = dot >= 0 ? nm.Substring(dot + 1) : nm;
                    it.Icon = ShellImage(p) ?? Tile("app", it.Name.Substring(0, 1).ToUpper());
                    List<RunWin> gu; if (groups.TryGetValue(it.Key, out gu)) { used.Add(it.Key); it.Name = gu[0].Title; foreach (var rw in gu) it.Wins.Add(rw.H); }
                }
                else
                {
                    bool exeOk = true; string target = p;
                    if (p.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                    {
                        var r = Resolve(p); target = r[0]; it.Name = Path.GetFileNameWithoutExtension(p);
                        exeOk = target.Length > 0 && File.Exists(target) && !(r[1].Length > 0 && target.EndsWith("explorer.exe", StringComparison.OrdinalIgnoreCase));
                    }
                    else it.Name = NameOf(p);
                    string pwaId = p.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ? PwaId(Resolve(p)[1]) : null;
                    it.Key = pwaId != null ? "pwa:" + pwaId : (exeOk ? target : p).ToLower();
                    // classic apps: shell icon list; Store-app shortcuts: ask the shell for the app's own picture
                    it.Icon = exeOk ? (IconFor(p) ?? IconFor(target) ?? ShellImage(p) ?? ShellImage(target)) : (ShellImage(p) ?? IconFor(p));
                    if (it.Icon == null) it.Icon = Tile("app", it.Name.Substring(0, 1).ToUpper());
                    List<RunWin> g;
                    if (exeOk && groups.TryGetValue(it.Key, out g)) { used.Add(it.Key); foreach (var rw in g) it.Wins.Add(rw.H); }
                    else if (!exeOk)
                    {
                        // Store pin shortcut: match its open windows by name, in the title or in the app id
                        string flat = it.Name.Replace(" ", "");
                        foreach (var k in order)
                        {
                            if (used.Contains(k) || groups[k][0].Aumid == null) continue;
                            bool hit = groups[k][0].Title.IndexOf(it.Name, StringComparison.OrdinalIgnoreCase) >= 0
                                || (groups[k][0].Aumid != null && groups[k][0].Aumid.IndexOf(flat, StringComparison.OrdinalIgnoreCase) >= 0);
                            if (!hit) continue;
                            used.Add(k); foreach (var rw in groups[k]) it.Wins.Add(rw.H);
                        }
                    }
                }
            }
            DItem o; if (old.TryGetValue(it.Key ?? "special:" + it.Special, out o)) it.Scale = o.Scale;
            fresh.Add(it);
        }
        bool sepAdded = false;
        foreach (var k in order)
        {
            if (used.Contains(k)) continue;
            if (!sepAdded) { fresh.Add(new DItem { Sep = true, Key = "sep:run" }); sepAdded = true; }
            var g = groups[k]; var it = new DItem(); it.Key = k; it.Pinned = false;
            string path = g[0].Path; it.Pin = path; it.Launch = path;
            if (g[0].Pwa)
            {
                it.Name = g[0].Title; it.Cmd = g[0].Relaunch; it.Launch = "cmd:" + g[0].Relaunch; it.Pin = null; if (k.StartsWith("uwp:")) { it.Pin = @"shell:AppsFolder\" + g[0].Aumid; it.Launch = it.Pin; }
                it.Icon = (g[0].Aumid != null ? ShellImage(@"shell:AppsFolder\" + g[0].Aumid) : null) ?? WindowIcon(g[0].H) ?? IconFor(path);
            }
            else if (g[0].Uwp)
            {
                it.Name = g[0].Title; it.Launch = null;
                if (g[0].Aumid != null) { it.Pin = @"shell:AppsFolder\" + g[0].Aumid; it.Launch = it.Pin; it.Icon = ShellImage(it.Pin); }
                if (it.Icon == null) it.Icon = WindowIcon(g[0].H) ?? Tile("app", g[0].Title.Substring(0, 1).ToUpper());
            }
            else if (g[0].Aumid != null)
            {
                it.Name = g[0].Title; it.Pin = @"shell:AppsFolder\" + g[0].Aumid; it.Launch = it.Pin;
                it.Icon = ShellImage(it.Pin) ?? WindowIcon(g[0].H) ?? IconFor(path);
            }
            else { it.Name = NameOf(path); it.Icon = IconFor(path) ?? ShellImage(path) ?? WindowIcon(g[0].H) ?? Tile("app", it.Name.Substring(0, 1).ToUpper()); }
            foreach (var rw in g) it.Wins.Add(rw.H);
            DItem o; if (old.TryGetValue(k, out o)) it.Scale = o.Scale;
            fresh.Add(it);
        }
        bool tailSep = false;
        foreach (var p in pins)
        {
            if (p != "special:downloads" && p != "special:recycle") continue;
            if (!tailSep) { fresh.Add(new DItem { Sep = true, Key = "sep:tail" }); tailSep = true; }
            var it = new DItem(); it.Special = p.Substring(8); it.Pin = p; it.Pinned = true;
            bool dl = it.Special == "downloads";
            it.Name = dl ? "Downloads" : "Recycle Bin";
            it.Icon = ShellImage(dl ? Path.Combine(Environment.GetEnvironmentVariable("USERPROFILE"), "Downloads") : "shell:::{645FF040-5081-101B-9F08-00AA002F954E}") ?? Tile("app", dl ? "D" : "R");
            DItem o; if (old.TryGetValue("special:" + it.Special, out o)) it.Scale = o.Scale;
            fresh.Add(it);
        }
        foreach (var it in fresh) if (it.Icon == null && !it.Sep) it.Icon = Tile("app", it.Name.Substring(0, 1).ToUpper());
        // carry bounce state over
        foreach (var it in fresh) { DItem o; if (old.TryGetValue(it.Key ?? "special:" + it.Special, out o)) it.Bounce = o.Bounce; }
        // animation state: new icons grow in, removed icons shrink away (they stay in the row until gone)
        var keep = new HashSet<string>();
        foreach (var it in fresh)
        {
            string kk = it.Key ?? (it.Special != null ? "special:" + it.Special : null);
            if (kk != null) keep.Add(kk);
            DItem o2;
            if (kk != null && old.TryGetValue(kk, out o2)) { it.Scale = o2.Scale; it.Pres = o2.Pres; it.Bounce = o2.Bounce; }
            else it.Pres = modelBuilt ? 0f : 1f;
        }
        for (int i = 0; i < items.Count; i++)
        {
            var o3 = items[i]; string k3 = o3.Key ?? (o3.Special != null ? "special:" + o3.Special : null);
            if (k3 == null || keep.Contains(k3) || o3.Pres <= 0.02f) continue;
            o3.Leaving = true; fresh.Insert(Math.Min(i, fresh.Count), o3);
        }
        ApplyOrder(fresh);
        modelBuilt = true;
        items = fresh;
        RecalcSize();
        firstDraw = true;
    }

    bool modelBuilt;
    static string IdOf(DItem d) { return (d.Key ?? "special:" + d.Special).ToLower(); }
    // put each group (between separators) into the order you dragged it to
    void ApplyOrder(List<DItem> list)
    {
        var order = SplitCfg("dockOrder", true); if (order.Count == 0) return;
        int start = 0;
        for (int i = 0; i <= list.Count; i++)
        {
            if (i < list.Count && !list[i].Sep) continue;
            var part = list.GetRange(start, i - start);
            var rank = new Dictionary<DItem, int>();
            for (int k = 0; k < part.Count; k++) { int at = order.IndexOf(IdOf(part[k])); rank[part[k]] = at >= 0 ? at : 10000 + k; }
            part.Sort(delegate(DItem x, DItem y) { return rank[x].CompareTo(rank[y]); });
            for (int k = 0; k < part.Count; k++) list[start + k] = part[k];
            start = i + 1;
        }
    }
    DItem held; bool dragging; int downX;
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        held = null; dragging = false;
        int i = HitIndex(Cursor.Position);
        if (i >= 0 && e.Button == MouseButtons.Left) { held = items[i]; downX = Cursor.Position.X; }
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (held == null || e.Button != MouseButtons.Left) return;
        if (!dragging && Math.Abs(Cursor.Position.X - downX) < 8 * s) return;
        dragging = true; Cursor = Cursors.SizeWE;
        int from = items.IndexOf(held), to = HitIndex(Cursor.Position);
        if (from < 0 || to < 0 || to == from) return;
        for (int i = Math.Min(from, to); i <= Math.Max(from, to); i++) if (items[i].Sep) return;   // stay in the same group
        items.RemoveAt(from); items.Insert(to, held); firstDraw = true;
    }
    void SaveOrder()
    {
        var ids = new List<string>();
        foreach (var d in items) if (!d.Sep && !d.Leaving) ids.Add(IdOf(d));
        foreach (var old in SplitCfg("dockOrder", true)) if (!ids.Contains(old)) ids.Add(old);   // remember closed apps
        Cfg.SetStr("dockOrder", string.Join("\t", ids.ToArray()));
    }
    float BaseTotal()
    {
        float t = 0; int c = 0;
        foreach (var it in items) { if (it.Leaving) continue; t += it.Sep ? 10 * s : baseSz; c++; }
        return t + gap * Math.Max(0, c - 1);
    }
    void RecalcSize()
    {
        float all = 0; foreach (var it in items) all += (it.Sep ? 10 * s : baseSz) + gap;
        winW = (int)(all + 2 * pad + baseSz * (MaxScale - 1f) * 2.6f + 60 * s);
        winH = (int)(baseSz * MaxScale + 90 * s);
    }
    void LayoutItems()
    {
        float total = 0, lastGap = 0;
        foreach (var it in items) { it.W = (it.Sep ? 10 * s : baseSz * it.Scale) * it.Pres; total += it.W + gap * it.Pres; lastGap = gap * it.Pres; }
        total -= lastGap;
        float x = (winW - total) / 2f;
        foreach (var it in items) { it.X = x; x += it.W + gap * it.Pres; }
    }

    // ---------- animation / hover ----------
    float animTarget = 0f, animFrom = 0f; DateTime animStart = DateTime.UtcNow, lastFrame = DateTime.UtcNow; double animDur = 400;
    DateTime lastForce = DateTime.UtcNow, lastErr = DateTime.MinValue;
    void OnTick()
    {
        try
        {
            OnTick2();
            if ((DateTime.UtcNow - lastHealth).TotalMinutes > 30)
            {
                lastHealth = DateTime.UtcNow;
                Program.Trace("health: dock slide=" + slide.ToString("0.00") + " appOpen=" + appOpen + " why=[" + openWhy + "] visible=" + N.IsWindowVisible(Handle)
                    + " rect=" + PX + "," + PY + " " + PW + "x" + PH + " icons=" + items.Count);
            }
            if ((DateTime.UtcNow - lastForce).TotalSeconds > 20)
            {
                lastForce = DateTime.UtcNow; firstDraw = true;                  // re-send the picture now and then (after sleep, Explorer restarts...)
                if (icons.Remove("shell:shell:::{645FF040-5081-101B-9F08-00AA002F954E}")) sig = "#";   // refresh the Recycle Bin picture (full/empty)
                if (!N.IsWindowVisible(Handle)) N.ShowWindow(Handle, 4);
            }
        }
        catch (Exception ex)
        {
            if ((DateTime.UtcNow - lastErr).TotalSeconds > 30) { lastErr = DateTime.UtcNow; Program.Trace("dock error: " + ex.Message); }
            firstDraw = true;
        }
    }

    void OnTick2()
    {
        Rectangle sb = Screen.PrimaryScreen.Bounds; Point pc = Cursor.Position;
        bool smart = Cfg.Bool("dockSmart", true);
        if (needReserve || reserved) { SetReserve(false); needReserve = false; }   // no reserved strip: the dock floats
        DateTime now = DateTime.UtcNow;
        if ((now - lastTop).TotalMilliseconds > 1000)
        {
            lastTop = now;   // keep the dock above every app window (only touched if it lost the top-most flag)
            if ((N.GetWindowLong(Handle, -20) & 8) == 0) N.SetWindowPos(Handle, (IntPtr)(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
        }
        if ((now - lastOpenCheck).TotalMilliseconds > (hovering ? 300 : 90))
        {
            lastOpenCheck = now; bool raw = AnyAppOpen();
            bool fgDesk = ForegroundIsDesktop();
            if (fgDesk) { if (deskSince == DateTime.MinValue) deskSince = now; } else { deskSince = DateTime.MinValue; phantomLogged = false; }
            if (raw && fgDesk && (now - deskSince).TotalSeconds > 20)
            {
                raw = false;   // you have been on the desktop for 20 s: whatever that window is, it is not blocking the screen
                if (!phantomLogged) { phantomLogged = true; Program.Trace("ignoring a window that never gets focus: " + openWhy); }
            }
            if (raw) { closedStreak = 0; if (!appOpen) { appOpen = true; Hush(1500); Program.Trace("dock hidden: app window " + openWhy); } }          // an app opened: vanish at once
            else { closedStreak++; if (appOpen && closedStreak >= 4) { appOpen = false; Program.Trace("dock shown: no app window"); } }          // come back only after ~0.4 s of calm, so closing animations can't cause flicker
        }
        bool inEdge = pc.Y >= sb.Bottom - 1 && pc.X >= sb.Left + sb.Width / 6 && pc.X <= sb.Right - sb.Width / 6;
        int zoneTop = hovering ? sb.Bottom - (int)(baseSz * MaxScale + 40 * s) : sb.Bottom - glassH - (int)(24 * s);
        bool inZone = slide > 0.5f && PW > 0 && pc.X >= PX && pc.X <= PX + PW && pc.Y >= zoneTop;
        bool want;
        if (smart && now < suppressUntil && !menuOpen) want = false;   // just launched / an app just opened: hidden
        else if (!smart || !appOpen) want = true;                       // home screen: always visible
        else if (menuOpen) want = true;
        else want = Cfg.Bool("dockEdge", false) && (inEdge || inZone);   // app open: stays hidden (unless you turn on edge reveal)
        if (want) lastIn = DateTime.UtcNow;
        bool show = want || (DateTime.UtcNow - lastIn).TotalMilliseconds < 500;
        float tgt = show ? 1f : 0f, oldSlide = slide;
        if (tgt != animTarget)
        {
            animTarget = tgt; animFrom = slide; animStart = now;
            animDur = tgt > animFrom ? 420.0 : 320.0;        // comes up a little slower than it goes away
        }
        if (slide != animTarget)
        {
            double p = (now - animStart).TotalMilliseconds / animDur;
            double ez = animTarget > animFrom ? Ui.EaseOutBack(p) : Ui.Ease(p);   // up: springy pop, down: smooth glide
            slide = p >= 1 ? animTarget : animFrom + (animTarget - animFrom) * (float)ez;
        }
        double dt = Math.Min(0.1, Math.Max(0.001, (now - lastFrame).TotalSeconds)); lastFrame = now;
        float follow = (float)(1 - Math.Exp(-dt / 0.055));      // magnification follows the mouse smoothly at any frame rate
        bool changed = slide != oldSlide || firstDraw;

        if (!menuOpen) hovering = inZone && slide > 0.9f;
        bool anim = false, removed = false;
        float presFollow = (float)(1 - Math.Exp(-dt / 0.10));
        foreach (var it in items)
        {
            float pt = it.Leaving ? 0f : 1f;
            if (it.Pres != pt)
            {
                it.Pres += (pt - it.Pres) * presFollow; if (Math.Abs(pt - it.Pres) < 0.01f) it.Pres = pt;
                changed = true; anim = true;
                if (it.Leaving && it.Pres <= 0f) removed = true;
            }
            if (it.Sep) continue;
            float t = 1f;
            if (hovering && !it.Leaving)
            {
                float c0 = CenterAtBase(it) + PX, d = pc.X - c0, sg = baseSz * 1.0f;
                t = 1f + (MaxScale - 1f) * (float)Math.Exp(-(d * d) / (2 * sg * sg));
            }
            it.Target = t;
            float ns = it.Scale + (t - it.Scale) * follow; if (Math.Abs(t - ns) < 0.003f) ns = t;
            if (ns != it.Scale) { it.Scale = ns; changed = true; }
            if ((DateTime.UtcNow - it.Bounce).TotalSeconds < 1.2) { changed = true; anim = true; }
        }
        if (removed) { items.RemoveAll(delegate(DItem d) { return d.Leaving && d.Pres <= 0f; }); RecalcSize(); changed = true; }
        int hi = -1;
        if (hovering && PW > 0)
            for (int i = 0; i < items.Count; i++)
                if (!items[i].Sep && !items[i].Leaving && pc.X - PX >= items[i].X - gap / 2f && pc.X - PX <= items[i].X + items[i].W + gap / 2f) hi = i;
        if (hi != hoverIdx) { hoverIdx = hi; changed = true; }

        if (changed) { Render(); firstDraw = false; }
        bool busy = hovering || changed || anim || slide != tgt;
        if (frameStep == null) frameStep = OnTick;
        if (busy) { timer.Stop(); Frame.Start(frameStep); }
        else { Frame.Stop(frameStep); timer.Interval = 100; timer.Start(); }

        if ((DateTime.UtcNow - lastModel).TotalMilliseconds > (anim || slide != tgt ? 5000 : 1500) && !hovering && held == null) { RefreshModel(false); Taskbar.Watchdog(); }
    }

    float CenterAtBase(DItem target)
    {
        float t = BaseTotal(), x = (winW - t) / 2f;
        foreach (var it in items)
        {
            if (it.Leaving) continue;
            float w = it.Sep ? 10 * s : baseSz;
            if (it == target) return x + w / 2f;
            x += w + gap;
        }
        return 0;
    }

    // ---------- drawing ----------
    Bitmap canvas;
    void Render()
    {
        if (!IsHandleCreated || winW <= 0) return;
        LayoutItems();
        Rectangle sb = Screen.PrimaryScreen.Bounds;
        int glassBottom = winH - (int)(10 * s), glassTop = glassBottom - glassH, iconBottom = glassBottom - (int)(12 * s);
        if (canvas == null || canvas.Width != winW || canvas.Height != winH) { if (canvas != null) canvas.Dispose(); canvas = new Bitmap(winW, winH, PixelFormat.Format32bppPArgb); }
        var bmp = canvas;
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.Bilinear;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            int stripTop = glassTop - (int)(14 * s);
            using (var b = new SolidBrush(Color.FromArgb(1, 0, 0, 0))) g.FillRectangle(b, 0, stripTop, winW, winH - stripTop);

            if (items.Count > 0)
            {
                var first = items[0]; var last = items[items.Count - 1];
                var gr = new RectangleF(first.X - pad, glassTop, last.X + last.W + pad - (first.X - pad), glassH);
                using (var path = Ui.Round(gr, 20 * s))
                {
                    using (var br = new LinearGradientBrush(gr, Color.FromArgb(100, 255, 255, 255), Color.FromArgb(48, 255, 255, 255), 90f)) g.FillPath(br, path);
                    using (var pen = new Pen(Color.FromArgb(125, 255, 255, 255), 1.2f * s)) g.DrawPath(pen, path);
                }
            }
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                if (it.Sep)
                {
                    using (var pen = new Pen(Color.FromArgb(120, 255, 255, 255), 1.2f * s))
                        g.DrawLine(pen, it.X + it.W / 2, glassTop + 14 * s, it.X + it.W / 2, glassBottom - 14 * s);
                    continue;
                }
                float bo = BounceOff(it), sz = it.W, y = iconBottom - sz - bo;
                if (it.Pres < 0.04f) continue;
                if (it.Icon != null) g.DrawImage(Scaled(it.Icon), new RectangleF(it.X, y, sz, sz));
                if (it.Wins.Count > 0 && it.Pres > 0.7f)
                    using (var b = new SolidBrush(Color.FromArgb(235, 255, 255, 255)))
                        g.FillEllipse(b, it.X + sz / 2 - 2.3f * s, glassBottom - 7.5f * s, 4.6f * s, 4.6f * s);
            }
            if (hoverIdx >= 0 && hoverIdx < items.Count)
            {
                var it = items[hoverIdx]; string t = it.Name ?? "";
                SizeF ts = g.MeasureString(t, fLabel); float w = ts.Width + 22 * s, h = ts.Height + 8 * s;
                float lx = Math.Max(4, Math.Min(winW - w - 4, it.X + it.W / 2 - w / 2));
                float ly = Math.Max(2, iconBottom - it.W - BounceOff(it) - h - 10 * s);
                using (var p = Ui.Round(new RectangleF(lx, ly, w, h), 9 * s))
                {
                    using (var b = new SolidBrush(Color.FromArgb(228, 38, 38, 42))) g.FillPath(b, p);
                    using (var pen = new Pen(Color.FromArgb(70, 255, 255, 255), 1f)) g.DrawPath(pen, p);
                }
                using (var b = new SolidBrush(Color.White)) g.DrawString(t, fLabel, b, lx + 11 * s, ly + 4 * s);
            }
            int y0 = sb.Bottom - (int)(winH * slide);
            Push(bmp, sb.Left + (sb.Width - winW) / 2, y0, (byte)Math.Max(0, Math.Min(255, 255 * Math.Min(1f, slide * 2f))));
        }
    }

    Dictionary<Bitmap, Bitmap> small = new Dictionary<Bitmap, Bitmap>();
    Bitmap Scaled(Bitmap icon)
    {
        Bitmap r; if (small.TryGetValue(icon, out r)) return r;
        int n = (int)Math.Ceiling(baseSz * MaxScale);
        r = new Bitmap(n, n, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(r))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(icon, 0, 0, n, n);
        }
        small[icon] = r; return r;
    }

    float BounceOff(DItem it)
    {
        double t = (DateTime.UtcNow - it.Bounce).TotalSeconds;
        if (t < 0 || t >= 1.2) return 0f;
        double u = (t % 0.6) / 0.6;
        return (float)(22 * s * 4 * u * (1 - u));
    }

    // ---------- interaction ----------
    int HitIndex(Point pc)
    {
        for (int i = 0; i < items.Count; i++)
            if (!items[i].Sep && !items[i].Leaving && pc.X - PX >= items[i].X - gap / 2f && pc.X - PX <= items[i].X + items[i].W + gap / 2f) return i;
        return -1;
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        bool moved = dragging; held = null; dragging = false; Cursor = Cursors.Default;
        if (moved) { SaveOrder(); return; }
        int i = HitIndex(Cursor.Position); if (i < 0) return;
        if (e.Button == MouseButtons.Left) ActivateItem(items[i]);
        else if (e.Button == MouseButtons.Right) ShowItemMenu(items[i]);
    }

    void ActivateItem(DItem it)
    {
        it.Bounce = DateTime.UtcNow;
        if (it.Special == "start") { App.Key(0x5B); return; }
        if (it.Special == "downloads") { App.Open(Path.Combine(Environment.GetEnvironmentVariable("USERPROFILE"), "Downloads")); return; }
        if (it.Special == "recycle") { App.Open("shell:RecycleBinFolder"); return; }
        if (it.Special == "settings" && it.Wins.Count == 0) { Hush(4000); App.Open("ms-settings:"); return; }
        if (it.Wins.Count > 0)
        {
            IntPtr fg = N.GetForegroundWindow(); bool isFg = it.Wins.Contains(fg);
            if (isFg && it.Wins.Count == 1)
            {
                Ghost.Minimise(fg, new Rectangle(PX + (int)it.X, PY + PH - (int)(22 * s) - (int)it.W, (int)it.W, (int)it.W));
                N.ShowWindow(fg, 6); return;
            }
            Hush(1500);
            IntPtr h = it.Wins[0];
            if (isFg && it.Wins.Count > 1) { int ix = it.Wins.IndexOf(fg); h = it.Wins[(ix + 1) % it.Wins.Count]; }
            if (N.IsIconic(h)) N.ShowWindow(h, 9);
            N.keybd_event(0x12, 0, 0, UIntPtr.Zero); N.keybd_event(0x12, 0, 2, UIntPtr.Zero);
            N.SetForegroundWindow(h);
            return;
        }
        Hush(4000);
        if (it.Icon != null) Ghost.Open(it.Icon, new Rectangle(PX + (int)it.X, PY + PH - (int)(22 * s) - (int)it.W, (int)it.W, (int)it.W));
        Launch(it);
    }

    void Launch(DItem it)
    {
        if (it.Launch == null) return;
        if (it.Launch.StartsWith("cmd:"))
        {
            string exe, args; SplitCmd(it.Launch.Substring(4), out exe, out args);
            try { Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false }); } catch { }
            return;
        }
        try { Process.Start(new ProcessStartInfo(it.Launch) { UseShellExecute = true }); } catch { }
    }

    void ShowItemMenu(DItem it)
    {
        var m = new ContextMenuStrip();
        var title = new ToolStripMenuItem(it.Name ?? "") { Enabled = false }; m.Items.Add(title);
        if (it.Special == null)
        {
            if (it.Wins.Count > 0)
            {
                var nw = new ToolStripMenuItem("New window"); nw.Click += delegate { Launch(it); it.Bounce = DateTime.UtcNow; };
                var cl = new ToolStripMenuItem("Close"); cl.Click += delegate { foreach (var h in it.Wins) N.PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); };
                m.Items.Add(nw); m.Items.Add(cl);
            }
            else { var op = new ToolStripMenuItem("Open"); op.Click += delegate { ActivateItem(it); }; m.Items.Add(op); }
        }
        if (it.Special == "recycle")
        {
            var emp = new ToolStripMenuItem("Empty Recycle Bin");
            emp.Click += delegate { N.SHEmptyRecycleBin(IntPtr.Zero, null, 0); icons.Remove("shell:shell:::{645FF040-5081-101B-9F08-00AA002F954E}"); RefreshModel(true); };
            m.Items.Add(emp);
        }
        if (it.Special == "downloads" || it.Special == "recycle") { var op2 = new ToolStripMenuItem("Open"); op2.Click += delegate { ActivateItem(it); }; m.Items.Insert(1, op2); }
        bool isPinned = it.Pinned || it.Special != null;
        var keep = new ToolStripMenuItem(isPinned ? "Remove from Dock" : "Keep in Dock");
        keep.Click += delegate
        {
            if (isPinned) { string id = it.Pin ?? ""; AddCfg("dockHidden", id.ToLower()); RemoveCfg("dockExtras", id); }
            else if (it.Cmd != null && it.Key != null && it.Key.StartsWith("pwa:")) { AddCfg("dockExtras", MakePwaPin(it)); }
            else if (it.Pin != null) { AddCfg("dockExtras", it.Pin); RemoveCfg("dockHidden", it.Pin); }
            RefreshModel(true);
        };
        m.Items.Add(keep);
        var showAll = new ToolStripMenuItem("Show all hidden dock items again");
        showAll.Click += delegate { Cfg.SetStr("dockHidden", ""); RefreshModel(true); };
        m.Items.Add(showAll);
        var ro = new ToolStripMenuItem("Reset icon order");
        ro.Click += delegate { Cfg.SetStr("dockOrder", ""); RefreshModel(true); };
        m.Items.Add(ro);
        App.FillMenu(m);
        menuOpen = true; m.Closed += delegate { menuOpen = false; lastIn = DateTime.UtcNow; };
        m.Show(Cursor.Position);
    }
}

static class Program
{
    static void Log(Exception ex)
    {
        try { File.AppendAllText(Path.Combine(Cfg.Dir, "error.log"), DateTime.Now + " " + ex + "\r\n"); } catch { }
    }

    public static void Trace(string m)
    {
        try { string lf = Path.Combine(Cfg.Dir, "startup.log"); if (File.Exists(lf) && new FileInfo(lf).Length > 150000) File.Delete(lf); } catch { }
        try { File.AppendAllText(Path.Combine(Cfg.Dir, "startup.log"), DateTime.Now.ToString("HH:mm:ss.fff") + "  " + m + "\r\n"); } catch { }
    }
    // true when you chose Quit after the current Windows desktop session began (so the safety-net task must not restart it)
    static bool QuitThisSession()
    {
        try
        {
            string q = Cfg.Str("quitAt", null); if (q == null) return false;
            var qt = new DateTime(long.Parse(q), DateTimeKind.Utc); var es = DateTime.MaxValue;
            foreach (var p in Process.GetProcessesByName("explorer")) { var st = p.StartTime.ToUniversalTime(); if (st < es) es = st; }
            return es != DateTime.MaxValue && qt > es;
        }
        catch { return false; }
    }
    static bool ShellReady()
    {
        return N.FindWindow("Shell_TrayWnd", null) != IntPtr.Zero && N.FindWindow("Progman", null) != IntPtr.Zero;
    }

    [STAThread]
    static void Main(string[] args)
    {
        Trace("launched " + string.Join(" ", args));
        bool autoStart = Array.IndexOf(args, "--auto") >= 0;
        if (autoStart && QuitThisSession()) { Trace("you quit MacBar earlier in this sign-in; not starting"); return; }
        if (!autoStart && args.Length == 0) { try { Cfg.Remove("quitAt"); } catch { } }
        var mtx = new System.Threading.Mutex(false, "MacBar2_SingleInstance"); bool got = false;
        try { got = mtx.WaitOne(args.Length > 0 ? 10000 : 0); }
        catch (System.Threading.AbandonedMutexException) { got = true; }
        if (!got) { Trace("already running, exiting"); return; }
        try { N.SetProcessDPIAware(); } catch { }

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += delegate(object o, System.Threading.ThreadExceptionEventArgs e) { Log(e.Exception); Trace("error: " + e.Exception.Message); };
        AppDomain.CurrentDomain.UnhandledException += delegate(object o, UnhandledExceptionEventArgs e)
        {
            Log(e.ExceptionObject as Exception); Trace("fatal error, restarting");
            try { Process.Start(Application.ExecutablePath, "--restarted"); } catch { }   // come back automatically
        };

        // started at sign-in: begin the moment the desktop exists (checked every 0.1 s, up to 60 s)
        int waited = 0;
        while (waited < 60000 && !ShellReady()) { System.Threading.Thread.Sleep(100); waited += 100; }
        Trace("desktop ready after " + waited + " ms");
        if (Cfg.Bool("hideTaskbar", true)) { try { Taskbar.Apply(true); } catch (Exception ex) { Log(ex); } }   // old taskbar goes first
        if (!Cfg.Bool("noAutoStart", false)) { try { App.SetAutoStart(true); } catch { } }   // re-asserted on every launch

        for (int attempt = 0; attempt < 5; attempt++)
        {
            try { Trace("starting bar and dock"); Application.Run(new MenuBar()); break; }
            catch (Exception ex) { Log(ex); Trace("start failed: " + ex.Message); System.Threading.Thread.Sleep(2000); }
        }
        GC.KeepAlive(mtx);
    }
}
