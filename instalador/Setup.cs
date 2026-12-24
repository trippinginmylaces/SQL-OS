// Instalador e desinstalador do SQL OS. Instala so para o usuario atual, sem pedir administrador.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

[assembly: AssemblyTitle("Instalador do SQL OS")]
[assembly: AssemblyProduct("SQL OS")]
[assembly: AssemblyVersion("1.7.0.0")]
[assembly: AssemblyFileVersion("1.7.0.0")]

static class Setup
{
    const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run", Un = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\SQL OS", Versao = "1.7.0";
    static string Alvo = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\SQLOS");
    static string Menu { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "SQL OS.lnk"); } }
    static string MenuAj { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Ajustes do SQL OS.lnk"); } }
    static string Mesa { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "SQL OS.lnk"); } }
    static string Dados { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SQLOS"); } }

    [STAThread]
    static int Main(string[] a)
    {
        bool quieto = a.Contains("/quieto"); string me = Assembly.GetExecutingAssembly().Location;
        try
        {
            if (a.Contains("/desinstalar"))
            {
                // roda de uma copia temporaria, para conseguir apagar a propria pasta
                string tmp = Path.Combine(Path.GetTempPath(), "SQLOS-desinstalar.exe");
                if (!string.Equals(me, tmp, StringComparison.OrdinalIgnoreCase)) { File.Copy(me, tmp, true); Process.Start(tmp, string.Join(" ", a)); return 0; }
                if (quieto) { Desinstalar(a.Contains("/tudo")); return 0; } Janela(true); return 0;
            }
            if (Build() < 17763) { if (!quieto) MessageBox.Show("O SQL OS precisa do Windows 10 versão 1809 ou mais novo.", "SQL OS"); return 2; }
            if (quieto) { Instalar(!a.Contains("/sem-inicio"), false); return 0; } Janela(false); return 0;
        }
        catch (Exception e) { if (quieto) Console.Error.WriteLine(e); else MessageBox.Show("Não deu certo: " + e.Message, "SQL OS"); return 1; }
    }

    static int Build() { int n; return int.TryParse(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuildNumber", "0") as string, out n) ? n : 0; }

    // ---------- instalar ----------
    static IEnumerable<string> Arquivos() { return Assembly.GetExecutingAssembly().GetManifestResourceNames().Where(n => n.StartsWith("app/")); }

    static void Fechar()   // pede para a dock sair do jeito certo, devolvendo a barra do Windows
    {
        foreach (Process p in Process.GetProcessesByName("SQLOS-Ajustes")) using (p) p.CloseMainWindow();
        EventWaitHandle q; foreach (string e in new[] { "SQLOS_sair", "SQLOS_fundo_sair" }) if (EventWaitHandle.TryOpenExisting(e, out q)) using (q) q.Set();
        for (int i = 0; i < 40; i++) { Mutex m; bool vivo = false; foreach (string x in new[] { "SQLOS_unica", "SQLOS_fundo_unico", "SQLOS_ajustes_unico" }) if (Mutex.TryOpenExisting(x, out m)) { m.Dispose(); vivo = true; } if (!vivo) { Thread.Sleep(300); return; } Thread.Sleep(200); }
        throw new Exception("o SQL OS ainda está aberto. Feche em Ajustes > Geral > Sair do SQL OS e tente de novo.");
    }

    static void Instalar(bool junto, bool mesa)
    {
        Fechar(); Directory.CreateDirectory(Alvo); long total = 0;
        foreach (string n in Arquivos())
        {
            string f = Path.Combine(Alvo, n.Substring(4).Replace('/', '\\')); Directory.CreateDirectory(Path.GetDirectoryName(f));
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(n)) using (var o = File.Create(f)) { s.CopyTo(o); total += s.Length; }
        }
        string exe = Path.Combine(Alvo, "SQLOS.exe"), un = Path.Combine(Alvo, "Desinstalar.exe"); File.Copy(Assembly.GetExecutingAssembly().Location, un, true); Atalho(Menu, exe); Atalho(MenuAj, Path.Combine(Alvo, "SQLOS-Ajustes.exe")); if (mesa) Atalho(Mesa, exe);
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Run)) if (junto) k.SetValue("SQL OS", "\"" + exe + "\""); else k.DeleteValue("SQL OS", false);
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Un))
        {
            k.SetValue("DisplayName", "SQL OS"); k.SetValue("DisplayVersion", Versao); k.SetValue("Publisher", "SQL OS"); k.SetValue("DisplayIcon", exe); k.SetValue("InstallLocation", Alvo);
            k.SetValue("UninstallString", "\"" + un + "\" /desinstalar"); k.SetValue("QuietUninstallString", "\"" + un + "\" /desinstalar /quieto"); k.SetValue("EstimatedSize", (int)(total / 1024), RegistryValueKind.DWord); k.SetValue("NoModify", 1, RegistryValueKind.DWord); k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        }
    }

    static void Atalho(string onde, string exe)
    {
        Type t = Type.GetTypeFromProgID("WScript.Shell"); object sh = Activator.CreateInstance(t), l = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { onde });
        l.GetType().InvokeMember("TargetPath", BindingFlags.SetProperty, null, l, new object[] { exe }); l.GetType().InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, l, new object[] { Path.GetDirectoryName(exe) }); l.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, l, null);
    }

    // ---------- desinstalar: apaga so o que o instalador colocou ----------
    static void Desinstalar(bool tudo)
    {
        using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Un)) { string p = k == null ? null : k.GetValue("InstallLocation") as string; if (!string.IsNullOrEmpty(p)) Alvo = p; }
        Fechar(); string exe = Path.Combine(Alvo, "SQLOS.exe"); if (File.Exists(exe)) using (Process r = Process.Start(exe, "/restaurar")) r.WaitForExit(15000);
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Run)) k.DeleteValue("SQL OS", false);
        foreach (string f in new[] { Menu, MenuAj, Mesa }) if (File.Exists(f)) File.Delete(f);
        var pastas = new HashSet<string>(); foreach (string n in Arquivos().Concat(new[] { "app/Desinstalar.exe" })) { string f = Path.Combine(Alvo, n.Substring(4).Replace('/', '\\')); Apagar(f); pastas.Add(Path.GetDirectoryName(f)); pastas.Add(Path.GetDirectoryName(Path.GetDirectoryName(f))); }
        foreach (string d in pastas.Where(x => x.StartsWith(Alvo, StringComparison.OrdinalIgnoreCase)).OrderByDescending(x => x.Length)) if (Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d);
        if (tudo && Directory.Exists(Dados))
        {
            // se o fundo do Windows usa a copia guardada, ela fica
            string foto = Path.Combine(Dados, "papel-antes"), fundo = Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop", "WallPaper", "") as string;
            if (string.Equals(foto, fundo, StringComparison.OrdinalIgnoreCase)) { foreach (string f in Directory.GetFiles(Dados)) if (f != foto) File.Delete(f); string at = Path.Combine(Dados, "atalhos"); if (Directory.Exists(at)) Directory.Delete(at, true); } else Directory.Delete(Dados, true);
        }
Registry.CurrentUser.DeleteSubKeyTree(Un, false);
    }
    static void Apagar(string f) { for (int i = 0; i < 15; i++) try { if (File.Exists(f)) File.Delete(f); return; } catch (Exception) { if (i == 14) throw; Thread.Sleep(200); } }

    // ---------- janela ----------
    static TextBlock Tx(string s, double z, byte a) { return new TextBlock { Text = s, FontSize = z, Foreground = new SolidColorBrush(Color.FromArgb(a, 255, 255, 255)), TextWrapping = TextWrapping.Wrap }; }
    static CheckBox Ck(string s, bool on) { return new CheckBox { Content = Tx(s, 14, 235), IsChecked = on, Margin = new Thickness(0, 7, 0, 7), VerticalContentAlignment = VerticalAlignment.Center }; }
    static Border Bt(string s, bool forte, Action a)
    {
        var t = Tx(s, 14.5, 255); t.FontWeight = FontWeights.SemiBold; if (forte) t.Foreground = new SolidColorBrush(Color.FromRgb(18, 18, 20)); var b = new Border { Child = t, Background = forte ? Brushes.WhiteSmoke : new SolidColorBrush(Color.FromArgb(34, 255, 255, 255)), CornerRadius = new CornerRadius(12), Padding = new Thickness(22, 10, 22, 11), Margin = new Thickness(10, 0, 0, 0), Cursor = Cursors.Hand };
        b.MouseEnter += delegate { b.Opacity = .82; }; b.MouseLeave += delegate { b.Opacity = 1; }; b.MouseLeftButtonUp += delegate { a(); }; return b;
    }

    static void Janela(bool sair)
    {
        var w = new Window { Title = "SQL OS", Width = 470, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterScreen, ResizeMode = ResizeMode.NoResize, Background = new SolidColorBrush(Color.FromRgb(24, 24, 27)), FontFamily = new FontFamily("Segoe UI") };
        var s = new StackPanel { Margin = new Thickness(30, 24, 30, 26) }; var h = Tx(sair ? "Remover o SQL OS" : "Instalar o SQL OS", 25, 255); h.FontWeight = FontWeights.SemiBold; s.Children.Add(h);
        var d = Tx(sair ? "A barra de tarefas, os avisos e o papel de parede do Windows voltam a ser como eram." : "Dock no estilo do iOS, barra em cima, Dynamic Island, Alt+Tab novo e papel de parede animado. Enquanto ele está aberto, a barra do Windows fica escondida; ao sair, ela volta.", 13.5, 170); d.Margin = new Thickness(0, 8, 0, 14); s.Children.Add(d);
        CheckBox c1 = sair ? Ck("Apagar também as minhas preferências", false) : Ck("Abrir junto com o Windows", true), c2 = Ck("Criar atalho na área de trabalho", false); s.Children.Add(c1); if (!sair) s.Children.Add(c2);
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 20, 0, 0) }; s.Children.Add(row); w.Content = s; bool busy = false;
        Border no = Bt("Cancelar", false, delegate { if (!busy) w.Close(); }), go = null;
        go = Bt(sair ? "Remover" : "Instalar", true, delegate
        {
            if (busy) return; busy = true; bool a = c1.IsChecked == true, b = c2.IsChecked == true; d.Text = sair ? "Removendo..." : "Instalando..."; go.Opacity = no.Opacity = .4;
            var th = new Thread(new ThreadStart(delegate
            {
                string er = null; try { if (sair) Desinstalar(a); else Instalar(a, b); } catch (Exception e) { er = e.Message; }
                w.Dispatcher.BeginInvoke(new Action(delegate
                {
                    busy = false; go.Opacity = no.Opacity = 1; if (er != null) { d.Text = "Não deu certo: " + er; return; }
                    c1.Visibility = c2.Visibility = Visibility.Collapsed; row.Children.Clear(); h.Text = "Pronto"; d.Text = sair ? "O SQL OS foi removido." : "Para mudar tema, papel de parede e o resto, clique na engrenagem da barra de cima.";
                    if (sair) row.Children.Add(Bt("Fechar", true, w.Close)); else { row.Children.Add(Bt("Fechar", false, w.Close)); row.Children.Add(Bt("Abrir o SQL OS", true, delegate { Process.Start(Path.Combine(Alvo, "SQLOS.exe")); w.Close(); })); }
                }));
            })); th.SetApartmentState(ApartmentState.STA); th.Start();
        });
        row.Children.Add(no); row.Children.Add(go); w.Closing += delegate(object o, System.ComponentModel.CancelEventArgs e) { if (busy) e.Cancel = true; }; new Application().Run(w);
    }
}
