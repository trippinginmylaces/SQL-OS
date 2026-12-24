// Dynamic Island: relogio, musica, notificacoes, volume e Caps Lock.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using Windows.Media.Control;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

// o compilador antigo nao sabe esperar operacoes do Windows moderno; isto ensina
static class Rt
{
    public static System.Runtime.CompilerServices.TaskAwaiter<T> GetAwaiter<T>(this Windows.Foundation.IAsyncOperation<T> op)
    {
        var s = new TaskCompletionSource<T>();
        op.Completed = delegate(Windows.Foundation.IAsyncOperation<T> o, Windows.Foundation.AsyncStatus st) { try { if (st == Windows.Foundation.AsyncStatus.Completed) s.TrySetResult(o.GetResults()); else s.TrySetException(new Exception("falhou")); } catch (Exception e) { s.TrySetException(e); } };
        return s.Task.GetAwaiter();
    }
}

partial class Island : Window
{
    const double WW = 530, HH = 290;
    public static Island Me;
    enum St { Idle, Music, Open, Note, Info }
    class Msg { public string App, Title, Body; public ImageSource Icone; }
    public string Titulo { get { return has ? title.Text : ""; } } public string Artista { get { return rawArtist; } } public bool Tocando { get { return has && playing; } } public Brush Capa { get { return art2.Background; } }
    public void Avisar(int glyph, string text) { Info(glyph, text, -1); infoUntil = DateTime.Now.AddSeconds(3); } Border sino;

    readonly CultureInfo pt = new CultureInfo("pt-BR");
    readonly Border pill = new Border(); readonly Dictionary<St, FrameworkElement> layer = new Dictionary<St, FrameworkElement>();
    readonly TextBlock clock = Ui.Text("", 13.5), mClock = Ui.Text("", 13), title = Ui.Text("", 15), artist = Ui.Text("", 12.5, 160), tNow = Ui.Text("", 11, 140), tEnd = Ui.Text("", 11, 140);
    readonly TextBlock nApp = Ui.Text("", 11.5, 150), nTitle = Ui.Text("", 14), nBody = Ui.Text("", 12.5, 190), iGlyph = Ui.Glyph(0xE995, 14), iText = Ui.Text("", 13), play = Ui.Glyph(0xE769, 20);
    readonly Border art1 = new Border(), art2 = new Border(), prog = new Border(), track = new Border(), iBar = new Border(), iTrack = new Border();
    readonly List<Rectangle> bars = new List<Rectangle>(); readonly Random rnd = new Random();
    readonly DispatcherTimer fast = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) }, eq = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(110) };
    readonly Queue<Msg> queue = new Queue<Msg>(); readonly HashSet<uint> seen = new HashSet<uint>(); readonly Stopwatch sw = Stopwatch.StartNew();

    St state = St.Idle; double w = 190, h = 26, vw, vh, last, screenW; bool animating, over, busyMedia, busyNotes, primed, playing, has, caps, ready; int beat;
    DateTime overAt, noteUntil, infoUntil; double vol = -1; bool muted; string song = "", rawArtist = "";
    TimeSpan pos, len; DateTimeOffset posAt, paradoEm; bool travou;   // travou = o player diz que toca, mas repete o mesmo ponto
    GlobalSystemMediaTransportControlsSessionManager mgr; GlobalSystemMediaTransportControlsSession ses; UserNotificationListener listener;

    [DllImport("user32.dll")] static extern short GetKeyState(int k);

    public Island()
    {
        Me = this; Title = "SQL OS Ilha"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = null; ShowInTaskbar = false; ShowActivated = false; Topmost = true; ResizeMode = ResizeMode.NoResize;
        Width = WW; Height = HH; Top = 0; Place();
        pill.BorderThickness = new Thickness(1); pill.HorizontalAlignment = HorizontalAlignment.Center; pill.VerticalAlignment = VerticalAlignment.Top;
        pill.Margin = new Thickness(0, 3, 0, 0); pill.ClipToBounds = true; pill.Cursor = Cursors.Hand;
        var g = new Grid { ClipToBounds = true }; pill.Child = g; Content = pill; shine = Vidro.Shine(g, 90); Build(g);
        pill.MouseEnter += delegate { over = true; overAt = DateTime.Now; Pick(); };
        pill.MouseLeave += delegate { over = false; Pick(); };
        pill.MouseLeftButtonDown += delegate { Click(); };
        pill.MouseWheel += delegate(object o, MouseWheelEventArgs e) { Volume.Set(Volume.Get() + (e.Delta > 0 ? .02 : -.02)); };
        SourceInitialized += delegate { Sys.Tool(this); caps = (GetKeyState(0x14) & 1) != 0; Skin(); Pick(); Start(); };
        fast.Tick += delegate { Tick(); }; fast.Start(); eq.Tick += delegate { Eq(); };
    }

    public void Quit() { fast.Stop(); eq.Stop(); }
    void Place() { screenW = SystemParameters.PrimaryScreenWidth; Left = Math.Round((screenW - WW) / 2); }

    // ---------- visual ----------
    void Build(Grid g)
    {
        clock.FontWeight = FontWeights.SemiBold; clock.HorizontalAlignment = HorizontalAlignment.Center; Add(g, St.Idle, clock, 190, 26);

        var m = new Grid(); art1.Width = art1.Height = 18; art1.CornerRadius = new CornerRadius(5); art1.HorizontalAlignment = HorizontalAlignment.Left; art1.Margin = new Thickness(6, 0, 0, 0); art1.VerticalAlignment = VerticalAlignment.Center;
        mClock.HorizontalAlignment = HorizontalAlignment.Right; mClock.Margin = new Thickness(0, 0, 38, 0); mClock.FontWeight = mText.FontWeight = FontWeights.SemiBold; mText.TextTrimming = TextTrimming.CharacterEllipsis; mText.TextAlignment = TextAlignment.Center; mText.Margin = new Thickness(32, 0, 82, 0); var e1 = EqBars(12); e1.HorizontalAlignment = HorizontalAlignment.Right; e1.Margin = new Thickness(0, 0, 10, 0);
        m.Children.Add(art1); m.Children.Add(mText); m.Children.Add(mClock); m.Children.Add(e1); Add(g, St.Music, m, 440, 26);

        var p = new Grid { Margin = new Thickness(18, 16, 18, 12) }; p.RowDefinitions.Add(new RowDefinition { Height = new GridLength(62) }); p.RowDefinitions.Add(lyRow); p.RowDefinitions.Add(new RowDefinition { Height = new GridLength(30) }); p.RowDefinitions.Add(new RowDefinition());
        art2.Width = art2.Height = 62; art2.CornerRadius = new CornerRadius(14); art2.HorizontalAlignment = HorizontalAlignment.Left; p.Children.Add(art2);
        var tx = new StackPanel { Margin = new Thickness(76, 0, 44, 0), VerticalAlignment = VerticalAlignment.Center }; title.FontWeight = FontWeights.SemiBold; title.TextTrimming = artist.TextTrimming = TextTrimming.CharacterEllipsis; artist.Margin = new Thickness(0, 4, 0, 0); tx.Children.Add(title); tx.Children.Add(artist); p.Children.Add(tx);
        var e2 = EqBars(22); e2.HorizontalAlignment = HorizontalAlignment.Right; p.Children.Add(e2);
        var line = new Grid(); line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) }); line.ColumnDefinitions.Add(new ColumnDefinition()); line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
        Bar(track, prog, 5); Grid.SetColumn(track, 1); Grid.SetColumn(tEnd, 2); tEnd.HorizontalAlignment = HorizontalAlignment.Right; line.Children.Add(tNow); line.Children.Add(track); line.Children.Add(tEnd); Grid.SetRow(line, 2); p.Children.Add(line);
        var ly = new StackPanel { VerticalAlignment = VerticalAlignment.Center, ClipToBounds = true }; foreach (TextBlock x in new[] { l1, l2, l3 }) { x.TextTrimming = TextTrimming.CharacterEllipsis; x.TextAlignment = TextAlignment.Center; x.Margin = new Thickness(0, 3, 0, 3); ly.Children.Add(x); } l2.FontWeight = FontWeights.SemiBold; Grid.SetRow(ly, 1); p.Children.Add(ly);
        var c = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Height = 34 }; Grid.SetRow(c, 3);
        c.Children.Add(Ctl(Ui.Glyph(0xE892, 16), delegate { if (ses != null) { var x = ses.TrySkipPreviousAsync(); } })); c.Children.Add(Ctl(play, delegate { if (ses != null) { var x = ses.TryTogglePlayPauseAsync(); } })); c.Children.Add(Ctl(Ui.Glyph(0xE893, 16), delegate { if (ses != null) { var x = ses.TrySkipNextAsync(); } }));
        p.Children.Add(c); Add(g, St.Open, p, 460, 162);

        var n = new Grid { Margin = new Thickness(14, 10, 18, 10) }; var bell = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(12), Background = Ui.A(30), Child = Ui.Glyph(0xEA8F, 18), HorizontalAlignment = HorizontalAlignment.Left }; sino = bell; n.Children.Add(bell);
        var ns = new StackPanel { Margin = new Thickness(54, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; nTitle.FontWeight = FontWeights.SemiBold; nTitle.TextTrimming = nBody.TextTrimming = TextTrimming.CharacterEllipsis; nBody.TextWrapping = TextWrapping.Wrap; nBody.MaxHeight = 34; ns.Children.Add(nApp); ns.Children.Add(nTitle); ns.Children.Add(nBody); n.Children.Add(ns); Add(g, St.Note, n, 400, 86);

        var i = new Grid { Margin = new Thickness(12, 0, 12, 0) }; iGlyph.HorizontalAlignment = HorizontalAlignment.Left; i.Children.Add(iGlyph); Bar(iTrack, iBar, 4); iTrack.Margin = new Thickness(28, 0, 46, 0); i.Children.Add(iTrack); iText.HorizontalAlignment = HorizontalAlignment.Right; i.Children.Add(iText); Add(g, St.Info, i, 250, 26);
    }

    void Add(Grid g, St s, FrameworkElement e, double ww, double hh)
    {
        var b = new Grid { Width = ww - 2, Height = hh - 2, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Opacity = 0, Visibility = Visibility.Hidden, Tag = new Size(ww, hh) };
        b.Children.Add(e); layer[s] = b; g.Children.Add(b);
    }

    static void Bar(Border t, Border f, double hh) { t.Height = f.Height = hh; t.CornerRadius = f.CornerRadius = new CornerRadius(hh / 2); t.Background = Ui.A(50); f.Background = Brushes.WhiteSmoke; f.HorizontalAlignment = HorizontalAlignment.Left; f.Width = 0; t.Child = f; t.VerticalAlignment = VerticalAlignment.Center; }

    static Border Ctl(TextBlock gl, Action a) { var b = Ui.Button(gl, a, null, 16); b.Width = 52; b.Height = 34; b.Margin = new Thickness(6, 0, 6, 0); return b; }

    StackPanel EqBars(double hh)
    {
        var s = new StackPanel { Orientation = Orientation.Horizontal, Height = hh, VerticalAlignment = VerticalAlignment.Center };
        for (int i = 0; i < 4; i++) { var r = new Rectangle { Width = hh > 15 ? 4 : 2.5, Height = 3, RadiusX = 1.5, RadiusY = 1.5, Fill = Brushes.WhiteSmoke, Margin = new Thickness(1.2, 0, 1.2, 0), VerticalAlignment = VerticalAlignment.Center, Tag = hh }; bars.Add(r); s.Children.Add(r); }
        return s;
    }

    void Eq() { foreach (Rectangle r in bars) { double m = (double)r.Tag; r.Height = playing ? Math.Max(3, r.Height * .35 + (3 + rnd.NextDouble() * (m - 3)) * .65) : 3; } if (!playing) eq.Stop(); }

    // ---------- estado e animacao ----------
    void Pick()
    {
        DateTime n = DateTime.Now; St s;
        if (n < noteUntil) s = St.Note;
        else if (n < infoUntil) s = St.Info;
        else if (has && over && (state == St.Open || (n - overAt).TotalMilliseconds > 220)) s = St.Open;
        else s = has && playing ? St.Music : St.Idle;
        if (s != state) { state = s; }
        Animate();
    }

    void Animate() { if (animating) return; animating = true; last = sw.Elapsed.TotalSeconds; CompositionTarget.Rendering += Frame; }

    void Frame(object o, EventArgs e)
    {
        double now = sw.Elapsed.TotalSeconds, dt = Math.Min(.03, now - last); if (dt <= 0) return; last = now;
        var t = (Size)layer[state].Tag; bool busy = false;
        for (int i = 0; i < 2; i++) { double d = dt / 2; vw += ((t.Width - w) * 300 - vw * 27) * d; w += vw * d; vh += ((t.Height - h) * 300 - vh * 27) * d; h += vh * d; }
        if (Math.Abs(t.Width - w) > .3 || Math.Abs(vw) > 3 || Math.Abs(t.Height - h) > .3 || Math.Abs(vh) > 3) busy = true; else { w = t.Width; h = t.Height; vw = vh = 0; }
        foreach (var k in layer)
        {
            double a = k.Key == state ? 1 : 0, c = k.Value.Opacity; c += (a - c) * Math.Min(1, dt * (a > 0 ? 11 : 24));
            if (Math.Abs(a - c) < .02) c = a; else busy = true;
            k.Value.Opacity = c; k.Value.Visibility = c > 0 ? Visibility.Visible : Visibility.Hidden;
        }
        Apply(); if (!busy) { CompositionTarget.Rendering -= Frame; animating = false; }
    }

    void Apply() { pill.Width = Math.Max(60, w); pill.Height = Math.Max(20, h); double r = Math.Min(h / 2, 30); pill.CornerRadius = new CornerRadius(r); if (pill.Background != null) pill.Background.Opacity = Vidro.Modo == "preta" ? 1 : .55 + .4 * Math.Max(0, Math.Min(1, (h - 26) / 50));
        ((Grid)pill.Child).Clip = new RectangleGeometry(new Rect(0, 0, Math.Max(1, pill.Width - 2), Math.Max(1, pill.Height - 2)), Math.Max(0, r - 1), Math.Max(0, r - 1)); }

    void Tick()
    {
        if (screenW != SystemParameters.PrimaryScreenWidth) Place();
        bool full = Sys.IsFull(Native.GetForegroundWindow()) || TopBar.TrayOpen; Visibility v = full ? Visibility.Hidden : Visibility.Visible;
        if (Visibility != v) { Visibility = v; if (!full) Native.SetWindowPos(new System.Windows.Interop.WindowInteropHelper(this).Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13); }
        DateTime n = DateTime.Now; string d = n.ToString("ddd", pt).TrimEnd('.');
        clock.Text = char.ToUpper(d[0]) + d.Substring(1) + ", " + n.ToString("d 'de' MMM", pt).TrimEnd('.') + "   " + n.ToString("HH:mm"); mClock.Text = n.ToString("HH:mm"); if (has && playing || state == St.Open) LyricTick(); if (beat % 45 == 20 && !full) Vidro.Pass(shine, w, 1.5);
        bool c = (GetKeyState(0x14) & 1) != 0; if (c != caps) { caps = c; Info(0xE84B, "Caps Lock " + (c ? "ligado" : "desligado"), -1); }
        if (beat % 2 == 0)
        {
            double x = Volume.Get(); bool m = Volume.Muted();
            if (vol >= 0 && (Math.Abs(x - vol) > .004 || m != muted)) Info(m ? 0xE74F : x < .34 ? 0xE993 : x < .67 ? 0xE994 : 0xE995, m ? "Mudo" : Math.Round(x * 100) + "%", m ? 0 : x);
            vol = x; muted = m;
        }
        if (beat % 5 == 0) { Media(); if (state == St.Open) Progress(); }
        if (beat % 5 == 2) Agora.Tick(has ? title.Text : "", has ? rawArtist : "", ses != null && Lyrics.Allowed(ses.SourceAppUserModelId), has && playing && !travou, Now().TotalSeconds, len.TotalSeconds);
        if (beat % 7 == 0) Notes();
        beat++;
        if (n > noteUntil && queue.Count > 0) Next();
        Pick();
    }

    void Info(int glyph, string text, double bar)
    {
        iGlyph.Text = ((char)glyph).ToString(); iText.Text = text; iTrack.Visibility = bar < 0 ? Visibility.Hidden : Visibility.Visible; iBar.Width = Math.Max(0, bar) * 150; infoUntil = DateTime.Now.AddSeconds(1.6); Pick();
    }

    void Click()
    {
        if (state == St.Note) { noteUntil = DateTime.MinValue; Activate(nApp.Text); return; }
        if (state == St.Open) return;
        if (has) { overAt = DateTime.MinValue; over = true; Pick(); } else TopBar.Me.ShowCalendar();
    }

    internal static void Activate(string app)
    {
        foreach (var k in Sys.AppWindows()) if (Sys.NameOf(k.Key).IndexOf(app, StringComparison.OrdinalIgnoreCase) >= 0 || Native.TitleOf(k.Key).IndexOf(app, StringComparison.OrdinalIgnoreCase) >= 0) { Sys.Focus(k.Key); return; }
        Sys.Open("ms-actioncenter:", "");
    }

    // ---------- musica ----------
    async void Start()
    {
        try { mgr = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync(); } catch { }
        try { listener = UserNotificationListener.Current; if (await listener.RequestAccessAsync() != UserNotificationListenerAccessStatus.Allowed) listener = null; } catch { listener = null; }
        ready = true; if (listener != null) Banners.AllOff();
    }

    async void Media()
    {
        if (!ready || mgr == null || busyMedia) return; busyMedia = true;
        try
        {
            GlobalSystemMediaTransportControlsSession s = null;
            foreach (var x in mgr.GetSessions()) if (x.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing) { s = x; break; }
            if (s == null) s = mgr.GetCurrentSession(); ses = s;
            if (s == null) { has = playing = false; if (song != "") { song = ""; SetCover(null); FindLyrics(false); } return; }
            playing = s.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            if (playing && !eq.IsEnabled) eq.Start(); play.Text = ((char)(playing ? 0xE769 : 0xE768)).ToString();
            var tl = s.GetTimelineProperties(); if (!playing || Math.Abs((tl.Position - pos).TotalSeconds) > .05 || paradoEm.Year < 2000) { travou = false; paradoEm = tl.LastUpdatedTime; } else if ((tl.LastUpdatedTime - paradoEm).TotalSeconds > 3) travou = true; pos = tl.Position; len = tl.EndTime - tl.StartTime; posAt = tl.LastUpdatedTime;
            var p = await s.TryGetMediaPropertiesAsync(); has = !string.IsNullOrEmpty(p.Title);
            string id = p.Title + "|" + p.Artist + "|" + (p.Thumbnail != null); if (id == song) return; song = id;
            title.Text = p.Title; rawArtist = p.Artist ?? ""; artist.Text = rawArtist + (string.IsNullOrEmpty(p.AlbumTitle) || p.AlbumTitle == p.Title ? "" : "  ·  " + p.AlbumTitle); ImageSource im = null;
            if (p.Thumbnail != null)
                using (var st = await p.Thumbnail.OpenReadAsync()) using (var ms = new MemoryStream())
                { var rd = new Windows.Storage.Streams.DataReader(st.GetInputStreamAt(0)); uint got = await (Windows.Foundation.IAsyncOperation<uint>)rd.LoadAsync((uint)st.Size); var by = new byte[got]; rd.ReadBytes(by); ms.Write(by, 0, by.Length); ms.Position = 0; var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelWidth = 160; b.StreamSource = ms; b.EndInit(); b.Freeze(); im = b; }
            Brush br = im == null ? (Brush)Ui.A(40) : new ImageBrush(im) { Stretch = Stretch.UniformToFill }; art1.Background = br; art2.Background = br;
            var ac = new SolidColorBrush(im == null ? Colors.WhiteSmoke : Accent((BitmapSource)im)); foreach (Rectangle r in bars) r.Fill = ac; prog.Background = ac; SetCover((BitmapSource)im); FindLyrics(false);
        }
        catch { ses = null; has = playing = false; }
        finally { busyMedia = false; }
    }

    // cor viva da capa, clareada para aparecer no preto
    internal static Color Accent(BitmapSource s)
    {
        var f = new FormatConvertedBitmap(new TransformedBitmap(s, new ScaleTransform(16.0 / s.PixelWidth, 16.0 / s.PixelHeight)), PixelFormats.Bgra32, null, 0);
        int st = f.PixelWidth * 4; var p = new byte[st * f.PixelHeight]; f.CopyPixels(p, st, 0); double r = 0, g = 0, b = 0, t = 0;
        for (int i = 0; i + 3 < p.Length; i += 4) { double mx = Math.Max(p[i], Math.Max(p[i + 1], p[i + 2])), mn = Math.Min(p[i], Math.Min(p[i + 1], p[i + 2])), k = (mx - mn) * mx / 255 + 1; b += p[i] * k; g += p[i + 1] * k; r += p[i + 2] * k; t += k; }
        r /= t; g /= t; b /= t; double m = Math.Max(r, Math.Max(g, b)); if (m < 1) return Colors.WhiteSmoke; double z = 235 / m;
        return Color.FromRgb((byte)Math.Min(255, r * z), (byte)Math.Min(255, g * z), (byte)Math.Min(255, b * z));
    }

    void Progress()
    {
        TimeSpan p = Now();
        bool ok = len.TotalSeconds > 1; tNow.Text = ok ? Fmt(p) : ""; tEnd.Text = ok ? Fmt(len) : ""; prog.Width = ok ? track.ActualWidth * p.TotalSeconds / len.TotalSeconds : 0;
    }
    static string Fmt(TimeSpan t) { return t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss"); }

    // ---------- notificacoes ----------
    async void Notes()
    {
        if (!ready || listener == null || busyNotes) return; busyNotes = true;
        try
        {
            var all = await listener.GetNotificationsAsync(NotificationKinds.Toast); var now = new HashSet<uint>();
            foreach (UserNotification n in all)
            {
                if (n.CreationTime > Avisos.Ultima) Avisos.Ultima = n.CreationTime;
                now.Add(n.Id); if (!seen.Add(n.Id) || !primed) continue;
                var m = new Msg { App = "Notificação", Title = "", Body = "" };
                try { m.App = n.AppInfo.DisplayInfo.DisplayName; Banners.Off(n.AppInfo.AppUserModelId); } catch { }
                try { var b = n.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric); var t = b.GetTextElements().Select(x => x.Text).ToList(); if (t.Count > 0) m.Title = t[0]; m.Body = string.Join(" ", t.Skip(1).ToArray()); } catch { }
                if (Avisos.Quieto) continue; try { m.Icone = await Avisos.Icone(n.AppInfo); } catch { } if (queue.Count < 5) queue.Enqueue(m);
            }
            seen.IntersectWith(now); primed = true;
        }
        catch { }
        finally { busyNotes = false; }
    }

    void Next()
    {
        Msg m = queue.Dequeue(); sino.Background = m.Icone == null ? Tema.Forte : new ImageBrush(m.Icone) { Stretch = Stretch.Uniform }; ((TextBlock)sino.Child).Foreground = Tema.Sobre; sino.Child.Visibility = m.Icone == null ? Visibility.Visible : Visibility.Hidden; nApp.Text = m.App; nTitle.Text = m.Title; nBody.Text = m.Body.Replace("\r", " ").Replace("\n", " "); nBody.Visibility = m.Body.Length > 0 ? Visibility.Visible : Visibility.Collapsed; noteUntil = DateTime.Now.AddSeconds(5);
    }
}

// Desliga so o aviso do canto do Windows enquanto a ilha esta aberta (a central de notificacoes continua recebendo) e devolve ao sair.
static class Banners
{
    const string K = @"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings";
    static string F { get { return Casa.Arq("avisos.txt"); } }
    static readonly HashSet<string> done = new HashSet<string>();

    public static void Off(string id)
    {
        if (string.IsNullOrEmpty(id) || !done.Add(id)) return;
        if (id.IndexOf("Defender", StringComparison.OrdinalIgnoreCase) >= 0 || id.IndexOf("Security", StringComparison.OrdinalIgnoreCase) >= 0) return;   // avisos de seguranca nunca sao silenciados
        try
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(K + "\\" + id))
            {
                if (k == null) return; object v = k.GetValue("ShowBanner"); if (v is int && (int)v == 0) return;
                File.AppendAllText(F, id + "|" + (v is int ? v.ToString() : "") + "\r\n"); k.SetValue("ShowBanner", 0, RegistryValueKind.DWord);
            }
        }
        catch { }
    }
    public static void AllOff()
    {
        try { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(K)) if (k != null) foreach (string n in Sub(k, "")) Off(n); } catch { }
    }
    static IEnumerable<string> Sub(RegistryKey k, string p) { foreach (string n in k.GetSubKeyNames()) { yield return p + n; using (RegistryKey c = k.OpenSubKey(n)) if (c != null) foreach (string x in Sub(c, p + n + "\\")) yield return x; } }
    public static void Restore()
    {
        if (!File.Exists(F)) return;
        try
        {
            foreach (string l in File.ReadAllLines(F))
            {
                int i = l.LastIndexOf('|'); if (i < 1) continue;
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(K + "\\" + l.Substring(0, i), true)) { if (k == null) continue; int v; if (int.TryParse(l.Substring(i + 1), out v)) k.SetValue("ShowBanner", v, RegistryValueKind.DWord); else k.DeleteValue("ShowBanner", false); }
            }
            File.Delete(F);
        }
        catch { }
    }
}

// Abertura estilo iOS: o app cresce a partir do icone na dock.
static class OpenFx
{
    public static void Play(Rect from, Rect to, UIElement icon, Action reveal)
    {
        Rect all = Rect.Union(from, to); var cv = new Canvas { IsHitTestVisible = false };
        var card = new Border { Background = new LinearGradientBrush(Color.FromRgb(46, 46, 46), Color.FromRgb(20, 20, 20), 90), BorderBrush = Ui.A(40), BorderThickness = new Thickness(1), Child = new Viewbox { Child = icon, Width = 40, Height = 40 } }; cv.Children.Add(card);
        var win = new Window { WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = null, ShowInTaskbar = false, ShowActivated = false, Topmost = true, ResizeMode = ResizeMode.NoResize, IsHitTestVisible = false, Left = all.X, Top = all.Y, Width = all.Width, Height = all.Height, Content = cv, Title = "SQL OS Fx" };
        win.SourceInitialized += delegate { Sys.Tool(win); IntPtr h = new System.Windows.Interop.WindowInteropHelper(win).Handle; Native.SetWindowLong(h, -20, Native.GetWindowLong(h, -20) | 0x20); };
        var t = Stopwatch.StartNew(); EventHandler f = null; double D = reveal == null ? 260 : 340;
        Action<double> set = delegate(double p)
        {
            double e = 1 - Math.Pow(1 - p, 4); card.Width = from.Width + (to.Width - from.Width) * e; card.Height = from.Height + (to.Height - from.Height) * e;
            Canvas.SetLeft(card, from.X + (to.X - from.X) * e - all.X); Canvas.SetTop(card, from.Y + (to.Y - from.Y) * e - all.Y); card.CornerRadius = new CornerRadius(14 - 8 * e); ((Viewbox)card.Child).Width = ((Viewbox)card.Child).Height = 38 + 50 * e;
        };
        f = delegate
        {
            double ms = t.Elapsed.TotalMilliseconds; set(Math.Min(1, ms / D)); if (ms > D * .74) { card.Opacity = Math.Max(0, 1 - (ms - D * .74) / 170); if (reveal != null) { reveal(); reveal = null; } }
            if (ms > D * .74 + 170) { CompositionTarget.Rendering -= f; win.Close(); }
        };
        set(0); win.Show(); CompositionTarget.Rendering += f;
    }
}
