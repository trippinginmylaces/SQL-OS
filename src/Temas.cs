// Visual da dock no estilo do iOS: icones que preenchem a forma arredondada, vidro fosco e temas.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

partial class Dock
{
    // ---------- escolhas ----------
    static readonly string[] Estilos = { "Mangá (preto e branco)|manga", "Colorido (padrão do iOS)|cor", "Escuro|escuro", "Vidro|vidro", "Tingido|tingido", "Cor única|solido", "Branco com desenho colorido|claro" };
    static readonly string[] Cores = { "Branco|#F2F2F7", "Rosa|#FF9EBF", "Vermelho|#FF7B73", "Pêssego|#FFB38A", "Amarelo|#FFD66B", "Menta|#86DDBB", "Azul|#7DB8FF", "Lilás|#B9A3FF", "Grafite|#6E6E78" };
    // nome | cor | estilo | cor da barra
    static readonly string[] Temas = { "iOS|#F2F2F7|cor|branca", "iOS escuro|#F2F2F7|escuro|preta", "Vidro|#F2F2F7|vidro|branca", "Preto e branco|#F2F2F7|tingido|preta", "Rosa|#FF9EBF|solido|icone", "Azul|#7DB8FF|solido|icone", "Lilás|#B9A3FF|solido|icone", "Menta|#86DDBB|solido|icone", "Pêssego|#FFB38A|solido|icone", "Grafite|#6E6E78|solido|preta", "Mangá|#F2F2F7|manga|preta|vidro", "Rosa 3D (com papel de parede)|#FF1D65|claro|branca|icone|rosa", "Fogo (com papel de parede)|#FF7A2A|tingido|preta|icone|fogo" };

    internal static string Estilo { get { return Sys.Val("estilo", "cor"); } }
    static Color Tinta { get { return Hex(Sys.Val("icone", "#F2F2F7"), Color.FromRgb(242, 242, 247)); } }
    internal static bool UsaCor { get { return Colore && Sat(Tinta) > 20; } }

    internal static Color Hex(string s, Color def) { try { return s.StartsWith("#") ? (Color)ColorConverter.ConvertFromString(s) : def; } catch { return def; } }
    internal static Color Hue(double h)
    {
        h = (h % 360 + 360) % 360 / 60; double x = 1 - Math.Abs(h % 2 - 1), r = 0, g = 0, b = 0;
        if (h < 1) { r = 1; g = x; } else if (h < 2) { r = x; g = 1; } else if (h < 3) { g = 1; b = x; } else if (h < 4) { g = x; b = 1; } else if (h < 5) { r = x; b = 1; } else { r = 1; b = x; }
        return Color.FromRgb((byte)(60 + 195 * r), (byte)(60 + 195 * g), (byte)(60 + 195 * b));
    }
    internal static Color Mix(Color a, Color b, double t) { return Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t)); }
    static int Sat(Color c) { return Math.Max(c.R, Math.Max(c.G, c.B)) - Math.Min(c.R, Math.Min(c.G, c.B)); }
    static double Lum(Color c) { return (c.R * .299 + c.G * .587 + c.B * .114) / 255; }
    static Color At(byte a, Color c) { return Color.FromArgb(a, c.R, c.G, c.B); }

    // ---------- icones ----------
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, BitmapSource> raws = new System.Collections.Concurrent.ConcurrentDictionary<string, BitmapSource>();
    internal static BitmapSource Raw(string file)
    {
        BitmapSource c; if (raws.TryGetValue(file, out c)) return c; var h = new IntPtr[1]; var id = new uint[1];
        try
        {
            if (Native.PrivateExtractIcons(file, 0, 256, 256, h, id, 1, 0) == 0 || h[0] == IntPtr.Zero) return null;
            BitmapSource b = Imaging.CreateBitmapSourceFromHIcon(h[0], Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            b = new FormatConvertedBitmap(b, PixelFormats.Bgra32, null, 0); b.Freeze(); return raws[file] = b;
        }
        catch { return null; }
        finally { if (h[0] != IntPtr.Zero) Native.DestroyIcon(h[0]); }
    }

    // preto e branco, usado no Alt+Tab
    internal static ImageSource IconOf(string file)
    {
        BitmapSource b = Raw(file); if (b == null) return null; int w = b.PixelWidth, hh = b.PixelHeight, st = w * 4; var px = new byte[st * hh]; b.CopyPixels(px, st, 0);
        for (int i = 0; i < px.Length; i += 4) { double l = (px[i] * .114 + px[i + 1] * .587 + px[i + 2] * .299) / 255.0; l = Math.Min(1, .10 + Math.Pow(l, .75) * .95); px[i] = px[i + 1] = px[i + 2] = (byte)(l * 255); }
        var r = BitmapSource.Create(w, hh, 96, 96, PixelFormats.Bgra32, null, px, st); r.Freeze(); return r;
    }
    ImageSource Picture(Item it) { return Raw(it.IconFile); }

    // o que da para saber do icone: recorte, se ele e um bloco cheio, a cor da borda e o desenho separado do fundo
    class Art { public readonly Dictionary<Color, BitmapSource> Inks = new Dictionary<Color, BitmapSource>(); public BitmapSource Grey; public BitmapSource Pic; public bool Full; public Color Top, Bot; public byte[] Mask; public int W, H, MW, MH; }
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Art> arts = new System.Collections.Concurrent.ConcurrentDictionary<string, Art>();
    static Art ArtOf(string file)
    {
        Art a; if (arts.TryGetValue(file, out a)) return a; BitmapSource b = Raw(file); if (b == null) return null;
        int W = b.PixelWidth, H = b.PixelHeight, st = W * 4; var p = new byte[st * H]; b.CopyPixels(p, st, 0); int x0 = W, y0 = H, x1 = -1, y1 = -1;
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) if (p[y * st + x * 4 + 3] > 60) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
        if (x1 < 0) return null; a = new Art { W = x1 - x0 + 1, H = y1 - y0 + 1 }; int w = a.W, h = a.H; var cr = new CroppedBitmap(b, new Int32Rect(x0, y0, w, h)); cr.Freeze(); a.Pic = cr;
        Func<int, int, int> al = delegate(int x, int y) { return x < 0 || y < 0 || x >= w || y >= h ? 0 : p[(y + y0) * st + (x + x0) * 4 + 3]; };
        int n = 0, near = Math.Max(2, w / 36), far = Math.Max(4, w / 14); var sum = new double[2, 4];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            if (al(x, y) > 200) n++; else continue;
            if (al(x - near, y) < 200 || al(x + near, y) < 200 || al(x, y - near) < 200 || al(x, y + near) < 200) continue;
            if (al(x - far, y) >= 200 && al(x + far, y) >= 200 && al(x, y - far) >= 200 && al(x, y + far) >= 200) continue;
            int k = y < h / 2 ? 0 : 1, o = (y + y0) * st + (x + x0) * 4; sum[k, 0] += p[o + 2]; sum[k, 1] += p[o + 1]; sum[k, 2] += p[o]; sum[k, 3]++;
        }
        for (int k = 0; k < 2; k++) { double c = Math.Max(1, sum[k, 3]); var q = Color.FromRgb((byte)(sum[k, 0] / c), (byte)(sum[k, 1] / c), (byte)(sum[k, 2] / c)); if (k == 0) a.Top = q; else a.Bot = q; }
        double ratio = (double)w / h; a.Full = n > .62 * w * h && ratio > .87 && ratio < 1.15; bool bloco = !a.Full && n > .8 * w * h;

        var ds = new double[w * h]; a.Mask = new byte[w * h];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            int o = (y + y0) * st + (x + x0) * 4; double t = (double)y / h, dr = p[o + 2] - (a.Top.R + (a.Bot.R - a.Top.R) * t), dg = p[o + 1] - (a.Top.G + (a.Bot.G - a.Top.G) * t), db = p[o] - (a.Top.B + (a.Bot.B - a.Top.B) * t);
            ds[y * w + x] = a.Full ? (al(x, y) > 200 ? Math.Sqrt(dr * dr + dg * dg + db * db) : 0) : al(x, y) / 255.0 * (.35 + .65 * (p[o] * .114 + p[o + 1] * .587 + p[o + 2] * .299) / 255);
        }
        double borda = 0, claro = 0; int nb = 0; if (a.Full) for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { if (al(x, y) < 200 || al(x - near, y) < 200 || al(x + near, y) < 200 || al(x, y - near) < 200 || al(x, y + near) < 200 || al(x - far, y) >= 200 && al(x + far, y) >= 200 && al(x, y - far) >= 200 && al(x, y + far) >= 200) continue; borda += ds[y * w + x]; int o = (y + y0) * st + (x + x0) * 4; claro += (p[o] * .114 + p[o + 1] * .587 + p[o + 2] * .299) / 255; nb++; }
        borda /= Math.Max(1, nb); claro /= Math.Max(1, nb);
        double top = 1; if (a.Full) { var s = ds.OrderBy(v => v).ToArray(); top = Math.Max(40, s[(int)(s.Length * .97)]); }
        for (int i = 0; i < ds.Length; i++) { double v = ds[i] / top; if (a.Full) { v = Math.Max(0, Math.Min(1, (v - .3) / .5)); v = v * v * (3 - 2 * v); } a.Mask[i] = (byte)(255 * Math.Min(1, v)); }
        int aceso = 0; foreach (byte v in a.Mask) if (v > 128) aceso++; if (a.Full && aceso > a.Mask.Length * .8) for (int i = 0; i < a.Mask.Length; i++) a.Mask[i] = (byte)(255 - a.Mask[i]);   // desenho escuro sobre quadro claro
        aceso = 0; int cheio = 0; for (int i = 0; i < a.Mask.Length; i++) { if (a.Mask[i] > 128) aceso++; if (al(i % w, i / w) > 200) cheio++; } double parte = aceso / (double)Math.Max(1, cheio); a.MW = w; a.MH = h;
        // fundo sem cor unica ou desenho que sumiu: usa os tons do proprio icone, com contraste
        double mx = 0, my = 0, mt = 1; for (int i = 0; i < a.Mask.Length; i++) { mx += a.Mask[i] * (double)(i % w); my += a.Mask[i] * (double)(i / w); mt += a.Mask[i]; } bool torto = parte < .3 && (Math.Abs(mx / mt / w - .5) > .2 || Math.Abs(my / mt / h - .5) > .2);
        if (bloco || a.Full && (borda > 46 || parte < .035 || parte > .72 || torto)) Tons(a, p, st, x0, y0, claro > .62); else Nitido(a);
        return arts[file] = a;
    }
    static void Tons(Art a, byte[] p, int st, int x0, int y0, bool inverte)
    {
        int w = a.W, h = a.H; var l = new double[w * h]; var v = new List<double>(); for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int o = (y + y0) * st + (x + x0) * 4; double q = (p[o] * .114 + p[o + 1] * .587 + p[o + 2] * .299) / 255; l[y * w + x] = q; if (p[o + 3] > 200) v.Add(q); }
        if (v.Count == 0) return; v.Sort(); double mn = v[(int)(v.Count * .04)], mx = v[Math.Min(v.Count - 1, (int)(v.Count * .96))], f = Math.Max(.12, mx - mn);
        for (int i = 0; i < l.Length; i++) { double q = Math.Max(0, Math.Min(1, (l[i] - mn) / f)); if (inverte) q = 1 - q; q = q * q * (3 - 2 * q); a.Mask[i] = (byte)(q * p[(i / w + y0) * st + (i % w + x0) * 4 + 3]); }
    }
    // icone pequeno: aumenta com suavidade e firma a borda, para nao ficar borrado nem quadriculado
    static void Nitido(Art a)
    {
        int w = a.W, h = a.H; if (Math.Max(w, h) > 150) return; int k = Math.Max(2, (int)Math.Ceiling(300.0 / Math.Max(w, h))), W = w * k, H = h * k; var o = new byte[W * H]; var m = a.Mask;
        Func<int, int, double> em = delegate(int x, int y) { return m[Math.Max(0, Math.Min(h - 1, y)) * w + Math.Max(0, Math.Min(w - 1, x))]; }; Func<double, double> b0 = t => (1 - t) * (1 - t) * (1 - t) / 6, b1 = t => (3 * t * t * t - 6 * t * t + 4) / 6;
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
        {
            double fx = (x + .5) / k - .5, fy = (y + .5) / k - .5, sum = 0; int ix = (int)Math.Floor(fx), iy = (int)Math.Floor(fy); double tx = fx - ix, ty = fy - iy; var cx = new[] { b0(tx), b1(tx), b1(1 - tx), b0(1 - tx) }; var cy = new[] { b0(ty), b1(ty), b1(1 - ty), b0(1 - ty) };
            for (int j = 0; j < 4; j++) for (int i = 0; i < 4; i++) sum += em(ix + i - 1, iy + j - 1) * cx[i] * cy[j]; double q = Math.Max(0, Math.Min(1, (sum / 255 - .3) / .4)); o[y * W + x] = (byte)(255 * q * q * (3 - 2 * q));
        }
        a.Mask = o; a.MW = W; a.MH = H;
    }
    // tons de cinza com contraste de nanquim
    static byte Tinteiro(double l) { l = Math.Max(0, Math.Min(1, l)); l = l * .45 + l * l * (3 - 2 * l) * .55; return (byte)(255 * l); }
    static Color Cinza(Color c) { byte v = Tinteiro(Lum(c)); return Color.FromRgb(v, v, v); }
    static BitmapSource Nanquim(BitmapSource b)
    {
        int w = b.PixelWidth, h = b.PixelHeight, st = w * 4; var p = new byte[st * h]; b.CopyPixels(p, st, 0);
        for (int i = 0; i < p.Length; i += 4) p[i] = p[i + 1] = p[i + 2] = Tinteiro((p[i] * .114 + p[i + 1] * .587 + p[i + 2] * .299) / 255);
        var r = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, p, st); r.Freeze(); return r;
    }
    static BitmapSource Draw(Art a, Color ink)
    {
        BitmapSource had; if (a.Inks.TryGetValue(ink, out had)) return had; var o = new byte[a.MW * a.MH * 4]; for (int i = 0; i < a.Mask.Length; i++) { o[i * 4] = ink.B; o[i * 4 + 1] = ink.G; o[i * 4 + 2] = ink.R; o[i * 4 + 3] = a.Mask[i]; }
        var r = BitmapSource.Create(a.MW, a.MH, 96, 96, PixelFormats.Bgra32, null, o, a.MW * 4); r.Freeze(); return a.Inks[ink] = r;
    }

    // curva continua dos icones da Apple
    static Geometry Squircle(double s)
    {
        var pts = new List<Point>(); for (int i = 0; i < 120; i++) { double t = i / 120.0 * Math.PI * 2, c = Math.Cos(t), n = Math.Sin(t); pts.Add(new Point(s / 2 * (1 + Math.Sign(c) * Math.Pow(Math.Abs(c), .4)), s / 2 * (1 + Math.Sign(n) * Math.Pow(Math.Abs(n), .4)))); }
        var g = new StreamGeometry(); using (var k = g.Open()) { k.BeginFigure(pts[0], true, true); k.PolyLineTo(pts.Skip(1).ToList(), true, true); } g.Freeze(); return g;
    }

    static void Sistema(string glyph, out Color a, out Color b, out Color ink)   // cores dos icones do Windows, como os da Apple
    {
        ink = Colors.White; string g = glyph.ToLowerInvariant();
        if (g == "win") { a = Color.FromRgb(84, 178, 255); b = Color.FromRgb(10, 108, 245); }
        else if (g == "e713" || g == "e115") { a = Color.FromRgb(168, 168, 174); b = Color.FromRgb(104, 104, 110); }
        else if (g == "e74d" || g == "e107") { a = Color.FromRgb(252, 252, 254); b = Color.FromRgb(218, 218, 224); ink = Color.FromRgb(110, 110, 118); }
        else { a = Color.FromRgb(110, 212, 252); b = Color.FromRgb(28, 146, 240); }
    }

    // ---------- montar o icone ----------
    Grid Face(Item it)
    {
        string st = Estilo; Simbolo sim = Simbolo.De(string.IsNullOrEmpty(it.Glyph) ? it.IconFile : "glifo:" + it.Glyph.ToLowerInvariant()); bool sys = sim != null || !string.IsNullOrEmpty(it.Glyph); Art art = sys ? null : ArtOf(it.IconFile); Color a, b, ink = Colors.White, tint = Tinta;
        if (sim != null) { a = sim.A; b = sim.B; ink = sim.Tinta; } else if (sys) Sistema(it.Glyph, out a, out b, out ink); else if (art != null && art.Full) { a = Mix(art.Top, Colors.White, .06); b = art.Bot; } else { a = Colors.White; b = Color.FromRgb(228, 228, 233); }
        Color brand = sys ? Mix(a, b, .4) : art == null ? Colors.White : Mix(art.Top, art.Bot, .5); byte op = 255;
        if (st == "manga") { a = Cinza(a); b = Cinza(b); if (sys && ink == Colors.White) { a = Color.FromRgb(84, 84, 86); b = Color.FromRgb(38, 38, 40); } }
        if (st == "escuro" || st == "tingido")
        {
            if (st == "tingido") ink = tint; else if (Sat(brand) < 40) ink = Color.FromRgb(242, 242, 247); else { double m = Math.Max(brand.R, Math.Max(brand.G, brand.B)), z = Math.Max(1, 245 / m); ink = Mix(Color.FromRgb((byte)Math.Min(255, brand.R * z), (byte)Math.Min(255, brand.G * z), (byte)Math.Min(255, brand.B * z)), Colors.White, .12); }
            a = Color.FromRgb(58, 58, 61); b = Color.FromRgb(24, 24, 26);
        }
        else if (st == "vidro") { a = b = Colors.White; ink = Colors.White; op = 60; }
        else if (st == "claro") { a = Colors.White; b = Mix(tint, Colors.White, .84); ink = tint; }
        else if (st == "solido") { a = Mix(tint, Colors.White, .16); b = Mix(tint, Colors.Black, .12); ink = Lum(tint) > .9 ? Color.FromRgb(70, 70, 76) : Colors.White; }

        Geometry shape = Squircle(S); var g = new Grid { Width = S, Height = S, Cursor = Cursors.Hand, Background = Brushes.Transparent };
        var back = new Path { Data = shape, Fill = new LinearGradientBrush(At(op, a), At((byte)(op == 255 ? 255 : op * .55), b), 90) };
        if (op == 255) back.Effect = new DropShadowEffect { Color = Colors.Black, ShadowDepth = 1.5 * Z, Direction = 270, BlurRadius = 7 * Z, Opacity = .3, RenderingBias = RenderingBias.Performance };
        g.Children.Add(back); FrameworkElement pic; var brush = new SolidColorBrush(ink);
        if (sim != null) pic = new Image { Source = sim.Desenho(ink, st == "cor"), Width = S * .64, Height = S * .64, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        else if (it.Glyph == "win")
        {
            var u = new System.Windows.Controls.Primitives.UniformGrid { Rows = 2, Columns = 2, Width = 27 * Z, Height = 27 * Z };
            for (int i = 0; i < 4; i++) u.Children.Add(new Border { Background = brush, Margin = new Thickness(1.4 * Z), CornerRadius = new CornerRadius(2.6 * Z) }); pic = u;
        }
        else if (sys) pic = new TextBlock { Text = ((char)Convert.ToInt32(it.Glyph, 16)).ToString(), FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 28 * Z, Foreground = brush, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        else
        {
            double q = art != null && art.Full ? S : S * .66; pic = new Image { Source = art == null ? null : st == "cor" ? art.Pic : st == "manga" ? (art.Grey ?? (art.Grey = Nanquim(art.Pic))) : Draw(art, ink), Width = q, Height = q, Stretch = art != null && art.Full ? Stretch.UniformToFill : Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality);
        }
        var clip = new Grid { Clip = shape, Width = S, Height = S }; clip.Children.Add(pic); g.Children.Add(clip);
        g.Children.Add(new Path { Data = shape, StrokeThickness = Math.Max(.7, Z), IsHitTestVisible = false, Stroke = new LinearGradientBrush(Color.FromArgb((byte)(op == 255 ? 70 : 170), 255, 255, 255), Color.FromArgb((byte)(op == 255 ? 0 : 50), 255, 255, 255), 90) });

        return g;
    }

    void Build(Item it)
    {
        Grid g = Face(it); it.Sc = new ScaleTransform(1, 1); it.Tr = new TranslateTransform(); var tg = new TransformGroup(); tg.Children.Add(it.Sc); tg.Children.Add(it.Tr); g.RenderTransform = tg;
        it.Sc.CenterX = S / 2; it.Sc.CenterY = S;
        it.Tile = g; it.Dot = new Ellipse { Width = 3.6, Height = 3.6, Fill = new SolidColorBrush(Color.FromArgb(225, 255, 255, 255)), Visibility = Visibility.Hidden, IsHitTestVisible = false };
        root.Children.Add(g); root.Children.Add(it.Dot);
    }

    // ---------- vidro fosco: o papel de parede desfocado atras da dock ----------
    static readonly Dictionary<string, BitmapSource> frosts = new Dictionary<string, BitmapSource>(); const double FK = 8;
    static BitmapSource Frost(Color tint, double amount)
    {
        string file = FotoMusica ?? Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop", "WallPaper", "") as string; double sw = SystemParameters.PrimaryScreenWidth, sh = SystemParameters.PrimaryScreenHeight; string key = file + tint + amount + sw + sh; BitmapSource frost; if (frosts.TryGetValue(key, out frost)) return frost;
        try
        {
            int w = (int)(sw / FK), h = (int)(sh / FK), st = w * 4; var im = new BitmapImage(); im.BeginInit(); im.CacheOption = BitmapCacheOption.OnLoad; im.DecodePixelWidth = w * 2; im.UriSource = new Uri(file); im.EndInit();
            var v = new DrawingVisual(); using (var c = v.RenderOpen()) c.DrawRectangle(new ImageBrush(im) { Stretch = Stretch.UniformToFill }, null, new Rect(0, 0, w, h)); var rt = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); rt.Render(v);
            var p = new byte[st * h]; rt.CopyPixels(p, st, 0); var t = new[] { tint.B, tint.G, tint.R };
            for (int pass = 0; pass < 6; pass++)
            {
                var q = new byte[p.Length]; int step = pass % 2 == 0 ? 4 : st;
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) for (int k = 0; k < 4; k++)
                { int sum = 0, n = 0, pos = step == 4 ? x : y, lim = step == 4 ? w : h; for (int j = -2; j <= 2; j++) { if (pos + j < 0 || pos + j >= lim) continue; sum += p[y * st + x * 4 + k + j * step]; n++; } q[y * st + x * 4 + k] = (byte)(sum / n); }
                p = q;
            }
            for (int i = 0; i < p.Length; i += 4) { for (int k = 0; k < 3; k++) p[i + k] = (byte)(p[i + k] + (t[k] - p[i + k]) * amount); p[i + 3] = 255; }
            frost = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, p, st); frost.Freeze();
        }
        catch { }
        return frosts[key] = frost;
    }

    ImageBrush glass;
    void Glass()
    {
        string f = Sys.Val("fundo", "vidro"), bc = Sys.Val("barra_cor", "branca"); Color t = bc == "branca" ? Color.FromRgb(235, 235, 240) : bc == "icone" && UsaCor ? Mix(Tinta, Colors.White, .1) : Color.FromRgb(18, 18, 20); double am = bc == "branca" ? .3 : bc == "icone" ? .42 : .5; glass = null;
        if (f == "nenhum") { bar.Background = Brushes.Transparent; bar.BorderBrush = null; return; }
        BitmapSource b = f == "claro" ? null : Frost(t, am);
        if (b == null) bar.Background = new SolidColorBrush(At(70, t)); else { glass = new ImageBrush(b) { ViewboxUnits = BrushMappingMode.Absolute, Stretch = Stretch.Fill }; RenderOptions.SetBitmapScalingMode(glass, BitmapScalingMode.HighQuality); bar.Background = glass; }
        bar.BorderBrush = new LinearGradientBrush(Color.FromArgb(120, 255, 255, 255), Color.FromArgb(34, 255, 255, 255), 90);
    }
    void GlassAt(double x, double y) { if (glass != null) glass.Viewbox = new Rect(Math.Max(0, (Left + x) / FK), (Top + y) / FK, bar.Width / FK, bar.Height / FK); }

    static void Skins() { if (Island.Me != null) Island.Me.Skin(); else TopBar.Me.Paint(); }
}
