// SQL OS Turbo (versao C#). Ajusta o Windows em 3 niveis e desfaz tudo. Sem administrador e sem servico.
// Linha de comando: /nivel 1|2|3   /desfazer   /limpar   (saida 0 = deu certo)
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
using System.Windows.Media;
using Microsoft.Win32;

[assembly: AssemblyTitle("SQL OS Turbo")]
[assembly: AssemblyProduct("SQL OS Turbo")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

class Item { public int Nivel; public char Tipo; public string Chave, Nome, Forma, Valor; }

static class Motor
{
    [StructLayout(LayoutKind.Sequential)] struct Anim { public int Tam, Min; }
    [StructLayout(LayoutKind.Sequential)] struct Mem { public int Tam, Uso; public ulong Total, Livre, a, b, c, d, e; }
    [StructLayout(LayoutKind.Sequential)] struct Bat { public byte Ac, Flag, Pct, Sis; public int a, b; }
    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")] static extern bool Spi(int a, int p, ref int v, int f);
    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")] static extern bool SpiSet(int a, int p, IntPtr v, int f);
    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")] static extern bool SpiAnim(int a, int p, ref Anim v, int f);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeoutW(IntPtr h, int m, IntPtr w, string l, int f, int t, out IntPtr r);
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Mem m);
    [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out Bat b);
    [DllImport("powrprof.dll")] static extern int PowerGetActiveScheme(IntPtr k, out IntPtr g);
    [DllImport("powrprof.dll")] static extern int PowerSetActiveScheme(IntPtr k, ref Guid g);
    [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);

    static readonly Guid Alto = new Guid("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
    public static List<Item> Itens = new List<Item>(); public static List<KeyValuePair<int, string>> Grupos = new List<KeyValuePair<int, string>>();

    static Motor()
    {
        int n = 1; string t; using (var r = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("ajustes.txt"), Encoding.UTF8)) t = r.ReadToEnd();
        foreach (string l in t.Split('\n').Select(x => x.TrimEnd('\r')))
        {
            if (l.Length == 0 || l[0] == '#') continue; string[] p = l.Split('|');
            if (l[0] == '@') { n = l[1] - '0'; Grupos.Add(new KeyValuePair<int, string>(n, p[1])); }
            else if (p[0] == "r") Itens.Add(new Item { Nivel = n, Tipo = 'r', Chave = p[1], Nome = p[2], Forma = p[3], Valor = p[4] });
            else if (p[0] == "v") Itens.Add(new Item { Nivel = n, Tipo = 'v', Nome = p[1], Valor = p[2] });
            else if (p[0] == "e") Itens.Add(new Item { Nivel = n, Tipo = 'e' });
        }
    }

    public static string Arquivo
    {
        get
        {
            string d = Environment.GetEnvironmentVariable("SQLOS_DADOS"); if (string.IsNullOrEmpty(d)) d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SQLOS");
            Directory.CreateDirectory(d); return Path.Combine(d, "turbo-antes.txt");
        }
    }
    public static double Gb { get { var m = new Mem { Tam = Marshal.SizeOf(typeof(Mem)) }; GlobalMemoryStatusEx(ref m); return m.Total / 1073741824.0; } }
    public static int Sugestao { get { double g = Gb; int c = Environment.ProcessorCount; return g < 4.5 || c <= 2 ? 3 : g < 8.5 ? 2 : 1; } }
    static bool TemBateria { get { Bat b; return !GetSystemPowerStatus(out b) || (b.Flag & 128) == 0; } }   // 255 (desconhecido) conta como sem bateria

    // ---------- efeitos visuais ----------
    static int Cod(string n) { return n == "janelas" ? 0x48 : n == "area" ? 0x1042 : n == "sombra" ? 0x1024 : n == "menus" ? 0x103E : 0; }
    static int Ver(string n) { int c = Cod(n), v = 0; if (c == 0x48) { var a = new Anim { Tam = 8 }; if (!SpiAnim(c, 8, ref a, 0)) throw new Exception("não li o efeito " + n); return a.Min != 0 ? 1 : 0; } if (!Spi(c, 0, ref v, 0)) throw new Exception("não li o efeito " + n); return v != 0 ? 1 : 0; }
    static void Por(string n, int v) { int c = Cod(n) + 1; bool ok; if (c == 0x49) { var a = new Anim { Tam = 8, Min = v }; ok = SpiAnim(c, 8, ref a, 1); } else ok = SpiSet(c, 0, (IntPtr)v, 1); if (!ok) throw new Exception("não mudei o efeito " + n); }

    // ---------- energia ----------
    static Guid Plano() { IntPtr p; if (PowerGetActiveScheme(IntPtr.Zero, out p) != 0) return Guid.Empty; var g = (Guid)Marshal.PtrToStructure(p, typeof(Guid)); LocalFree(p); return g; }

    // ---------- registro: devolve null quando o valor tem um tipo inesperado (ai o ajuste e pulado) ----------
    static string Antes(Item i)
    {
        using (RegistryKey k = Registry.CurrentUser.OpenSubKey(i.Chave))
        {
            object o = k == null ? null : k.GetValue(i.Nome, null, RegistryValueOptions.DoNotExpandEnvironmentNames); string c = "r|" + i.Chave + "|" + i.Nome + "|"; if (o == null) return c + "-|";
            RegistryValueKind t = k.GetValueKind(i.Nome); if (t == RegistryValueKind.DWord) return c + "d|" + unchecked((uint)(int)o); if (t == RegistryValueKind.String && ((string)o).IndexOfAny(new[] { '\r', '\n' }) < 0) return c + "s|" + o; return null;
        }
    }
    static void Gravar(string chave, string nome, string forma, string valor)
    {
        if (forma == "-") { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(chave, true)) if (k != null) k.DeleteValue(nome, false); return; }
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(chave)) if (forma == "d") k.SetValue(nome, unchecked((int)uint.Parse(valor)), RegistryValueKind.DWord); else k.SetValue(nome, valor, RegistryValueKind.String);
    }
    // Avisa as janelas abertas em paralelo e espera no maximo 1,5 s: programa travado nao segura o app
    static void Avisar()
    {
        var ts = new[] { "ImmersiveColorSet", "TraySettings", "Policy" }.Select(s => new Thread(new ThreadStart(delegate { IntPtr r; SendMessageTimeoutW((IntPtr)0xffff, 0x1A, IntPtr.Zero, s, 2, 100, out r); })) { IsBackground = true }).ToList();
        ts.ForEach(t => t.Start()); var rel = Stopwatch.StartNew(); foreach (Thread t in ts) t.Join((int)Math.Max(0, 1500 - rel.ElapsedMilliseconds));
    }

    public static int Atual { get { try { string l = File.ReadLines(Arquivo).FirstOrDefault(); return l != null && l.StartsWith("nivel|") ? l[6] - '0' : 0; } catch (IOException) { return 0; } } }

    // Primeiro anota como estava, depois muda. Trocar de nivel desfaz o anterior antes.
    public static void Aplicar(int nivel)
    {
        if (File.Exists(Arquivo)) Desfazer();
        var antes = new List<string> { "nivel|" + nivel }; var fazer = new List<Item>();
        foreach (Item i in Itens.Where(x => x.Nivel <= nivel))
        {
            string a = i.Tipo == 'r' ? Antes(i) : i.Tipo == 'v' ? "v|" + i.Nome + "|" + Ver(i.Nome) : TemBateria || Plano() == Guid.Empty ? null : "e|" + Plano();
            if (a != null) { antes.Add(a); fazer.Add(i); }
        }
        string tmp = Arquivo + ".novo"; File.WriteAllLines(tmp, antes, new UTF8Encoding(false)); File.Move(tmp, Arquivo);
        foreach (Item i in fazer)
            if (i.Tipo == 'r') Gravar(i.Chave, i.Nome, i.Forma, i.Valor); else if (i.Tipo == 'v') Por(i.Nome, int.Parse(i.Valor)); else { Guid g = Alto; PowerSetActiveScheme(IntPtr.Zero, ref g); }   // alguns PCs nao tem esse plano: fica como estava
        Avisar();
    }

    public static bool Desfazer()
    {
        if (!File.Exists(Arquivo)) return false; string erro = null;
        // de tras para frente: o interruptor geral dos efeitos volta antes dos outros
        foreach (string l in File.ReadAllLines(Arquivo, Encoding.UTF8).Reverse())
        {
            string[] p = l.Split(new[] { '|' }, 5);
            try { if (p[0] == "r") Gravar(p[1], p[2], p[3], p[4]); else if (p[0] == "v") Por(p[1], int.Parse(p[2])); else if (p[0] == "e") { var g = new Guid(p[1]); PowerSetActiveScheme(IntPtr.Zero, ref g); } }
            catch (Exception e) { erro = e.Message; }
        }
        Avisar(); if (erro != null) throw new Exception(erro); File.Delete(Arquivo); return true;
    }

    // Apaga da pasta temporaria do usuario so arquivos parados ha mais de 7 dias. Nao entra em atalhos de pasta.
    public static long Limpar()
    {
        long total = 0; DateTime lim = DateTime.UtcNow.AddDays(-7); var fila = new Stack<string>(); fila.Push(Path.GetTempPath());
        while (fila.Count > 0)
        {
            FileSystemInfo[] tudo; try { tudo = new DirectoryInfo(fila.Pop()).GetFileSystemInfos(); } catch (Exception) { continue; }
            foreach (FileSystemInfo f in tudo)
                try
                {
                    if ((f.Attributes & FileAttributes.ReparsePoint) != 0) continue; if (f is DirectoryInfo) { fila.Push(f.FullName); continue; }
                    if (f.LastWriteTimeUtc < lim && f.CreationTimeUtc < lim) { long n = ((FileInfo)f).Length; f.Delete(); total += n; }
                }
                catch (Exception) { }   // em uso: fica
        }
        return total;
    }
}

static class Turbo
{
    static readonly string[] Nomes = { "", "PC normal", "PC fraco", "PC ultra fraco" }, Sub = { "", "Fica bonito igual, só tira o que atrapalha.", "Menos efeitos e menos coisa rodando escondida.", "Visual simples, tudo pelo desempenho." };

    [STAThread]
    static int Main(string[] a)
    {
        try
        {
            int n = Array.IndexOf(a, "/nivel"); if (n >= 0) { int v; if (n + 1 >= a.Length || !int.TryParse(a[n + 1], out v) || v < 1 || v > 3) return 2; Motor.Aplicar(v); return 0; }
            if (a.Contains("/desfazer")) { Motor.Desfazer(); return 0; } if (a.Contains("/limpar")) { Motor.Limpar(); return 0; }
        }
        catch (Exception) { return 1; }
        Janela(); return 0;
    }

    static SolidColorBrush C(byte a, byte r, byte g, byte b) { return new SolidColorBrush(Color.FromArgb(a, r, g, b)); }
    static TextBlock Tx(string s, double z, byte a) { return new TextBlock { Text = s, FontSize = z, Foreground = C(a, 255, 255, 255), TextWrapping = TextWrapping.Wrap }; }
    static Border Bt(string s, bool forte, Action f)
    {
        var t = Tx(s, 14, 255); t.FontWeight = FontWeights.SemiBold; if (forte) t.Foreground = C(255, 18, 18, 20);
        var b = new Border { Child = t, Background = forte ? Brushes.WhiteSmoke : C(34, 255, 255, 255), CornerRadius = new CornerRadius(12), Padding = new Thickness(18, 10, 18, 11), Margin = new Thickness(0, 0, 10, 0), Cursor = Cursors.Hand };
        b.MouseEnter += delegate { b.Opacity = .82; }; b.MouseLeave += delegate { b.Opacity = 1; }; b.MouseLeftButtonUp += delegate { f(); }; return b;
    }

    static void Janela()
    {
        int sug = Motor.Sugestao, sel = Motor.Atual > 0 ? Motor.Atual : sug; bool busy = false; var cards = new Border[4]; var selos = new TextBlock[4];
        var w = new Window { Title = "SQL OS Turbo", Width = 860, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.CanMinimize, WindowStartupLocation = WindowStartupLocation.CenterScreen, Background = C(255, 24, 24, 27), FontFamily = new FontFamily("Segoe UI") };
        var s = new StackPanel { Margin = new Thickness(28, 22, 28, 24) }; w.Content = s; var h = Tx("SQL OS Turbo", 26, 255); h.FontWeight = FontWeights.SemiBold; s.Children.Add(h);
        var d = Tx(string.Format("Seu PC: {0:0} GB de memória, {1} núcleos lógicos. Sugestão: {2}.", Motor.Gb, Environment.ProcessorCount, Nomes[sug]), 14, 170); d.Margin = new Thickness(0, 4, 0, 18); s.Children.Add(d);
        var g = new Grid(); s.Children.Add(g); var st = Tx("Escolha um nível e clique em Aplicar. Dá para desfazer quando quiser.", 13.5, 200);
        Action pintar = delegate { int at = Motor.Atual; for (int i = 1; i < 4; i++) { cards[i].BorderBrush = i == sel ? C(255, 10, 132, 255) : C(26, 255, 255, 255); cards[i].Background = i == sel ? C(40, 10, 132, 255) : C(14, 255, 255, 255); selos[i].Text = i == at ? "Aplicado" : i == sug ? "Sugerido" : " "; } };
        for (int i = 1; i < 4; i++)
        {
            int n = i; g.ColumnDefinitions.Add(new ColumnDefinition()); var c = new StackPanel(); selos[i] = Tx(" ", 12, 255); selos[i].Foreground = C(255, 100, 176, 255); c.Children.Add(selos[i]);
            var t = Tx(Nomes[i], 19, 255); t.FontWeight = FontWeights.SemiBold; c.Children.Add(t); var u = Tx(Sub[i], 13, 160); u.Margin = new Thickness(0, 3, 0, 12); u.MinHeight = 36; c.Children.Add(u);
            if (i > 1) { var m = Tx("Tudo do anterior, e mais:", 13, 215); m.Margin = new Thickness(0, 0, 0, 6); c.Children.Add(m); }
            foreach (var x in Motor.Grupos.Where(q => q.Key == n)) { var l = Tx("•  " + x.Value, 13, 215); l.Margin = new Thickness(0, 0, 0, 6); c.Children.Add(l); }
            cards[i] = new Border { Child = c, CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(2), Padding = new Thickness(16, 12, 14, 12), Margin = new Thickness(i == 1 ? 0 : 6, 0, i == 3 ? 0 : 6, 0), Cursor = Cursors.Hand };
            cards[i].MouseLeftButtonUp += delegate { if (busy) return; sel = n; pintar(); }; Grid.SetColumn(cards[i], i - 1); g.Children.Add(cards[i]);
        }
        Action<string, Func<string>> rodar = delegate(string antes, Func<string> f)
        {
            if (busy) return; busy = true; st.Text = antes; var th = new Thread(new ThreadStart(delegate { string r; try { r = f(); } catch (Exception e) { r = "Não deu certo: " + e.Message; } w.Dispatcher.BeginInvoke(new Action(delegate { busy = false; st.Text = r; pintar(); })); })); th.Start();
        };
        st.Margin = new Thickness(2, 16, 0, 16); s.Children.Add(st); var row = new WrapPanel(); s.Children.Add(row);
        row.Children.Add(Bt("Aplicar", true, delegate { int n = sel; rodar("Aplicando...", delegate { Motor.Aplicar(n); return Nomes[n] + " aplicado. Alguns efeitos só mudam depois de sair e entrar de novo no Windows."; }); }));
        row.Children.Add(Bt("Desfazer tudo", false, delegate { rodar("Desfazendo...", delegate { return Motor.Desfazer() ? "Pronto, voltou como estava antes." : "Não tem nada para desfazer."; }); }));
        row.Children.Add(Bt("Limpar temporários", false, delegate
        {
            if (busy || MessageBox.Show(w, "Apagar os arquivos temporários parados há mais de 7 dias? Isso não dá para desfazer.", "SQL OS Turbo", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            rodar("Limpando...", delegate { return string.Format("Limpeza feita: {0:0.0} MB liberados.", Motor.Limpar() / 1048576.0); });
        }));
        row.Children.Add(Bt("O que abre com o Windows", false, delegate { Process.Start("ms-settings:startupapps"); }));
        pintar(); new Application().Run(w);
    }
}
