// Area de trabalho no estilo do iOS: icones dos atalhos, pastas, lixeira, ponteiro do mouse e cor de selecao.
// Nada e trocado no lugar: o que havia antes fica anotado em mesa-antes.txt e volta quando a pessoa escolhe "Do Windows".
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using Arquivo = System.IO.Path;
using Path = System.Windows.Shapes.Path;

static class Mesa
{
    // ---------- o que existe para escolher ----------
    public static readonly string[] Icones = { "Do Windows|nao", "Igual à dock|dock", "Colorido|cor", "Escuro|escuro", "Vidro|vidro", "Cor do tema|solido", "Branco|claro" };
    public static readonly string[] Pastas = { "Do Windows|nao", "Pasta azul|arquivos", "Cor do tema|tema", "Escura|escura", "Clara|clara", "Grupo do iPhone|ios" };
    public static readonly string[] Ponteiros = { "Do Windows|nao", "Seta do iPad|preta", "Seta branca|branca", "Seta de vidro|vidro", "Seta na cor do tema|tema", "Bolinha do iPad|ipad", "Bolinha escura|noite", "Bolinha na cor do tema|bolatema" };

    static string Nome { get { return System.Reflection.Assembly.GetExecutingAssembly().GetName().Name; } }
    static string Casa { get { string d = Arquivo.Combine(Papel.Dados, "mesa"); Directory.CreateDirectory(d); return d; } }
    static string Comum { get { return Arquivo.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), Nome, "icones"); } }   // atalhos que valem para todos os usuarios
    static string Minha { get { return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); } }
    static string Todos { get { return Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory); } }
    const string Lixo = @"Software\Microsoft\Windows\CurrentVersion\Explorer\CLSID\{645FF040-5081-101B-9F08-00AA002F954E}\DefaultIcon", Cursores = @"Control Panel\Cursors", CoresWin = @"Control Panel\Colors", Setas = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Shell Icons";

    // o que a pessoa escolheu, sem contar o visual emprestado pela musica
    static string Val(string k, string def) { var m = Sys.Musica; var o = Sys.Over; Sys.Musica = null; Sys.Over = null; try { return Sys.Val(k, def); } finally { Sys.Musica = m; Sys.Over = o; } }
    static Color Tema { get { return Dock.Hex(Val("icone", "#F2F2F7"), Color.FromRgb(242, 242, 247)); } }

    // ---------- vigia ----------
    static DispatcherTimer tique; static string feitoI, feitoP, feitoC, feitoS, visto = ""; static bool ocupado, novos = true; static readonly List<FileSystemWatcher> olhos = new List<FileSystemWatcher>();
    static string SigI { get { string e = Val("mesa_icones", "nao"); return e == "nao" ? "nao" : (e == "dock" ? Val("estilo", "cor") : e) + "|" + Val("icone", "") + "|" + Val("mesa_pastas", "nao"); } }
    static string SigP { get { string e = Val("mesa_pastas", "nao"); return e == "tema" ? e + Val("icone", "") : e; } }
    static string SigC { get { string e = Val("cursor", "nao"); return e == "nao" ? e : e + "|" + Zoom(Val("cursor_tam", "100")) + (e.EndsWith("tema") ? Val("icone", "") : ""); } }
    static string SigS { get { string e = Val("selecao", "nao"); return e == "tema" ? Val("icone", "#F2F2F7") : e; } }

    public static void Comecar()
    {
        foreach (string d in new[] { Minha, Todos }) try { var w = new FileSystemWatcher(d) { NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite }; FileSystemEventHandler f = delegate(object o, FileSystemEventArgs e) { if (EhAtalho(e.FullPath) || e.ChangeType == WatcherChangeTypes.Created && Directory.Exists(e.FullPath)) novos = true; }; w.Created += f; w.Changed += f; w.Renamed += delegate { novos = true; }; w.EnableRaisingEvents = true; olhos.Add(w); } catch { }
        Antes.Ler(); tique = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) }; tique.Tick += delegate { Olhar(); }; tique.Start();
    }
    static async void Olhar()
    {
        if (ocupado) return; string pede = Val("mesa_admin", ""); bool admin = pede == "pedir" || pede == "devolver";
        string agora = SigI + "/" + SigP + "/" + SigC + "/" + SigS + "/" + admin; if (agora != visto || novos) { visto = agora; if (novos) refaz = true; novos = false; return; }   // espera parar de mudar
        if (SigI == feitoI && SigP == feitoP && SigC == feitoC && SigS == feitoS && !admin && !refaz) return; ocupado = true; refaz = false;
        try
        {
            if (SigC != feitoC) { string s = SigC; Ponteiro(Val("cursor", "nao")); feitoC = s; }
            if (SigS != feitoS) { string s = SigS; Selecao(s); feitoS = s; }
            bool mudou = false; if (SigP != feitoP) { string s = SigP; mudou |= DePastas(Val("mesa_pastas", "nao")); feitoP = s; }
            { string s = SigI; mudou |= await DeAtalhos(); feitoI = s; } NasPastas(Val("mesa_pastas", "nao"));
            if (admin) { string r = await ComoAdmin(pede == "pedir"); Dock.Guardar2("mesa_admin", r); mudou |= await DeAtalhos(); }
            if (mudou) { Limpeza(); Avisar(); } Dock.MostraMesa();
        }
        catch (Exception e) { feitoI = SigI; feitoP = SigP; feitoC = SigC; feitoS = SigS; try { File.WriteAllText(Arquivo.Combine(Casa, "erro.txt"), DateTime.Now + "\r\n" + e); } catch { } }
        finally { ocupado = false; }
    }
    static bool refaz = true;
    [DllImport("shell32.dll")] static extern void SHChangeNotify(int e, uint f, IntPtr a, IntPtr b);
    static void Avisar() { SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero); }

    // ---------- o que havia antes ----------
    static class Antes
    {
        static Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); static string F { get { return Arquivo.Combine(Papel.Dados, "mesa-antes.txt"); } }
        public static void Ler() { d.Clear(); if (File.Exists(F)) foreach (string l in File.ReadAllLines(F, Encoding.UTF8)) { int i = l.IndexOf('\t'); if (i > 0) d[l.Substring(0, i)] = l.Substring(i + 1); } }
        static void Gravar() { File.WriteAllLines(F, d.Select(x => x.Key + "\t" + x.Value), Encoding.UTF8); }
        public static void Guarda(string k, string v) { if (d.ContainsKey(k)) return; d[k] = v; Gravar(); }
        public static string Tem(string k) { string v; return d.TryGetValue(k, out v) ? v : null; }
        public static List<string> Chaves(string com) { return d.Keys.Where(k => k.StartsWith(com, StringComparison.OrdinalIgnoreCase)).ToList(); }
        public static void Tira(string k) { if (d.Remove(k)) Gravar(); }
    }
    // valor de registro com volta: "-" quer dizer que ele nao existia
    static void Poe(string chave, string nome, string valor)
    {
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(chave)) { object v = k.GetValue(nome, null, RegistryValueOptions.DoNotExpandEnvironmentNames); Antes.Guarda("reg:" + chave + "::" + nome, v == null ? "-" : (k.GetValueKind(nome) == RegistryValueKind.ExpandString ? "e" : "s") + v); k.SetValue(nome, valor, valor.Contains("%") ? RegistryValueKind.ExpandString : RegistryValueKind.String); }
    }
    static bool Volta(string chave)
    {
        var l = Antes.Chaves("reg:" + chave + "::"); if (l.Count == 0) return false;
        foreach (string c in l)
        {
            string nome = c.Substring(c.IndexOf("::") + 2), v = Antes.Tem(c); using (RegistryKey k = Registry.CurrentUser.CreateSubKey(chave)) { if (v == "-") k.DeleteValue(nome, false); else k.SetValue(nome, v.Substring(1), v[0] == 'e' ? RegistryValueKind.ExpandString : RegistryValueKind.String); }
            Antes.Tira(c);
        }
        if (chave.StartsWith(@"Software\Classes\")) using (RegistryKey k = Registry.CurrentUser.OpenSubKey(chave)) if (k != null && k.ValueCount == 0 && k.SubKeyCount == 0) { k.Close(); Registry.CurrentUser.DeleteSubKey(chave, false); }
        return true;
    }

    // tudo volta a ser como era; usado pelo desinstalador
    public static void Restaurar()
    {
        Antes.Ler(); foreach (string k in Antes.Chaves("lnk:")) DevolveAtalho(k); foreach (string k in Antes.Chaves("pst:")) DevolvePasta(k); foreach (string c in new[] { Lixo, @"Software\Classes\Directory\DefaultIcon", @"Software\Classes\Folder\DefaultIcon" }) Volta(c);
        if (Volta(Cursores)) SystemParametersInfo(0x57, 0, IntPtr.Zero, 3); if (Antes.Chaves("reg:" + CoresWin).Count > 0) { Volta(CoresWin); CoresDoRegistro(); } if (File.Exists(Arquivo.Combine(Comum, "antes.txt"))) try { Eleva(false); } catch { } Avisar();
    }

    // ---------- atalhos ----------
    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ILink
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder f, int n, IntPtr d, uint o); void GetIDList(out IntPtr p); void SetIDList(IntPtr p); void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string s);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string s); void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string s);
        void GetHotkey(out short k); void SetHotkey(short k); void GetShowCmd(out int c); void SetShowCmd(int c); void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n, out int i); void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string s, int i);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string s, uint r); void Resolve(IntPtr w, uint f); void SetPath([MarshalAs(UnmanagedType.LPWStr)] string s);
    }
    [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class LinkObj { }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern uint GetPrivateProfileString(string s, string k, string d, StringBuilder r, uint n, string f);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool WritePrivateProfileString(string s, string k, string v, string f);

    static bool EhAtalho(string f) { return f.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".url", StringComparison.OrdinalIgnoreCase); }
    static List<string> Da(string pasta) { try { return Directory.GetFiles(pasta).Where(EhAtalho).ToList(); } catch { return new List<string>(); } }
    static string Hash(string s) { ulong h = 1469598103934665603; foreach (char c in s.ToLowerInvariant()) h = (h ^ c) * 1099511628211; return h.ToString("x16"); }

    static void LerIcone(string f, out string ic, out int n, out string alvo)
    {
        if (f.EndsWith(".url", StringComparison.OrdinalIgnoreCase)) { var a = new StringBuilder(1024); GetPrivateProfileString("InternetShortcut", "IconFile", "", a, 1024, f); ic = a.ToString(); GetPrivateProfileString("InternetShortcut", "IconIndex", "0", a, 1024, f); int.TryParse(a.ToString(), out n); GetPrivateProfileString("InternetShortcut", "URL", "", a, 1024, f); alvo = a.ToString(); return; }
        var o = new LinkObj(); try { ((IPersistFile)o).Load(f, 0); var l = (ILink)o; var b = new StringBuilder(1024); l.GetIconLocation(b, 1024, out n); ic = b.ToString(); b.Clear(); l.GetPath(b, 1024, IntPtr.Zero, 0); alvo = b.ToString(); if (alvo.EndsWith("\\explorer.exe", StringComparison.OrdinalIgnoreCase)) { b.Clear(); l.GetArguments(b, 1024); string p = b.ToString().Trim().Trim('"'); if (p.Length > 3 && Directory.Exists(p)) alvo = p; } } finally { Marshal.FinalReleaseComObject(o); }
    }
    // atalho de pasta: o Windows desenha a miniatura da pasta por cima do icone. Abrindo pelo Explorer da no mesmo e o icone aparece; o atalho original fica guardado inteiro
    static string Guardado(string f) { return Arquivo.Combine(Casa, "originais", Hash(f) + ".lnk"); }
    static bool Embrulha(string f)
    {
        if (!f.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return false; DateTime t = File.GetLastWriteTimeUtc(f); var o = new LinkObj(); try
        {
            var p = (IPersistFile)o; p.Load(f, 2); var l = (ILink)o; var b = new StringBuilder(1024); l.GetPath(b, 1024, IntPtr.Zero, 0); string d = b.ToString(); if (d == "" || !Directory.Exists(d)) return false;
            Directory.CreateDirectory(Arquivo.Combine(Casa, "originais")); File.Copy(f, Guardado(f), true); l.SetPath(Arquivo.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe")); l.SetArguments("\"" + d + "\""); p.Save(f, true);
        }
        finally { Marshal.FinalReleaseComObject(o); } Cutuca(f, t); return true;
    }
    // muda a data em 2 segundos, ora para frente ora para tras: a ordem por data fica e o Windows larga a imagem que tinha guardado
    static void Cutuca(string f, DateTime t) { try { File.SetLastWriteTimeUtc(f, t.AddSeconds(t.Second % 4 < 2 ? 2 : -2)); } catch { } }
    static bool redesenhou;
    static void PorIcone(string f, string ic, int n)
    {
        DateTime t = File.GetLastWriteTimeUtc(f);
        if (f.EndsWith(".url", StringComparison.OrdinalIgnoreCase)) { if (!WritePrivateProfileString("InternetShortcut", "IconFile", ic == "" ? null : ic, f)) throw new IOException("atalho protegido"); WritePrivateProfileString("InternetShortcut", "IconIndex", ic == "" ? null : n.ToString(), f); }
        else { var o = new LinkObj(); try { var p = (IPersistFile)o; p.Load(f, 2); ((ILink)o).SetIconLocation(ic, n); p.Save(f, true); } finally { Marshal.FinalReleaseComObject(o); } }
        Cutuca(f, t);
    }
    static bool Nosso(string ic) { string x = Environment.ExpandEnvironmentVariables(ic); return x.StartsWith(Casa + "\\", StringComparison.OrdinalIgnoreCase) || x.StartsWith(Comum + "\\", StringComparison.OrdinalIgnoreCase); }
    static bool DevolveAtalho(string k)
    {
        string f = k.Substring(4), v = Antes.Tem(k); try { string gu = Guardado(f); if (File.Exists(gu)) { if (File.Exists(f)) File.Copy(gu, f, true); File.Delete(gu); } if (File.Exists(f)) { string ic, al; int n; LerIcone(f, out ic, out n, out al); if (Nosso(ic)) { int i = v.IndexOf('|'); PorIcone(f, v.Substring(i + 1), int.Parse(v.Substring(0, i))); } Mostra(f); } } catch { return false; } Antes.Tira(k); return true;
    }

    // o desenho original do atalho, em 256; fica guardado para refazer em outro estilo
    static string Original(string f, string ic, int n, string alvo)
    {
        string d = Arquivo.Combine(Casa, "originais"), g = Arquivo.Combine(d, Hash(f + "|" + ic + "|" + n + "|" + alvo) + ".png"), chave = "mesa:" + g + "|" + alvo; if (Dock.Pronto(chave)) return chave; BitmapSource b = null;
        if (File.Exists(g)) { var im = new BitmapImage(); im.BeginInit(); im.CacheOption = BitmapCacheOption.OnLoad; im.UriSource = new Uri(g); im.EndInit(); b = new FormatConvertedBitmap(im, PixelFormats.Bgra32, null, 0); b.Freeze(); }
        else
        {
            string e = Environment.ExpandEnvironmentVariables(ic); if (e != "" && File.Exists(e)) b = Dock.Tirar(e, n); if (b == null && alvo != "" && File.Exists(alvo)) b = Dock.Tirar(alvo, 0); if (b == null) b = Inicio.Figura(alvo != "" && File.Exists(alvo) ? alvo : f); if (b == null) return null;
            Directory.CreateDirectory(d); var c = new PngBitmapEncoder(); c.Frames.Add(BitmapFrame.Create(b)); using (var o = File.Create(g)) c.Save(o);
        }
        Dock.Guardar(chave, b); return chave;
    }

    static async Task<bool> DeAtalhos()
    {
        string est = Val("mesa_icones", "nao"); bool mudou = false; if (est == "nao") { foreach (string k in Antes.Chaves("lnk:")) mudou |= DevolveAtalho(k); }
        string real = est == "dock" ? null : est, sig = Hash("4" + SigI), pas = Val("mesa_pastas", "nao"); var erro = new List<string>();
        if (est != "nao") foreach (string f in Da(Minha)) try
        {
            string ic, alvo; int n; LerIcone(f, out ic, out n, out alvo); string meu = Arquivo.Combine(Casa, Hash(f) + "-" + sig + ".ico"), k = "lnk:" + f; if (pas != "nao" && Directory.Exists(alvo) && Antes.Tem(k) != null && Embrulha(f)) { mudou = true; Mostra(f); } if (string.Equals(ic, meu, StringComparison.OrdinalIgnoreCase) && File.Exists(meu)) continue;
            if (Nosso(ic)) { string v = Antes.Tem(k); if (v == null) { ic = ""; n = 0; } else { int i = v.IndexOf('|'); n = int.Parse(v.Substring(0, i)); ic = v.Substring(i + 1); } } else { Antes.Tira(k); }
            if (!await Desenhar(f, ic, n, alvo, real, pas, meu)) { if (Antes.Tem(k) != null) mudou |= DevolveAtalho(k); continue; } Antes.Guarda(k, n + "|" + ic); if (pas != "nao" && Directory.Exists(alvo)) Embrulha(f); PorIcone(f, meu, 0); Mostra(f); mudou = true;
        }
        catch (Exception e) { erro.Add(Arquivo.GetFileName(f) + ": " + e.Message); }
        // ao abrir: se o icone mudou com o programa fechado, o Windows pode estar com a imagem errada nos atalhos de site e de jogo
        if (est != "nao" && !redesenhou) foreach (string f in Da(Minha)) if (f.EndsWith(".url", StringComparison.OrdinalIgnoreCase)) { Cutuca(f, File.GetLastWriteTimeUtc(f)); Mostra(f); } redesenhou = true;
        // atalhos de todos os usuarios: o caminho do icone e fixo, entao so a primeira vez precisa de permissao
        int faltam = 0; string marca = Arquivo.Combine(Casa, "todos.txt"), feito = File.Exists(marca) ? File.ReadAllText(marca) : ""; string era = Ficha(); bool dono = era != "";
        foreach (string f in Da(Todos)) try
        {
            string ic, alvo; int n; LerIcone(f, out ic, out n, out alvo); string meu = Arquivo.Combine(Comum, Hash(f) + ".ico"); if (!string.Equals(ic, meu, StringComparison.OrdinalIgnoreCase)) { faltam++; if (est == "nao" || Val("mesa_admin", "") != "pedir") continue; Directory.CreateDirectory(Comum); await Desenhar(f, ic, n, alvo, real, pas, meu); Antes.Tira("todos:" + f); Antes.Guarda("todos:" + f, n + "|" + ic); continue; }
            if (feito == sig && File.Exists(meu)) continue; string v = Antes.Tem("todos:" + f) ?? "0|"; int i = v.IndexOf('|'); await Desenhar(f, v.Substring(i + 1), int.Parse(v.Substring(0, i)), alvo, est == "nao" ? "-" : real, pas == "nao" ? "arquivos" : pas, meu); mudou = true;
        }
        catch (Exception e) { erro.Add(Arquivo.GetFileName(f) + ": " + e.Message); }
        File.WriteAllText(marca, sig); Dock.Guardar2("mesa_faltam", faltam.ToString()); string er = Arquivo.Combine(Casa, "atalhos-erro.txt"); if (erro.Count > 0) File.WriteAllLines(er, erro); else if (File.Exists(er)) File.Delete(er); return mudou;
    }
    static string Ficha() { string f = Arquivo.Combine(Comum, "antes.txt"); return File.Exists(f) ? f : ""; }

    static async Task<bool> Desenhar(string f, string ic, int n, string alvo, string est, string pas, string sai)
    {
        await Dispatcher.Yield(DispatcherPriority.Background); bool pasta = alvo != "" && Directory.Exists(alvo); if (pasta && pas == "nao") return false; string nome = Arquivo.GetFileNameWithoutExtension(f), chave = pasta ? null : Original(f, ic, n, alvo); if (!pasta && chave == null) return false;
        var l = new List<BitmapSource>(); foreach (int t in Tams) { l.Add(Foto(pasta ? Pasta(pas, t) : Icone(nome, chave, est, t), t)); if (t >= 96) await Dispatcher.Yield(DispatcherPriority.Background); } Ico(sai, l); return true;
    }
    static readonly int[] Tams = { 16, 20, 24, 32, 40, 48, 64, 96, 128, 256 };

    static FrameworkElement Icone(string nome, string chave, string est, double t)
    {
        if (est == "-") { var im = new Image { Source = Dock.Raw(chave), Width = t, Height = t }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); return new Grid { Width = t, Height = t, Children = { im } }; }
        double q = Math.Round(t * .94); var m = Sys.Musica; var o = Sys.Over; Sys.Musica = null; Sys.Over = est == null ? null : new Dictionary<string, string> { { "estilo", est } }; try { return new Grid { Width = t, Height = t, Children = { Meio(Dock.Me == null ? new Grid() : Dock.Me.Cara(nome, chave, q)) } }; } finally { Sys.Musica = m; Sys.Over = o; }
    }
    static FrameworkElement Meio(FrameworkElement e) { e.HorizontalAlignment = HorizontalAlignment.Center; e.VerticalAlignment = VerticalAlignment.Center; return e; }

    static BitmapSource Foto(FrameworkElement e, int t) { return Foto(e, t, t); }
    static BitmapSource Foto(FrameworkElement e, int w, int h)
    {
        e.Measure(new Size(w, h)); e.Arrange(new Rect(0, 0, w, h)); e.UpdateLayout(); var r = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); r.Render(e); var b = new FormatConvertedBitmap(r, PixelFormats.Bgra32, null, 0); b.Freeze(); return b;
    }

    // ---------- arquivos .ico, .cur e .ani ----------
    static byte[] Conjunto(List<BitmapSource> l, Func<int, Point> ponta)
    {
        var corpos = new List<byte[]>(); foreach (BitmapSource b in l)
        {
            int w = b.PixelWidth, h = b.PixelHeight; var ms = new MemoryStream(); if (w >= 256) { var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); e.Save(ms); corpos.Add(ms.ToArray()); continue; }
            var p = new byte[w * h * 4]; b.CopyPixels(p, w * 4, 0); var o = new BinaryWriter(ms); int ms1 = (w + 31) / 32 * 4; o.Write(40); o.Write(w); o.Write(h * 2); o.Write((short)1); o.Write((short)32); o.Write(0); o.Write(w * h * 4 + ms1 * h); o.Write(0); o.Write(0); o.Write(0); o.Write(0);
            for (int y = h - 1; y >= 0; y--) o.Write(p, y * w * 4, w * 4); for (int y = h - 1; y >= 0; y--) { var m = new byte[ms1]; for (int x = 0; x < w; x++) if (p[(y * w + x) * 4 + 3] == 0) m[x / 8] |= (byte)(128 >> x % 8); o.Write(m); } corpos.Add(ms.ToArray());
        }
        var s = new MemoryStream(); var r = new BinaryWriter(s); r.Write((short)0); r.Write((short)(ponta == null ? 1 : 2)); r.Write((short)l.Count); int pos = 6 + 16 * l.Count;
        for (int i = 0; i < l.Count; i++) { int w = l[i].PixelWidth, h = l[i].PixelHeight; Point c = ponta == null ? new Point(1, 32) : ponta(w); r.Write((byte)(w >= 256 ? 0 : w)); r.Write((byte)(h >= 256 ? 0 : h)); r.Write((short)0); r.Write((short)c.X); r.Write((short)c.Y); r.Write(corpos[i].Length); r.Write(pos); pos += corpos[i].Length; }
        foreach (byte[] c in corpos) r.Write(c); return s.ToArray();
    }
    static void Ico(string f, List<BitmapSource> l) { string t = f + ".novo"; File.WriteAllBytes(t, Conjunto(l, null)); File.Copy(t, f, true); File.Delete(t); }
    static void Ani(string f, List<byte[]> quadros, int vez)
    {
        var fr = new MemoryStream(); var w = new BinaryWriter(fr); w.Write(Encoding.ASCII.GetBytes("fram")); foreach (byte[] q in quadros) { w.Write(Encoding.ASCII.GetBytes("icon")); w.Write(q.Length); w.Write(q); if (q.Length % 2 == 1) w.Write((byte)0); }
        using (var o = new BinaryWriter(File.Create(f))) { int tam = 4 + 8 + 36 + 8 + (int)fr.Length; o.Write(Encoding.ASCII.GetBytes("RIFF")); o.Write(tam); o.Write(Encoding.ASCII.GetBytes("ACONanih")); o.Write(36); o.Write(36); o.Write(quadros.Count); o.Write(quadros.Count); o.Write(0); o.Write(0); o.Write(0); o.Write(0); o.Write(vez); o.Write(1); o.Write(Encoding.ASCII.GetBytes("LIST")); o.Write((int)fr.Length); o.Write(fr.ToArray()); }
    }

    // ---------- pastas e lixeira ----------
    static Brush Dg(Color a, Color b) { return new LinearGradientBrush(a, b, 90); }
    static Color C(byte a, byte r, byte g, byte b) { return Color.FromArgb(a, r, g, b); }
    static readonly string[] Bolinhas = { "#34C759", "#0A84FF", "#FF9F0A", "#FF375F", "#BF5AF2", "#5AC8FA", "#FFD60A", "#FF6482", "#64D2FF" };

    static FrameworkElement Pasta(string est, double t)
    {
        var g = new Grid { Width = t, Height = t };
        if (est == "ios")   // a pasta da tela do iPhone: vidro com os apps dentro
        {
            double q = Math.Round(t * .94), e = q * .115, v = q * .065, m = (q - 2 * e - 2 * v) / 3; int lado = t < 24 ? 2 : 3; if (lado == 2) { e = q * .17; v = q * .1; m = (q - 2 * e - v) / 2; }
            Geometry s = Dock.Curva(q); var c = new Canvas { Width = q, Height = q }; c.Children.Add(new Path { Data = s, Fill = Dg(C(178, 226, 230, 240), C(150, 178, 184, 200)) });
            for (int i = 0; i < lado * lado; i++) { Color k = Dock.Hex(Bolinhas[i], Colors.Gray); var b = new Path { Data = Dock.Curva(m), Fill = Dg(Dock.Mix(k, Colors.White, .2), k) }; Canvas.SetLeft(b, e + i % lado * (m + v)); Canvas.SetTop(b, e + i / lado * (m + v)); c.Children.Add(b); }
            c.Children.Add(new Path { Data = s, StrokeThickness = Math.Max(.6, t / 90), Stroke = Dg(C(190, 255, 255, 255), C(60, 255, 255, 255)) }); g.Children.Add(Meio(c)); return g;
        }
        Color p = Color.FromRgb(74, 178, 255); if (est == "tema") p = Tema; else if (est == "escura") p = Color.FromRgb(78, 78, 86); else if (est == "clara") p = Color.FromRgb(240, 241, 246);
        Color tr = Dock.Mix(p, Colors.Black, .2), a = Dock.Mix(p, Colors.White, .26), z = Dock.Mix(p, Colors.Black, .1); if (est == "arquivos") { tr = Color.FromRgb(28, 128, 226); a = Color.FromRgb(118, 205, 255); z = Color.FromRgb(46, 150, 246); }
        var d = new Canvas { Width = 48, Height = 48 }; Func<string, Brush, Path> f = (x, b) => new Path { Data = Geometry.Parse(x), Fill = b };
        d.Children.Add(f("M2,12.5 A4.5,4.5 0 0 1 6.5,8 H16.6 A4.5,4.5 0 0 1 20,9.6 L21.6,11.4 A3.5,3.5 0 0 0 24.2,12.5 H41.5 A4.5,4.5 0 0 1 46,17 V34 H2 Z", new SolidColorBrush(tr)));
        d.Children.Add(f("M6.6,16 H41.4 A4.6,4.6 0 0 1 46,20.6 V36 A5,5 0 0 1 41,41 H7 A5,5 0 0 1 2,36 V20.6 A4.6,4.6 0 0 1 6.6,16 Z", Dg(a, z)));
        d.Children.Add(f("M6.6,16 H41.4 A4.6,4.6 0 0 1 46,20.6 V21.5 A4.6,4.6 0 0 0 41.4,16.9 H6.6 A4.6,4.6 0 0 0 2,21.5 V20.6 A4.6,4.6 0 0 1 6.6,16 Z", new SolidColorBrush(C(120, 255, 255, 255)))); g.Children.Add(new Viewbox { Child = d, Width = t, Height = t }); return g;
    }
    static FrameworkElement Lata(string est, bool cheia, double t)
    {
        double q = Math.Round(t * .94); bool esc = est == "escura", tem = est == "tema"; Color p = Tema, tin = esc ? Colors.WhiteSmoke : tem ? (.3 * p.R + .59 * p.G + .11 * p.B > 200 ? Color.FromRgb(70, 70, 78) : Colors.White) : Color.FromRgb(112, 114, 124); var c = new Canvas { Width = 24, Height = 24 };
        Action<string, bool, double> r = (x, ch, op) => { var b = new SolidColorBrush(tin) { Opacity = op }; c.Children.Add(ch ? new Path { Data = Geometry.Parse(x), Fill = b } : new Path { Data = Geometry.Parse(x), Stroke = b, StrokeThickness = 1.9, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round }); };
        if (cheia) { r("M7.2,5.2 L8.6,1.6 L12.2,2.6 L15.2,1.2 L17,5.2 Z", true, .5); } r("M3.8,6.6 H20.2 M9.2,6.6 V5 H14.8 V6.6", false, 1); r("M5.2,8.8 H18.8 L18,20 A2.2,2.2 0 0 1 15.8,22 H8.2 A2.2,2.2 0 0 1 6,20 Z", true, cheia ? 1 : .5); if (!cheia) r("M5.8,9.4 H18.2 L17.4,20 A1.6,1.6 0 0 1 15.8,21.4 H8.2 A1.6,1.6 0 0 1 6.6,20 Z", false, 1);
        Geometry s = Dock.Curva(q); var k = new Grid { Width = q, Height = q }; k.Children.Add(new Path { Data = s, Fill = esc ? Dg(Color.FromRgb(62, 62, 68), Color.FromRgb(28, 28, 31)) : tem ? Dg(Dock.Mix(p, Colors.White, .2), Dock.Mix(p, Colors.Black, .1)) : est == "ios" ? Dg(C(205, 250, 250, 253), C(180, 205, 210, 222)) : Dg(Colors.White, Color.FromRgb(222, 223, 229)) });
        k.Children.Add(new Path { Data = s, StrokeThickness = Math.Max(.6, t / 90), Stroke = Dg(C(150, 255, 255, 255), C(30, 255, 255, 255)) }); k.Children.Add(Meio(new Viewbox { Child = c, Width = q * .62, Height = q * .62 })); return new Grid { Width = t, Height = t, Children = { Meio(k) } };
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)] struct LIXO { public int cb; public long tam, n; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHQueryRecycleBin(string r, ref LIXO i);
    static bool DePastas(string est)
    {
        string[] pc = { @"Software\Classes\Directory\DefaultIcon", @"Software\Classes\Folder\DefaultIcon" }; bool m = false; foreach (string c in pc) m |= Volta(c); if (est == "nao") { if (File.Exists(Arquivo.Combine(Comum, "pasta.ico"))) { var w = Dock.Tirar(Environment.ExpandEnvironmentVariables(@"%windir%\System32\imageres.dll"), 3); Ico(Arquivo.Combine(Comum, "pasta.ico"), Tams.Select(t => { var im = new Image { Source = w, Width = t, Height = t }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); return Foto(im, t); }).ToList()); } return Volta(Lixo) | m; }
        string s = Hash("3" + SigP), p = Arquivo.Combine(Casa, "pasta-" + s + ".ico"), v = Arquivo.Combine(Casa, "vazia-" + s + ".ico"), ch = Arquivo.Combine(Casa, "cheia-" + s + ".ico");
        if (!File.Exists(p)) Ico(p, Tams.Select(t => Foto(Pasta(est, t), t)).ToList()); if (!File.Exists(v)) Ico(v, Tams.Select(t => Foto(Lata(est, false, t), t)).ToList()); if (!File.Exists(ch)) Ico(ch, Tams.Select(t => Foto(Lata(est, true, t), t)).ToList());
        if (Directory.Exists(Comum)) File.Copy(p, Arquivo.Combine(Comum, "pasta.ico"), true); var l = new LIXO { cb = Marshal.SizeOf(typeof(LIXO)) }; bool tem = SHQueryRecycleBin(null, ref l) == 0 && l.n > 0; Poe(Lixo, "empty", v + ",0"); Poe(Lixo, "full", ch + ",0"); Poe(Lixo, "", (tem ? ch : v) + ",0"); return true;
    }

    // as pastas da area de trabalho ganham o icone pelo desktop.ini, que e o jeito do proprio Windows; as outras dependem da permissao
    static void NasPastas(string est)
    {
        string ico = Arquivo.Combine(Casa, "pasta-" + Hash("3" + SigP) + ".ico"); if (est == "nao") { foreach (string k in Antes.Chaves("pst:")) DevolvePasta(k); return; }
        foreach (string d in Directory.GetDirectories(Minha)) try
        {
            var a = File.GetAttributes(d); if ((a & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint)) != 0) continue; if ((DateTime.UtcNow - Directory.GetCreationTimeUtc(d)).TotalSeconds < 15) { novos = true; continue; }   // recem criada: a pessoa pode estar escrevendo o nome
            string ini = Arquivo.Combine(d, "desktop.ini"), k = "pst:" + d; bool havia = File.Exists(ini); var b = new StringBuilder(1024); if (havia) GetPrivateProfileString(".ShellClassInfo", "IconResource", "", b, 1024, ini); string era = b.ToString(); if (era == ico + ",0") continue;
            if (!Nosso(era)) { Antes.Tira(k); Antes.Guarda(k, (int)a + "|" + (havia ? "1" : "0") + "|" + era); } DateTime t = Directory.GetLastWriteTimeUtc(d); if (havia) File.SetAttributes(ini, FileAttributes.Normal); else File.WriteAllText(ini, "", Encoding.Unicode);
            WritePrivateProfileString(".ShellClassInfo", "IconResource", ico + ",0", ini); File.SetAttributes(ini, FileAttributes.Hidden | FileAttributes.System); File.SetAttributes(d, a | FileAttributes.ReadOnly); try { Directory.SetLastWriteTimeUtc(d, t); } catch { } Mostra(d);
        }
        catch (Exception e) { if (e is UnauthorizedAccessException || e is IOException) continue; throw; }
    }
    static void DevolvePasta(string k)
    {
        string d = k.Substring(4), v = Antes.Tem(k), ini = Arquivo.Combine(d, "desktop.ini"); string[] p = v.Split(new[] { (char)124 }, 3); try
        {
            if (File.Exists(ini)) { var b = new StringBuilder(1024); GetPrivateProfileString(".ShellClassInfo", "IconResource", "", b, 1024, ini); if (Nosso(b.ToString())) { File.SetAttributes(ini, FileAttributes.Normal); WritePrivateProfileString(".ShellClassInfo", "IconResource", p[2] == "" ? null : p[2], ini); if (p[1] == "0" && !File.ReadAllLines(ini).Any(l => l.Contains("="))) File.Delete(ini); else File.SetAttributes(ini, FileAttributes.Hidden | FileAttributes.System); } }
            if (Directory.Exists(d)) { if (((FileAttributes)int.Parse(p[0]) & FileAttributes.ReadOnly) == 0) File.SetAttributes(d, File.GetAttributes(d) & ~FileAttributes.ReadOnly); Mostra(d); }
        }
        catch { return; } Antes.Tira(k);
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHChangeNotify")] static extern void Notar(int e, uint f, string a, IntPtr b);
    static void Mostra(string d) { Notar(0x800, 5, d, IntPtr.Zero); Notar(0x2000, 5, d, IntPtr.Zero); }

    // ---------- cor de selecao ----------
    [DllImport("user32.dll")] static extern bool SetSysColors(int n, int[] e, int[] c);
    static void CoresDoRegistro()
    {
        var pads = new[] { Tuple.Create("Hilight", 13, "0 120 215"), Tuple.Create("HilightText", 14, "255 255 255"), Tuple.Create("HotTrackingColor", 26, "0 102 204") }; using (RegistryKey k = Registry.CurrentUser.OpenSubKey(CoresWin))
        { var c = pads.Select(x => { var v = ((k == null ? null : k.GetValue(x.Item1) as string) ?? x.Item3).Split(' '); return int.Parse(v[0]) | int.Parse(v[1]) << 8 | int.Parse(v[2]) << 16; }).ToArray(); SetSysColors(3, pads.Select(x => x.Item2).ToArray(), c); }
    }
    static void Selecao(string v)
    {
        if (v == "nao") { if (Volta(CoresWin)) CoresDoRegistro(); return; }
        Color c = Dock.Hex(v, Color.FromRgb(10, 132, 255)); double l = (c.R * .299 + c.G * .587 + c.B * .114); if (l > 215) c = Dock.Mix(c, Colors.Black, .22); Func<Color, string> t = x => x.R + " " + x.G + " " + x.B; Poe(CoresWin, "Hilight", t(c)); Poe(CoresWin, "HilightText", l > 165 ? "20 20 24" : "255 255 255"); Poe(CoresWin, "HotTrackingColor", t(c)); CoresDoRegistro();
    }

    // ---------- ponteiro do mouse ----------
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint a, uint b, IntPtr c, uint d);
    class Jeito { public bool Bola, Vidro; public Brush Cheio, Borda; public Color Cor; public double Traco; }
    static Jeito JeitoDe(string e)
    {
        Color t = Tema; Func<Color, Brush> b = c => new SolidColorBrush(c); bool clara = t.R * .299 + t.G * .587 + t.B * .114 > 200;
        if (e == "ipad") return new Jeito { Bola = true, Cor = Color.FromRgb(120, 120, 128), Cheio = b(C(150, 120, 120, 128)), Borda = b(C(200, 255, 255, 255)), Traco = 1.1 };
        if (e == "noite") return new Jeito { Bola = true, Cor = Color.FromRgb(20, 20, 23), Cheio = b(C(190, 20, 20, 23)), Borda = b(C(215, 255, 255, 255)), Traco = 1.2 };
        if (e == "bolatema") return new Jeito { Bola = true, Cor = t, Cheio = b(C(185, t.R, t.G, t.B)), Borda = b(clara ? C(220, 60, 60, 66) : C(225, 255, 255, 255)), Traco = 1.2 };
        if (e == "branca") return new Jeito { Cor = Colors.White, Cheio = b(Colors.White), Borda = b(Color.FromRgb(38, 38, 42)), Traco = 1.5 };
        if (e == "vidro") return new Jeito { Vidro = true, Cor = Colors.White, Cheio = Dg(C(170, 255, 255, 255), C(95, 214, 222, 240)), Borda = b(C(235, 255, 255, 255)), Traco = 1.4 };
        if (e == "tema") return new Jeito { Cor = t, Cheio = Dg(Dock.Mix(t, Colors.White, .18), Dock.Mix(t, Colors.Black, .06)), Borda = b(clara ? Color.FromRgb(50, 50, 56) : Colors.White), Traco = 1.7 };
        return new Jeito { Cor = Color.FromRgb(16, 16, 18), Cheio = b(Color.FromRgb(16, 16, 18)), Borda = b(Colors.White), Traco = 1.7 };
    }
    static string N(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }
    static Geometry G(string s) { return Geometry.Parse(s); }
    static Geometry Une(params Geometry[] l) { Geometry r = l[0]; for (int i = 1; i < l.Length; i++) r = Geometry.Combine(r, l[i], GeometryCombineMode.Union, null); return r; }
    static Geometry Ret(double x, double y, double w, double h, double r, double gira = 0) { return new RectangleGeometry(new Rect(x, y, w, h), r, r) { Transform = gira == 0 ? Transform.Identity : new RotateTransform(gira, x + w / 2, y + h / 2) }; }
    static Geometry Seta2(double ang) { return new PathGeometry(new[] { PathGeometry.CreateFromGeometry(G("M16,4.6 L21,10.6 H17.5 V21.4 H21 L16,27.4 L11,21.4 H14.5 V10.6 H11 Z")).Figures[0] }) { Transform = new RotateTransform(ang, 16, 16) }; }

    // cada ponteiro vive num quadro de 32; devolve o desenho e a ponta que clica
    static Canvas Peca(string q, Jeito j, double z, int giro, out Point ponta)
    {
        var c = new Canvas { Width = 32, Height = 32 }; ponta = new Point(16, 16); Geometry g = null; double k = q == "Hand" && !j.Bola ? Math.Min(z, 1.18) : z;
        Action<Geometry, Brush, Brush, double> add = (x, f, b, t) => c.Children.Add(new Path { Data = x, Fill = f, Stroke = b, StrokeThickness = t, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
        Action<Geometry> pinta = x => { add(x, null, j.Borda, j.Traco * 2); if (j.Vidro) { x = x.Clone(); c.Children.Clear(); add(x, j.Cheio, j.Borda, j.Traco); } else add(x, j.Cheio, null, 0); };
        if (q == "Wait") { Roda(c, 16, 16, 11 * k / 1.0 > 13 ? 13 : 11 * k, giro, j); return c; }
        if (j.Bola && (q == "Arrow" || q == "Hand" || q == "AppStarting" || q == "UpArrow" || q == "Help" || q == "No"))
        {
            double r = (q == "Hand" ? 11 : 8.2) * k; r = Math.Min(r, 14.2); add(new EllipseGeometry(new Point(16, 16), r, r), j.Cheio, j.Borda, j.Traco); if (q == "Hand") add(new EllipseGeometry(new Point(16, 16), r * .3, r * .3), new SolidColorBrush(C(225, 255, 255, 255)), null, 0);
            if (q == "AppStarting") Roda(c, 16, 16, r * .72, giro, new Jeito { Cor = Colors.White }); if (q == "Help") add(Texto("?", r * 1.05, 16, 16), Brushes.White, null, 0); if (q == "No") add(G("M" + N(16 - r * .5) + ",16 H" + N(16 + r * .5)), null, Brushes.White, 2.4 * k); if (q == "UpArrow") add(G("M16," + N(16 + r * .45) + " V" + N(16 - r * .4) + " M" + N(16 - r * .4) + ",16 L16," + N(16 - r * .45) + " L" + N(16 + r * .4) + ",16"), null, Brushes.White, 1.8 * k); return c;
        }
        double cx = 0, cy = 0;
        if (q == "Arrow" || q == "AppStarting" || q == "Help" || q == "No")
        {
            g = G("M2.1,.2 L16.6,5.6 C18.3,6.3 18.2,8.6 16.5,9.1 L11.3,10.7 C11,10.8 10.8,11 10.7,11.3 L9.1,16.5 C8.6,18.2 6.3,18.3 5.6,16.6 L.2,2.1 C-.3,.9 .9,-.3 2.1,.2 Z"); g = g.Clone(); g.Transform = new TransformGroup { Children = { new ScaleTransform(k, k), new TranslateTransform(2, 2) } }; ponta = new Point(2, 2); pinta(g);
            if (q == "AppStarting") Roda(c, Math.Min(25.4, 4 + 18.4 * k), Math.Min(25.4, 4 + 18.4 * k), 6 * Math.Max(.7, Math.Min(1, k)), giro, j); if (q != "Arrow" && q != "AppStarting") { double b = Math.Max(.7, Math.Min(1, k)), x = Math.Min(24.6, 4 + 17.6 * k), y = x; add(new EllipseGeometry(new Point(x, y), 6.4 * b, 6.4 * b), q == "No" ? new SolidColorBrush(Color.FromRgb(255, 59, 48)) : new SolidColorBrush(Color.FromRgb(10, 132, 255)), Brushes.White, 1.2); if (q == "Help") add(Texto("?", 7 * b, x, y), Brushes.White, null, 0); else add(G("M" + N(x - 3.2 * b) + "," + N(y) + " H" + N(x + 3.2 * b)), null, Brushes.White, 2 * b); } return c;
        }
        if (q == "Hand")
        {
            g = Une(Ret(8, 1.5, 4, 14, 2), Ret(11.6, 7.6, 3.9, 9, 1.95), Ret(15.1, 8.4, 3.8, 9, 1.9), Ret(18.5, 9.9, 3.5, 8, 1.75), Ret(3.6, 11.4, 4.1, 10.4, 2.05, -34), G("M8,11 H22 V16.5 C22,21.8 19.4,24.4 14.9,24.4 C11,24.4 8.9,23 7,19.6 L5.6,17 Z")); g = PathGeometry.CreateFromGeometry(g); g.Transform = new TransformGroup { Children = { new ScaleTransform(k * .98, k * .98, 10, 1.5), new TranslateTransform(1, 1) } }; ponta = new Point(11, 2.6); pinta(g);
            foreach (string x in new[] { "M12,13.4 V9.4", "M15.5,14 V10", "M18.9,14.6 V11.4" }) { Geometry l = G(x).Clone(); l.Transform = g.Transform; add(l, null, j.Borda, .9 * k); } return c;
        }
        if (q == "IBeam") { g = G("M12.2,5 C14.2,5 15.6,5.6 16,6.8 C16.4,5.6 17.8,5 19.8,5 M16,6.8 V25.2 M12.2,27 C14.2,27 15.6,26.4 16,25.2 C16.4,26.4 17.8,27 19.8,27"); Brush co = new SolidColorBrush(j.Bola || j.Vidro ? Color.FromRgb(40, 40, 46) : j.Cor), bo = new SolidColorBrush(j.Cor == Colors.White && !j.Vidro ? Color.FromRgb(38, 38, 42) : C(235, 255, 255, 255)); g = g.Clone(); g.Transform = new ScaleTransform(Math.Min(1.12, k), Math.Min(1.12, k), 16, 16); add(g, null, bo, 4.2); add(g, null, co, 1.9); return c; }
        if (q == "Crosshair") { g = G("M16,5 V27 M5,16 H27"); add(g, null, j.Bola ? j.Borda : j.Borda, 4); add(g, null, new SolidColorBrush(j.Vidro ? Color.FromRgb(70, 74, 86) : j.Cor), 1.6); return c; }
        double ang = q == "SizeNS" || q == "UpArrow" ? 0 : q == "SizeWE" ? 90 : q == "SizeNWSE" ? -45 : 45; if (q == "UpArrow") { g = G("M16,4 L22,11 H18 V27 H14 V11 H10 Z").Clone(); ponta = new Point(16, 4); } else if (q == "SizeAll") g = PathGeometry.CreateFromGeometry(Une(Seta2(0), Seta2(90))); else g = PathGeometry.CreateFromGeometry(Seta2(ang));
        cx = cy = 16; double kk = Math.Min(1.12, .55 + k * .45); g = g.Clone(); if (q != "UpArrow") g.Transform = new TransformGroup { Children = { g.Transform ?? Transform.Identity, new ScaleTransform(kk, kk, cx, cy) } }; if (j.Bola) { Brush f = new SolidColorBrush(Color.FromArgb(235, j.Cor.R, j.Cor.G, j.Cor.B)); add(g, null, j.Borda, 2.6); add(g, f, null, 0); } else pinta(g); return c;
    }
    static Geometry Texto(string t, double alt, double cx, double cy) { var f = new FormattedText(t, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), 20, Brushes.White); Geometry g = f.BuildGeometry(new Point(0, 0)).Clone(); Rect b = g.Bounds; double k = alt / b.Height; return new GeometryGroup { Children = { g }, FillRule = FillRule.Nonzero, Transform = new TransformGroup { Children = { new TranslateTransform(-b.X - b.Width / 2, -b.Y - b.Height / 2), new ScaleTransform(k, k), new TranslateTransform(cx, cy) } } }; }
    static void Roda(Canvas c, double x, double y, double r, int giro, Jeito j)   // a rodinha de espera do iOS, com 8 riscos
    {
        bool cl = j.Cor == Colors.White && !j.Vidro && j.Cheio == null; Color cor = cl ? Colors.White : j.Vidro || j.Cor == Colors.White ? Color.FromRgb(96, 96, 104) : j.Cor; for (int p = cl ? 1 : 0; p < 2; p++) for (int i = 0; i < 8; i++)
        { double a = (i * 45 - 90) * Math.PI / 180, cs = Math.Cos(a), sn = Math.Sin(a), op = 1 - ((giro - i + 8) % 8) * .11; c.Children.Add(new Line { X1 = x + cs * r * .46, Y1 = y + sn * r * .46, X2 = x + cs * r * .92, Y2 = y + sn * r * .92, StrokeThickness = r * (p == 0 ? .4 : .24), Stroke = new SolidColorBrush(p == 0 ? Colors.White : cor) { Opacity = p == 0 ? op * .75 : op }, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round }); }
    }
    static readonly string[] Pecas = { "Arrow", "Hand", "IBeam", "AppStarting", "Wait", "Help", "No", "Crosshair", "SizeNS", "SizeWE", "SizeNWSE", "SizeNESW", "SizeAll", "UpArrow" };
    // tamanho em porcento: 100 e o do iPad; os nomes sao de versoes de teste
    static double Zoom(string t) { int v; if (!int.TryParse(t, out v)) v = t == "pequeno" ? 80 : t == "grande" ? 180 : 100; return Math.Max(60, Math.Min(190, v)) / 100.0 * .72; }

    static byte[] Cur(string q, Jeito j, double z, int giro, int[] tams)
    {
        Point p = new Point(); var l = tams.Select(t => { Canvas c = Peca(q, j, z, giro, out p); return Foto(new Viewbox { Child = new Border { Child = c, Width = 32, Height = 32, Effect = t >= 32 && !j.Bola ? new DropShadowEffect { BlurRadius = 2.6, ShadowDepth = .8, Direction = 270, Opacity = .34 } : null }, Width = t, Height = t }, t); }).ToList(); Point q2 = p; return Conjunto(l, t => new Point(Math.Round(q2.X * t / 32), Math.Round(q2.Y * t / 32)));
    }
    public static void Fazer(string est, string tam, string pasta)
    {
        Directory.CreateDirectory(pasta); Jeito j = JeitoDe(est); double z = Zoom(tam); int[] t = { 32, 48, 64, 96, 128 }, ta = { 32, 48, 64 };
        foreach (string q in Pecas) if (q == "Wait" || q == "AppStarting") Ani(Arquivo.Combine(pasta, q + ".ani"), Enumerable.Range(0, 8).Select(i => Cur(q, j, z, i, ta)).ToList(), 6); else File.WriteAllBytes(Arquivo.Combine(pasta, q + ".cur"), Cur(q, j, z, 0, t));
    }
    static void Ponteiro(string est)
    {
        if (est == "nao") { if (Volta(Cursores)) SystemParametersInfo(0x57, 0, IntPtr.Zero, 3); return; }
        string d = Arquivo.Combine(Casa, "ponteiro-" + Hash("5" + SigC)); if (!File.Exists(Arquivo.Combine(d, "UpArrow.cur"))) Fazer(est, Val("cursor_tam", "100"), d);
        foreach (string q in Pecas) Poe(Cursores, q, Arquivo.Combine(d, q + (q == "Wait" || q == "AppStarting" ? ".ani" : ".cur"))); Poe(Cursores, "", Nome); SystemParametersInfo(0x57, 0, IntPtr.Zero, 3);
        foreach (string x in Directory.GetDirectories(Casa, "ponteiro-*")) if (x != d) try { Directory.Delete(x, true); } catch { }
    }

    // icones que ninguem usa mais
    static readonly HashSet<string> sobra = new HashSet<string>(StringComparer.OrdinalIgnoreCase);   // so apaga na vez seguinte: o Explorer pode ainda estar lendo o antigo
    static void Limpeza()
    {
        var usa = new HashSet<string>(StringComparer.OrdinalIgnoreCase); foreach (string f in Da(Minha)) try { string ic, a; int n; LerIcone(f, out ic, out n, out a); usa.Add(ic); } catch { return; } string sp = Hash("3" + SigP);
        foreach (string f in Directory.GetFiles(Casa, "*.ico")) if (!usa.Contains(f) && !f.EndsWith("-" + sp + ".ico")) { if (sobra.Contains(f)) try { File.Delete(f); } catch { } else sobra.Add(f); } else sobra.Remove(f);
    }

    // ---------- a parte que o Windows so deixa com permissao ----------
    static async Task<string> ComoAdmin(bool liga)
    {
        if (liga) { Directory.CreateDirectory(Comum); await DeAtalhos(); string p = Arquivo.Combine(Casa, "pasta-" + Hash("3" + SigP) + ".ico"); if (File.Exists(p)) File.Copy(p, Arquivo.Combine(Comum, "pasta.ico"), true); } bool ok = await Task.Run(() => { try { return Eleva(liga); } catch { return false; } }); return ok ? (liga ? "sim" : "") : (liga ? (Ficha() != "" ? "sim" : "") : "sim");
    }
    static bool Eleva(bool liga) { using (Process p = Process.Start(new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location, liga ? "/mesa-admin 1" : "/mesa-admin 0") { UseShellExecute = true, Verb = "runas" })) { p.WaitForExit(60000); return p.HasExited && p.ExitCode == 0; } }
    // roda separado, com permissao: so troca o icone dos atalhos comuns e a setinha, e anota o que havia
    public static int Admin(bool liga)
    {
        string ficha = Arquivo.Combine(Comum, "antes.txt"); Directory.CreateDirectory(Comum); var l = File.Exists(ficha) ? File.ReadAllLines(ficha, Encoding.UTF8).ToList() : new List<string>();
        using (RegistryKey r = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)) using (RegistryKey k = r.CreateSubKey(Setas))
        {
            if (liga)
            {
                foreach (string f in Da(Todos)) { string ic, a, meu = Arquivo.Combine(Comum, Hash(f) + ".ico"); int n; if (!File.Exists(meu)) continue; LerIcone(f, out ic, out n, out a); if (Nosso(ic)) continue; l.RemoveAll(x => x.StartsWith(f + "\t")); l.Add(f + "\t" + n + "|" + ic); File.WriteAllLines(ficha, l, Encoding.UTF8); PorIcone(f, meu, 0); }
                if (!l.Any(x => x.StartsWith("seta\t"))) l.Add("seta\t" + (k.GetValue("29", "-", RegistryValueOptions.DoNotExpandEnvironmentNames) as string ?? "-")); File.WriteAllLines(ficha, l, Encoding.UTF8); k.SetValue("29", @"%windir%\System32\shell32.dll,-50", RegistryValueKind.ExpandString);
                string pa = Arquivo.Combine(Comum, "pasta.ico"); if (File.Exists(pa)) foreach (string n in new[] { "3", "4" }) { if (!l.Any(x => x.StartsWith("pasta" + n + "\t"))) l.Add("pasta" + n + "\t" + (k.GetValue(n, "-", RegistryValueOptions.DoNotExpandEnvironmentNames) as string ?? "-")); File.WriteAllLines(ficha, l, Encoding.UTF8); k.SetValue(n, pa + ",0"); } return 0;
            }
            foreach (string x in l) { int t = x.IndexOf('\t'); string f = x.Substring(0, t), v = x.Substring(t + 1); if (f == "seta" || f.StartsWith("pasta") && f.Length == 6) { string n0 = f == "seta" ? "29" : f.Substring(5); if (v == "-") k.DeleteValue(n0, false); else k.SetValue(n0, v, RegistryValueKind.ExpandString); continue; } if (!File.Exists(f)) continue; string ic, a; int n; LerIcone(f, out ic, out n, out a); if (Nosso(ic)) { int i = v.IndexOf('|'); PorIcone(f, v.Substring(i + 1), int.Parse(v.Substring(0, i))); } }
        }
        foreach (string f in Directory.GetFiles(Comum)) File.Delete(f); return 0;
    }

    // ---------- amostras para o app de ajustes ----------
    static string amostras = "";
    public static List<string> Listas()
    {
        string sig = Hash("6" + Val("icone", "") + Val("estilo", "")), d = Arquivo.Combine(Casa, "ver"); Directory.CreateDirectory(d); bool faz = sig != amostras; amostras = sig; var o = new List<string>();
        Action<string, string[], Func<string, FrameworkElement>> um = (t, l, f) => { foreach (string x in l) { string[] v = x.Split('|'); string p = Arquivo.Combine(d, t + "-" + v[1] + "-" + sig + ".png"); if (faz && !File.Exists(p)) try { Salva(p, f(v[1])); } catch { } o.Add("mesa|" + t + "|" + v[0] + "|" + v[1] + "|" + p); } };
        um("icones", Icones, v => Fila(new[] { "mesa-ver|C:\\x\\calc.exe", "mesa-ver|windowscamera", "mesa-ver|zunemusic" }.Select(k => v == "nao" ? (FrameworkElement)new Image { Source = SystemIcone(k), Width = 58, Height = 58 } : Icone("", k, v == "dock" ? null : v, 62)))); um("pastas", Pastas, v => v == "nao" ? Fila(new[] { (FrameworkElement)new Image { Source = Padrao(3), Width = 70, Height = 70 }, new Image { Source = Padrao(31), Width = 70, Height = 70 } }) : Fila(new[] { Pasta(v, 74), Lata(v, false, 74) }));
        um("ponteiro", Ponteiros, v => { Point p; if (v == "nao") return Fila(new[] { Cursor0("Arrow"), Cursor0("Hand") }); Jeito j = JeitoDe(v); return Fila(new[] { "Arrow", "Hand", "Wait" }.Select(q => (FrameworkElement)new Viewbox { Child = Peca(q, j, 1, 6, out p), Width = 66, Height = 66 })); });
        if (faz) foreach (string f in Directory.GetFiles(d, "*.png")) if (!f.EndsWith("-" + sig + ".png")) try { File.Delete(f); } catch { } return o;
    }
    static FrameworkElement Fila(IEnumerable<FrameworkElement> l) { var p = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; foreach (var e in l) { e.Margin = new Thickness(9, 0, 9, 0); p.Children.Add(e); } return new Border { Width = 320, Height = 140, Background = new LinearGradientBrush(Color.FromRgb(127, 140, 166), Color.FromRgb(74, 82, 112), 45), Child = p }; }
    static void Salva(string f, FrameworkElement e) { var c = new PngBitmapEncoder(); c.Frames.Add(BitmapFrame.Create(Foto(new Viewbox { Child = e, Width = 640, Height = 280 }, 640, 280))); using (var o = File.Create(f)) c.Save(o); }
    static ImageSource Padrao(int n) { return Dock.Tirar(Environment.ExpandEnvironmentVariables(@"%windir%\System32\shell32.dll"), n); }
    static ImageSource SystemIcone(string k) { return Dock.Tirar(Environment.ExpandEnvironmentVariables(k.EndsWith("calc.exe") ? @"%windir%\System32\calc.exe" : k.EndsWith("camera") ? @"%windir%\System32\mspaint.exe" : @"%windir%\System32\notepad.exe"), 0); }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr LoadImage(IntPtr i, string n, uint t, int w, int h, uint f);
    [DllImport("user32.dll")] static extern bool DestroyCursor(IntPtr h);
    static FrameworkElement Cursor0(string q)
    {
        string f = Environment.ExpandEnvironmentVariables(q == "Arrow" ? @"%windir%\Cursors\aero_arrow_xl.cur" : @"%windir%\Cursors\aero_link_xl.cur"); IntPtr h = LoadImage(IntPtr.Zero, f, 2, 64, 64, 0x10); try { var b = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(h, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); b.Freeze(); return new Image { Source = b, Width = 66, Height = 66 }; } finally { DestroyCursor(h); }
    }
}

partial class Dock
{
    internal static Geometry Curva(double s) { return Squircle(s); }
    internal static void Guardar2(string k, string v) { if (Sys.Val(k, "") != v) Gravar(k, v); }
    internal static void MostraMesa() { Listas(); }
    // icone de um arquivo pelo numero dele, no maior tamanho que houver
    internal static BitmapSource Tirar(string f, int n)
    {
        var h = new IntPtr[1]; var id = new uint[1]; try { if (Native.PrivateExtractIcons(f, n, 256, 256, h, id, 1, 0) == 0 || h[0] == IntPtr.Zero) return null; BitmapSource b = new FormatConvertedBitmap(System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(h[0], Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()), PixelFormats.Bgra32, null, 0); b = new WriteableBitmap(b); b.Freeze(); return b; }
        catch { return null; } finally { if (h[0] != IntPtr.Zero) Native.DestroyIcon(h[0]); }
    }
}
