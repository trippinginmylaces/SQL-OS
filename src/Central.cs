// Paineis da barra de cima no estilo do iPhone: central de controle, notificacoes, desempenho e bateria. Tudo com vidro na cor do tema.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Devices.Radios;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

// ---------- cor do tema ----------
static class Tema
{
    static bool Capa { get { return Vidro.Modo == "musica" && Island.Me != null && Island.Me.Cover != null; } }
    static bool Colorido { get { return Capa || Dock.UsaCor; } }
    public static Color Cor
    {
        get
        {
            Color c = Capa ? Island.Me.Cover.Value : Dock.UsaCor ? Dock.Hex(Sys.Val("icone", "#F2F2F7"), Colors.WhiteSmoke) : Color.FromRgb(242, 242, 247);
            return Math.Max(c.R, Math.Max(c.G, c.B)) < 170 ? Dock.Mix(c, Colors.White, .35) : c;
        }
    }
    public static Color Fundo { get { return Colorido ? Dock.Mix(Cor, Colors.Black, .76) : Color.FromRgb(24, 24, 27); } }
    public static Brush Forte { get { return new SolidColorBrush(Cor); } }
    public static Brush Sobre { get { Color c = Cor; return new SolidColorBrush(c.R * .299 + c.G * .587 + c.B * .114 > 140 ? Color.FromRgb(20, 20, 24) : Colors.White); } }   // simbolo em cima da cor
}

// ---------- vidro: o que esta atras do painel, borrado e tingido ----------
class Fosco
{
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int w, int h);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr dc, int m);
    [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, int sw, int sh, uint op);

    byte[] p; int w, h;

    public void Pegar(double x, double y, double ww, double hh, double k)
    {
        p = null; int sw = (int)(ww * k), sh = (int)(hh * k); if (sw < 8 || sh < 8) return; w = Math.Max(6, sw / 16); h = Math.Max(6, sh / 16);
        IntPtr tela = GetDC(IntPtr.Zero), dc = CreateCompatibleDC(tela), bm = CreateCompatibleBitmap(tela, w, h), old = SelectObject(dc, bm);
        try
        {
            SetStretchBltMode(dc, 4); if (!StretchBlt(dc, 0, 0, w, h, tela, (int)(x * k), (int)(y * k), sw, sh, 0x40CC0020)) return; SelectObject(dc, old);
            var s = new FormatConvertedBitmap(Imaging.CreateBitmapSourceFromHBitmap(bm, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()), PixelFormats.Bgra32, null, 0);
            var q = new byte[w * h * 4]; s.CopyPixels(q, w * 4, 0); for (int i = 0; i < 4; i++) q = Borra(q); p = q;
        }
        catch { p = null; }
        finally { SelectObject(dc, old); DeleteObject(bm); DeleteDC(dc); ReleaseDC(IntPtr.Zero, tela); }
    }

    byte[] Borra(byte[] a)
    {
        var q = new byte[a.Length];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) for (int c = 0; c < 3; c++)
                { int sum = 0, n = 0; for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) { int yy = y + dy, xx = x + dx; if (yy < 0 || xx < 0 || yy >= h || xx >= w) continue; sum += a[(yy * w + xx) * 4 + c]; n++; } q[(y * w + x) * 4 + c] = (byte)(sum / n); }
        return q;
    }

    public Brush Tinta(Color f)
    {
        if (p == null) return new LinearGradientBrush(Dock.Mix(f, Colors.White, .06), f, 90);
        var q = new byte[p.Length]; var cor = new double[] { f.B, f.G, f.R };
        for (int i = 0; i < p.Length; i += 4)
        {
            double l = p[i] * .114 + p[i + 1] * .587 + p[i + 2] * .299, z = l > 105 ? 105 / l : 1;   // fundo claro demais esconderia o texto branco
            for (int c = 0; c < 3; c++) q[i + c] = (byte)(p[i + c] * z * .42 + cor[c] * .58); q[i + 3] = 255;
        }
        var r = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, q, w * 4); r.Freeze(); var b = new ImageBrush(r) { Stretch = Stretch.Fill }; RenderOptions.SetBitmapScalingMode(b, BitmapScalingMode.HighQuality); return b;
    }
}

// painel que abre embaixo da barra e fecha ao clicar fora
class Panel2 : Window
{
    readonly DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) }; bool armed, saindo; public DateTime ClosedAt; static Panel2 current; static readonly List<Panel2> todos = new List<Panel2>();
    readonly Border casca; readonly Fosco vidro = new Fosco(); readonly ScaleTransform zoom = new ScaleTransform(1, 1); public Action Pinta;

    public Panel2(UIElement body, double w, double canto = 1, double raio = 30, double margem = 16)
    {
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = null; ShowInTaskbar = false; ShowActivated = false; Topmost = true; ResizeMode = ResizeMode.NoResize; Title = "SQL OS Painel";
        Width = w; SizeToContent = SizeToContent.Height;
        casca = new Border { CornerRadius = new CornerRadius(raio), Padding = new Thickness(margem), BorderThickness = new Thickness(1), Child = body, RenderTransform = zoom, RenderTransformOrigin = new Point(canto, 0) };
        casca.BorderBrush = new LinearGradientBrush(Color.FromArgb(105, 255, 255, 255), Color.FromArgb(26, 255, 255, 255), 70); Content = casca; todos.Add(this);
        SourceInitialized += delegate { Sys.Tool(this); };
        t.Tick += delegate
        {
            bool down = (Sys.GetAsyncKeyState(1) & 0x8001) != 0 | (Sys.GetAsyncKeyState(2) & 0x8001) != 0;
            if (!down) { armed = true; if ((Sys.GetAsyncKeyState(0x1B) & 0x8000) != 0) Shut(); return; }
            if (armed && !IsMouseOver && !IsMouseCaptureWithin) Shut();
        };
    }

    public bool Aberto { get { return IsVisible && !saindo; } }
    public bool Recente { get { return (DateTime.Now - ClosedAt).TotalMilliseconds < 250; } }

    void Shut()
    {
        if (saindo) return; t.Stop(); ClosedAt = DateTime.Now; saindo = true;
        var a = new DoubleAnimation(0, TimeSpan.FromMilliseconds(110)); a.Completed += delegate { if (saindo) { saindo = false; Hide(); } }; casca.BeginAnimation(OpacityProperty, a);
    }

    public void Flip(double left, double top)
    {
        if (Aberto) { Shut(); return; }
        if (Recente) return;
        if (current != null && current != this) current.Close2(); current = this; armed = false; if (saindo) { saindo = false; Hide(); } Left = left; Top = top;
        casca.Measure(new Size(Width, double.PositiveInfinity)); double k = 1; var s = TopBar.Me == null ? null : PresentationSource.FromVisual(TopBar.Me); if (s != null && s.CompositionTarget != null) k = s.CompositionTarget.TransformToDevice.M11;
        vidro.Pegar(left, top, Width, casca.DesiredSize.Height, k); Vestir(); Show(); t.Start();
        var e = new CubicEase { EasingMode = EasingMode.EaseOut }; casca.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)));
        var z = new DoubleAnimation(.9, 1, TimeSpan.FromMilliseconds(240)) { EasingFunction = e }; zoom.BeginAnimation(ScaleTransform.ScaleXProperty, z); zoom.BeginAnimation(ScaleTransform.ScaleYProperty, z);
    }

    public void Vestir() { casca.Background = vidro.Tinta(Tema.Fundo); if (Pinta != null) Pinta(); }
    public static void TemaMudou() { foreach (Panel2 p in todos) if (p.Aberto) p.Vestir(); }
    public void Close2() { if (IsVisible) Shut(); }
}

// ---------- pecas ----------
class Anel : FrameworkElement
{
    double v; public double Grosso = 2.2; public bool Claro;
    public Anel(double d) { Width = Height = d; VerticalAlignment = VerticalAlignment.Center; }
    public double V { get { return v; } set { double n = Math.Max(0, Math.Min(1, value)); if (Math.Abs(n - v) < .004) return; v = n; InvalidateVisual(); } }
    protected override void OnRender(DrawingContext d)
    {
        double r = (Width - Grosso) / 2; var c = new Point(Width / 2, Width / 2); d.DrawEllipse(null, new Pen(Ui.A(52), Grosso), c, r, r); if (v <= 0) return;
        var p = new Pen(new SolidColorBrush(v > .88 ? Color.FromRgb(255, 92, 92) : Claro ? Dock.Mix(Tema.Cor, Colors.White, .62) : Tema.Cor), Grosso) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        if (v > .995) { d.DrawEllipse(null, p, c, r, r); return; }
        double a = v * Math.PI * 2; var g = new StreamGeometry(); using (var q = g.Open()) { q.BeginFigure(new Point(c.X, c.Y - r), false, false); q.ArcTo(new Point(c.X + r * Math.Sin(a), c.Y - r * Math.Cos(a)), new Size(r, r), 0, v > .5, SweepDirection.Clockwise, true, false); } d.DrawGeometry(null, p, g);
    }
}

// pilha do iPhone; so existe em notebook
class Pilha : FrameworkElement
{
    [StructLayout(LayoutKind.Sequential)] struct SPS { public byte Ac, Flag, Pct, Saver; public int Life, Full; }
    [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out SPS s);
    public static int Teste = -1; public static bool TesteLigada;
    public int Pct; public bool Tem, Ligada, Economia;
    public Pilha() { Width = 25; Height = 12; VerticalAlignment = VerticalAlignment.Center; }
    public void Ler()
    {
        SPS s; int p = 0; bool t = false, l = false, e = false;
        if (Teste >= 0) { t = true; p = Teste; l = TesteLigada; }
        else if (GetSystemPowerStatus(out s) && s.Flag != 255 && (s.Flag & 128) == 0 && s.Pct <= 100) { t = true; p = s.Pct; l = s.Ac == 1; e = s.Saver == 1; }
        if (t == Tem && p == Pct && l == Ligada && e == Economia) return; Tem = t; Pct = p; Ligada = l; Economia = e; InvalidateVisual();
    }
    protected override void OnRender(DrawingContext d)
    {
        d.DrawRoundedRectangle(null, new Pen(Ui.A(130), 1), new Rect(.5, .5, 21, 11), 3.6, 3.6); d.DrawRoundedRectangle(Ui.A(130), null, new Rect(22.8, 4, 1.7, 4), .8, .8);
        Color c = Ligada ? Color.FromRgb(52, 209, 88) : Pct <= 20 ? Color.FromRgb(255, 69, 58) : Economia ? Color.FromRgb(255, 204, 0) : Colors.White; double w = Math.Max(2, 18 * Pct / 100.0);
        d.DrawRoundedRectangle(new SolidColorBrush(c), null, new Rect(2, 2, w, 8), Math.Min(2.3, w / 2), 2.3);
        if (Ligada) d.DrawGeometry(Brushes.White, new Pen(new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)), .6), Geometry.Parse("M12.2,0.6 L7.4,6.7 L10.6,6.7 L9.6,11.4 L14.6,5.2 L11.4,5.2 Z"));
    }
}

class Bola : Border
{
    readonly TextBlock g; bool on; readonly ScaleTransform z = new ScaleTransform(1, 1);
    public Bola(int glyph, double d, double fs, string tip, Action click)
    {
        Width = Height = d; CornerRadius = new CornerRadius(d / 2); Child = g = Ui.Glyph(glyph, fs); Cursor = Cursors.Hand; if (tip != null) ToolTip = tip; RenderTransform = z; RenderTransformOrigin = new Point(.5, .5); Pintar();
        MouseEnter += delegate { Opacity = .82; }; MouseLeave += delegate { Opacity = 1; Vai(1); };
        MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; Vai(.9); }; MouseLeftButtonUp += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; Vai(1); if (click != null) click(); };
    }
    void Vai(double v) { var a = new DoubleAnimation(v, TimeSpan.FromMilliseconds(120)); z.BeginAnimation(ScaleTransform.ScaleXProperty, a); z.BeginAnimation(ScaleTransform.ScaleYProperty, a); }
    public int Glyph { set { g.Text = ((char)value).ToString(); } }
    public bool On { get { return on; } set { on = value; Pintar(); } }
    public void Pintar() { Background = on ? Tema.Forte : Ui.A(40); g.Foreground = on ? Tema.Sobre : Ui.A(240); }
}

// barra grossa em pe, como o volume e o brilho do iPhone
class Coluna : Border
{
    readonly Border cheio = new Border { VerticalAlignment = VerticalAlignment.Bottom }; readonly TextBlock g; double v; readonly double alt; public Action<double> Mudou; public Action Toque;
    public Coluna(int glyph, double w, double h, string tip)
    {
        Width = w; Height = alt = h; ToolTip = tip; Cursor = Cursors.Hand; Background = Ui.A(40); CornerRadius = new CornerRadius(24); g = Ui.Glyph(glyph, 21); g.VerticalAlignment = VerticalAlignment.Bottom; g.Margin = new Thickness(0, 0, 0, 17);
        var q = new Grid { Clip = new RectangleGeometry(new Rect(0, 0, w, h), 24, 24) }; q.Children.Add(cheio); q.Children.Add(g); Child = q;
        MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; CaptureMouse(); Por(e); }; MouseMove += delegate(object o, MouseEventArgs e) { if (IsMouseCaptured) Por(e); }; MouseLeftButtonUp += delegate { ReleaseMouseCapture(); };
        MouseRightButtonUp += delegate { if (Toque != null) Toque(); }; MouseWheel += delegate(object o, MouseWheelEventArgs e) { e.Handled = true; Manda(v + (e.Delta > 0 ? .04 : -.04)); }; Pintar();
    }
    void Por(MouseEventArgs e) { Manda(1 - e.GetPosition(this).Y / alt); }
    void Manda(double x) { V = x; if (Mudou != null) Mudou(v); }
    public double V { get { return v; } set { v = Math.Max(0, Math.Min(1, value)); cheio.Height = v * alt; Pintar(); } }
    public int Glyph { set { g.Text = ((char)value).ToString(); } }
    public void Pintar() { cheio.Background = Tema.Forte; g.Foreground = v * alt > 34 ? Tema.Sobre : Ui.A(240); }
}

// ---------- brilho: tela do notebook (WMI) ou monitor que aceita ajuste pelo cabo (DDC) ----------
static class Brilho
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct PM { public IntPtr h; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string d; }
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Native.POINT p, uint f);
    [DllImport("dxva2.dll")] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr m, out uint n);
    [DllImport("dxva2.dll")] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr m, uint n, [Out] PM[] p);
    [DllImport("dxva2.dll")] static extern bool DestroyPhysicalMonitors(uint n, PM[] p);
    [DllImport("dxva2.dll")] static extern bool GetMonitorBrightness(IntPtr h, out uint a, out uint c, out uint b);
    [DllImport("dxva2.dll")] static extern bool SetMonitorBrightness(IntPtr h, uint v);

    static int tipo = -1; static double alvo = -1; static bool indo; static readonly object tranca = new object();

    static bool Fisico(Func<IntPtr, bool> f)
    {
        IntPtr m = MonitorFromPoint(new Native.POINT(), 1); uint n; if (!GetNumberOfPhysicalMonitorsFromHMONITOR(m, out n) || n == 0) return false; var p = new PM[n]; if (!GetPhysicalMonitorsFromHMONITOR(m, n, p)) return false;
        try { return f(p[0].h); } finally { DestroyPhysicalMonitors(n, p); }
    }

    // tem monitor que responde "ok" e ignora: muda um passo so, confere e volta
    static bool Obedece(IntPtr h, uint a, uint c)
    {
        uint n = c > a ? c - 1 : c + 1, x, y, z; if (!SetMonitorBrightness(h, n)) return false; System.Threading.Thread.Sleep(250); bool ok = GetMonitorBrightness(h, out x, out y, out z) && y == n; SetMonitorBrightness(h, c); System.Threading.Thread.Sleep(60); return ok;
    }

    // -1 = esta tela nao deixa mudar o brilho por programa
    public static Task<double> Ler()
    {
        return Task.Run(delegate
        {
            lock (tranca)
            {
                double r = -1;
                if (tipo == 1 || tipo == -1) try { using (var s = new System.Management.ManagementObjectSearcher(@"root\wmi", "SELECT CurrentBrightness FROM WmiMonitorBrightness")) foreach (System.Management.ManagementObject o in s.Get()) { r = Convert.ToDouble(o["CurrentBrightness"]) / 100; tipo = 1; break; } } catch { }
                if (r < 0 && (tipo == 2 || tipo == -1)) try { Fisico(delegate(IntPtr h) { uint a, c, b; if (!GetMonitorBrightness(h, out a, out c, out b) || b <= a) return false; if (tipo == -1 && !Obedece(h, a, c)) return false; r = (c - a) / (double)(b - a); tipo = 2; return true; }); } catch { }
                if (r < 0 && tipo == -1) tipo = 0; return r;
            }
        });
    }

    public static void Set(double v)
    {
        alvo = Math.Max(.02, v); if (indo) return; indo = true;
        Task.Run(delegate
        {
            double feito = -1; while (Math.Abs(alvo - feito) > .001) { feito = alvo; try { lock (tranca) Manda(feito); } catch { } } indo = false;
        });
    }
    static void Manda(double v)
    {
        if (tipo == 1) using (var s = new System.Management.ManagementObjectSearcher(@"root\wmi", "SELECT * FROM WmiMonitorBrightnessMethods")) foreach (System.Management.ManagementObject o in s.Get()) { o.InvokeMethod("WmiSetBrightness", new object[] { (uint)0, (byte)Math.Round(v * 100) }); break; }
        if (tipo == 2) Fisico(delegate(IntPtr h) { uint a, c, b; if (!GetMonitorBrightness(h, out a, out c, out b)) return false; return SetMonitorBrightness(h, (uint)Math.Round(a + v * (b - a))); });
    }
}

// ---------- central de controle ----------
class Central
{
    const double C = 66, G = 12; readonly Canvas q = new Canvas { Width = 4 * C + 3 * G, Height = 6 * C + 5 * G }; public readonly Panel2 Painel; readonly Action energia;
    readonly Bola aviao, rede, blue, moon; readonly Coluna vol, bri; readonly Border capa = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(9), HorizontalAlignment = HorizontalAlignment.Left }; readonly TextBlock mt = Ui.Text("", 12.5), ma = Ui.Text("", 11.5, 165), mp = Ui.Glyph(0xE768, 17), ms = Ui.Text("", 11, 165);
    readonly Bola noite, tela; readonly List<Bola> bolas = new List<Bola>(); readonly DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) }; List<Radio> radios = new List<Radio>(); bool lendo; public static bool SemHardware;

    public Central(Action abreEnergia)
    {
        energia = abreEnergia;
        aviao = B(0xE709, 54, 20, "Modo avião", delegate { Aviao(); }); var dev = B(0xE703, 54, 20, "Conectar aparelhos", delegate { Vai("ms-settings-connectabledevices:devicediscovery"); });
        rede = B(0xE701, 54, 20, "Internet", delegate { Radio r = De(RadioKind.WiFi); if (r != null && !TopBar.Cabo) Vira(r, rede); else Vai("ms-availablenetworks:"); }); blue = B(0xE702, 54, 20, "Bluetooth", delegate { Radio r = De(RadioKind.Bluetooth); if (r != null) Vira(r, blue); else Vai("ms-settings:bluetooth"); });
        rede.MouseRightButtonUp += delegate { Vai("ms-settings:network"); }; blue.MouseRightButtonUp += delegate { Vai("ms-settings:bluetooth"); };
        var con = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Rows = 2, Margin = new Thickness(6) }; foreach (Bola b in new[] { aviao, dev, rede, blue }) con.Children.Add(b); Por(Modulo(con), 0, 0, 2, 2);

        var m = new Grid { Margin = new Thickness(13, 13, 13, 8) }; capa.VerticalAlignment = VerticalAlignment.Top; m.Children.Add(capa); var tx = new StackPanel { Margin = new Thickness(0, 46, 0, 0) }; mt.FontWeight = FontWeights.SemiBold; mt.TextTrimming = ma.TextTrimming = TextTrimming.CharacterEllipsis; tx.Children.Add(mt); tx.Children.Add(ma); m.Children.Add(tx);
        var cs = new Grid { VerticalAlignment = VerticalAlignment.Bottom, Height = 30 }; cs.Children.Add(Ctl(Ui.Glyph(0xE892, 14), HorizontalAlignment.Left, 0xB1)); cs.Children.Add(Ctl(mp, HorizontalAlignment.Center, 0xB3)); cs.Children.Add(Ctl(Ui.Glyph(0xE893, 14), HorizontalAlignment.Right, 0xB0)); m.Children.Add(cs); Por(Modulo(m), 2, 0, 2, 2);

        moon = B(0xE708, 42, 17, null, null); moon.IsHitTestVisible = false; var fx = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 0, 4, 0) }; fx.Children.Add(moon); var ft = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(9, 0, 0, 0) }; var fa = Ui.Text("Não\nperturbe", 12); fa.FontWeight = FontWeights.SemiBold; fa.LineHeight = 14; ft.Children.Add(fa); ft.Children.Add(ms); fx.Children.Add(ft);
        var foco = Modulo(fx); foco.Cursor = Cursors.Hand; foco.ToolTip = "Os avisos continuam na lista, mas não aparecem na tela"; foco.MouseLeftButtonUp += delegate { Avisos.Quieto = !Avisos.Quieto; Foco(); }; Por(foco, 0, 2, 2, 1);
        Por(B(0xE7F5, C, 22, "Saída de som", delegate { Vai("ms-settings:sound"); }), 0, 3, 1, 1); Por(B(0xE7F4, C, 22, "Projetar tela", delegate { Painel.Close2(); Sys.Open("DisplaySwitch.exe", ""); }), 1, 3, 1, 1);

        bri = new Coluna(0xE706, C, 2 * C + G, "Brilho"); bri.Mudou = delegate(double x) { if (!SemHardware) Brilho.Set(x); }; Por(bri, 2, 2, 1, 2); bri.Visibility = Visibility.Hidden;
        noite = B(0xE706, C, 22, "Luz noturna", delegate { Vai("ms-settings:nightlight"); }); tela = B(0xE771, C, 22, "Personalizar", delegate { Vai("ms-settings:personalization"); }); Por(noite, 2, 2, 1, 1); Por(tela, 2, 3, 1, 1);
        vol = new Coluna(0xE995, C, 2 * C + G, "Volume (botão direito deixa mudo)"); vol.Mudou = delegate(double x) { if (!SemHardware) Volume.Set(x); }; vol.Toque = delegate { Volume.Toggle(); Som(); }; Por(vol, 3, 2, 1, 2);

        Por(B(0xE722, C, 22, "Print de um pedaço da tela", delegate { Vai("ms-screenclip:"); }), 0, 4, 1, 1); Por(B(0xE8EF, C, 22, "Calculadora", delegate { Vai("calculator:"); }), 1, 4, 1, 1);
        Por(B(0xE896, C, 22, "Downloads", delegate { Painel.Close2(); Sys.Open("explorer.exe", "shell:Downloads"); }), 2, 4, 1, 1); Por(B(0xE9D9, C, 22, "Gerenciador de Tarefas", delegate { Vai("taskmgr.exe"); }), 3, 4, 1, 1);
        Por(B(0xE713, C, 22, "Ajustes do Windows", delegate { Vai("ms-settings:"); }), 0, 5, 1, 1); Por(B(0xE790, C, 22, "Temas e ajustes do SQL OS", delegate { Painel.Close2(); Motor.Ajustes(); }), 1, 5, 1, 1);
        Por(B(0xE72E, C, 22, "Bloquear", delegate { Painel.Close2(); Sys.LockWorkStation(); }), 2, 5, 1, 1); Por(B(0xE7E8, C, 22, "Desligar, reiniciar, suspender", delegate { Painel.Close2(); energia(); }), 3, 5, 1, 1);

        Painel = new Panel2(q, 4 * C + 3 * G + 34, .92, 38); Painel.Pinta = Pintar; t.Tick += delegate { if (!Painel.Aberto) { t.Stop(); return; } Som(); Musica(); };
    }

    Bola B(int g, double d, double fs, string tip, Action a) { var b = new Bola(g, d, fs, tip, a) { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; bolas.Add(b); return b; }
    static Border Modulo(UIElement e) { return new Border { Child = e, CornerRadius = new CornerRadius(30), Background = Ui.A(26) }; }
    static Border Ctl(TextBlock g, HorizontalAlignment h, byte tecla) { var b = Ui.Button(g, delegate { Sys.Key(tecla); }, null, 14); b.Width = 36; b.Padding = new Thickness(0); b.HorizontalAlignment = h; return b; }
    void Por(FrameworkElement e, int x, int y, int w, int h) { e.Width = w * C + (w - 1) * G; e.Height = h * C + (h - 1) * G; Canvas.SetLeft(e, x * (C + G)); Canvas.SetTop(e, y * (C + G)); q.Children.Add(e); }
    void Vai(string s) { Painel.Close2(); Sys.Open(s, ""); }

    public void Abrir(double x, double y) { if (!Painel.Aberto && !Painel.Recente) { Preparar(); t.Start(); } Painel.Flip(x, y); }
    public void Preparar() { Som(); Musica(); Foco(); Ligacoes(); Tela(); }

    void Pintar() { foreach (Bola b in bolas) b.Pintar(); vol.Pintar(); bri.Pintar(); }
    void Foco() { bool f = Avisos.Quieto; moon.On = f; ms.Text = f ? "Ligado" : "Desligado"; }

    void Som() { if (vol.IsMouseCaptured) return; double x = Volume.Get(); bool m = Volume.Muted(); vol.V = m ? 0 : x; vol.Glyph = m ? 0xE74F : x < .01 ? 0xE992 : x < .34 ? 0xE993 : x < .67 ? 0xE994 : 0xE995; }

    void Musica()
    {
        Island i = Island.Me; bool tem = i != null && i.Titulo != ""; mt.Text = tem ? i.Titulo : "Nada tocando"; ma.Text = tem ? i.Artista : ""; mp.Text = ((char)(tem && i.Tocando ? 0xE769 : 0xE768)).ToString();
        capa.Background = tem && i.Capa != null ? i.Capa : Ui.A(36); if (capa.Child == null) capa.Child = Ui.Glyph(0xE8D6, 17); capa.Child.Visibility = tem && i.Capa is ImageBrush ? Visibility.Hidden : Visibility.Visible;
    }

    async void Tela()
    {
        double b = SemHardware ? .7 : await Brilho.Ler(); bool ok = b >= 0; bri.Visibility = ok ? Visibility.Visible : Visibility.Hidden; noite.Visibility = tela.Visibility = ok ? Visibility.Hidden : Visibility.Visible; if (ok && !bri.IsMouseCaptured) bri.V = b;
    }

    // ---------- wi-fi e bluetooth ----------
    Radio De(RadioKind k) { return radios.FirstOrDefault(r => r.Kind == k); }
    async void Ligacoes()
    {
        if (lendo) return; lendo = true;
        try { if (await Radio.RequestAccessAsync() == RadioAccessStatus.Allowed) radios = (await Radio.GetRadiosAsync()).ToList(); } catch { radios = new List<Radio>(); } finally { lendo = false; }
        Mostrar();
    }
    void Mostrar()
    {
        Radio w = De(RadioKind.WiFi), b = De(RadioKind.Bluetooth); bool cabo = TopBar.Cabo; rede.Glyph = cabo ? 0xE839 : 0xE701; rede.ToolTip = cabo ? "Internet pelo cabo" : w == null ? "Internet" : "Wi-Fi (botão direito abre os ajustes)"; rede.On = cabo || (w == null ? TopBar.Online : w.State == RadioState.On);
        blue.On = b != null && b.State == RadioState.On; blue.ToolTip = b == null ? "Este PC não tem Bluetooth ligado" : "Bluetooth (botão direito abre os ajustes)"; var l = radios.Where(r => r.Kind == RadioKind.WiFi || r.Kind == RadioKind.Bluetooth).ToList(); aviao.On = l.Count > 0 && l.All(r => r.State != RadioState.On) && !cabo;
    }
    async void Vira(Radio r, Bola b) { if (SemHardware) return; bool on = r.State != RadioState.On; b.On = on; try { await r.SetStateAsync(on ? RadioState.On : RadioState.Off); } catch { } Mostrar(); }
    async void Aviao()
    {
        var l = radios.Where(r => r.Kind == RadioKind.WiFi || r.Kind == RadioKind.Bluetooth).ToList(); if (l.Count == 0) { Vai("ms-settings:network-airplanemode"); return; } if (SemHardware) return;
        bool liga = !l.All(r => r.State != RadioState.On); aviao.On = liga; foreach (Radio r in l) try { await r.SetStateAsync(liga ? RadioState.Off : RadioState.On); } catch { } Mostrar();
    }
}

// ---------- desempenho ----------
class Desempenho
{
    readonly Anel[] a = new Anel[3]; readonly TextBlock[] v = new TextBlock[3]; readonly TextBlock dn = Ui.Text("", 14), up = Ui.Text("", 14), livre = Ui.Text("", 11.5, 165); public readonly Panel2 Painel;
    public Desempenho()
    {
        var s = new StackPanel(); var t = Ui.Text("Desempenho", 17); t.FontWeight = FontWeights.SemiBold; t.Margin = new Thickness(4, 0, 0, 12); s.Children.Add(t); var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3 }; string[] n = { "Processador", "Memória", "Disco C:" };
        for (int i = 0; i < 3; i++)
        {
            var q = new Grid { Width = 64, Height = 64, Margin = new Thickness(0, 12, 0, 8) }; a[i] = new Anel(64) { Grosso = 6 }; v[i] = Ui.Text("", 14.5); v[i].FontWeight = FontWeights.SemiBold; v[i].HorizontalAlignment = HorizontalAlignment.Center; q.Children.Add(a[i]); q.Children.Add(v[i]);
            var x = new StackPanel(); x.Children.Add(q); var l = Ui.Text(n[i], 11.5, 200); l.HorizontalAlignment = HorizontalAlignment.Center; l.Margin = new Thickness(0, 0, 0, 12); x.Children.Add(l); g.Children.Add(new Border { Child = x, CornerRadius = new CornerRadius(22), Background = Ui.A(26), Margin = new Thickness(i == 0 ? 0 : 4, 0, i == 2 ? 0 : 4, 0) });
        }
        s.Children.Add(g); var r = new Grid { Margin = new Thickness(16, 12, 16, 12) }; var c = new StackPanel { Orientation = Orientation.Horizontal }; c.Children.Add(Seta(0xE74B)); c.Children.Add(dn); dn.MinWidth = 78; c.Children.Add(Seta(0xE74A)); c.Children.Add(up); r.Children.Add(c); livre.HorizontalAlignment = HorizontalAlignment.Right; r.Children.Add(livre); s.Children.Add(new Border { Child = r, CornerRadius = new CornerRadius(22), Background = Ui.A(26), Margin = new Thickness(0, 9, 0, 9) });
        var bt = Ui.Text("Abrir o Gerenciador de Tarefas", 13); bt.HorizontalAlignment = HorizontalAlignment.Center; var b = new Border { Child = bt, Height = 40, CornerRadius = new CornerRadius(20), Background = Ui.A(26), Cursor = Cursors.Hand }; b.MouseEnter += delegate { b.Background = Ui.A(50); }; b.MouseLeave += delegate { b.Background = Ui.A(26); }; b.MouseLeftButtonUp += delegate { Painel.Close2(); Sys.Open("taskmgr.exe", ""); }; s.Children.Add(b);
        Painel = new Panel2(s, 350, .7); Painel.Pinta = delegate { foreach (Anel x in a) x.InvalidateVisual(); };
    }
    static TextBlock Seta(int g) { var t = Ui.Glyph(g, 11); t.Margin = new Thickness(0, 1, 6, 0); t.Opacity = .65; return t; }
    public void Por(int cpu, int ram, double disco, string sobra, string d, string u) { double[] x = { cpu / 100.0, ram / 100.0, disco }; for (int i = 0; i < 3; i++) { a[i].V = x[i]; v[i].Text = Math.Round(x[i] * 100) + "%"; } dn.Text = d; up.Text = u; livre.Text = sobra + " livres"; }
}

// ---------- central de notificacoes ----------
static class Avisos
{
    public class Av { public uint Id; public string App = "Notificação", Chave = "", Titulo = "", Corpo = ""; public DateTimeOffset Em; public ImageSource Icone; }
    static UserNotificationListener ouve; static bool negado, abrindo; static Panel2 painel; static readonly StackPanel lista = new StackPanel(); static readonly TextBlock limpa = Ui.Text("Limpar", 12.5); static Border bLimpa; static Bola lua; static readonly HashSet<string> abertos = new HashSet<string>(); static readonly Dictionary<string, ImageSource> icones = new Dictionary<string, ImageSource>(); static List<Av> tudo = new List<Av>();
    public static List<Av> Teste; public static DateTimeOffset Visto = DateTimeOffset.Now, Ultima = DateTimeOffset.MinValue; public static bool Novos { get { return Ultima > Visto; } }
    public static bool Quieto { get { return Sys.Val("quieto", "0") == "1"; } set { Sys.SetVal("quieto", value ? "1" : "0"); } }

    public static async Task<ImageSource> Icone(Windows.ApplicationModel.AppInfo i)
    {
        string k = ""; ImageSource r = null; try { k = i.AppUserModelId ?? ""; } catch { } if (icones.TryGetValue(k, out r)) return r;
        try
        {
            using (var st = await i.DisplayInfo.GetLogo(new Windows.Foundation.Size(64, 64)).OpenReadAsync()) using (var ms = new System.IO.MemoryStream())
            { var rd = new Windows.Storage.Streams.DataReader(st.GetInputStreamAt(0)); uint n = await (Windows.Foundation.IAsyncOperation<uint>)rd.LoadAsync((uint)st.Size); var by = new byte[n]; rd.ReadBytes(by); ms.Write(by, 0, by.Length); ms.Position = 0; var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelWidth = 64; b.StreamSource = ms; b.EndInit(); b.Freeze(); r = b; }
        }
        catch { r = null; }
        if (r == null && k != "") try { r = Inicio.Imagem(k); } catch { r = null; }   // programas comuns: o mesmo icone do menu
        icones[k] = r; return r;
    }

    static async Task<List<Av>> Ler()
    {
        if (Teste != null) return Teste; var r = new List<Av>();
        try
        {
            if (ouve == null) { ouve = UserNotificationListener.Current; if (await ouve.RequestAccessAsync() != UserNotificationListenerAccessStatus.Allowed) { ouve = null; negado = true; return r; } negado = false; }
            foreach (UserNotification n in await ouve.GetNotificationsAsync(NotificationKinds.Toast))
            {
                var a = new Av { Id = n.Id, Em = n.CreationTime }; try { a.App = n.AppInfo.DisplayInfo.DisplayName; a.Chave = n.AppInfo.AppUserModelId; } catch { } if (string.IsNullOrEmpty(a.Chave)) a.Chave = a.App;
                try { var t = n.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric).GetTextElements().Select(x => x.Text).ToList(); if (t.Count > 0) a.Titulo = t[0]; a.Corpo = string.Join("\n", t.Skip(1).ToArray()).Trim(); } catch { }
                try { a.Icone = await Icone(n.AppInfo); } catch { } r.Add(a);
            }
        }
        catch { }
        return r;
    }

    static void Montar()
    {
        var s = new StackPanel(); var h = new Grid { Margin = new Thickness(6, 0, 0, 12), Height = 34 }; var t = Ui.Text("Notificações", 20); t.FontWeight = FontWeights.SemiBold; h.Children.Add(t); var d = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        lua = new Bola(0xE708, 32, 14, "Não perturbe", delegate { Quieto = !Quieto; lua.On = Quieto; }); lua.Margin = new Thickness(0, 0, 8, 0); d.Children.Add(lua);
        bLimpa = new Border { Child = limpa, Height = 32, Padding = new Thickness(14, 0, 14, 0), CornerRadius = new CornerRadius(16), Background = Ui.A(40), Cursor = Cursors.Hand }; bLimpa.MouseEnter += delegate { bLimpa.Background = Ui.A(66); }; bLimpa.MouseLeave += delegate { bLimpa.Background = Ui.A(40); }; bLimpa.MouseLeftButtonUp += delegate { Tirar(tudo.ToList()); }; d.Children.Add(bLimpa); h.Children.Add(d); s.Children.Add(h);
        s.Children.Add(new ScrollViewer { Content = lista, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, MaxHeight = Math.Max(300, SystemParameters.PrimaryScreenHeight * .62), Focusable = false });
        painel = new Panel2(s, 390, .85, 34); painel.Pinta = delegate { lua.Pintar(); Desenhar(); };
    }

    public static async void Abrir(double y)
    {
        if (abrindo) return; if (painel == null) Montar(); if (painel.Aberto) { painel.Close2(); return; } if (painel.Recente) return; abrindo = true;
        try { tudo = await Ler(); abertos.Clear(); Desenhar(); Visto = DateTimeOffset.Now; painel.Flip(SystemParameters.PrimaryScreenWidth - 398, y); } finally { abrindo = false; }
    }
    public static Panel2 Painel { get { return painel; } }
    public static void Fechar() { if (painel != null) painel.Close2(); }

    static void Tirar(List<Av> l) { foreach (Av a in l) { tudo.Remove(a); if (Teste == null && ouve != null) try { ouve.RemoveNotification(a.Id); } catch { } } Desenhar(); }

    static string Quando(DateTimeOffset e)
    {
        TimeSpan d = DateTimeOffset.Now - e; DateTime l = e.LocalDateTime; if (d.TotalMinutes < 1) return "agora"; if (d.TotalMinutes < 60) return (int)d.TotalMinutes + " min"; if (l.Date == DateTime.Today) return l.ToString("HH:mm"); return l.Date == DateTime.Today.AddDays(-1) ? "ontem" : l.ToString("dd/MM");
    }

    static void Desenhar()
    {
        lista.Children.Clear(); lua.On = Quieto; bLimpa.Visibility = tudo.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (tudo.Count == 0)
        {
            var v = new StackPanel { Margin = new Thickness(0, 34, 0, 46) }; var g = Ui.Glyph(negado ? 0xE72E : 0xEA8F, 34); g.Opacity = .45; v.Children.Add(g); var x = Ui.Text(negado ? "Sem permissão para ler as notificações" : "Tudo em dia", 14, 200); x.HorizontalAlignment = HorizontalAlignment.Center; x.Margin = new Thickness(0, 14, 0, 0); v.Children.Add(x);
            if (negado) { var b = Ui.Button(Ui.Text("Liberar nos ajustes", 13), delegate { painel.Close2(); Sys.Open("ms-settings:privacy-notifications", ""); }, null, 14); b.Height = 30; b.HorizontalAlignment = HorizontalAlignment.Center; b.Margin = new Thickness(0, 10, 0, 0); v.Children.Add(b); }
            lista.Children.Add(v); return;
        }
        foreach (var gr in tudo.GroupBy(a => a.Chave).OrderByDescending(g => g.Max(a => a.Em)))
        {
            var l = gr.OrderByDescending(a => a.Em).ToList(); string k = gr.Key; bool solto = l.Count == 1 || abertos.Contains(k);
            if (solto) { foreach (Av a in l) lista.Children.Add(Cartao(a, new List<Av> { a }, false, k)); continue; }
            var p = new StackPanel { Margin = new Thickness(0, 0, 0, 9) }; var c = Cartao(l[0], l, true, k); c.Margin = new Thickness(0); p.Children.Add(c); p.Children.Add(Aba(12, 20)); if (l.Count > 2) p.Children.Add(Aba(24, 12)); lista.Children.Add(p);   // pilha: os outros ficam atras
        }
    }
    static Border Aba(double lado, byte a) { return new Border { Height = 7, Margin = new Thickness(lado, 0, lado, 0), CornerRadius = new CornerRadius(0, 0, 14, 14), Background = Ui.A(a) }; }

    static Border Cartao(Av a, List<Av> grupo, bool pilha, string k)
    {
        var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(50) }); g.ColumnDefinitions.Add(new ColumnDefinition()); var ic = new Border { Width = 38, Height = 38, CornerRadius = new CornerRadius(10), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        bool escudo = a.Chave.IndexOf("Security", StringComparison.OrdinalIgnoreCase) >= 0 || a.Chave.IndexOf("Defender", StringComparison.OrdinalIgnoreCase) >= 0; if (a.Icone != null) ic.Background = new ImageBrush(a.Icone) { Stretch = Stretch.Uniform }; else if (escudo) { ic.Background = Tema.Forte; var q = Ui.Glyph(0xE83D, 19); q.Foreground = Tema.Sobre; ic.Child = q; } else { ic.Background = Tema.Forte; var q = Ui.Text(a.App.Length > 0 ? a.App.Substring(0, 1).ToUpper() : "•", 17); q.FontWeight = FontWeights.SemiBold; q.HorizontalAlignment = HorizontalAlignment.Center; q.Foreground = Tema.Sobre; ic.Child = q; } g.Children.Add(ic);
        var s = new StackPanel(); Grid.SetColumn(s, 1); var c = new DockPanel(); var h = Ui.Text(Quando(a.Em), 11.5, 140); var x = Ui.Button(Ui.Glyph(0xE711, 9), delegate { Tirar(grupo); }, pilha ? "Limpar todas deste app" : "Limpar", 9); x.Width = x.Height = 18; x.Padding = new Thickness(0); x.Visibility = Visibility.Hidden;
        var dir = new Grid { MinWidth = 20 }; h.HorizontalAlignment = x.HorizontalAlignment = HorizontalAlignment.Right; dir.Children.Add(h); dir.Children.Add(x); DockPanel.SetDock(dir, System.Windows.Controls.Dock.Right); c.Children.Add(dir); var n = Ui.Text(a.App, 11.5, 165); n.TextTrimming = TextTrimming.CharacterEllipsis; c.Children.Add(n); s.Children.Add(c);
        if (a.Titulo != "") { var t = Ui.Text(a.Titulo, 13.5); t.FontWeight = FontWeights.SemiBold; t.TextTrimming = TextTrimming.CharacterEllipsis; t.Margin = new Thickness(0, 1, 0, 0); s.Children.Add(t); }
        if (a.Corpo != "") { var t = Ui.Text(a.Corpo, 12.5, 215); t.TextWrapping = TextWrapping.Wrap; t.TextTrimming = TextTrimming.CharacterEllipsis; t.MaxHeight = pilha ? 34 : 68; t.Margin = new Thickness(0, 1, 0, 0); s.Children.Add(t); }
        if (pilha) { var t = Ui.Text("+ " + (grupo.Count - 1) + (grupo.Count == 2 ? " notificação" : " notificações"), 11.5, 150); t.Margin = new Thickness(0, 4, 0, 0); s.Children.Add(t); }
        g.Children.Add(s); var b = new Border { Child = g, Padding = new Thickness(12, 11, 12, 12), CornerRadius = new CornerRadius(22), Background = Ui.A(30), Margin = new Thickness(0, 0, 0, 8), Cursor = Cursors.Hand };
        b.MouseEnter += delegate { b.Background = Ui.A(48); x.Visibility = Visibility.Visible; h.Visibility = Visibility.Hidden; }; b.MouseLeave += delegate { b.Background = Ui.A(30); x.Visibility = Visibility.Hidden; h.Visibility = Visibility.Visible; };
        b.MouseLeftButtonUp += delegate { if (pilha) { abertos.Add(k); Desenhar(); return; } painel.Close2(); Island.Activate(a.App); }; return b;
    }
}
