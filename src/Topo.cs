// Barra do topo: menu iniciar, app em uso, data e hora, acesso rapido.
using System;
using System.Collections.Generic;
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

class TopBar : Window
{
    public const double Hgt = 32; public const string Infos = "Minimalista|mini;Completa|tudo;Escondida|nao";
    readonly CultureInfo pt = new CultureInfo("pt-BR");
    readonly TextBlock app = Ui.Text("", 13), clock = Ui.Text("", 13.5), vol = Ui.Glyph(0xE995, 14), net = Ui.Glyph(0xE839, 14);
    readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
    Border arrow, info, completo, energia, engrenagem; readonly List<UIElement> musica = new List<UIElement>(); Panel2 cal, power; Central central; Desempenho uso; Segundo segundo; readonly Anel aCpu = new Anel(14) { Claro = true }, aRam = new Anel(14) { Claro = true }; readonly Pilha pilha = new Pilha(); readonly TextBlock pct = Ui.Text("", 12); readonly StackPanel bat = new StackPanel { Orientation = Orientation.Horizontal, Visibility = Visibility.Collapsed }; readonly Border ponto = new Border { Width = 6, Height = 6, CornerRadius = new CornerRadius(3), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 5, -2, 0), Visibility = Visibility.Collapsed }; bool batLida, batLigada; int batPct; public static bool Cabo, Online; StackPanel calBody; DateTime month; int beat; IntPtr me; uint created; DateTime trayUntil; bool tray; IntPtr before; double sw;

    readonly Grid face = new Grid(); readonly System.Windows.Shapes.Rectangle shine; long rx = -1, tx; DateTime netAt;
    readonly TextBlock cpu = Ui.Text("", 12), ram = Ui.Text("", 12), down = Ui.Text("", 12), up = Ui.Text("", 12), disk = Ui.Text("", 12);
    static readonly Brush red = new SolidColorBrush(Color.FromRgb(255, 107, 107));

    public Brush Fundo { get { return face.Background; } set { face.Background = value; } }
    public void Paint() { if (Dock.Mexendo) return; Vidro.Blur(this, Vidro.Modo != "preta"); face.Background = Vidro.BarFill(); ponto.Background = new SolidColorBrush(Dock.Mix(Tema.Cor, Colors.White, .62)); aCpu.InvalidateVisual(); aRam.InvalidateVisual(); Panel2.TemaMudou(); }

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
        completo = Ui.Button(st, AbreUso, "Desempenho"); right.Children.Add(completo);
        var mini = new StackPanel { Orientation = Orientation.Horizontal }; mini.Children.Add(Mini("CPU", aCpu)); mini.Children.Add(Mini("RAM", aRam)); info = Ui.Button(mini, AbreUso, null); right.Children.Add(info);
        musica.Add(Ui.Button(Ui.Glyph(0xE892, 12), delegate { Sys.Key(0xB1); }, "Música anterior"));
        musica.Add(Ui.Button(Ui.Glyph(0xE768, 12), delegate { Sys.Key(0xB3); }, "Tocar / pausar"));
        musica.Add(Ui.Button(Ui.Glyph(0xE893, 12), delegate { Sys.Key(0xB0); }, "Próxima música")); foreach (UIElement x in musica) right.Children.Add(x);
        arrow = Ui.Button(Ui.Glyph(0xE70D, 11), delegate { if (Bandeja.Tem) segundo.Abrir(arrow.TranslatePoint(new Point(arrow.ActualWidth / 2, 0), this).X, Hgt + 6, Width); else Tray(); }, "Apps em segundo plano"); arrow.MouseRightButtonUp += delegate { Tray(); }; right.Children.Add(arrow);
        pct.Margin = new Thickness(12, 0, 5, 0); bat.Children.Add(pct); bat.Children.Add(pilha); vol.Margin = new Thickness(12, 0, 0, 0); var cc = new StackPanel { Orientation = Orientation.Horizontal }; cc.Children.Add(net); cc.Children.Add(vol); cc.Children.Add(bat);
        var v = Ui.Button(cc, delegate { central.Abrir(Width - 346, Hgt + 6); }, "Central de controle (role para ajustar o volume)");
        v.MouseWheel += delegate(object o, MouseWheelEventArgs e) { Volume.Set(Volume.Get() + (e.Delta > 0 ? .02 : -.02)); ShowVol(); };
        right.Children.Add(v);
        var sino = new Grid(); sino.Children.Add(Ui.Glyph(0xEA8F, 14)); sino.Children.Add(ponto); right.Children.Add(Ui.Button(sino, delegate { Avisos.Abrir(Hgt + 6); }, "Notificações"));
        engrenagem = Ui.Button(Ui.Glyph(0xE713, 13), delegate { Motor.Ajustes(); }, "Ajustes do SQL OS"); right.Children.Add(engrenagem);
        energia = Ui.Button(Ui.Glyph(0xE7E8, 13), delegate { power.Flip(Width - 238, Hgt + 6); }, "Energia"); right.Children.Add(energia);

        clock.FontWeight = FontWeights.SemiBold;
        var mid = Row(HorizontalAlignment.Center); mid.Children.Add(Ui.Button(clock, ShowCalendar, "Calendário"));
        g.Children.Add(left); g.Children.Add(mid); g.Children.Add(right); Content = g;

        MakePower(); central = new Central(delegate { power.ClosedAt = DateTime.MinValue; power.Flip(Width - 238, Hgt + 6); }); uso = new Desempenho(); segundo = new Segundo(); calBody = new StackPanel(); cal = new Panel2(calBody, 300, .5, 26); cal.Pinta = Month;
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
        string q = Sys.Val("topo_info", "mini"); completo.Visibility = energia.Visibility = engrenagem.Visibility = q == "tudo" ? Visibility.Visible : Visibility.Collapsed; info.Visibility = q == "mini" ? Visibility.Visible : Visibility.Collapsed; foreach (UIElement x in musica) x.Visibility = completo.Visibility;
    }

    static UIElement Mini(string n, Anel a) { var s = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(n == "CPU" ? 0 : 12, 0, 0, 0) }; var t = Ui.Text(n, 11, 165); t.FontWeight = FontWeights.SemiBold; t.Margin = new Thickness(0, 0, 5, 0); s.Children.Add(t); s.Children.Add(a); return s; }
    void AbreUso() { uso.Painel.Flip(Width - 520, Hgt + 6); }

    // so aparece em notebook; avisa na ilha quando liga na tomada e quando esta acabando
    void Bateria()
    {
        pilha.Ler(); bat.Visibility = pilha.Tem ? Visibility.Visible : Visibility.Collapsed; if (!pilha.Tem) return; pct.Text = pilha.Pct + "%"; Island i = Island.Me;
        if (batLida && i != null) { if (pilha.Ligada && !batLigada) i.Avisar(0xE83E, "Carregando  " + pilha.Pct + "%"); else if (!pilha.Ligada && (batPct > 20 && pilha.Pct <= 20 || batPct > 10 && pilha.Pct <= 10)) i.Avisar(0xE851, "Bateria fraca  " + pilha.Pct + "%"); }
        batLida = true; batLigada = pilha.Ligada; batPct = pilha.Pct;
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
        if (Visibility != want) { Visibility = want; if (want == Visibility.Visible) Native.SetWindowPos(me, new IntPtr(-1), 0, 0, 0, 0, 0x13); else { central.Painel.Close2(); uso.Painel.Close2(); segundo.Painel.Close2(); Avisos.Fechar(); cal.Close2(); power.Close2(); } }
        if (full) return;
        if (beat % 22 == 10 && want == Visibility.Visible) Vidro.Pass(shine, sw, 2.4);
        app.Text = f == IntPtr.Zero || Sys.IsShell(f) ? "Área de Trabalho" : Sys.NameOf(f);
        if (beat++ % 5 != 0) return;
        int c1 = Sys.Cpu(), r1 = Sys.Ram(); double usado = 0; aCpu.V = c1 / 100.0; aRam.V = r1 / 100.0; info.ToolTip = "Processador " + c1 + "%, memória " + r1 + "%"; Bateria(); ponto.Visibility = Avisos.Novos ? Visibility.Visible : Visibility.Collapsed; cpu.Text = c1 + "%"; ram.Text = r1 + "%"; cpu.Foreground = c1 > 85 ? red : Ui.A(235); ram.Foreground = r1 > 88 ? red : Ui.A(235); ShowVol();
        try { var c = new System.IO.DriveInfo("C"); disk.Text = Math.Round(c.AvailableFreeSpace / 1073741824.0) + " GB"; usado = 1 - c.AvailableFreeSpace / (double)c.TotalSize; } catch { }
        bool wifi = false, on = false; long a = 0, b = 0;
        foreach (NetworkInterface i in NetworkInterface.GetAllNetworkInterfaces())
            if (i.OperationalStatus == OperationalStatus.Up && i.GetIPProperties().GatewayAddresses.Count > 0) { on = true; try { var q = i.GetIPStatistics(); a += q.BytesReceived; b += q.BytesSent; } catch { } if (i.NetworkInterfaceType == NetworkInterfaceType.Wireless80211) wifi = true; }
        double dt = (n - netAt).TotalSeconds; if (rx >= 0 && dt > 0) { down.Text = Speed(Math.Max(0, a - rx) / dt); up.Text = Speed(Math.Max(0, b - tx) / dt); } rx = a; tx = b; netAt = n; Online = on; Cabo = on && !wifi; uso.Por(c1, r1, usado, disk.Text, down.Text, up.Text);
        net.Text = ((char)(!on ? 0xEB55 : wifi ? 0xE701 : 0xE839)).ToString();
    }

    void ShowVol()
    {
        double x = Volume.Get(); bool m = Volume.Muted();
        vol.Text = ((char)(m ? 0xE74F : x < .01 ? 0xE992 : x < .34 ? 0xE993 : x < .67 ? 0xE994 : 0xE995)).ToString();
    }

    // mostra a barra original por um instante, para chegar nos icones perto do relogio
    void Tray()
    {
        before = Native.GetForegroundWindow(); tray = true; trayUntil = DateTime.Now.AddSeconds(5); Visibility = Visibility.Hidden; Sys.Taskbar(true);
        Native.SetForegroundWindow(Sys.FindWindow("Shell_TrayWnd", null));
    }

    // ---------- paineis ----------
    void MakePower()
    {
        var s = new StackPanel();
        Pw(s, 0xE72E, "Bloquear", false, delegate { Sys.LockWorkStation(); });
        Pw(s, 0xE708, "Suspender", false, delegate { Sys.SetSuspendState(false, false, false); });
        Pw(s, 0xE777, "Reiniciar", true, delegate { Sys.Open("shutdown.exe", "/r /t 0"); });
        Pw(s, 0xE7E8, "Desligar", true, delegate { Sys.Open("shutdown.exe", "/s /t 0"); });
        power = new Panel2(s, 230, .95, 24, 10);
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
            if (now) { t.Foreground = Tema.Sobre; t.FontWeight = FontWeights.Bold; }
            g.Children.Add(new Border { Width = 32, Height = 32, CornerRadius = new CornerRadius(16), Background = now ? Tema.Forte : null, Child = t });
        }
        calBody.Children.Add(g);
    }
}
