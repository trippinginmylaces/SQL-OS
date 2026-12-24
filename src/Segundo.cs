// Apps em segundo plano, no estilo do iPhone: os que ficam escondidos perto do relogio do Windows e os minimizados.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

// le os icones que os programas puseram na barra do Windows e repassa o clique para eles
static class Bandeja
{
    public class Ico { public IntPtr H; public uint Id, Msg, Ver, Pid; public IntPtr Icone; public string Dica = "", Exe = ""; public bool Protegido; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint ms, out IntPtr r);
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(uint pid);
    [DllImport("kernel32.dll")] static extern IntPtr VirtualAllocEx(IntPtr p, IntPtr a, IntPtr s, uint t, uint pr);
    [DllImport("kernel32.dll")] static extern bool VirtualFreeEx(IntPtr p, IntPtr a, IntPtr s, uint t);
    [DllImport("kernel32.dll")] static extern bool ReadProcessMemory(IntPtr p, IntPtr a, byte[] b, IntPtr n, out IntPtr r);

    // o Windows 11 mudou essa parte e nao tem mais esta janela: la a setinha mostra a barra original
    public static bool Tem { get { return IntPtr.Size == 8 && Sys.FindWindow("NotifyIconOverflowWindow", null) != IntPtr.Zero; } }
    static IntPtr Filho(IntPtr p, string c) { return p == IntPtr.Zero && c != "Shell_TrayWnd" && c != "NotifyIconOverflowWindow" ? IntPtr.Zero : FindWindowEx(p, IntPtr.Zero, c, null); }
    static bool Le(IntPtr p, long a, byte[] b) { IntPtr r; return a != 0 && ReadProcessMemory(p, new IntPtr(a), b, new IntPtr(b.Length), out r); }

    public static List<Ico> Ler()
    {
        var o = new List<Ico>(); if (IntPtr.Size != 8) return o;
        foreach (IntPtr h in new[] { Filho(Filho(Filho(Filho(IntPtr.Zero, "Shell_TrayWnd"), "TrayNotifyWnd"), "SysPager"), "ToolbarWindow32"), Filho(Filho(IntPtr.Zero, "NotifyIconOverflowWindow"), "ToolbarWindow32") })
        {
            IntPtr n, x; if (h == IntPtr.Zero || SendMessageTimeout(h, 0x418, IntPtr.Zero, IntPtr.Zero, 2, 300, out n) == IntPtr.Zero) continue;
            uint dono; Native.GetWindowThreadProcessId(h, out dono); IntPtr p = Native.OpenProcess(0x18, false, dono); if (p == IntPtr.Zero) continue; IntPtr m = VirtualAllocEx(p, IntPtr.Zero, new IntPtr(4096), 0x1000, 4);
            try
            {
                for (int i = 0; m != IntPtr.Zero && i < Math.Min(80, n.ToInt32()); i++)
                {
                    if (SendMessageTimeout(h, 0x417, new IntPtr(i), m, 2, 300, out x) == IntPtr.Zero || x == IntPtr.Zero) break;
                    byte[] b = new byte[32], d = new byte[32], w = new byte[520]; if (!Le(p, m.ToInt64(), b) || (b[8] & 8) != 0 || !Le(p, BitConverter.ToInt64(b, 16), d)) continue;
                    var c = new Ico { H = new IntPtr(BitConverter.ToInt64(d, 0)), Id = BitConverter.ToUInt32(d, 8), Msg = BitConverter.ToUInt32(d, 12), Ver = BitConverter.ToUInt32(d, 20), Icone = new IntPtr(BitConverter.ToInt64(d, 24)) };
                    Native.GetWindowThreadProcessId(c.H, out c.Pid); if (c.Pid == 0 || c.Pid == dono) continue;   // os do proprio Windows (rede, som) ja estao na barra de cima
                    var t = new byte[256]; if (Le(p, BitConverter.ToInt64(b, 24), t)) { string q = Encoding.Unicode.GetString(t); int z = q.IndexOf('\0'); c.Dica = (z >= 0 ? q.Substring(0, z) : q).Trim(); }
                    c.Exe = Native.ExeOf(c.H);
                    // programa fechado a forca deixa um icone fantasma, e o Windows pode dar a janela dele para outro: confere o dono anotado no icone
                    if (c.Exe != "" && Le(p, BitConverter.ToInt64(b, 16) + 48, w)) { string q = Encoding.Unicode.GetString(w); int z = q.IndexOf('\0'); if (z >= 0) q = q.Substring(0, z); q = q.Substring(q.LastIndexOf('\\') + 1); if (q.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && !string.Equals(q, Path.GetFileName(c.Exe), StringComparison.OrdinalIgnoreCase)) continue; }
                    o.RemoveAll(k => k.H == c.H && k.Id == c.Id); if (c.Exe == "") { if (c.Dica == "") continue; c.Protegido = true; c.Exe = "sistema:" + c.Pid; } o.Add(c);
                }
            }
            finally { if (m != IntPtr.Zero) VirtualFreeEx(p, m, IntPtr.Zero, 0x8000); Native.CloseHandle(p); }
        }
        return o;
    }

    static void Manda(Ico c, uint m)
    {
        Native.POINT q; Native.GetCursorPos(out q);
        if (c.Ver >= 4) Native.PostMessage(c.H, c.Msg, new IntPtr((q.Y << 16) | (q.X & 0xFFFF)), new IntPtr((long)((c.Id << 16) | m))); else Native.PostMessage(c.H, c.Msg, new IntPtr((long)c.Id), new IntPtr((long)m));
    }
    static void Licenca(Ico c) { Sys.Key(0xE8); AllowSetForegroundWindow(c.Pid); }   // deixa o programa vir para a frente
    public static void Clique(Ico c) { Licenca(c); Manda(c, 0x201); Manda(c, 0x202); if (c.Ver >= 3) Manda(c, 0x400); }
    public static void Duplo(Ico c) { Licenca(c); Manda(c, 0x201); Manda(c, 0x202); Manda(c, 0x203); Manda(c, 0x202); }
    public static void Menu(Ico c) { Licenca(c); Manda(c, 0x204); Manda(c, 0x205); if (c.Ver >= 3) Manda(c, 0x7B); }
}

class Segundo
{
    const double W = 104, L = 3 * W + 2 * 9 + 34;
    class Item { public string Nome, Exe; public Bandeja.Ico Ico; public List<IntPtr> Jan = new List<IntPtr>(); public string Chave; public bool Fixo, Loja; }
    readonly StackPanel lista = new StackPanel(); readonly TextBlock dica = Ui.Text("", 11.5, 150); public readonly Panel2 Painel; List<Item> tudo = new List<Item>();

    public Segundo()
    {
        var s = new StackPanel(); var t = Ui.Text("Em segundo plano", 20); t.FontWeight = FontWeights.SemiBold; t.Margin = new Thickness(6, 0, 0, 12); s.Children.Add(t);
        s.Children.Add(new ScrollViewer { Content = lista, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, MaxHeight = Math.Max(300, SystemParameters.PrimaryScreenHeight * .6), Focusable = false });
        dica.HorizontalAlignment = HorizontalAlignment.Center; dica.Margin = new Thickness(0, 4, 0, 0); s.Children.Add(dica);
        Painel = new Panel2(s, L, .6, 34); Painel.Pinta = Desenhar;
    }

    public void Abrir(double centro, double y, double larg)
    {
        if (!Painel.Aberto && !Painel.Recente) { Ler(); Desenhar(); } Painel.Flip(Math.Max(8, Math.Min(larg - L - 8, centro - L / 2)), y);
    }

    static bool Windows(string e) { return e.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\", StringComparison.OrdinalIgnoreCase); }
    static bool Meu(string e) { return e.EndsWith("\\SQLOS.exe", StringComparison.OrdinalIgnoreCase); }

    static bool Loja(string e) { return e.EndsWith("\\ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase); }   // todos os apps da Loja usam o mesmo programa: cada janela e um app
    // desenho proprio, icone do programa, o que ele pos na barra do Windows ou, se nao tiver nada, a inicial
    static string ChaveDe(string exe, string nome, IntPtr h, bool sistema)
    {
        if (Dock.Pronto(exe) || !sistema && Dock.Raw(exe) != null) return exe; string k = "bandeja:" + exe; if (Dock.Pronto(k)) return k; BitmapSource b = DoIcone(h) as BitmapSource;
        if (b != null) { var q = new FormatConvertedBitmap(b, PixelFormats.Bgra32, null, 0); q.Freeze(); if (Dock.Guardar(k, q)) return k; } Simbolo.Inicial(k, nome); return k;
    }

    void Ler()
    {
        var r = new List<Item>(); var jan = Sys.AppWindows();
        foreach (Bandeja.Ico c in Enumerable.Reverse(Bandeja.Ler()))
        {
            if (Meu(c.Exe) || r.Any(x => string.Equals(x.Exe, c.Exe, StringComparison.OrdinalIgnoreCase))) continue; bool w = c.Protegido || Windows(c.Exe); var i = new Item { Exe = c.Exe, Ico = c, Fixo = w };
            string d = c.Dica.Split('\n')[0]; int z = d.IndexOf(" - "); if (z > 0) d = d.Substring(0, z); i.Nome = w && d != "" ? d.Trim() : Sys.NameOf(c.H);
            i.Jan = jan.Where(x => string.Equals(x.Value, c.Exe, StringComparison.OrdinalIgnoreCase)).Select(x => x.Key).ToList();
            i.Chave = ChaveDe(c.Exe, i.Nome, c.Icone, w); r.Add(i);
        }
        foreach (var g in jan.GroupBy(x => Loja(x.Value) ? x.Value + x.Key : x.Value.ToLowerInvariant()))   // minimizados tambem estao em segundo plano
        {
            var l = g.Select(x => x.Key).ToList(); string e = g.First().Value; bool loja = Loja(e); if (Meu(e) || !l.All(Native.IsIconic) || !loja && r.Any(x => string.Equals(x.Exe, e, StringComparison.OrdinalIgnoreCase))) continue;
            r.Add(new Item { Exe = e, Nome = Sys.NameOf(l[0]), Jan = l, Loja = loja, Chave = loja ? ChaveDe(Inicio.ChaveDe(Native.TitleOf(l[0])) ?? "loja:" + Native.TitleOf(l[0]), Native.TitleOf(l[0]), IntPtr.Zero, false) : ChaveDe(e, Sys.NameOf(l[0]), IntPtr.Zero, false) });
        }
        tudo = r.OrderBy(x => x.Fixo).ThenBy(x => x.Nome, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    static ImageSource DoIcone(IntPtr h) { try { if (h == IntPtr.Zero) return null; var b = Imaging.CreateBitmapSourceFromHIcon(h, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); b.Freeze(); return b; } catch { return null; } }

    void Desenhar()
    {
        lista.Children.Clear(); dica.Text = tudo.Any(x => !x.Fixo) ? "Clique para abrir, arraste para cima para fechar" : ""; dica.Visibility = dica.Text == "" ? Visibility.Collapsed : Visibility.Visible;
        if (tudo.Count == 0) { var g = Ui.Glyph(0xE73E, 32); g.Opacity = .45; g.Margin = new Thickness(0, 26, 0, 12); lista.Children.Add(g); var x = Ui.Text("Nada em segundo plano", 14, 200); x.HorizontalAlignment = HorizontalAlignment.Center; x.Margin = new Thickness(0, 0, 0, 34); lista.Children.Add(x); return; }
        var u = new WrapPanel { Margin = new Thickness(0, 0, -9, 0) }; foreach (Item i in tudo) u.Children.Add(Cartao(i)); lista.Children.Add(u);
    }

    Border Cartao(Item i)
    {
        var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; FrameworkElement ic = Dock.Me.Cara(i.Nome, i.Chave, 50); ic.HorizontalAlignment = HorizontalAlignment.Center;   // o mesmo visual dos icones da dock
        s.Children.Add(ic); var n = Ui.Text(i.Nome, 12); n.TextTrimming = TextTrimming.CharacterEllipsis; n.HorizontalAlignment = HorizontalAlignment.Center; n.Margin = new Thickness(7, 9, 7, 0); s.Children.Add(n);
        var xt = Ui.Glyph(0xE711, 8); var x = new Border { Child = xt, Height = 20, MinWidth = 20, CornerRadius = new CornerRadius(10), Background = Ui.A(60), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 6, 6, 0), Visibility = Visibility.Hidden, Cursor = Cursors.Hand, ToolTip = "Fechar" };
        var g = new Grid(); g.Children.Add(s); g.Children.Add(x); var mv = new TranslateTransform(); string dt = i.Ico != null && i.Ico.Dica != "" ? i.Ico.Dica : i.Nome;
        var b = new Border { Child = g, Width = W, Height = 108, CornerRadius = new CornerRadius(24), Background = Ui.A(28), Margin = new Thickness(0, 0, 9, 9), Cursor = Cursors.Hand, RenderTransform = mv, ToolTip = i.Jan.Count > 0 && i.Jan.All(Native.IsIconic) && i.Ico == null ? dt + " (minimizado)" : dt };
        bool certeza = false; double y0 = 0; bool preso = false;
        x.MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; };
        x.MouseLeftButtonUp += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; if (certeza) { Sumir(i, b, mv); return; } certeza = true; var f = Ui.Text("Fechar?", 10.5); f.FontWeight = FontWeights.SemiBold; f.Margin = new Thickness(8, 0, 8, 1); x.Child = f; x.Background = new SolidColorBrush(Color.FromRgb(255, 69, 58)); };
        b.MouseEnter += delegate { b.Background = Ui.A(50); if (!i.Fixo) x.Visibility = Visibility.Visible; };
        b.MouseLeave += delegate { b.Background = Ui.A(28); x.Visibility = Visibility.Hidden; certeza = false; x.Child = xt; x.Background = Ui.A(60); };
        b.MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; preso = b.CaptureMouse(); y0 = e.GetPosition(lista).Y; };
        b.MouseMove += delegate(object o, MouseEventArgs e) { if (!preso || i.Fixo) return; double d = Math.Min(0, e.GetPosition(lista).Y - y0); mv.BeginAnimation(TranslateTransform.YProperty, null); b.BeginAnimation(UIElement.OpacityProperty, null); mv.Y = d; b.Opacity = Math.Max(.25, 1 + d / 150); };
        b.MouseLeftButtonUp += delegate(object o, MouseButtonEventArgs e) { if (!preso) return; preso = false; double d = e.GetPosition(lista).Y - y0; b.ReleaseMouseCapture(); if (!i.Fixo && d < -55) Sumir(i, b, mv); else if (Math.Abs(d) < 8) Abrir(i); else { var a = new DoubleAnimation(0, TimeSpan.FromMilliseconds(180)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }; mv.BeginAnimation(TranslateTransform.YProperty, a); b.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(180))); } };
        b.MouseRightButtonUp += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; if (i.Ico == null) return; Painel.Close2(); Bandeja.Menu(i.Ico); };   // menu do proprio programa
        return b;
    }

    static List<IntPtr> Janelas(Item i) { return i.Loja ? i.Jan.Where(h => Native.IsWindow(h) && Native.IsWindowVisible(h)).ToList() : Janelas(i.Exe); }
    static List<IntPtr> Janelas(string exe) { return Sys.AppWindows().Where(x => string.Equals(x.Value, exe, StringComparison.OrdinalIgnoreCase)).Select(x => x.Key).ToList(); }
    // qualquer coisa que o programa tenha mostrado, inclusive menu ou janelinha
    static int Visiveis(string exe) { int n = 0; Native.EnumWindows(delegate(IntPtr h, IntPtr l) { Native.RECT r; if (Native.IsWindowVisible(h) && Native.GetWindowRect(h, out r) && r.R - r.L > 20 && r.B - r.T > 20 && string.Equals(Native.ExeOf(h), exe, StringComparison.OrdinalIgnoreCase)) n++; return true; }, IntPtr.Zero); return n; }

    async void Abrir(Item i)
    {
        Painel.Close2(); var j = Janelas(i); if (j.Count > 0) { Sys.Focus(j[0]); return; } if (i.Ico == null) return;
        int antes = Visiveis(i.Exe); Bandeja.Clique(i.Ico); await Task.Delay(650); if (Visiveis(i.Exe) <= antes) Bandeja.Duplo(i.Ico);   // alguns so abrem com dois cliques
        for (int k = 0; k < 10; k++) { await Task.Delay(200); j = Janelas(i); if (j.Count > 0) { if (Native.GetForegroundWindow() != j[0]) Sys.Focus(j[0]); return; } }
    }

    void Sumir(Item i, Border b, TranslateTransform mv)
    {
        var t = TimeSpan.FromMilliseconds(190); var a = new DoubleAnimation(-150, t) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } }; b.IsHitTestVisible = false;
        a.Completed += delegate { tudo.Remove(i); Desenhar(); }; mv.BeginAnimation(TranslateTransform.YProperty, a); b.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, t)); Fechar(i);
    }

    // primeiro pede para fechar, para o programa poder perguntar se quer salvar; so encerra o que nao tem mais janela aberta
    static async void Fechar(Item i)
    {
        if (i.Fixo) return; foreach (IntPtr h in Janelas(i)) Native.PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); if (i.Ico == null) return;
        for (int k = 0; k < 12; k++) { await Task.Delay(200); if (Janelas(i).Count == 0) break; } if (Janelas(i).Count > 0) return;
        await Task.Run(delegate
        {
            int eu; using (var q = Process.GetCurrentProcess()) eu = q.SessionId;
            foreach (Process p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(i.Exe))) using (p) try { if (p.SessionId == eu && string.Equals(p.MainModule.FileName, i.Exe, StringComparison.OrdinalIgnoreCase)) p.Kill(); } catch { }
        });
    }
}