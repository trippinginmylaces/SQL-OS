// Barra do topo: menu iniciar, app em uso, data e hora, acesso rapido.
using System;
using System.Globalization;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

static class Ui
{
    public static readonly FontFamily Font = new FontFamily("Segoe UI"), Glyphs = new FontFamily("Segoe MDL2 Assets");
    public static Brush A(byte a) { return new SolidColorBrush(Color.FromArgb(a, 255, 255, 255)); }
    public static TextBlock Text(string t, double s, byte a = 240) { return new TextBlock { Text = t, FontFamily = Font, FontSize = s, Foreground = A(a), VerticalAlignment = VerticalAlignment.Center }; }
    public static TextBlock Glyph(int c, double s) { return new TextBlock { Text = ((char)c).ToString(), FontFamily = Glyphs, FontSize = s, Foreground = A(240), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center }; }
    public static Border Button(UIElement child, Action click, string tip = null, double r = 7)
    {
        var b = new Border { Child = child, CornerRadius = new CornerRadius(r), Padding = new Thickness(9, 0, 9, 0), Background = Brushes.Transparent, Cursor = Cursors.Hand };
        b.MouseEnter += delegate { b.Background = A(38); }; b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
        b.MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; click(); };
        if (tip != null) b.ToolTip = tip;
        return b;
    }
}

// painel que abre embaixo da barra e fecha ao clicar fora
class Panel2 : Window
{
    readonly DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) }; bool armed; public DateTime ClosedAt; static Panel2 current;
    public Panel2(UIElement body, double w)
    {
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = null; ShowInTaskbar = false; ShowActivated = false; Topmost = true; ResizeMode = ResizeMode.NoResize;
        Width = w; SizeToContent = SizeToContent.Height;
        Content = new Border
        {
            CornerRadius = new CornerRadius(18), Padding = new Thickness(16), BorderThickness = new Thickness(1), BorderBrush = Ui.A(50), Child = body,
            Background = new LinearGradientBrush(Color.FromArgb(244, 40, 40, 40), Color.FromArgb(248, 20, 20, 20), 90)
        };
        SourceInitialized += delegate { Sys.Tool(this); };
        t.Tick += delegate
        {
            bool down = (Sys.GetAsyncKeyState(1) & 0x8001) != 0 | (Sys.GetAsyncKeyState(2) & 0x8001) != 0;
            if (!down) { armed = true; if ((Sys.GetAsyncKeyState(0x1B) & 0x8000) != 0) Shut(); return; }
            if (armed && !IsMouseOver && !IsMouseCaptureWithin) Shut();
        };
    }
    void Shut() { t.Stop(); ClosedAt = DateTime.Now; Hide(); }
    public void Flip(double left, double top)
    {
        if (IsVisible) { Shut(); return; }
        if ((DateTime.Now - ClosedAt).TotalMilliseconds < 250) return;
        if (current != null) current.Close2(); current = this; armed = false; Left = left; Top = top; Show(); t.Start();
    }
    public void Close2() { if (IsVisible) Shut(); }
}

class TopBar : Window
{
    public const double Hgt = 32;
    readonly CultureInfo pt = new CultureInfo("pt-BR");
    readonly TextBlock app = Ui.Text("", 13), clock = Ui.Text("", 13.5), vol = Ui.Glyph(0xE995, 14), net = Ui.Glyph(0xE839, 14);
    readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
    Border arrow; Panel2 control, cal, power; Slider slider; TextBlock volText; StackPanel calBody; DateTime month; bool setting; int beat; IntPtr me; uint created; DateTime trayUntil; bool tray; IntPtr before; double sw;

    readonly Grid face = new Grid(); readonly System.Windows.Shapes.Rectangle shine; long rx = -1, tx; DateTime netAt;
    readonly TextBlock cpu = Ui.Text("", 12), ram = Ui.Text("", 12), down = Ui.Text("", 12), up = Ui.Text("", 12), disk = Ui.Text("", 12);
    static readonly Brush red = new SolidColorBrush(Color.FromRgb(255, 107, 107));

    public void Paint() { Vidro.Blur(this, Vidro.Modo != "preta"); face.Background = Vidro.BarFill(); }

    static UIElement Stat(string name, Color c, TextBlock v)
    {
        var s = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 11, 0) }; var n = Ui.Text(name, 11.5); n.FontWeight = FontWeights.SemiBold; n.Foreground = new SolidColorBrush(Color.FromArgb(150, 255, 255, 255)); n.Margin = new Thickness(0, 0, 4, 0); s.Children.Add(n); s.Children.Add(v); return s;
    }
    static string Speed(double b) { return b >= 1048576 ? (b / 1048576).ToString("0.0") + " MB/s" : Math.Round(b / 1024) + " KB/s"; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessage(string s);

    public TopBar()
    {
        Me = this;
        Title = "SQL OS Topo"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = null; ShowInTaskbar = false; ShowActivated = false; Topmost = true; ResizeMode = ResizeMode.NoResize;
        Height = Hgt; Left = 0; Top = 0;
        var g = face; g.ClipToBounds = true; shine = Vidro.Shine(g, 220); g.Children.Add(new Border { BorderBrush = Ui.A(46), BorderThickness = new Thickness(0, 0, 0, 1), IsHitTestVisible = false });

        var win = new UniformGrid { Rows = 2, Columns = 2, Width = 14, Height = 14 };
        for (int i = 0; i < 4; i++) win.Children.Add(new Border { Background = Brushes.WhiteSmoke, Margin = new Thickness(.8), CornerRadius = new CornerRadius(1) });
        var left = Row(HorizontalAlignment.Left);
        left.Children.Add(Ui.Button(win, delegate { Sys.Key(0x5B); }, "Menu Iniciar"));
        left.Children.Add(Ui.Button(Ui.Glyph(0xE7C4, 14), delegate { if (AltTab.Me != null) AltTab.Me.Toggle(); }, "Janelas abertas"));
        app.FontWeight = FontWeights.SemiBold; app.Margin = new Thickness(8, 0, 0, 0); app.MaxWidth = 420; app.TextTrimming = TextTrimming.CharacterEllipsis; left.Children.Add(app);

        var right = Row(HorizontalAlignment.Right);
        var st = new StackPanel { Orientation = Orientation.Horizontal }; down.MinWidth = up.MinWidth = 52;
        st.Children.Add(Stat("↓", Color.FromRgb(255, 196, 91), down)); st.Children.Add(Stat("↑", Color.FromRgb(255, 140, 190), up)); st.Children.Add(Stat("CPU", Color.FromRgb(91, 228, 155), cpu)); st.Children.Add(Stat("RAM", Color.FromRgb(106, 184, 255), ram)); st.Children.Add(Stat("C:", Color.FromRgb(199, 155, 255), disk));
        right.Children.Add(Ui.Button(st, delegate { Sys.Open("taskmgr.exe", ""); }, "Gerenciador de Tarefas"));
        right.Children.Add(Ui.Button(Ui.Glyph(0xE892, 12), delegate { Sys.Key(0xB1); }, "Música anterior"));
        right.Children.Add(Ui.Button(Ui.Glyph(0xE768, 12), delegate { Sys.Key(0xB3); }, "Tocar / pausar"));
        right.Children.Add(Ui.Button(Ui.Glyph(0xE893, 12), delegate { Sys.Key(0xB0); }, "Próxima música"));
        arrow = Ui.Button(Ui.Glyph(0xE70D, 11), Tray, "Ícones ocultos do Windows"); right.Children.Add(arrow);
        right.Children.Add(Ui.Button(net, delegate { Sys.Open("ms-availablenetworks:", ""); }, "Internet"));
        var v = Ui.Button(vol, delegate { OpenControl(); }, "Volume e atalhos (role para ajustar)");
        v.MouseWheel += delegate(object o, MouseWheelEventArgs e) { Volume.Set(Volume.Get() + (e.Delta > 0 ? .02 : -.02)); ShowVol(); };
        right.Children.Add(v);
        right.Children.Add(Ui.Button(Ui.Glyph(0xE91C, 14), delegate { Sys.Open("ms-actioncenter:", ""); }, "Notificações"));
        right.Children.Add(Ui.Button(Ui.Glyph(0xE713, 13), delegate { Motor.Ajustes(); }, "Ajustes do SQL OS"));
        right.Children.Add(Ui.Button(Ui.Glyph(0xE7E8, 13), delegate { power.Flip(Width - 238, Hgt + 6); }, "Energia"));

        clock.FontWeight = FontWeights.SemiBold;
        var mid = Row(HorizontalAlignment.Center); mid.Children.Add(Ui.Button(clock, ShowCalendar, "Calendário"));
        g.Children.Add(left); g.Children.Add(mid); g.Children.Add(right); Content = g;

        MakeControl(); MakePower(); calBody = new StackPanel(); cal = new Panel2(calBody, 300);
        created = RegisterWindowMessage("TaskbarCreated");
        SourceInitialized += delegate
        {
            me = new WindowInteropHelper(this).Handle; Sys.Tool(this); HwndSource.FromHwnd(me).AddHook(Hook); Fit(); Paint(); Tick();
        };
        timer.Tick += delegate { Tick(); }; timer.Start();
    }

    static StackPanel Row(HorizontalAlignment a) { return new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = a, Margin = new Thickness(8, 3, 8, 3) }; }

    IntPtr Hook(IntPtr h, int m, IntPtr w, IntPtr l, ref bool done)
    {
        if ((uint)m == created) { Sys.Forget(); Dispatcher.BeginInvoke(new Action(delegate { Fit(); Dock.Me.Reserve(); Sys.AutoHide(!Sys.WinBar); }), DispatcherPriority.Background); }
        return IntPtr.Zero;
    }

    public static TopBar Me; public static bool TrayOpen { get { return Me != null && Me.tray; } }
    public void ShowCalendar() { month = DateTime.Today; Month(); cal.Flip((Width - 300) / 2, Hgt + 6); }
    public void ClockOn(bool on) { clock.Visibility = on ? Visibility.Visible : Visibility.Hidden; }

    public void Fit()
    {
        sw = SystemParameters.PrimaryScreenWidth; Width = sw;
        double k = PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11; if (Sys.Opt("barra_topo")) Sys.Reserve(me, 1, (int)(Hgt * k)); else Sys.Release(me);
        arrow.Visibility = Sys.WinBar ? Visibility.Collapsed : Visibility.Visible;
    }

    // ---------- atualizacao ----------
    void Tick()
    {
        DateTime n = DateTime.Now;
        string d = n.ToString("ddd", pt).TrimEnd('.'); clock.Text = char.ToUpper(d[0]) + d.Substring(1) + ", " + n.ToString("d 'de' MMM", pt).TrimEnd('.') + "   " + n.ToString("HH:mm");
        if (sw != SystemParameters.PrimaryScreenWidth) Fit();
        IntPtr f = Native.GetForegroundWindow();
        bool full = Sys.IsFull(f);
        if (tray)
        {
            Native.POINT p; Native.GetCursorPos(out p); string c = Native.ClassOf(f);
            if (p.Y > Sys.GetSystemMetrics(1) - 60 || c == "NotifyIconOverflowWindow" || c == "#32768") trayUntil = n.AddSeconds(1.5);
            if (n > trayUntil) { tray = false; if (c == "Shell_TrayWnd" && Native.IsWindow(before)) Sys.Focus(before); }
        }
        if (!tray) Sys.Taskbar(Sys.WinBar);
        Visibility want = full || tray || !Sys.Opt("barra_topo") ? Visibility.Hidden : Visibility.Visible;
        if (Visibility != want) { Visibility = want; if (want == Visibility.Visible) Native.SetWindowPos(me, new IntPtr(-1), 0, 0, 0, 0, 0x13); else { control.Close2(); cal.Close2(); power.Close2(); } }
        if (full) return;
        if (beat % 22 == 10 && want == Visibility.Visible) Vidro.Pass(shine, sw, 2.4);
        app.Text = f == IntPtr.Zero || Sys.IsShell(f) ? "Área de Trabalho" : Sys.NameOf(f);
        if (beat++ % 5 != 0) return;
        int c1 = Sys.Cpu(), r1 = Sys.Ram(); cpu.Text = c1 + "%"; ram.Text = r1 + "%"; cpu.Foreground = c1 > 85 ? red : Ui.A(235); ram.Foreground = r1 > 88 ? red : Ui.A(235); ShowVol();
        try { disk.Text = Math.Round(new System.IO.DriveInfo("C").AvailableFreeSpace / 1073741824.0) + " GB"; } catch { }
        bool wifi = false, on = false; long a = 0, b = 0;
        foreach (NetworkInterface i in NetworkInterface.GetAllNetworkInterfaces())
            if (i.OperationalStatus == OperationalStatus.Up && i.GetIPProperties().GatewayAddresses.Count > 0) { on = true; try { var q = i.GetIPStatistics(); a += q.BytesReceived; b += q.BytesSent; } catch { } if (i.NetworkInterfaceType == NetworkInterfaceType.Wireless80211) wifi = true; }
        double dt = (n - netAt).TotalSeconds; if (rx >= 0 && dt > 0) { down.Text = Speed(Math.Max(0, a - rx) / dt); up.Text = Speed(Math.Max(0, b - tx) / dt); } rx = a; tx = b; netAt = n;
        net.Text = ((char)(!on ? 0xEB55 : wifi ? 0xE701 : 0xE839)).ToString();
    }

    void ShowVol()
    {
        double x = Volume.Get(); bool m = Volume.Muted();
        vol.Text = ((char)(m ? 0xE74F : x < .01 ? 0xE992 : x < .34 ? 0xE993 : x < .67 ? 0xE994 : 0xE995)).ToString();
        if (control != null && control.IsVisible && !slider.IsMouseCaptureWithin) { setting = true; slider.Value = x * 100; setting = false; }
        if (volText != null) volText.Text = m ? "Mudo" : Math.Round(x * 100) + "%";
    }

    // mostra a barra original por um instante, para chegar nos icones perto do relogio
    void Tray()
    {
        before = Native.GetForegroundWindow(); tray = true; trayUntil = DateTime.Now.AddSeconds(5); Visibility = Visibility.Hidden; Sys.Taskbar(true);
        Native.SetForegroundWindow(Sys.FindWindow("Shell_TrayWnd", null));
    }

    // ---------- paineis ----------
    void OpenControl() { ShowVol(); setting = true; slider.Value = Volume.Get() * 100; setting = false; control.Flip(Width - 338, Hgt + 6); }

    void MakeControl()
    {
        var s = new StackPanel();
        var h = new DockPanel { Margin = new Thickness(2, 0, 2, 6) }; volText = Ui.Text("", 13, 180); DockPanel.SetDock(volText, System.Windows.Controls.Dock.Right);
        h.Children.Add(volText); h.Children.Add(Ui.Text("Volume", 14)); s.Children.Add(h);
        slider = new Slider { Minimum = 0, Maximum = 100, IsMoveToPointEnabled = true, Margin = new Thickness(0, 0, 0, 14), Focusable = false };
        slider.ValueChanged += delegate { if (!setting) { Volume.Set(slider.Value / 100); ShowVol(); } }; s.Children.Add(slider);
        var g = new UniformGrid { Columns = 3 };
        Tile(g, 0xE74F, "Mudo", delegate { Volume.Toggle(); ShowVol(); }, false);
        Tile(g, 0xE701, "Internet", delegate { Sys.Open("ms-settings:network", ""); }, true);
        Tile(g, 0xE702, "Bluetooth", delegate { Sys.Open("ms-settings:bluetooth", ""); }, true);
        Tile(g, 0xE7F5, "Saída de som", delegate { Sys.Open("ms-settings:sound", ""); }, true);
        Tile(g, 0xE7F4, "Tela", delegate { Sys.Open("ms-settings:display", ""); }, true);
        Tile(g, 0xE722, "Print", delegate { Sys.Open("ms-screenclip:", ""); }, true);
        Tile(g, 0xE896, "Downloads", delegate { Sys.Open("explorer.exe", "shell:Downloads"); }, true);
        Tile(g, 0xE9D9, "Tarefas", delegate { Sys.Open("taskmgr.exe", ""); }, true);
        Tile(g, 0xE713, "Ajustes", delegate { Sys.Open("ms-settings:", ""); }, true);
        s.Children.Add(g); control = new Panel2(s, 330);
    }

    void Tile(UniformGrid g, int glyph, string name, Action a, bool close)
    {
        var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; s.Children.Add(Ui.Glyph(glyph, 19));
        var t = Ui.Text(name, 11.5, 210); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 7, 0, 0); s.Children.Add(t);
        var b = new Border { Child = s, Height = 68, Margin = new Thickness(4), CornerRadius = new CornerRadius(14), Background = Ui.A(22), Cursor = Cursors.Hand };
        b.MouseEnter += delegate { b.Background = Ui.A(52); }; b.MouseLeave += delegate { b.Background = Ui.A(22); };
        b.MouseLeftButtonUp += delegate { if (close) control.Close2(); a(); }; g.Children.Add(b);
    }

    void MakePower()
    {
        var s = new StackPanel();
        Pw(s, 0xE72E, "Bloquear", false, delegate { Sys.LockWorkStation(); });
        Pw(s, 0xE708, "Suspender", false, delegate { Sys.SetSuspendState(false, false, false); });
        Pw(s, 0xE777, "Reiniciar", true, delegate { Sys.Open("shutdown.exe", "/r /t 0"); });
        Pw(s, 0xE7E8, "Desligar", true, delegate { Sys.Open("shutdown.exe", "/s /t 0"); });
        power = new Panel2(s, 230);
    }

    void Pw(StackPanel s, int glyph, string name, bool ask, Action a)
    {
        var r = new StackPanel { Orientation = Orientation.Horizontal, Height = 38 }; r.Children.Add(Ui.Glyph(glyph, 15));
        var t = Ui.Text(name, 14); t.Margin = new Thickness(12, 0, 0, 0); r.Children.Add(t); bool sure = false;
        Border b = null; b = Ui.Button(r, delegate { if (ask && !sure) { sure = true; t.Text = "Clique de novo"; return; } power.Close2(); a(); }, null, 10);
        b.MouseLeave += delegate { sure = false; t.Text = name; }; s.Children.Add(b);
    }

    void Month()
    {
        calBody.Children.Clear();
        var h = new DockPanel { Margin = new Thickness(0, 0, 0, 10), Height = 28 };
        var nx = Ui.Button(Ui.Glyph(0xE76C, 12), delegate { month = month.AddMonths(1); Month(); }); var pv = Ui.Button(Ui.Glyph(0xE76B, 12), delegate { month = month.AddMonths(-1); Month(); });
        DockPanel.SetDock(nx, System.Windows.Controls.Dock.Right); DockPanel.SetDock(pv, System.Windows.Controls.Dock.Right); h.Children.Add(nx); h.Children.Add(pv);
        string m = month.ToString("MMMM 'de' yyyy", pt); var tt = Ui.Text(char.ToUpper(m[0]) + m.Substring(1), 15); tt.FontWeight = FontWeights.SemiBold; h.Children.Add(tt); calBody.Children.Add(h);
        var g = new UniformGrid { Columns = 7 };
        foreach (string x in new[] { "D", "S", "T", "Q", "Q", "S", "S" }) { var t = Ui.Text(x, 12, 130); t.HorizontalAlignment = HorizontalAlignment.Center; g.Children.Add(new Border { Height = 26, Child = t }); }
        var first = new DateTime(month.Year, month.Month, 1); DateTime d = first.AddDays(-(int)first.DayOfWeek);
        for (int i = 0; i < 42; i++, d = d.AddDays(1))
        {
            bool now = d == DateTime.Today; var t = Ui.Text(d.Day.ToString(), 13, (byte)(d.Month == month.Month ? 235 : 75)); t.HorizontalAlignment = HorizontalAlignment.Center;
            if (now) { t.Foreground = Brushes.Black; t.FontWeight = FontWeights.Bold; }
            g.Children.Add(new Border { Width = 32, Height = 32, CornerRadius = new CornerRadius(16), Background = now ? Brushes.WhiteSmoke : null, Child = t });
        }
        calBody.Children.Add(g);
    }
}
