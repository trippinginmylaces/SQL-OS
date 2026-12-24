// SQL OS - dock estilo iOS/macOS. Sem servico e sem administrador.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

static class Native
{
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint c);
    [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int i, int v);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int hh, uint f);
    [DllImport("user32.dll")] public static extern void keybd_event(byte k, byte s, uint f, UIntPtr e);
    [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern uint PrivateExtractIcons(string f, int i, int cx, int cy, IntPtr[] h, uint[] id, uint n, uint fl);
    [DllImport("kernel32.dll")] public static extern IntPtr OpenProcess(uint a, bool b, uint pid);
    [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern bool QueryFullProcessImageName(IntPtr h, uint f, StringBuilder s, ref int n);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int s);

    public static string ClassOf(IntPtr h) { var s = new StringBuilder(256); GetClassName(h, s, 256); return s.ToString(); }
    public static string TitleOf(IntPtr h) { var s = new StringBuilder(256); GetWindowText(h, s, 256); return s.ToString(); }
    public static string ExeOf(IntPtr h)
    {
        uint pid; GetWindowThreadProcessId(h, out pid);
        IntPtr p = OpenProcess(0x1000, false, pid);
        if (p == IntPtr.Zero) return "";
        var s = new StringBuilder(1024); int n = 1024;
        bool ok = QueryFullProcessImageName(p, 0, s, ref n); CloseHandle(p);
        return ok ? s.ToString() : "";
    }
}

class Item
{
    public string Name, Launch, IconFile, Glyph, Line;
    public string[] Match = new string[0];
    public bool Pinned;
    public List<IntPtr> Wins = new List<IntPtr>();
    public FrameworkElement Tile; public Ellipse Dot;
    public ScaleTransform Sc = new ScaleTransform(1, 1); public TranslateTransform Tr = new TranslateTransform();
    public double Scale = 1;
}

partial class Dock : Window
{
    const double Bottom = 10; static double S = 54, Z = 1, Gap = 10, Pad = 12, Max = 1.55, Range = 150, H = 170; System.Windows.Forms.NotifyIcon tray;

    // tamanho, zoom e fundo escolhidos no menu
    void ReadLook()
    {
        S = Sys.Num("tamanho", 54, 30, 90); Z = S / 54; Gap = Math.Round(10 * Z); Pad = Math.Max(8, Math.Round(12 * Z)); Range = 150 * Z; Max = Sys.Num("zoom", 1.55, 1, 2); H = Math.Ceiling(Bottom + Pad * 2 + S * Max + 44);
        Height = H; bar.CornerRadius = new CornerRadius((S + Pad * 2) * .34); bar.Height = S + Pad * 2; sep.Height = 38 * Z;
        Glass();
    }
    public void Restyle()
    {
        ReadLook(); foreach (Item it in items) { FrameworkElement velho = it.Tile; root.Children.Remove(it.Tile); root.Children.Remove(it.Dot); if (!suave) it.Scale = 1; Visibility dot = it.Dot.Visibility; Build(it); it.Dot.Visibility = dot; if (suave) Guardar(velho, it); }
        Place(); if (!trying) Reserve(); Animate();
    }
    // troca entre a dock e a barra do Windows
    public void Swap()
    {
        bool w = Sys.WinBar; if (w) { hidden = true; hover = false; mouseX = -1; Visibility = Visibility.Hidden; } else { Visibility = Visibility.Visible; }
        Sys.Taskbar(w); Sys.AutoHide(!w); Reserve(); TopBar.Me.Fit();
    }
    readonly string dir = Casa.Dados;
    readonly Canvas root = new Canvas(); readonly TranslateTransform slide = new TranslateTransform();
    readonly Border bar = new Border(); readonly Rectangle sep = new Rectangle();
    readonly Border tip = new Border(); readonly TextBlock tipText = new TextBlock();
    readonly List<Item> items = new List<Item>();
    readonly DispatcherTimer timer = new DispatcherTimer();
    IntPtr me; bool animating, hidden, hover, menuOpen; double mouseX = -1; int beat; double sw, sh;

    delegate void ShowProc(IntPtr a, uint b, IntPtr h, int o, int c, uint t, uint m); ShowProc onShow; readonly DispatcherTimer soon = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(25) };
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint a, uint b, IntPtr m, ShowProc p, uint pid, uint tid, uint f);
    public static Dock Me; readonly HashSet<IntPtr> seen = new HashSet<IntPtr>(); bool primed;

    // reserva o espaco da dock: janela maximizada para acima dela
    public void Reserve()
    {
        double k = PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11;
        if (Sys.DockFixed && !Sys.WinBar) Sys.Reserve(me, 3, (int)((Bottom + S + Pad * 2 + 6) * k)); else Sys.Release(me);
    }

    // janela nova que nasce com o titulo embaixo da barra do topo: desce um pouco
    void Nudge(IntPtr h)
    {
        Native.RECT r; int st = Native.GetWindowLong(h, -16); if ((st & 0x00C40000) != 0x00C40000 || Sys.IsZoomed(h) || Native.IsIconic(h) || Sys.IsFull(h) || !Native.GetWindowRect(h, out r)) return;
        int top = (int)TopBar.Hgt; if (!Sys.Opt("barra_topo")) return; if (r.T >= 0 && r.T < top) Native.SetWindowPos(h, IntPtr.Zero, r.L, top, 0, 0, 0x15);
    }

    public Dock()
    {
        Me = this;
        Title = "SQL OS"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = null;
        ShowInTaskbar = false; Topmost = true; ResizeMode = ResizeMode.NoResize; ShowActivated = false;
        Content = root; root.RenderTransform = slide;
        ReadLook(); bar.BorderThickness = new Thickness(1);
        sep.Width = 1; sep.Fill = new SolidColorBrush(Color.FromArgb(80, 255, 255, 255));
        tipText.Foreground = Brushes.White; tipText.FontFamily = new FontFamily("Segoe UI"); tipText.FontSize = 13;
        tip.Child = tipText; tip.CornerRadius = new CornerRadius(8); tip.Padding = new Thickness(10, 4, 10, 5);
        tip.Background = new SolidColorBrush(Color.FromArgb(230, 24, 24, 24)); tip.IsHitTestVisible = false; tip.Visibility = Visibility.Hidden;
        root.Children.Add(bar); root.Children.Add(sep); root.Children.Add(tip); Panel.SetZIndex(tip, 99);
        LoadPins();
        MouseMove += delegate(object o, MouseEventArgs e) { hover = true; mouseX = e.GetPosition(root).X; Animate(); };
        MouseLeave += delegate { if (menuOpen) return; hover = false; mouseX = -1; tip.Visibility = Visibility.Hidden; Animate(); };
        PreviewMouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { Item it = At(e.GetPosition(root).X); if (it != null) Click(it); };
        PreviewMouseRightButtonUp += delegate(object o, MouseButtonEventArgs e) { Item it = At(e.GetPosition(root).X); if (it != null) Menu(it); };
        SourceInitialized += delegate
        {
            me = new WindowInteropHelper(this).Handle;
            Native.SetWindowLong(me, -20, Native.GetWindowLong(me, -20) | 0x80 | 0x08000000); // toolwindow + noactivate
            Place(); Refresh(); primed = true; Reserve();
            onShow = delegate(IntPtr a, uint b, IntPtr h, int o, int c, uint t, uint m) { if (o == 0 && c == 0 && h != IntPtr.Zero && (Native.GetWindowLong(h, -16) & 0x40000000) == 0 && Native.IsWindowVisible(h) && !seen.Contains(h)) soon.Start(); };
            SetWinEventHook(0x8002, 0x8002, IntPtr.Zero, onShow, 0, 0, 0); SetWinEventHook(0x8018, 0x8018, IntPtr.Zero, onShow, 0, 0, 0);
            soon.Tick += delegate { soon.Stop(); Refresh(); };
        };
        timer.Interval = TimeSpan.FromMilliseconds(200);
        timer.Tick += delegate { Tick(); }; timer.Start();
    }

    // ---------- apps ----------
    void LoadPins()
    {
        string f = System.IO.Path.Combine(dir, "apps.txt");
        if (!File.Exists(f)) return;
        foreach (string line in File.ReadAllLines(f, Encoding.UTF8))
        {
            if (line.Trim().Length == 0 || line.StartsWith("#")) continue;
            string[] p = line.Split('|'); if (p.Length < 3) continue;
            var it = new Item { Name = p[0].Trim(), Launch = Environment.ExpandEnvironmentVariables(p[1].Trim()), Pinned = true, Line = line };
            it.Match = p[2].ToLowerInvariant().Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).ToArray();
            if (p.Length > 3) it.Glyph = p[3].Trim();
            it.IconFile = Resolve(it.Launch);
            if (string.IsNullOrEmpty(it.Glyph) && !File.Exists(it.IconFile)) continue;
            Build(it); items.Add(it);
        }
    }

    static string Resolve(string path)
    {
        if (!path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) || !File.Exists(path)) return path;
        try
        {
            Type t = Type.GetTypeFromProgID("WScript.Shell"); object sh = Activator.CreateInstance(t);
            object l = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { path });
            return (string)l.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, l, null);
        }
        catch { return path; }
    }

    // app sob o mouse, contando o zoom atual
    Item At(double x)
    {
        return items.OrderBy(i => Math.Abs(i.Tr.X + S / 2 - x)).FirstOrDefault(i => Math.Abs(i.Tr.X + S / 2 - x) <= S * i.Scale / 2 + Gap / 2);
    }

    void Click(Item it)
    {
        if (it.Launch == "start") { if (Inicio.On && Inicio.Me != null) Inicio.Me.Alternar(); else MenuDoWindows(); return; }
        List<IntPtr> w = it.Wins.Where(Native.IsWindow).ToList();
        if (w.Count == 0) { Launch(it); return; }
        IntPtr fg = Native.GetForegroundWindow(); int i = w.IndexOf(fg);
        if (i >= 0 && w.Count == 1) { Native.ShowWindow(fg, 6); return; }
        // varias janelas: vai para a que esta ha mais tempo sem uso
        IntPtr t = i >= 0 ? w[w.Count - 1] : w[0];
        Sys.Focus(t);
    }

    // Ctrl+Esc: abre o menu original sem passar pela tecla Windows
    static void MenuDoWindows() { Native.keybd_event(0x11, 0, 0, UIntPtr.Zero); Sys.Key(0x1B); Native.keybd_event(0x11, 0, 2, UIntPtr.Zero); }

    // janela nova: cresce a partir do icone, como no iOS 
    bool Fx(IntPtr h, Item it, Action reveal)
    {
        Native.RECT r; if (!Sys.Opt("animar") || hidden || Native.IsIconic(h) || Sys.IsFull(h) || Sys.IsFull(Native.GetForegroundWindow()) || !Native.GetWindowRect(h, out r)) return false;
        double k = PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11; var to = new Rect(r.L / k + 7, r.T / k, Math.Max(0, (r.R - r.L) / k - 14), Math.Max(0, (r.B - r.T) / k - 7)); if (to.Width < 200 || to.Height < 120) return false;
        UIElement ic = it.Glyph == null ? new Image { Source = Picture(it) } : (UIElement)Ui.Glyph(it.Glyph == "win" ? 0xE80F : Convert.ToInt32(it.Glyph, 16), 34);
        OpenFx.Play(new Rect(Left + it.Tr.X, Top + it.Tr.Y, S, S), to, ic, reveal); return true;
    }

    void Launch(Item it)
    {
        try
        {
            if (it.Launch.StartsWith("shell:")) Process.Start("explorer.exe", it.Launch);
            else
            {
                var p = new ProcessStartInfo(it.Launch) { UseShellExecute = true };
                if (File.Exists(it.IconFile)) p.WorkingDirectory = System.IO.Path.GetDirectoryName(it.IconFile);
                Process.Start(p);
            }
        }
        catch (Exception) { }
    }

    void Menu(Item it)
    {
        var m = Dark(); MenuItem x;
        if (it.Launch != "start") { x = new MenuItem { Header = "Abrir " + it.Name }; x.Click += delegate { Launch(it); }; m.Items.Add(x); } else if (Inicio.On) { x = new MenuItem { Header = "Menu Iniciar do Windows" }; x.Click += delegate { MenuDoWindows(); }; m.Items.Add(x); }
        if (it.Wins.Count > 0) { x = new MenuItem { Header = "Fechar" }; x.Click += delegate { foreach (IntPtr h in it.Wins) Native.PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); }; m.Items.Add(x); }
        Pins(m, it); Fill(m);
        m.PlacementTarget = bar; m.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint; Pop(m);
    }

    // fixar, mover e tirar apps
    void Pins(ContextMenu m, Item it)
    {
        Action<string, Action> add = delegate(string t, Action a) { var i = new MenuItem { Header = t }; i.Click += delegate { a(); Reload(); }; m.Items.Add(i); };
        if (!it.Pinned) { if (it.Match[0].EndsWith(".exe") && System.IO.File.Exists(it.Launch)) add("Fixar na dock", delegate { Casa.Fixar(it.Name, it.Launch, it.Match[0]); }); return; }
        add("Mover para a esquerda", delegate { Casa.Mover(it.Line, -1); }); add("Mover para a direita", delegate { Casa.Mover(it.Line, 1); }); add("Tirar da dock", delegate { Casa.Tirar(it.Line); });
    }
    void Reload() { foreach (Item it in items) { root.Children.Remove(it.Tile); root.Children.Remove(it.Dot); } items.Clear(); LoadPins(); Refresh(); Place(); Animate(); }

    void Pop(ContextMenu m)
    {
        menuOpen = true; tip.Visibility = Visibility.Hidden; m.Closed += delegate { menuOpen = false; hover = false; mouseX = -1; Animate(); };
        // clique em outro programa fecha o menu
        var w = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) }; w.Tick += delegate
        {
            if (!m.IsOpen) return; if ((Sys.GetAsyncKeyState(1) & 0x8001) == 0 && (Sys.GetAsyncKeyState(2) & 0x8001) == 0) return;
            Native.POINT p; Native.GetCursorPos(out p); uint pid; Native.GetWindowThreadProcessId(WindowFromPoint(p), out pid); if (pid != Process.GetCurrentProcess().Id) m.IsOpen = false;
        };
        m.Opened += delegate { Sys.GetAsyncKeyState(1); Sys.GetAsyncKeyState(2); w.Start(); }; m.Closed += delegate { w.Stop(); };
        Dispatcher.BeginInvoke(new Action(delegate { m.IsOpen = true; }), DispatcherPriority.Background);   // depois que o clique termina
    }
    public void Options() { var m = Dark(); Fill(m); Pop(m); }

    static ResourceDictionary look;
    // Com a espera dos menus do Windows em zero, o submenu some no caminho ate ele. Vale so aqui dentro, o Windows fica como esta.
    static void Folga()
    {
        try
        {
            if (SystemParameters.MenuShowDelay >= 300) return; Type t = typeof(SystemParameters); const System.Reflection.BindingFlags B = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
            t.GetField("_menuShowDelay", B).SetValue(null, 340); ((System.Collections.BitArray)t.GetField("_cacheValid", B).GetValue(null))[(int)Enum.Parse(t.GetNestedType("CacheSlot", System.Reflection.BindingFlags.NonPublic), "MenuShowDelay")] = true;
        }
        catch { }
    }
    internal static int FolgaAgora() { Folga(); return SystemParameters.MenuShowDelay; }
    static ContextMenu Dark()
    {
        Folga();
        if (look == null) look = (ResourceDictionary)System.Windows.Markup.XamlReader.Parse(@"<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
<Style TargetType='ContextMenu'><Setter Property='HasDropShadow' Value='False'/><Setter Property='FontFamily' Value='Segoe UI'/><Setter Property='FontSize' Value='13.5'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ContextMenu'><Border Background='#FA1C1C1C' BorderBrush='#33FFFFFF' BorderThickness='1' CornerRadius='14' Padding='6'><StackPanel IsItemsHost='True'/></Border></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType='MenuItem'><Setter Property='Foreground' Value='WhiteSmoke'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='MenuItem'><Border x:Name='b' CornerRadius='8' Background='Transparent' Height='34' MinWidth='150'><Grid><Grid.ColumnDefinitions><ColumnDefinition Width='30'/><ColumnDefinition/><ColumnDefinition Width='30'/></Grid.ColumnDefinitions>
<TextBlock x:Name='c' Text='&#xE73E;' FontFamily='Segoe MDL2 Assets' FontSize='12' HorizontalAlignment='Center' VerticalAlignment='Center' Visibility='Hidden'/><ContentPresenter Grid.Column='1' ContentSource='Header' VerticalAlignment='Center'/><TextBlock x:Name='s' Grid.Column='2' Text='&#xE76C;' FontFamily='Segoe MDL2 Assets' FontSize='9' HorizontalAlignment='Center' VerticalAlignment='Center' Visibility='Hidden'/>
<Popup x:Name='PART_Popup' AllowsTransparency='True' Placement='Right' HorizontalOffset='4' VerticalOffset='-7' Focusable='False' IsOpen='{Binding IsSubmenuOpen, RelativeSource={RelativeSource TemplatedParent}}'><Border Background='#FA1C1C1C' BorderBrush='#33FFFFFF' BorderThickness='1' CornerRadius='14' Padding='6'><StackPanel IsItemsHost='True'/></Border></Popup></Grid></Border>
<ControlTemplate.Triggers><Trigger Property='IsHighlighted' Value='True'><Setter TargetName='b' Property='Background' Value='#2EFFFFFF'/></Trigger><Trigger Property='IsChecked' Value='True'><Setter TargetName='c' Property='Visibility' Value='Visible'/></Trigger><Trigger Property='HasItems' Value='True'><Setter TargetName='s' Property='Visibility' Value='Visible'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style x:Key='sec' TargetType='Separator'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Separator'><TextBlock Text='{TemplateBinding Tag}' Foreground='#80FFFFFF' FontSize='11' FontWeight='SemiBold' Margin='12,9,0,5'/></ControlTemplate></Setter.Value></Setter></Style>
</ResourceDictionary>");
        var m = new ContextMenu { Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint }; m.Resources.MergedDictionaries.Add(look); m.Style = (Style)look[typeof(ContextMenu)]; return m;
    }
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Native.POINT p);
    // icone perto do relogio do Windows: sempre da para voltar por ele
    public void TrayIcon()
    {
        var b = new System.Drawing.Bitmap(32, 32); using (var g = System.Drawing.Graphics.FromImage(b)) { g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; for (int i = 0; i < 3; i++) g.FillEllipse(System.Drawing.Brushes.WhiteSmoke, 1 + i * 11, 12, 8, 8); }
        tray = new System.Windows.Forms.NotifyIcon { Icon = System.Drawing.Icon.FromHandle(b.GetHicon()), Text = "Opções da dock (2 cliques: trocar a barra)", Visible = true };
        tray.MouseUp += delegate(object o, System.Windows.Forms.MouseEventArgs e) { if (e.Button == System.Windows.Forms.MouseButtons.Right) { Native.SetForegroundWindow(me); Options(); } };
        tray.DoubleClick += delegate { Sys.SetVal("barra", Sys.WinBar ? "dock" : "windows"); Swap(); };
    }
    public void Bye() { if (tray != null) tray.Dispose(); }

    // ---------- janelas abertas ----------
    static readonly HashSet<string> skip = new HashSet<string> { "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow" };

    void Refresh()
    {
        var found = new List<KeyValuePair<IntPtr, string>>();
        Native.EnumWindows(delegate(IntPtr h, IntPtr l)
        {
            if (h == me || !Native.IsWindowVisible(h)) return true;
            int ex = Native.GetWindowLong(h, -20); bool app = (ex & 0x40000) != 0;
            if (!app && ((ex & 0x80) != 0 || (ex & 0x08000000) != 0 || Native.GetWindow(h, 4) != IntPtr.Zero)) return true;
            int c; if (Native.DwmGetWindowAttribute(h, 14, out c, 4) == 0 && c != 0) return true;
            if (Native.TitleOf(h).Length == 0 || skip.Contains(Native.ClassOf(h))) return true;
            string e = Native.ExeOf(h); if (e.Length > 0) found.Add(new KeyValuePair<IntPtr, string>(h, e));
            return true;
        }, IntPtr.Zero);

        foreach (Item it in items) it.Wins.Clear(); var fresh = new List<KeyValuePair<IntPtr, Item>>();
        bool changed = false;
        foreach (var f in found)
        {
            string n = System.IO.Path.GetFileName(f.Value).ToLowerInvariant();
            bool uwp = n == "applicationframehost.exe"; string key = n == "sqlos.exe" ? "sqlos:" + Native.TitleOf(f.Key).ToLowerInvariant() : uwp ? "uwp:" + Native.TitleOf(f.Key).ToLowerInvariant() : n;
            Item it = items.FirstOrDefault(i => i.Match.Contains(key));
            if (it == null)
            {
                string nm = System.IO.Path.GetFileNameWithoutExtension(f.Value);
                if (uwp || n == "sqlos-ajustes.exe") nm = Native.TitleOf(f.Key);
                else try { string d = FileVersionInfo.GetVersionInfo(f.Value).FileDescription; if (!string.IsNullOrEmpty(d)) nm = d; } catch { }
                it = new Item { Name = nm, Launch = f.Value, IconFile = f.Value, Match = new[] { key }, Glyph = uwp ? "ECAA" : null };
                Build(it); items.Add(it); changed = true;
            }
            it.Wins.Add(f.Key);
            if (seen.Add(f.Key) && primed) { Nudge(f.Key); fresh.Add(new KeyValuePair<IntPtr, Item>(f.Key, it)); }
        }
        foreach (Item it in items.Where(i => !i.Pinned && i.Wins.Count == 0).ToList())
        { root.Children.Remove(it.Tile); root.Children.Remove(it.Dot); items.Remove(it); changed = true; }
        foreach (Item it in items) it.Dot.Visibility = it.Wins.Count > 0 ? Visibility.Visible : Visibility.Hidden;
        if (changed) { Place(); }
        foreach (var x in fresh) Fx(x.Key, x.Value, null);
    }

    // ---------- layout e animacao ----------
    double Slots(Func<Item, double> w)
    {
        double t = items.Sum(i => S * w(i)) + Gap * Math.Max(0, items.Count - 1);
        return t + (items.Any(i => !i.Pinned) ? Gap + 1 : 0);
    }

    void Place()
    {
        sw = SystemParameters.PrimaryScreenWidth; sh = SystemParameters.PrimaryScreenHeight;
        Width = Math.Min(sw, Slots(i => 1) + Pad * 2 + 260 * Math.Max(1, Z) * Math.Max(1, Max / 1.55)); Left = (sw - Width) / 2; Top = sh - H; Layout();
    }

    void Layout()
    {
        double total = Slots(i => i.Scale), x = (Width - total) / 2, y = H - Bottom - Pad - S;
        bar.Width = total + Pad * 2; Canvas.SetLeft(bar, x - Pad); Canvas.SetTop(bar, y - Pad); GlassAt(x - Pad, y - Pad);
        bool ext = false; sep.Visibility = Visibility.Hidden;
        foreach (Item it in items)
        {
            if (!it.Pinned && !ext) { ext = true; sep.Visibility = Visibility.Visible; Canvas.SetLeft(sep, x); Canvas.SetTop(sep, y + 8 * Z); x += Gap + 1; }
            double w = S * it.Scale; it.Sc.ScaleX = it.Sc.ScaleY = it.Scale;
            it.Tr.X = x + w / 2 - S / 2; it.Tr.Y = y;
            Canvas.SetLeft(it.Dot, x + w / 2 - 2); Canvas.SetTop(it.Dot, y + S + 4); x += w + Gap;
        }
    }

    void Animate() { if (animating) return; animating = true; CompositionTarget.Rendering += Frame; }

    void Frame(object o, EventArgs e)
    {
        bool busy = false; double x = (Width - Slots(i => 1)) / 2; Item near = null; double best = S * .62; bool ext = false;
        foreach (Item it in items)
        {
            if (!it.Pinned && !ext) { ext = true; x += Gap + 1; }
            double d = Math.Abs(mouseX - (x + S / 2)); x += S + Gap;
            double t = hover && !hidden && d < Range ? 1 + (Max - 1) * (Math.Cos(d / Range * Math.PI) + 1) / 2 : 1;
            if (Math.Abs(t - it.Scale) > .003) { it.Scale += (t - it.Scale) * .28; busy = true; } else it.Scale = t;
            if (hover && !hidden && d < best) { best = d; near = it; }
        }
        double ty = hidden ? S + Pad * 2 + Bottom + 6 : 0;
        if (Math.Abs(ty - slide.Y) > .4) { slide.Y += (ty - slide.Y) * .22; busy = true; } else slide.Y = ty;
        Layout();
        if (near != null && !menuOpen)
        {
            tipText.Text = near.Name; tip.Visibility = Visibility.Visible; tip.Measure(new Size(400, 60));
            Canvas.SetLeft(tip, near.Tr.X + S / 2 - tip.DesiredSize.Width / 2);
            Canvas.SetTop(tip, H - Bottom - Pad - S * near.Scale - tip.DesiredSize.Height - 9);
        }
        else tip.Visibility = Visibility.Hidden;
        if (!busy) { CompositionTarget.Rendering -= Frame; animating = false; }
    }

    // ---------- esconder sozinha ----------
    void Tick()
    {
        if (sw != SystemParameters.PrimaryScreenWidth || sh != SystemParameters.PrimaryScreenHeight) { Place(); Reserve(); }
        if (++beat % 5 == 0) Refresh();
        PresentationSource src = PresentationSource.FromVisual(this); if (src == null) return;
        double k = src.CompositionTarget.TransformToDevice.M11;
        IntPtr fg = Native.GetForegroundWindow(); Sys.Track(fg); Native.RECT r; Native.POINT p; Native.GetCursorPos(out p);
        if (Sys.WinBar) { hidden = true; if (Visibility != Visibility.Hidden) Visibility = Visibility.Hidden; return; }
        double bl = (Left + Width / 2 - bar.Width / 2) * k, br = bl + bar.Width * k, bt = (sh - Bottom - S - Pad * 2) * k;
        bool cover = false, full = false;
        if (fg != IntPtr.Zero && fg != me && !Inicio.Aberto && !skip.Contains(Native.ClassOf(fg)) && !Native.IsIconic(fg) && Native.GetWindowRect(fg, out r))
        {
            cover = r.B > bt + 4 && r.R > bl && r.L < br;
            full = r.L <= 0 && r.T <= 0 && r.R >= sw * k && r.B >= sh * k && (Native.GetWindowLong(fg, -16) & 0x00C00000) != 0x00C00000;
        }
        bool inX = p.X >= bl && p.X <= br;
        bool want = inX && (p.Y >= sh * k - 2 || (!hidden && p.Y >= bt - 6));
        bool hide = !menuOpen && (full || TopBar.TrayOpen || (cover && !want && !Sys.DockFixedCached));
        if (hide != hidden)
        {
            hidden = hide; if (hidden) { hover = false; mouseX = -1; }
            else Native.SetWindowPos(me, new IntPtr(-1), 0, 0, 0, 0, 0x13);
            Animate();
        }
    }

}

static class Program
{
    static Island isle;
    public static void IslandOnOff()
    {
        bool on = Sys.Opt("ilha"); TopBar.Me.ClockOn(!on);
        if (on && isle == null) { isle = new Island { Owner = TopBar.Me }; isle.Show(); } else if (!on && isle != null) { isle.Quit(); isle.Close(); isle = null; Island.Me = null; TopBar.Me.Paint(); Banners.Restore(); }
    }

    [STAThread]
    static void Main(string[] a)
    {
        if (a.Length > 1 && a[0] == "/mesa-admin") { try { Environment.ExitCode = Mesa.Admin(a[1] == "1"); } catch { Environment.ExitCode = 1; } return; }
        bool first, x; var quit = new EventWaitHandle(false, EventResetMode.AutoReset, "SQLOS_sair", out x);
        if (a.Length > 0 && a[0] == "/sair") { quit.Set(); return; }
        using (var mx = new Mutex(true, "SQLOS_unica", out first))
        {
            if (!first) return; Casa.Preparar();
            if (a.Length > 0 && a[0] == "/restaurar") { Sys.Taskbar(true); Sys.AutoHide(false); Banners.Restore(); Papel.Limpar(); try { Mesa.Restaurar(); } catch { } return; }   // usado pelo desinstalador
            quit.Reset(); AltTab alt = null;
            AppDomain.CurrentDomain.UnhandledException += delegate(object o, UnhandledExceptionEventArgs e)
            {
                Sys.Taskbar(true); Sys.AutoHide(false); Banners.Restore();   // se algo der errado, a barra do Windows volta
                try { File.WriteAllText(Casa.Arq("erro.txt"), DateTime.Now + "\r\n" + e.ExceptionObject); } catch { }
            };
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.Startup += delegate { new Dock().Show(); new TopBar().Show(); alt = new AltTab(); IslandOnOff(); Snap.Start(); Inicio.Preparar(); Dock.Me.TrayIcon(); Dock.Me.Swap(); Dock.Me.Vigiar(); };
            app.Exit += delegate { Dock.Me.Bye(); Motor.Parar(); Agora.Off(); Sys.AutoHide(false); if (alt != null) alt.Stop(); Sys.ReleaseAll(); Sys.Taskbar(true); Banners.Restore(); };
            ThreadPool.RegisterWaitForSingleObject(quit, delegate { app.Dispatcher.BeginInvoke(new Action(app.Shutdown)); }, null, -1, true);
            app.Run();
        }
    }
}