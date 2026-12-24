// Funcoes de sistema usadas pela barra do topo, pela dock e pelo Alt+Tab.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

static class Sys
{
    [StructLayout(LayoutKind.Sequential)] struct APPBARDATA { public int cb; public IntPtr h; public uint msg; public uint edge; public Native.RECT rc; public IntPtr l; }
    [StructLayout(LayoutKind.Sequential)] struct MEM { public uint len, load; public ulong tp, ap, tf, af, tv, av, ex; }
    [DllImport("shell32.dll")] static extern IntPtr SHAppBarMessage(uint m, ref APPBARDATA d);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
    [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int k);
    [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] public static extern void SwitchToThisWindow(IntPtr h, bool alt);
    [DllImport("user32.dll")] public static extern bool LockWorkStation();
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool on);
    [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr h);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("powrprof.dll")] public static extern bool SetSuspendState(bool hib, bool force, bool wake);
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEM m);
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

    // ---- reservar espaco na tela (mesmo recurso que a barra do Windows usa) ----
    static readonly HashSet<IntPtr> bars = new HashSet<IntPtr>();
    public static void Reserve(IntPtr h, uint edge, int px)
    {
        var d = new APPBARDATA { h = h, edge = edge }; d.cb = Marshal.SizeOf(d);
        if (bars.Add(h)) SHAppBarMessage(0, ref d);
        int w = GetSystemMetrics(0), hh = GetSystemMetrics(1);
        d.rc = edge == 1 ? new Native.RECT { L = 0, T = 0, R = w, B = px } : new Native.RECT { L = 0, T = hh - px, R = w, B = hh };
        SHAppBarMessage(3, ref d);
    }
    public static void Release(IntPtr h)
    {
        if (!bars.Remove(h)) return;
        var d = new APPBARDATA { h = h }; d.cb = Marshal.SizeOf(d); SHAppBarMessage(1, ref d);
    }
    public static void ReleaseAll() { foreach (IntPtr h in new List<IntPtr>(bars)) Release(h); }
    public static void Forget() { bars.Clear(); }   // o Explorer reiniciou

    // ---- barra original do Windows ----
    public static void Taskbar(bool show)
    {
        IntPtr t = FindWindow("Shell_TrayWnd", null);
        if (t != IntPtr.Zero && Native.IsWindowVisible(t) != show) Native.ShowWindow(t, show ? 5 : 0);
    }

    // dock ligada: a barra do Windows fica recolhida; senao, fixa embaixo como sempre
    public static void AutoHide(bool on)
    {
        var d = new APPBARDATA { h = FindWindow("Shell_TrayWnd", null), l = new IntPtr(on ? 3 : 2) }; if (d.h == IntPtr.Zero) return; d.cb = Marshal.SizeOf(d); SHAppBarMessage(10, ref d);
    }

    public static bool IsShell(IntPtr h)
    {
        string c = Native.ClassOf(h);
        return c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Windows.UI.Core.CoreWindow" || Native.TitleOf(h).StartsWith("SQL OS ");
    }

    public static bool IsFull(IntPtr h)
    {
        Native.RECT r; if (h == IntPtr.Zero || IsShell(h) || Native.IsIconic(h) || !Native.GetWindowRect(h, out r)) return false;
        return r.L <= 0 && r.T <= 0 && r.R >= GetSystemMetrics(0) && r.B >= GetSystemMetrics(1) && (Native.GetWindowLong(h, -16) & 0x00C00000) != 0x00C00000;
    }

    // historico de uso das janelas (janelas sempre no topo baguncariam a ordem do Windows)
    static readonly List<IntPtr> mru = new List<IntPtr>();
    public static void Track(IntPtr h)
    {
        if (h == IntPtr.Zero || (mru.Count > 0 && mru[0] == h)) return;
        mru.Remove(h); mru.Insert(0, h); if (mru.Count > 200) mru.RemoveAt(200);
    }

    // janelas de programas, da mais recente para a mais antiga
    public static List<KeyValuePair<IntPtr, string>> AppWindows()
    {
        var found = new List<KeyValuePair<IntPtr, string>>();
        Native.EnumWindows(delegate(IntPtr h, IntPtr l)
        {
            if (!Native.IsWindowVisible(h)) return true;
            int ex = Native.GetWindowLong(h, -20); bool app = (ex & 0x40000) != 0;
            if (!app && ((ex & 0x80) != 0 || (ex & 0x08000000) != 0 || Native.GetWindow(h, 4) != IntPtr.Zero)) return true;
            int c; if (Native.DwmGetWindowAttribute(h, 14, out c, 4) == 0 && c != 0) return true;
            if (Native.TitleOf(h).Length == 0 || IsShell(h) || Native.ClassOf(h) == "Shell_SecondaryTrayWnd") return true;
            string e = Native.ExeOf(h); if (e.Length > 0) found.Add(new KeyValuePair<IntPtr, string>(h, e));
            return true;
        }, IntPtr.Zero);
        Track(Native.GetForegroundWindow());
        var pos = new Dictionary<IntPtr, int>(); for (int i = 0; i < found.Count; i++) { int j = mru.IndexOf(found[i].Key); pos[found[i].Key] = j < 0 ? 10000 + i : j; }
        found.Sort((x, y) => pos[x.Key].CompareTo(pos[y.Key])); return found;
    }

    static readonly Dictionary<string, string> names = new Dictionary<string, string>();
    public static string NameOf(IntPtr h)
    {
        string e = Native.ExeOf(h), n; if (e.Length == 0) return Native.TitleOf(h);
        if (System.IO.Path.GetFileName(e).ToLowerInvariant() == "applicationframehost.exe") return Native.TitleOf(h);
        if (e.EndsWith("\\sqlos.exe", StringComparison.OrdinalIgnoreCase)) return Native.TitleOf(h);
        if (e.EndsWith("\\explorer.exe", StringComparison.OrdinalIgnoreCase)) return "Explorador de Arquivos";
        if (names.TryGetValue(e, out n)) return n;
        n = System.IO.Path.GetFileNameWithoutExtension(e);
        try { string d = FileVersionInfo.GetVersionInfo(e).FileDescription; if (!string.IsNullOrWhiteSpace(d)) n = d.Trim(); } catch { }
        return names[e] = n;
    }

    static readonly Dictionary<string, ImageSource> icons = new Dictionary<string, ImageSource>();
    public static ImageSource Icon(string exe)
    {
        ImageSource s; if (!icons.TryGetValue(exe, out s)) icons[exe] = s = Dock.IconOf(exe); return s;
    }

    public static void Focus(IntPtr h)
    {
        if (Native.IsIconic(h)) Native.ShowWindow(h, 9);
        Key(0xE8);   // tecla vazia: da a este programa o direito de trocar a janela da frente
        Native.SetForegroundWindow(h);
        if (Native.GetForegroundWindow() == h) return;
        uint x, me = GetCurrentThreadId(), fg = Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out x);
        bool on = fg != 0 && fg != me && AttachThreadInput(me, fg, true);
        BringWindowToTop(h); Native.SetForegroundWindow(h);
        if (on) AttachThreadInput(me, fg, false);
        if (Native.GetForegroundWindow() != h) SwitchToThisWindow(h, true);
    }

    public static void Tool(Window w)   // janela auxiliar: fora do Alt+Tab e sem roubar o foco
    {
        IntPtr h = new WindowInteropHelper(w).Handle;
        Native.SetWindowLong(h, -20, Native.GetWindowLong(h, -20) | 0x80 | 0x08000000);
    }

    public static Dictionary<string, string> Over;   // valores so para a previa do menu, nunca gravados
    static Dictionary<string, string> opts;
    static void LoadOpts() { opts = new Dictionary<string, string>(); if (File.Exists(Cfg)) foreach (string l in File.ReadAllLines(Cfg)) { int i = l.IndexOf('='); if (i > 0) opts[l.Substring(0, i).Trim()] = l.Substring(i + 1).Trim(); } }
    public static Dictionary<string, string> Musica;   // visual emprestado pela musica que esta tocando, tambem nunca gravado
    public static string Val(string k, string def) { if (opts == null) LoadOpts(); string v; if (Over != null && Over.TryGetValue(k, out v)) return v; if (Musica != null && Musica.TryGetValue(k, out v)) return v; return opts.TryGetValue(k, out v) ? v : def; }
    public static double Num(string k, double def, double min, double max) { double v; return double.TryParse(Val(k, ""), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) ? Math.Max(min, Math.Min(max, v)) : def; }
    public static bool Opt(string k) { return Val(k, "1") != "0"; }
    public static bool WinBar { get { return Val("barra", "dock") == "windows"; } }
    public static void SetOpt(string k, bool v) { SetVal(k, v ? "1" : "0"); }
    public static void SetVal(string k, string v) { if (opts == null) LoadOpts(); opts[k] = v; if (!Dock.Combinando && (k == "icone" || k == "tema") && opts.ContainsKey("cor_papel")) opts["cor_papel"] = "nao"; fixedNow = null; var s = new StringBuilder(); foreach (var o in opts) s.AppendLine(o.Key + "=" + o.Value); File.WriteAllText(Cfg, s.ToString()); }

    // outro programa mexeu no arquivo: le de novo e diz o que mudou
    public static List<string> Reler()
    {
        var a = opts ?? new Dictionary<string, string>(); LoadOpts(); fixedNow = null; if (opts.Count == 0) { opts = a; return new List<string>(); } string v;
        var m = new List<string>(); foreach (var o in opts) if (!a.TryGetValue(o.Key, out v) || v != o.Value) m.Add(o.Key); foreach (var o in a) if (!opts.ContainsKey(o.Key)) m.Add(o.Key); return m;
    }
    public static void Tirar(string k) { if (opts != null && opts.Remove(k)) foreach (var o in opts) { SetVal(o.Key, o.Value); return; } }

    public static void Key(byte k) { Native.keybd_event(k, 0, 0, UIntPtr.Zero); Native.keybd_event(k, 0, 2, UIntPtr.Zero); }
    public static void Open(string f, string a) { try { Process.Start(new ProcessStartInfo(f, a) { UseShellExecute = true }); } catch { } }

    static long pi, pt;
    public static int Cpu()
    {
        long i, k, u; GetSystemTimes(out i, out k, out u); long t = k + u, di = i - pi, dt = t - pt; pi = i; pt = t;
        return dt <= 0 ? 0 : (int)Math.Max(0, Math.Min(100, 100 - di * 100 / dt));
    }
    public static int Ram() { var m = new MEM(); m.len = (uint)Marshal.SizeOf(m); GlobalMemoryStatusEx(ref m); return (int)m.load; }

    // ---- opcoes ----
    static string Cfg { get { return Casa.Arq("opcoes.txt"); } }
    static bool? fixedNow; public static bool DockFixedCached { get { if (fixedNow == null) fixedNow = DockFixed; return fixedNow.Value; } }
    public static bool DockFixed
    {
        get { return Opt("dock_fixa"); }
        set { SetOpt("dock_fixa", value); }
    }
}

// ---------- volume ----------
[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }
[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDeviceEnumerator { void EnumAudioEndpoints(int f, int m, out IntPtr c); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice d); }
[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDevice { [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
[ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioEndpointVolume
{
    void RegisterControlChangeNotify(IntPtr n); void UnregisterControlChangeNotify(IntPtr n); void GetChannelCount(out int c);
    void SetMasterVolumeLevel(float l, ref Guid g); void SetMasterVolumeLevelScalar(float l, ref Guid g);
    void GetMasterVolumeLevel(out float l); void GetMasterVolumeLevelScalar(out float l);
    void SetChannelVolumeLevel(uint c, float l, ref Guid g); void SetChannelVolumeLevelScalar(uint c, float l, ref Guid g);
    void GetChannelVolumeLevel(uint c, out float l); void GetChannelVolumeLevelScalar(uint c, out float l);
    void SetMute([MarshalAs(UnmanagedType.Bool)] bool m, ref Guid g); void GetMute([MarshalAs(UnmanagedType.Bool)] out bool m);
}

static class Volume
{
    static T With<T>(Func<IAudioEndpointVolume, T> f, T bad)
    {
        object e = null, o = null; IMMDevice d = null;
        try
        {
            e = new MMDeviceEnumerator(); if (((IMMDeviceEnumerator)e).GetDefaultAudioEndpoint(0, 1, out d) != 0) return bad;
            Guid g = typeof(IAudioEndpointVolume).GUID; if (d.Activate(ref g, 23, IntPtr.Zero, out o) != 0) return bad;
            return f((IAudioEndpointVolume)o);
        }
        catch { return bad; }
        finally { if (o != null) Marshal.ReleaseComObject(o); if (d != null) Marshal.ReleaseComObject(d); if (e != null) Marshal.ReleaseComObject(e); }
    }
    public static double Get() { return With(v => { float l; v.GetMasterVolumeLevelScalar(out l); return (double)l; }, 0.0); }
    public static bool Muted() { return With(v => { bool m; v.GetMute(out m); return m; }, false); }
    public static void Set(double x) { With(v => { Guid g = Guid.Empty; v.SetMasterVolumeLevelScalar((float)Math.Max(0, Math.Min(1, x)), ref g); v.SetMute(false, ref g); return 0; }, 0); }
    public static void Toggle() { bool m = !Muted(); With(v => { Guid g = Guid.Empty; v.SetMute(m, ref g); return 0; }, 0); }
}
