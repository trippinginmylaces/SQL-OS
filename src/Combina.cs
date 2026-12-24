// A cor do tema tirada do papel de parede, o papel de cada musica e as teclas de atalho do fundo.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

static class Paleta
{
    // ate cinco cores que mais chamam atencao na imagem, ja no brilho certo para tingir icones
    public static string[] De(string arq)
    {
        var im = new BitmapImage(); im.BeginInit(); im.CacheOption = BitmapCacheOption.OnLoad; im.DecodePixelWidth = 128; im.UriSource = new Uri(arq); im.EndInit(); var f = new FormatConvertedBitmap(im, PixelFormats.Bgra32, null, 0); int w = f.PixelWidth, h = f.PixelHeight; var p = new byte[w * h * 4]; f.CopyPixels(p, w * 4, 0);
        const int N = 36; var peso = new double[N]; var sx = new double[N]; var sy = new double[N]; var ss = new double[N]; var sv = new double[N]; double tudo = 0;
        for (int i = 0; i < p.Length; i += 4)
        {
            double b = p[i] / 255.0, g = p[i + 1] / 255.0, r = p[i + 2] / 255.0, mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)), d = mx - mn; if (mx < .12 || d < .06) continue;
            double m = mx == r ? (g - b) / d % 6 : mx == g ? (b - r) / d + 2 : (r - g) / d + 4; if (m < 0) m += 6; double s = d / mx, q = d * d * (.35 + s); int k = (int)(m * N / 6) % N; double a = m * Math.PI / 3;
            peso[k] += q; sx[k] += Math.Cos(a) * q; sy[k] += Math.Sin(a) * q; ss[k] += s * q; sv[k] += mx * q; tudo += q;
        }
        var l = new List<string>(); if (tudo / (w * h) < .0025) return new[] { "#F2F2F7", "#B8BCC8", "#6E6E78" };   // preto e branco
        var soma = Enumerable.Range(0, N).Select(k => peso[(k + N - 1) % N] * .6 + peso[k] + peso[(k + 1) % N] * .6).ToArray(); var usados = new List<int>();
        foreach (int k in Enumerable.Range(0, N).OrderByDescending(x => soma[x]))
        {
            if (l.Count == 5 || peso[k] < tudo * .015) break; if (usados.Any(u => Math.Min((u - k + N) % N, (k - u + N) % N) < 4)) continue; usados.Add(k);
            double a = Math.Atan2(sy[k], sx[k]) * 180 / Math.PI; if (a < 0) a += 360; l.Add(Hsv(a, Math.Max(.42, Math.Min(.82, ss[k] / peso[k] * 1.05)), Math.Max(.86, Math.Min(1, sv[k] / peso[k] * 1.15))));
        }
        Color c = Dock.Hex(l[0], Colors.White); foreach (string x in new[] { Txt(Dock.Mix(c, Colors.White, .45)), Txt(Dock.Mix(c, Colors.Black, .3)) }) if (l.Count < 5) l.Add(x); return l.ToArray();
    }
    static string Hsv(double h, double s, double v) { double c = v * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = v - c, r = 0, g = 0, b = 0; switch ((int)(h / 60) % 6) { case 0: r = c; g = x; break; case 1: r = x; g = c; break; case 2: g = c; b = x; break; case 3: g = x; b = c; break; case 4: r = x; b = c; break; default: r = c; b = x; break; } return Txt(Color.FromRgb((byte)((r + m) * 255), (byte)((g + m) * 255), (byte)((b + m) * 255))); }
    static string Txt(Color c) { return "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2"); }
}

// ---------- o papel de cada musica (musica-papel.txt, escrito pelo app de ajustes) ----------
static class Musicas
{
    public class Par { public string Linha, Titulo, Artista, Tipo, Alvo, Cor; public bool Todas, Junto; public double Acerto; }
    static List<Par> l = new List<Par>(); static DateTime lido = DateTime.MinValue, olhei = DateTime.MinValue;

    static List<Par> Ler()
    {
        if ((DateTime.UtcNow - olhei).TotalSeconds < 1) return l; olhei = DateTime.UtcNow; string f = Path.Combine(Papel.Dados, "musica-papel.txt"); DateTime h = File.Exists(f) ? File.GetLastWriteTimeUtc(f) : DateTime.MinValue; if (h == lido) return l;
        try { l = h == DateTime.MinValue ? new List<Par>() : File.ReadAllLines(f, Encoding.UTF8).Select(Um).Where(p => p != null).ToList(); lido = h; } catch (IOException) { } return l;
    }
    static Par Um(string s)
    {
        string[] v = s.Trim('\uFEFF').Split('|'); double a; if (v.Length < 5 || v[2].Trim() == "") return null; double.TryParse(v.Length > 7 ? v[7] : "0", NumberStyles.Float, CultureInfo.InvariantCulture, out a);
        return new Par { Linha = v[0] + "|" + v[1] + "|" + v[2] + "|" + v[4] + "|" + (v.Length > 5 ? v[5] : ""), Todas = v[0] == "artista", Titulo = v[1].Trim(), Artista = v[2].Trim(), Tipo = v[3], Alvo = v[4], Cor = v.Length > 5 ? v[5] : "auto", Junto = v.Length < 7 || v[6] != "0", Acerto = a };
    }
    static string Lim(string s) { return (s ?? "").Replace('|', '/').Trim(); }
    // a escolha de uma musica vale mais que a do artista inteiro
    public static Par De(string titulo, string artista)
    {
        string t = Lim(titulo), a = Lim(artista); if (t == "") return null;
        return Ler().Where(p => (p.Todas || string.Equals(p.Titulo, t, StringComparison.CurrentCultureIgnoreCase)) && a.IndexOf(p.Artista, StringComparison.CurrentCultureIgnoreCase) >= 0 && (p.Tipo == "cena" || p.Alvo.StartsWith("http") || File.Exists(p.Alvo))).OrderBy(p => p.Todas).FirstOrDefault();
    }

    // em que instante a musica comecou; o player informa com folga, entao vale o do meio das ultimas leituras
    static string de = ""; static readonly List<double> vistos = new List<double>();
    public static double Inicio(string qual, double agora)
    {
        double st = (DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds - agora * 1000; if (qual != de || vistos.Count > 0 && Math.Abs(st - Meio()) > 400) { de = qual; vistos.Clear(); } vistos.Add(st); if (vistos.Count > 7) vistos.RemoveAt(0); return Meio();
    }
    static double Meio() { return vistos.OrderBy(x => x).ElementAt(vistos.Count / 2); }

    // imagem parada do papel, para o vidro da dock e para tirar a cor
    public static string Foto(string tipo, string alvo)
    {
        if (tipo == "imagem") return alvo; if (tipo == "cena" || alvo.StartsWith("http")) return null;
        if (tipo == "pagina") return new[] { "estatico.png", "estatico.jpg" }.Select(n => Path.Combine(Path.GetDirectoryName(alvo), n)).FirstOrDefault(File.Exists);
        string d = Path.Combine(Papel.Dados, "musica-fotos"); int h = 17; foreach (char c in alvo + File.GetLastWriteTimeUtc(alvo).Ticks) h = h * 31 + c; string f = Path.Combine(d, h.ToString("x8") + ".png"); if (File.Exists(f)) return f;
        BitmapSource b = Inicio2.Miniatura(alvo, 960); if (b == null) return null; Directory.CreateDirectory(d); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using (var o = File.Create(f)) e.Save(o); return f;
    }
    // a foto e a cor ("" = deixa a cor da pessoa)
    public static string[] Preparar(Par p)
    {
        string foto = null, cor = p.Cor; try { foto = Foto(p.Tipo, p.Alvo); } catch { }
        if (cor == "nao") cor = ""; else if (!cor.StartsWith("#")) { cor = ""; try { if (foto != null) cor = Paleta.De(foto)[0]; else if (p.Tipo == "cena") cor = Papel.De(p.Alvo == "fogo" ? "chamas" : p.Alvo)[3]; } catch { } } return new[] { foto, cor };
    }
}

// miniatura de um arquivo, feita pelo proprio Windows (serve para video tambem)
static class Inicio2
{
    [StructLayout(LayoutKind.Sequential)] struct Tam { public int X, Y; }
    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IFab { [PreserveSig] int GetImage(Tam t, int f, out IntPtr b); }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)] static extern void SHCreateItemFromParsingName(string p, IntPtr c, [MarshalAs(UnmanagedType.LPStruct)] Guid g, [MarshalAs(UnmanagedType.Interface)] out IFab o);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
    public static BitmapSource Miniatura(string arq, int px)
    {
        IFab f; SHCreateItemFromParsingName(arq, IntPtr.Zero, typeof(IFab).GUID, out f); IntPtr b; if (f.GetImage(new Tam { X = px, Y = px }, 9, out b) != 0 || b == IntPtr.Zero) return null;
        try { var r = new FormatConvertedBitmap(Imaging.CreateBitmapSourceFromHBitmap(b, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()), PixelFormats.Bgr24, null, 0); r.Freeze(); return r; } finally { DeleteObject(b); }
    }
}

partial class Dock
{
    // ---------- cor do tema tirada do papel de parede ----------
    internal static bool Combinando; string combinei = "";
    static bool CorAuto { get { return Sys.Val("cor_papel", "nao") == "auto"; } }
    static void Gravar(params string[] kv) { Combinando = true; try { for (int i = 0; i < kv.Length; i += 2) Sys.SetVal(kv[i], kv[i + 1]); } finally { Combinando = false; } }

    async void Combinar(bool ligou)
    {
        try
        {
            string f = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop", "WallPaper", "") as string; if (string.IsNullOrEmpty(f) || !File.Exists(f)) return; string k = f + File.GetLastWriteTimeUtc(f).Ticks; if (k == combinei && !ligou) return; combinei = k;
            string[] p = await Task.Run(() => Paleta.De(f)); if (k != combinei) return; string t = string.Join(",", p); if (Sys.Val("paleta", "") != t) Gravar("paleta", t); if (CorAuto) Vestir(p[0]);
        }
        catch { }
    }
    // muda a cor de tudo devagar; se os icones estao num estilo sem cor, passam para o tingido
    void Vestir(string cor)
    {
        var g = Sys.Musica; Sys.Musica = null; bool usa, igual; try { usa = Colore; igual = usa && Sys.Val("icone", "") == cor && Sys.Val("barra_cor", "") == "icone" && Sys.Val("topo_cor", "") == "icone"; } finally { Sys.Musica = g; } if (igual) return;
        Action muda = delegate { Gravar("icone", cor, "barra_cor", "icone", "topo_cor", "icone", "tema", "-"); if (!usa) Gravar("estilo", "tingido"); };
        if (Mexendo || Sys.Over != null || menuOpen) { muda(); All(); } else Suave(1.4, muda);
    }

    // ---------- teclas de atalho ----------
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint m, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    static readonly string[] Teclas = { "tecla_proximo", "tecla_anterior", "tecla_pausa", "tecla_cor" }; HwndSource ouvido;

    void Atalhos()
    {
        if (ouvido == null) { ouvido = new HwndSource(new HwndSourceParameters("atalhos") { ParentWindow = new IntPtr(-3), WindowStyle = 0 }); ouvido.AddHook(delegate(IntPtr h, int m, IntPtr w, IntPtr l, ref bool ok) { if (m == 0x312) { ok = true; Atalho(w.ToInt32()); } return IntPtr.Zero; }); }
        var ruins = new List<string>();
        for (int i = 0; i < Teclas.Length; i++)
        {
            UnregisterHotKey(ouvido.Handle, i); string v = Sys.Val(Teclas[i], ""); if (v == "") continue; uint mod = 0x4000; Key t = Key.None;
            foreach (string x in v.Split('+')) { if (x == "Ctrl") mod |= 2; else if (x == "Alt") mod |= 1; else if (x == "Shift") mod |= 4; else Enum.TryParse(x, out t); } if (t == Key.None || !RegisterHotKey(ouvido.Handle, i, mod, (uint)KeyInterop.VirtualKeyFromKey(t))) ruins.Add(Teclas[i]);
        }
        string r = string.Join(",", ruins); if (Sys.Val("teclas_ruins", "") != r) Gravar("teclas_ruins", r);
    }
    void Atalho(int n)
    {
        if (n < 2) { Trocar(n == 0 ? 1 : -1); return; }
        if (n == 2) { bool p = Motor.Val("parado", "0") != "1"; Motor.Por("parado", p ? "1" : "0"); Diz(p ? 0xE769 : 0xE768, p ? "Fundo pausado" : "Fundo rodando"); return; }
        string[] c = Sys.Val("paleta", "").Split(','); if (c.Length < 2) return; int i = Array.IndexOf(c, Sys.Val("icone", "")); Largar(); Gravar("cor_papel", "nao"); Vestir(c[(i + 1) % c.Length]); Diz(0xE790, "Cor do tema");
    }
    static void Diz(int g, string t) { if (Island.Me != null) Island.Me.Dizer(g, t); }
    // passa pelos papeis da lista e pelos que a pessoa colocou
    void Trocar(int passo)
    {
        var l = Papel.Lista.Select(x => new[] { x.Split('|')[0], x.Split('|')[1], "", "" }).Where(x => x[1] != "meu").ToList(); string f = Path.Combine(Papel.Dados, "fundos.txt");
        if (File.Exists(f)) foreach (string s in File.ReadAllLines(f, Encoding.UTF8)) { string[] v = s.Split(new[] { '|' }, 3); if (v.Length == 3 && (v[2].StartsWith("http") || File.Exists(v[2]))) l.Add(new[] { v[1], "proprio", v[0], v[2] }); }
        string id = Sys.Val("papel", ""), alvo = Motor.Val("alvo", ""); int i = l.FindIndex(x => x[1] == id && (id != "proprio" || x[3] == alvo)); i = i < 0 ? (passo > 0 ? 0 : l.Count - 1) : (i + passo + l.Count) % l.Count;
        Largar(); string[] q = l[i]; if (q[1] == "proprio") { Papel.Set("proprio"); Motor.Usar(q[2], q[3]); All(); } else Fundo(q[1]); Diz(0xE91B, q[0]);
    }
}

partial class Island { public void Dizer(int g, string t) { Info(g, t, -1); } }
