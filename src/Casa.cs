// Onde ficam as preferencias de cada pessoa, a primeira abertura e os apps fixados.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

static class Casa
{
    const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run"; static string dados;

    // %APPDATA%\DockPC (a variavel DOCKPC_DADOS troca a pasta, util para testar)
    public static string Dados
    {
        get
        {
            if (dados != null) return dados; string d = Environment.GetEnvironmentVariable("DOCKPC_DADOS");
            if (string.IsNullOrEmpty(d)) d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DockPC"); Directory.CreateDirectory(d); return dados = d;
        }
    }
    public static string Arq(string n) { return Path.Combine(Dados, n); }
    public static string App { get { return AppDomain.CurrentDomain.BaseDirectory; } }

    // ---------- iniciar com o Windows ----------
    public static bool Junto
    {
        get { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Run)) return k != null && k.GetValue("DockPC") != null; }
        set { using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Run)) if (value) k.SetValue("DockPC", "\"" + Path.Combine(App, "DockPC.exe") + "\""); else k.DeleteValue("DockPC", false); }
    }

    // ---------- primeira abertura ----------
    public static void Preparar()
    {
        if (!File.Exists(Arq("opcoes.txt"))) File.WriteAllLines(Arq("opcoes.txt"), new[] { "tema=iOS", "animar=0", "edit=nao", "papel=meu" });
        if (!File.Exists(Arq("musicas.txt"))) File.WriteAllLines(Arq("musicas.txt"), new[] { "# Músicas que ligam a letra animada no papel de parede (opção \"Só as da minha lista\").", "# Uma por linha: título | artista", "" }, Encoding.UTF8);
        if (File.Exists(Arq("apps.txt"))) return;
        var l = new List<string> { "# Apps da dock: Nome | caminho ou atalho | processo(s) | ícone especial (opcional)", "# Também dá para fixar, mover e tirar apps clicando neles com o botão direito.", "Iniciar|start||win", @"Arquivos|%WINDIR%\explorer.exe|explorer.exe|ED25" };
        try { l.AddRange(DaBarra()); } catch { }
        l.Add("Configurações|ms-settings:|uwp:configurações,uwp:settings|E713"); l.Add("Lixeira|shell:RecycleBinFolder||E74D"); Gravar(l);
    }

    // comeca com os apps que a pessoa ja tinha fixado na barra do Windows
    static IEnumerable<string> DaBarra()
    {
        string de = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar"), para = Arq("atalhos"); if (!Directory.Exists(de)) yield break;
        Directory.CreateDirectory(para); Type t = Type.GetTypeFromProgID("WScript.Shell"); object sh = Activator.CreateInstance(t); int n = 0;
        foreach (string f in Directory.GetFiles(de, "*.lnk"))
        {
            object a = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { f }); Func<string, string> g = p => (a.GetType().InvokeMember(p, BindingFlags.GetProperty, null, a, null) as string) ?? "";
            string exe = g("TargetPath"); if (!File.Exists(exe) || exe.EndsWith("\\explorer.exe", StringComparison.OrdinalIgnoreCase) || !exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
            Match m = Regex.Match(g("Arguments"), @"--processStart\s+""?([^""\s]+\.exe)", RegexOptions.IgnoreCase); string proc = (m.Success ? m.Groups[1].Value : Path.GetFileName(exe)).ToLowerInvariant(), to = Path.Combine(para, Path.GetFileName(f));
            File.Copy(f, to, true); yield return Path.GetFileNameWithoutExtension(f).Replace('|', ' ') + "|" + to + "|" + proc; if (++n == 10) yield break;
        }
    }

    // ---------- fixar, mover e tirar ----------
    public static string[] Linhas() { return File.Exists(Arq("apps.txt")) ? File.ReadAllLines(Arq("apps.txt"), Encoding.UTF8) : new string[0]; }
    static void Gravar(IEnumerable<string> l) { File.WriteAllLines(Arq("apps.txt"), l, Encoding.UTF8); }
    public static void Fixar(string nome, string exe, string proc)
    {
        var l = Linhas().ToList(); int i = l.FindIndex(x => x.StartsWith("Configurações|")); l.Insert(i < 0 ? l.Count : i, nome.Replace('|', ' ') + "|" + exe + "|" + proc); Gravar(l);
    }
    public static void Tirar(string linha) { var l = Linhas().ToList(); l.Remove(linha); Gravar(l); }
    public static void Mover(string linha, int passo)
    {
        var l = Linhas().ToList(); int i = l.IndexOf(linha), j = i + passo; while (j >= 0 && j < l.Count && (l[j].Trim().Length == 0 || l[j].StartsWith("#"))) j += passo;
        if (i < 0 || j < 0 || j >= l.Count) return; l[i] = l[j]; l[j] = linha; Gravar(l);
    }
}
