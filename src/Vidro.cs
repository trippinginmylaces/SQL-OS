// Vidro da barra de cima e da ilha: desfoque, cores, reflexo que passa e letra da musica.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

static class Vidro
{
    [StructLayout(LayoutKind.Sequential)] struct ACCENT { public int state, flags; public uint color; public int anim; }
    [StructLayout(LayoutKind.Sequential)] struct DATA { public int attr; public IntPtr p; public int size; }
    [DllImport("user32.dll")] static extern int SetWindowCompositionAttribute(IntPtr h, ref DATA d);

    public static readonly string[] Cores = { "Da cor da música|musica", "Da cor dos ícones|icone", "Vidro puro|vidro", "Colorida|arcoiris", "Preta|preta" };
    public static string Modo { get { return Sys.Val("topo_cor", "musica"); } }

    // desfoca o que esta atras da janela
    public static void Blur(Window w, bool on)
    {
        var a = new ACCENT { state = on ? 4 : 0, color = 0x01000000 }; IntPtr p = Marshal.AllocHGlobal(Marshal.SizeOf(a));
        try { Marshal.StructureToPtr(a, p, false); var d = new DATA { attr = 19, p = p, size = Marshal.SizeOf(a) }; SetWindowCompositionAttribute(new WindowInteropHelper(w).Handle, ref d); } finally { Marshal.FreeHGlobal(p); }
    }

    public static Color Tint()
    {
        string m = Modo; if (m == "vidro" || m == "preta") return Color.FromRgb(120, 120, 120);
        if (m == "musica" && Island.Me != null && Island.Me.Cover != null) return Island.Me.Cover.Value;
        return Dock.UsaCor ? Dock.Hex(Sys.Val("icone", "#F2F2F7"), Colors.Gray) : Color.FromRgb(132, 132, 140);
    }

    static Color At(Color c, byte a) { return Color.FromArgb(a, c.R, c.G, c.B); }

    public static Brush BarFill()
    {
        if (Modo == "preta") return new LinearGradientBrush(Color.FromArgb(225, 14, 14, 14), Color.FromArgb(205, 22, 22, 22), 90);
        var b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
        if (Modo == "arcoiris") { for (int i = 0; i <= 6; i++) b.GradientStops.Add(new GradientStop(At(Dock.Mix(Dock.Hue(i * 52), Colors.Black, .38), 160), i / 6.0)); return b; }
        Color c = Tint(), dark = Dock.Mix(c, Colors.Black, .66), mid = Dock.Mix(c, Colors.Black, .3);
        b.GradientStops.Add(new GradientStop(At(mid, 150), 0)); b.GradientStops.Add(new GradientStop(At(dark, 120), .3)); b.GradientStops.Add(new GradientStop(At(mid, 140), .5)); b.GradientStops.Add(new GradientStop(At(dark, 120), .7)); b.GradientStops.Add(new GradientStop(At(mid, 150), 1));
        return b;
    }

    public static Brush PillFill()
    {
        if (Modo == "preta") return new SolidColorBrush(Colors.Black);
        if (Modo == "arcoiris") { var b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, .4) }; for (int i = 0; i <= 4; i++) b.GradientStops.Add(new GradientStop(Dock.Mix(Dock.Hue(190 + i * 45), Colors.Black, .58), i / 4.0)); return b; }
        Color c = Tint(); return new LinearGradientBrush(Dock.Mix(c, Colors.Black, .5), Dock.Mix(c, Colors.Black, .8), 60);
    }

    // capa da musica bem borrada e escurecida, para servir de fundo
    public static Brush Blurred(BitmapSource s)
    {
        const int N = 12; var f = new FormatConvertedBitmap(new TransformedBitmap(s, new ScaleTransform((double)N / s.PixelWidth, (double)N / s.PixelHeight)), PixelFormats.Bgra32, null, 0);
        int w = f.PixelWidth, h = f.PixelHeight, st = w * 4; var p = new byte[st * h]; f.CopyPixels(p, st, 0);
        for (int pass = 0; pass < 3; pass++)
        {
            var q = new byte[p.Length];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) for (int k = 0; k < 4; k++)
            { int sum = 0, n = 0; for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) { int yy = y + dy, xx = x + dx; if (yy < 0 || xx < 0 || yy >= h || xx >= w) continue; sum += p[yy * st + xx * 4 + k]; n++; } q[y * st + x * 4 + k] = (byte)(sum / n); }
            p = q;
        }
        for (int i = 0; i < p.Length; i += 4) { double l = (p[i] * .114 + p[i + 1] * .587 + p[i + 2] * .299), z = l > 95 ? 95 / l * .8 : .8; for (int k = 0; k < 3; k++) p[i + k] = (byte)(p[i + k] * z); p[i + 3] = 255; }
        var r = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, p, st); r.Freeze(); var br = new ImageBrush(r) { Stretch = Stretch.UniformToFill }; RenderOptions.SetBitmapScalingMode(br, BitmapScalingMode.HighQuality); return br;
    }

    // ---------- reflexo de luz que atravessa o vidro ----------
    public static Rectangle Shine(Grid g, double w)
    {
        var b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
        b.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 0)); b.GradientStops.Add(new GradientStop(Color.FromArgb(74, 255, 255, 255), .5)); b.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 1));
        var t = new TransformGroup(); t.Children.Add(new SkewTransform(-22, 0)); t.Children.Add(new TranslateTransform(-w * 3, 0));
        var r = new Rectangle { Width = w, HorizontalAlignment = HorizontalAlignment.Left, Fill = b, IsHitTestVisible = false, RenderTransform = t }; g.Children.Add(r); return r;
    }
    public static void Pass(Rectangle r, double w, double sec)
    {
        if (Modo == "preta") return; var a = new DoubleAnimation(-r.Width * 1.6, w + r.Width, TimeSpan.FromSeconds(sec)) { EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }, FillBehavior = FillBehavior.Stop };
        Timeline.SetDesiredFrameRate(a, 40); ((TransformGroup)r.RenderTransform).Children[1].BeginAnimation(TranslateTransform.XProperty, a);
    }
}

// Letra sincronizada, do servico aberto lrclib.net. So o nome da musica e do artista sao enviados.
static class Lyrics
{
    public class Line { public double At; public string Text; }
    static readonly string[] web = { "chrome", "brave", "edge", "firefox", "opera", "vivaldi", "browser" };

    public static bool Allowed(string source)
    {
        string o = Sys.Val("letra", "apps"); if (o == "nao") return false; if (o == "todos") return true;
        string s = (source ?? "").ToLowerInvariant(); foreach (string x in web) if (s.Contains(x)) return false; return true;
    }

    static readonly Dictionary<string, List<Line>> cache = new Dictionary<string, List<Line>>();
    public static async Task<List<Line>> Get(string title, string artist, double len)
    {
        string key = title + "|" + artist + "|" + Math.Round(len); List<Line> l; if (cache.TryGetValue(key, out l)) return l;
        l = await Task.Run(() => Fetch(title, artist, len)); if (l != null) cache[key] = l; return l;
    }

    static List<Line> Fetch(string title, string artist, double len)
    {
        try
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            string t = Regex.Replace(title, @"[\(\[][^\)\]]*(official|oficial|video|vídeo|audio|áudio|lyric|letra|clipe|remaster|visualizer)[^\)\]]*[\)\]]", "", RegexOptions.IgnoreCase); t = Regex.Replace(t, @"\s+-\s+[^-]*remaster.*$", "", RegexOptions.IgnoreCase).Trim();
            string js; using (var c = new WebClient { Encoding = System.Text.Encoding.UTF8 }) { c.Headers[HttpRequestHeader.UserAgent] = "SQLOS/1.1"; js = c.DownloadString("https://lrclib.net/api/search?track_name=" + Uri.EscapeDataString(t) + "&artist_name=" + Uri.EscapeDataString(artist)); }
            var all = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = 20000000 }.Deserialize<List<Dictionary<string, object>>>(js); string best = null; double bd = len > 1 ? 6 : 1e9;
            foreach (var r in all)
            {
                object s, d; if (!r.TryGetValue("syncedLyrics", out s) || string.IsNullOrEmpty(s as string)) continue;
                double df = r.TryGetValue("duration", out d) && d != null && len > 1 ? Math.Abs(Convert.ToDouble(d, CultureInfo.InvariantCulture) - len) : 0; if (df < bd) { bd = df; best = (string)s; }
            }
            return best == null ? new List<Line>() : Parse(best);
        }
        catch { return null; }   // sem internet: tenta de novo na proxima vez
    }

    static List<Line> Parse(string s)
    {
        var o = new List<Line>();
        foreach (string raw in s.Split('\n'))
        {
            var m = Regex.Matches(raw, @"\[(\d+):(\d+(?:\.\d+)?)\]"); if (m.Count == 0) continue; string tx = Regex.Replace(raw, @"\[[^\]]*\]|<[^>]*>", "").Trim();
            foreach (Match x in m) o.Add(new Line { At = int.Parse(x.Groups[1].Value) * 60 + double.Parse(x.Groups[2].Value, CultureInfo.InvariantCulture), Text = tx.Length == 0 ? "♪" : tx });
        }
        o.Sort((a, b) => a.At.CompareTo(b.At)); return o;
    }
}

partial class Island
{
    readonly TextBlock mText = Ui.Text("", 13), l1 = Ui.Text("", 12.5, 110), l2 = Ui.Text("", 16), l3 = Ui.Text("", 12.5, 140);
    readonly RowDefinition lyRow = new RowDefinition { Height = new GridLength(0) }; Rectangle shine; Brush coverFill;
    List<Lyrics.Line> lines; string lyKey = ""; int lyAt = -2;
    public Color? Cover;

    TimeSpan Now()
    {
        TimeSpan p = pos; if (playing && !travou && posAt.Year > 2000) p += DateTimeOffset.Now - posAt; if (len.TotalSeconds > 1 && p > len) p = len; return p < TimeSpan.Zero ? TimeSpan.Zero : p;
    }

    public void Skin()
    {
        if (Dock.Mexendo) return;   // a troca suave termina e pinta de novo
        pill.Background = (Vidro.Modo == "musica" && coverFill != null && has ? coverFill : Vidro.PillFill()).Clone(); pill.BorderBrush = new LinearGradientBrush(Color.FromArgb(130, 255, 255, 255), Color.FromArgb(28, 255, 255, 255), 90);
        Apply(); if (TopBar.Me != null) TopBar.Me.Paint();
    }

    void SetCover(BitmapSource im) { if (im == null) { Cover = null; coverFill = null; } else
        {
            Color a = Accent(im); bool grey = Math.Max(a.R, Math.Max(a.G, a.B)) - Math.Min(a.R, Math.Min(a.G, a.B)) < 34;   // capa preto e branco: fica a cor dos icones
            Cover = grey ? (Color?)null : a; coverFill = grey ? null : Vidro.Blurred(im);
        } Skin(); }

    public async void FindLyrics(bool force)
    {
        string t = title.Text, a = rawArtist; string k = t + "|" + a; if (!force && k == lyKey) return; lyKey = k; lines = null; lyAt = -2; ShowLyrics();
        try
        {
            if (!has || t.Length == 0 || string.IsNullOrEmpty(a) || ses == null || !Lyrics.Allowed(ses.SourceAppUserModelId)) return;
            await Task.Delay(1200); if (k != lyKey) return;   // espera a duracao certa e ignora musica pulada
            var l = await Lyrics.Get(t, a, len.TotalSeconds); if (k != lyKey || l == null || l.Count == 0) return; lines = l; lyAt = -2; ShowLyrics();
        }
        catch { }
    }

    void ShowLyrics()
    {
        bool on = lines != null; lyRow.Height = new GridLength(on ? 84 : 0); var s = new Size(460, on ? 246 : 162); var b = layer[St.Open]; b.Tag = s; b.Height = s.Height - 2; LyricTick();
        if (state == St.Open) Animate();
    }

    void LyricTick()
    {
        if (!has) return; string head = title.Text + (string.IsNullOrEmpty(rawArtist) ? "" : "  ·  " + rawArtist);
        if (lines == null) { if (mText.Text != head) mText.Text = head; return; }
        double p = Now().TotalSeconds + .15; int i = -1; while (i + 1 < lines.Count && lines[i + 1].At <= p) i++;
        if (i == lyAt) return; lyAt = i; Func<int, string> at = delegate(int n) { return n >= 0 && n < lines.Count ? lines[n].Text : ""; };
        l1.Text = at(i - 1); l2.Text = i < 0 ? "♪" : at(i); l3.Text = at(i + 1); mText.Text = i < 0 ? head : at(i);
        var fade = new DoubleAnimation(.15, 1, TimeSpan.FromMilliseconds(260)); l2.BeginAnimation(OpacityProperty, fade); mText.BeginAnimation(OpacityProperty, fade);
    }
}
