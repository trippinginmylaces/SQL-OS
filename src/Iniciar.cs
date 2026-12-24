// Tela de apps no lugar do menu Iniciar: paginas de icones, busca e desligar, como a tela inicial do iPhone.
// A lista vem do proprio Windows (a mesma do menu Iniciar). So conta aqui no PC quantas vezes cada app foi aberto, para as sugestoes.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

partial class Dock
{
    internal static ContextMenu Escuro() { return Dark(); }
    internal static Brush FundoInicio() { BitmapSource b = Frost(Color.FromRgb(16, 16, 20), .46); if (b == null) return new SolidColorBrush(Color.FromRgb(24, 24, 28)); var g = new ImageBrush(b) { Stretch = Stretch.Fill }; RenderOptions.SetBitmapScalingMode(g, BitmapScalingMode.HighQuality); return g; }
    // o mesmo icone da dock, em outro tamanho e sem sombra
    internal FrameworkElement Cara(string nome, string chave, double tam)
    {
        double s = S, z = Z; S = tam; Z = tam / 54; try { var g = Face(new Item { Name = nome, IconFile = chave }); ((UIElement)g.Children[0]).Effect = null; return g; } finally { S = s; Z = z; }
    }
    internal static string Jeito { get { return Estilo + Sys.Val("icone", ""); } }
    // prepara o icone fora da tela
    internal static bool Guardar(string chave, BitmapSource b) { raws[chave] = b; return Simbolo.De(chave) != null || ArtOf(chave) != null; }
    internal static bool Pronto(string chave) { return Simbolo.De(chave) != null || arts.ContainsKey(chave); }
    internal void PraFrente() { if (!Sys.WinBar) Native.SetWindowPos(me, new IntPtr(-1), 0, 0, 0, 0, 0x13); }
    internal static double Rodape { get { return Sys.WinBar ? 20 : S + Pad * 2 + Bottom + 10; } }
}

class Inicio : Window
{
    [StructLayout(LayoutKind.Sequential)] struct TAM { public int X, Y; }
    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IFabrica { [PreserveSig] int GetImage(TAM t, int f, out IntPtr b); }
    [StructLayout(LayoutKind.Sequential)] struct BMI { public int size, w, h; public short planes, bits; public int comp, img, xp, yp, used, imp, c0; }
    [StructLayout(LayoutKind.Sequential)] struct BMP { public int type, w, h, wb; public short planes, bits; public IntPtr p; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)] static extern void SHCreateItemFromParsingName(string n, IntPtr c, [MarshalAs(UnmanagedType.LPStruct)] Guid g, [MarshalAs(UnmanagedType.Interface)] out IFabrica f);
    [DllImport("gdi32.dll")] static extern int GetObject(IntPtr h, int n, out BMP b);
    [DllImport("gdi32.dll")] static extern int GetDIBits(IntPtr dc, IntPtr b, uint s, uint n, byte[] d, ref BMI i, uint u);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint k, byte a, uint f);

    class App { public string Nome, Id, Busca; public bool Util; public string Chave { get { return "app:" + Id; } } }

    public static Inicio Me; public static volatile bool On = true, Aberto;
    static List<App> apps = new List<App>(); static DateTime lido; static bool lendo; static readonly Dictionary<string, int> usos = new Dictionary<string, int>();
    readonly Grid tudo = new Grid(); readonly Canvas trilho = new Canvas(); readonly TranslateTransform anda = new TranslateTransform(); readonly ScaleTransform zoom = new ScaleTransform(1, 1);
    readonly StackPanel pontos = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; readonly TextBox busca = new TextBox(); readonly TextBlock dica = Ui.Text("Buscar", 16, 150);
    readonly List<Border> achados = new List<Border>(); List<App> lista = new List<App>(); int pag, pags, sel, cols, rows; double cel, alt, ico; string feito = ""; IntPtr me; bool menu; DateTime roda, fechou;

    public static void Preparar() { On = Sys.Opt("iniciar"); Me = new Inicio(); var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) }; t.Tick += delegate { t.Stop(); Ler(); }; t.Start(); }
    static string Contas { get { return System.IO.Path.Combine(Papel.Dados, "iniciar.log"); } }

    public Inicio()
    {
        Title = "SQL OS Iniciar"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; WindowStartupLocation = WindowStartupLocation.Manual; UseLayoutRounding = true;
        busca.Background = Brushes.Transparent; busca.BorderThickness = new Thickness(0); busca.Foreground = Brushes.White; busca.CaretBrush = Brushes.White; busca.FontFamily = Ui.Font; busca.FontSize = 16; busca.VerticalContentAlignment = VerticalAlignment.Center; busca.FocusVisualStyle = null; busca.ContextMenu = null;
        System.Windows.Automation.AutomationProperties.SetName(busca, "Buscar apps");
        var campo = new Grid(); campo.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) }); campo.ColumnDefinitions.Add(new ColumnDefinition()); var lupa = Ui.Glyph(0xE721, 15); lupa.Opacity = .7; campo.Children.Add(lupa); dica.IsHitTestVisible = false; dica.Margin = new Thickness(2, 0, 0, 1); Grid.SetColumn(dica, 1); Grid.SetColumn(busca, 1); campo.Children.Add(dica); campo.Children.Add(busca);
        var pilula = new Border { Child = campo, Width = 400, Height = 44, CornerRadius = new CornerRadius(14), Background = Ui.A(38), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top };
        pilula.MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; busca.Focus(); };
        trilho.RenderTransform = anda; trilho.HorizontalAlignment = HorizontalAlignment.Left; trilho.VerticalAlignment = VerticalAlignment.Top; pontos.VerticalAlignment = VerticalAlignment.Bottom;
        var canto = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 28, 26) };
        canto.Children.Add(Redondo(0xE713, "Ajustes", delegate { Fechar(); Motor.Ajustes(); })); canto.Children.Add(Redondo(0xE7E8, "Desligar", Energia));
        tudo.Children.Add(trilho); tudo.Children.Add(pilula); tudo.Children.Add(pontos); tudo.Children.Add(canto); tudo.Tag = pilula; tudo.RenderTransform = zoom; tudo.RenderTransformOrigin = new Point(.5, .5);
        Content = new Grid { Children = { tudo }, Background = Brushes.Transparent };
        busca.TextChanged += delegate { dica.Visibility = busca.Text.Length > 0 ? Visibility.Hidden : Visibility.Visible; Montar(); };
        PreviewKeyDown += Tecla; MouseLeftButtonDown += delegate { Fechar(); }; Deactivated += delegate { if (!menu) Fechar(); };
        PreviewMouseWheel += delegate(object o, MouseWheelEventArgs e) { if ((DateTime.Now - roda).TotalMilliseconds < 260) return; roda = DateTime.Now; Ir(pag + (e.Delta < 0 ? 1 : -1)); };
        me = new WindowInteropHelper(this).EnsureHandle(); Native.SetWindowLong(me, -20, Native.GetWindowLong(me, -20) | 0x80 | 0x80000); SetLayeredWindowAttributes(me, 0, 0, 2);
        try { if (File.Exists(Contas)) foreach (string l in File.ReadAllLines(Contas, Encoding.UTF8)) { int i = l.IndexOf('|'), n; if (i > 0 && int.TryParse(l.Substring(0, i), out n)) usos[l.Substring(i + 1)] = n; } } catch (IOException) { }
    }

    Border Redondo(int g, string nome, Action a)
    {
        var b = new Border { Width = 46, Height = 46, CornerRadius = new CornerRadius(23), Background = Ui.A(38), Margin = new Thickness(12, 0, 0, 0), Child = Ui.Glyph(g, 17), Cursor = Cursors.Hand, ToolTip = nome }; System.Windows.Automation.AutomationProperties.SetName(b, nome);
        b.MouseEnter += delegate { b.Background = Ui.A(70); }; b.MouseLeave += delegate { b.Background = Ui.A(38); }; b.MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; a(); }; return b;
    }

    // ---------- a lista de apps, lida fora da tela ----------
    static string Limpa(string s) { var o = new StringBuilder(); foreach (char c in s.ToLowerInvariant().Normalize(NormalizationForm.FormD)) if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) o.Append(c); return o.ToString(); }
    static readonly Regex Fora = new Regex(@"desinstal|un-?install|^more\.\.\.$|leia-?me|read ?me|release notes|documenta|website|\bmanual\b|licen[cs]", RegexOptions.IgnoreCase), Arq = new Regex(@"\.(txt|url|chm|html?|pdf|rtf)$|^https?:", RegexOptions.IgnoreCase);
    static readonly Regex Sistema = new Regex(@"\.msc$|^\{(1AC14E77-02E7-4E5D-B744-2EB1AE5198B7|D65231B0-B2F1-4857-A4CE-A8E7C6EA7D27|F38BF404-1D43-42F2-9305-67DE0B28FC23)\}|^Microsoft\.AutoGenerated\.\{(3F15AA6F|8D61D65F|9232D09F|9FCBFD0F)|^Microsoft\.Windows\.(ControlPanel|AdministrativeTools|Computer|Shell\.RunDialog)|Accessibility|WindowsPowerShell", RegexOptions.IgnoreCase), Uteis = new Regex(@"\\(cmd|notepad|mspaint|SnippingTool|calc|Taskmgr)\.exe$|ControlPanel$", RegexOptions.IgnoreCase);
    static void Ler()
    {
        if (lendo) return; lendo = true; var t = new Thread(delegate()
        {
            try
            {
                var l = new List<App>(); var ja = new HashSet<string>(); object sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
                Func<object, string, object[], object> chama = (o, n, a) => o.GetType().InvokeMember(n, BindingFlags.InvokeMethod | BindingFlags.GetProperty, null, o, a);
                object itens = chama(chama(sh, "NameSpace", new object[] { "shell:AppsFolder" }), "Items", null); int c = (int)chama(itens, "Count", null);
                for (int i = 0; i < c; i++)
                {
                    object x = chama(itens, "Item", new object[] { i }); string nome = (string)chama(x, "Name", null), id = (string)chama(x, "Path", null);
                    if (string.IsNullOrEmpty(nome) || string.IsNullOrEmpty(id) || Fora.IsMatch(nome) || Arq.IsMatch(id) || !ja.Add(nome.ToLowerInvariant())) continue;
                    l.Add(new App { Nome = nome, Id = id, Busca = Limpa(nome), Util = Sistema.IsMatch(id) && !Uteis.IsMatch(id) });
                }
                l = l.OrderBy(x => x.Nome, StringComparer.CurrentCultureIgnoreCase).ToList();
                foreach (App a in l) if (!Dock.Pronto(a.Chave)) { try { if (SemIcone(a.Id)) { Simbolo.Inicial(a.Chave, a.Nome); continue; } BitmapSource b = Imagem(a.Id); if (b != null) Dock.Guardar(a.Chave, b); } catch { } }
                Me.Dispatcher.BeginInvoke(new Action(delegate { bool muda = !l.Select(x => x.Id).SequenceEqual(apps.Select(x => x.Id)); apps = l; lido = DateTime.Now; lendo = false; if (muda) { Me.feito = ""; if (Aberto) Me.Montar(); } }));
            }
            catch { lendo = false; }
        }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }; t.SetApartmentState(ApartmentState.STA); t.Start();
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern uint ExtractIconEx(string f, int i, IntPtr a, IntPtr b, uint n);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid g, uint f, IntPtr t, out IntPtr p);
    static bool SemIcone(string id)
    {
        if (!id.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return false; string f = id; Guid g; int i = id.IndexOf((char)125);
        if (i > 0 && Guid.TryParse(id.Substring(0, i + 1), out g)) { IntPtr p; if (SHGetKnownFolderPath(g, 0, IntPtr.Zero, out p) != 0) return false; f = Marshal.PtrToStringUni(p) + id.Substring(i + 1); Marshal.FreeCoTaskMem(p); }
        return File.Exists(f) && ExtractIconEx(f, -1, IntPtr.Zero, IntPtr.Zero, 0) == 0;
    }
    internal static string ChaveDe(string nome) { App a = apps.FirstOrDefault(x => string.Equals(x.Nome, nome, StringComparison.CurrentCultureIgnoreCase)); return a == null ? null : a.Chave; }
    internal static BitmapSource PorNome(string nome) { try { App a = apps.FirstOrDefault(x => string.Equals(x.Nome, nome, StringComparison.CurrentCultureIgnoreCase)); return a == null ? null : Imagem(a.Id); } catch { return null; } }   // apps da Loja
    internal static BitmapSource Imagem(string id) { return Figura("shell:AppsFolder\\" + id); }
    internal static BitmapSource Figura(string id)
    {
        IFabrica f; SHCreateItemFromParsingName(id, IntPtr.Zero, typeof(IFabrica).GUID, out f); IntPtr b; if (f.GetImage(new TAM { X = 256, Y = 256 }, 5, out b) != 0 || b == IntPtr.Zero) return null;
        try
        {
            BMP m; GetObject(b, Marshal.SizeOf(typeof(BMP)), out m); if (m.w < 1 || m.h < 1 || m.w > 1024 || m.h > 1024) return null; var i = new BMI { size = 40, w = m.w, h = -m.h, planes = 1, bits = 32 }; var d = new byte[m.w * m.h * 4]; IntPtr dc = GetDC(IntPtr.Zero); int n = GetDIBits(dc, b, 0, (uint)m.h, d, ref i, 0); ReleaseDC(IntPtr.Zero, dc); if (n == 0) return null;
            bool semAlfa = true; for (int k = 3; k < d.Length; k += 4) if (d[k] != 0) { semAlfa = false; break; } if (semAlfa) for (int k = 3; k < d.Length; k += 4) d[k] = 255;
            BitmapSource r = BitmapSource.Create(m.w, m.h, 96, 96, PixelFormats.Pbgra32, null, d, m.w * 4); Int32Rect q = Miolo(d, m.w, m.h); if (q.Width > 0) { if (id.IndexOf((char)33) > 0) { SemPlaca(d, m.w, m.h); r = BitmapSource.Create(m.w, m.h, 96, 96, PixelFormats.Pbgra32, null, d, m.w * 4); } r = new CroppedBitmap(r, q); } r = new FormatConvertedBitmap(r, PixelFormats.Bgra32, null, 0); r = new WriteableBitmap(r); r.Freeze(); return r;
        }
        finally { DeleteObject(b); }
    }

    // o Windows poe uma placa cinza atras de alguns apps da Loja: tira a placa e deixa so o desenho
    static void SemPlaca(byte[] d, int w, int h)
    {
        int o = (Math.Max(3, w / 24) * w + Math.Max(3, w / 24)) * 4; int b = d[o], g = d[o + 1], r = d[o + 2]; if (d[o + 3] < 250 || Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b)) > 14) return;
        for (int i = 0; i < d.Length; i += 4)
        {
            double k = Math.Max(Math.Abs(d[i] - b), Math.Max(Math.Abs(d[i + 1] - g), Math.Abs(d[i + 2] - r))), a = Math.Max(0, Math.Min(1, (k - 4) / 44)); if (a >= 1) continue;
            d[i] = (byte)Math.Max(0, Math.Min(255 * a, d[i] - b * (1 - a))); d[i + 1] = (byte)Math.Max(0, Math.Min(255 * a, d[i + 1] - g * (1 - a))); d[i + 2] = (byte)Math.Max(0, Math.Min(255 * a, d[i + 2] - r * (1 - a))); d[i + 3] = (byte)(255 * a);
        }
    }

    // apps da Loja e icones antigos vem com o desenho pequeno no meio de um quadro liso: corta mais perto
    static Int32Rect Miolo(byte[] d, int w, int h)
    {
        int b = Math.Max(3, w / 24), x0 = w, y0 = h, x1 = -1, y1 = -1, o = (b * w + b) * 4;
        for (int y = b; y < h - b; y++) for (int x = b; x < w - b; x++) { int i = (y * w + x) * 4; if (Math.Abs(d[i] - d[o]) + Math.Abs(d[i + 1] - d[o + 1]) + Math.Abs(d[i + 2] - d[o + 2]) + Math.Abs(d[i + 3] - d[o + 3]) < 40) continue; if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
        int lado = Math.Max(x1 - x0, y1 - y0) + 1; if (x1 < 0 || lado < 8 || lado > w * .62) return new Int32Rect(); int n = Math.Min(Math.Min(w, h), (int)(lado * 1.34)); return new Int32Rect(Math.Max(0, Math.Min(w - n, (x0 + x1 + 1 - n) / 2)), Math.Max(0, Math.Min(h - n, (y0 + y1 + 1 - n) / 2)), n, n);
    }

    // ---------- desenhar ----------
    void Medir()
    {
        Left = Top = 0; Width = SystemParameters.PrimaryScreenWidth; Height = SystemParameters.PrimaryScreenHeight; double topo = TopBar.Me != null && Sys.Opt("barra_topo") ? TopBar.Hgt : 0, pe = Dock.Rodape;
        cols = Math.Max(5, Math.Min(8, (int)(Width / 200))); double livre = Height - topo - pe - 150; rows = Math.Max(3, Math.Min(6, (int)(livre / 150))); alt = Math.Min(180, livre / rows); cel = Math.Min(190, (Width - 160) / cols); ico = Math.Max(48, Math.Min(88, Math.Min(cel * .52, alt * .52)));
        ((Border)tudo.Tag).Margin = new Thickness(0, topo + 34, 0, 0); trilho.Margin = new Thickness(0, topo + 108, 0, 0); pontos.Margin = new Thickness(0, 0, 0, pe + 12);
    }
    void Montar()
    {
        string q = Limpa(busca.Text.Trim()), k = DateTime.Today.Day + q + "|" + Dock.Jeito + "|" + Width + "x" + Height + "|" + apps.Count + "|" + cols + rows + ico + "|" + string.Join(",", Sugeridos().Select(x => x.Id)); if (k == feito) return; feito = k;
        lista = q.Length == 0 ? apps.Where(a => !a.Util).ToList() : apps.Where(a => a.Busca.Contains(q)).OrderBy(a => a.Busca.StartsWith(q) ? 0 : a.Busca.Contains(" " + q) ? 1 : 2).ThenByDescending(a => Uso(a)).Take(cols * rows).ToList();
        trilho.Children.Clear(); achados.Clear(); sel = q.Length > 0 && lista.Count > 0 ? 0 : -1; double x0 = (Width - cols * cel) / 2; int por = cols * rows, desloca = 0;
        if (q.Length == 0) { var s = Sugeridos(); if (s.Count >= 3) { desloca = cols; for (int i = 0; i < s.Count && i < cols; i++) Por(s[i], x0 + i * cel, 0); var r = new Rectangle { Width = cols * cel - 40, Height = 1, Fill = Ui.A(34) }; Canvas.SetLeft(r, x0 + 20); Canvas.SetTop(r, alt - 9); trilho.Children.Add(r); } }
        for (int i = 0; i < lista.Count; i++) { int n = i + desloca, p = n / por, c = n % por; Por(lista[i], p * Width + x0 + c % cols * cel, c / cols * alt); }
        pags = Math.Max(1, (lista.Count + desloca + por - 1) / por); if (lista.Count == 0 && q.Length > 0) Nada(busca.Text.Trim());
        pontos.Children.Clear(); for (int i = 0; i < pags && pags > 1; i++) { int n = i; var e = new Border { Width = 22, Height = 22, Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = new Ellipse { Width = 8, Height = 8, Fill = Brushes.White } }; e.MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs a) { a.Handled = true; Ir(n); }; pontos.Children.Add(e); }
        pag = 0; anda.BeginAnimation(TranslateTransform.XProperty, null); anda.X = 0; Pontos(); Marcar();
    }
    static int Uso(App a) { int n; return usos.TryGetValue(a.Id, out n) ? n : 0; }
    List<App> Sugeridos() { return apps.Where(a => Uso(a) > 1).OrderByDescending(a => Uso(a)).ThenBy(a => a.Nome).Take(Math.Max(1, cols)).ToList(); }
    void Por(App a, double x, double y)
    {
        FrameworkElement f = Dock.Pronto(a.Chave) ? Dock.Me.Cara(a.Nome, a.Chave, ico) : new Border { Width = ico, Height = ico, CornerRadius = new CornerRadius(ico * .24), Background = Ui.A(46), Child = Ui.Glyph(0xECAA, ico * .42) }; f.HorizontalAlignment = HorizontalAlignment.Center;
        var t = Ui.Text(a.Nome, 13, 245); t.TextAlignment = TextAlignment.Center; t.TextTrimming = TextTrimming.CharacterEllipsis; t.Margin = new Thickness(0, 8, 0, 0); t.MaxWidth = cel - 26; var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; s.Children.Add(f); s.Children.Add(t);
        var sc = new ScaleTransform(1, 1); f.RenderTransform = sc; f.RenderTransformOrigin = new Point(.5, .5); var b = new Border { Width = cel - 10, Height = alt - 12, Child = s, Background = Brushes.Transparent, CornerRadius = new CornerRadius(20), Cursor = Cursors.Hand, ToolTip = a.Nome.Length > 18 ? a.Nome : null }; System.Windows.Automation.AutomationProperties.SetName(b, a.Nome);
        Action<double> vai = v => { var d = new DoubleAnimation(v, TimeSpan.FromMilliseconds(130)) { EasingFunction = new CubicEase() }; sc.BeginAnimation(ScaleTransform.ScaleXProperty, d); sc.BeginAnimation(ScaleTransform.ScaleYProperty, d); };
        b.MouseEnter += delegate { vai(1.07); }; b.MouseLeave += delegate { vai(1); }; b.MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; vai(.93); }; b.MouseLeftButtonUp += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; Abrir(a, false); };
        b.MouseRightButtonUp += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; Menu(new[] { Tuple.Create("Abrir", new Action(delegate { Abrir(a, false); })), Tuple.Create("Abrir como administrador", new Action(delegate { Abrir(a, true); })), Tuple.Create("Desinstalar ou mudar", new Action(delegate { Fechar(); Sys.Open("ms-settings:appsfeatures", ""); })) }); };
        Canvas.SetLeft(b, x + 5); Canvas.SetTop(b, y); trilho.Children.Add(b); if (busca.Text.Trim().Length > 0) achados.Add(b);
    }
    void Nada(string q)
    {
        var s = new StackPanel { Width = 420 }; var t = Ui.Text("Nenhum app com esse nome", 17); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 60, 0, 22); s.Children.Add(t);
        s.Children.Add(Faixa(0xE8B7, "Procurar nos arquivos", delegate { Fechar(); Sys.Open("explorer.exe", "\"search-ms:query=" + Uri.EscapeDataString(q) + "&crumb=location:" + Uri.EscapeDataString(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)) + "\""); }));
        s.Children.Add(Faixa(0xE774, "Procurar na internet", delegate { Fechar(); Sys.Open("https://www.google.com/search?q=" + Uri.EscapeDataString(q), ""); })); Canvas.SetLeft(s, (Width - 420) / 2); trilho.Children.Add(s);
    }
    static Border Faixa(int g, string n, Action a) { var r = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; r.Children.Add(Ui.Glyph(g, 15)); var t = Ui.Text(n, 15); t.Margin = new Thickness(11, 0, 0, 0); r.Children.Add(t); var b = Ui.Button(r, a, null, 14); b.Height = 46; b.Margin = new Thickness(0, 0, 0, 10); b.BorderBrush = Ui.A(40); b.BorderThickness = new Thickness(1); return b; }
    void Pontos() { for (int i = 0; i < pontos.Children.Count; i++) ((Border)pontos.Children[i]).Child.Opacity = i == pag ? 1 : .36; }
    void Marcar() { for (int i = 0; i < achados.Count; i++) achados[i].Background = i == sel ? Ui.A(40) : Brushes.Transparent; }
    void Ir(int p) { p = Math.Max(0, Math.Min(pags - 1, p)); if (p == pag) return; pag = p; Pontos(); anda.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-pag * Width, TimeSpan.FromMilliseconds(330)) { EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut } }); }

    void Tecla(object o, KeyEventArgs e)
    {
        bool q = busca.Text.Trim().Length > 0; Key k = e.Key; if (k == Key.Escape) { if (q) busca.Clear(); else Fechar(); }
        else if (k == Key.Enter) { if (sel >= 0 && sel < lista.Count) Abrir(lista[sel], false); }
        else if (!q && (k == Key.Right || k == Key.PageDown || k == Key.Down)) Ir(pag + 1); else if (!q && (k == Key.Left || k == Key.PageUp || k == Key.Up)) Ir(pag - 1);
        else if (q && lista.Count > 0 && (k == Key.Right || k == Key.Left || k == Key.Down || k == Key.Up)) { int d = k == Key.Right ? 1 : k == Key.Left ? -1 : k == Key.Down ? cols : -cols; sel = Math.Max(0, Math.Min(lista.Count - 1, sel + d)); Marcar(); }
        else return; e.Handled = true;
    }
    void Abrir(App a, bool admin)
    {
        usos[a.Id] = Uso(a) + 1; try { File.WriteAllLines(Contas, usos.Select(x => x.Value + "|" + x.Key), Encoding.UTF8); } catch (IOException) { } Fechar();
        try { if (admin) Process.Start(new ProcessStartInfo("shell:AppsFolder\\" + a.Id) { UseShellExecute = true, Verb = "runas" }); else Process.Start("explorer.exe", "\"shell:AppsFolder\\" + a.Id + "\""); } catch (System.ComponentModel.Win32Exception) { }
    }
    void Menu(IEnumerable<Tuple<string, Action>> l)
    {
        var m = Dock.Escuro(); foreach (var x in l) { var a = x.Item2; var i = new MenuItem { Header = x.Item1 }; i.Click += delegate { a(); }; m.Items.Add(i); } menu = true; m.Closed += delegate { menu = false; if (Aberto && !IsActive) Fechar(); }; m.PlacementTarget = this; m.IsOpen = true;
    }
    void Energia()
    {
        var m = Dock.Escuro(); Action<ItemCollection, string, Action> add = (c, n, a) => { var i = new MenuItem { Header = n }; i.Click += delegate { Fechar(); a(); }; c.Add(i); };
        add(m.Items, "Bloquear", delegate { Sys.LockWorkStation(); }); add(m.Items, "Suspender", delegate { Sys.SetSuspendState(false, false, false); });
        // reiniciar e desligar pedem um segundo clique
        foreach (var x in new[] { Tuple.Create("Reiniciar", "/r /t 0"), Tuple.Create("Desligar", "/s /t 0") }) { var i = new MenuItem { Header = x.Item1 }; string ar = x.Item2; add(i.Items, "Sim, " + x.Item1.ToLowerInvariant(), delegate { Sys.Open("shutdown.exe", ar); }); m.Items.Add(i); }
        menu = true; m.Closed += delegate { menu = false; if (Aberto && !IsActive) Fechar(); }; m.PlacementTarget = this; m.IsOpen = true;
    }

    // ---------- abrir e fechar ----------
    public void Alternar() { if (Aberto) Fechar(); else if ((DateTime.Now - fechou).TotalMilliseconds > 180) Mostrar(); }
    void Preencher() { Medir(); Background = Dock.FundoInicio(); if (busca.Text.Length > 0) busca.Clear(); else Montar(); pag = 0; anda.BeginAnimation(TranslateTransform.XProperty, null); anda.X = 0; Pontos(); }
    void Mostrar()
    {
        if (apps.Count == 0) { Ler(); } else if ((DateTime.Now - lido).TotalSeconds > 60) Ler();
        Preencher(); Aberto = true; SetLayeredWindowAttributes(me, 0, 0, 2); Show(); Sys.Focus(me); Activate(); busca.Focus(); Dock.Me.PraFrente(); if (TopBar.Me != null) Native.SetWindowPos(new WindowInteropHelper(TopBar.Me).Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13);
        var d = new DoubleAnimation(1.09, 1, TimeSpan.FromMilliseconds(260)) { EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut } }; zoom.BeginAnimation(ScaleTransform.ScaleXProperty, d); zoom.BeginAnimation(ScaleTransform.ScaleYProperty, d); Clarear(true);
    }
    EventHandler quadro; double tom;
    void Clarear(bool abre)
    {
        if (quadro != null) CompositionTarget.Rendering -= quadro; var t = Stopwatch.StartNew(); double de = tom; quadro = delegate { double k = Math.Min(1, t.ElapsedMilliseconds / (abre ? 170.0 : 120.0)); tom = de + ((abre ? 1 : 0) - de) * k; SetLayeredWindowAttributes(me, 0, (byte)(255 * tom), 2); if (k >= 1) { CompositionTarget.Rendering -= quadro; quadro = null; if (!abre) Hide(); } }; CompositionTarget.Rendering += quadro;
    }
    public void Fechar() { if (!Aberto) return; Aberto = false; fechou = DateTime.Now; Clarear(false); }

    // usado nos testes: desenha sem abrir a janela
    public static bool Lido { get { return apps.Count > 0; } }
    public BitmapSource Foto(string texto, int p)
    {
        Medir(); Background = Dock.FundoInicio(); busca.Text = texto; Montar(); pag = Math.Min(p, pags - 1); anda.X = -pag * Width; Pontos(); var r = (Grid)Content; r.Background = Background; r.Measure(new Size(Width, Height)); r.Arrange(new Rect(0, 0, Width, Height)); r.UpdateLayout();
        var b = new RenderTargetBitmap((int)Width, (int)Height, 96, 96, PixelFormats.Pbgra32); b.Render(r); r.Background = Brushes.Transparent; return b;
    }
}
