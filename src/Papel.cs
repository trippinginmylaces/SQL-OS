// Papel de parede. So muda quando a pessoa escolhe, e o que ela tinha antes fica guardado para voltar.
// Quem desenha o fundo animado e o SQLOS-Fundo.exe; aqui fica a escolha.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

static class Papel
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SystemParametersInfo(uint a, uint b, string c, uint d);
    public static readonly string[] Lista = { "O meu, como estava|meu", "Seda|seda", "Aurora|aurora", "Ondas|ondas", "Chuva|chuva", "Estrelas|estrelas", "Chamas|chamas", "Rosa 3D|rosa", "Fogo|fogo" };
    // cena ou pagina, onde esta, imagem parada e duas cores
    public static string[] De(string id)
    {
        string p = Path.Combine(Casa.App, "papeis", id);
        switch (id)
        {
            case "seda": return new[] { "cena", "seda", "", "#7C5CFF", "#1B1140" };
            case "aurora": return new[] { "cena", "aurora", "", "#2BE0A0", "#06121A" };
            case "ondas": return new[] { "cena", "ondas", "", "#5AA0FF", "#1C2C6E" };
            case "chuva": return new[] { "cena", "chuva", "", "#5B6B85", "#0B1018" };
            case "estrelas": return new[] { "cena", "estrelas", "", "#8A5CFF", "#0A0618" };
            case "chamas": return new[] { "cena", "fogo", "", "#FFB03E", "#7A1200" };
            case "rosa": return new[] { "pagina", Path.Combine(p, "index.html"), Path.Combine(p, "estatico.jpg"), "#FF8FB4", "#FF1D65" };
            case "fogo": return new[] { "pagina", Path.Combine(p, "index.html"), Path.Combine(p, "estatico.jpg"), "#FFC446", "#C42208" };
            case "meu": string f = Sys.Val("papel_atual", "meu") == "meu" ? Atual : Sys.Val("papel_antes", ""); return new[] { "nada", "", File.Exists(f) ? f : "", "#9AA4BA", "#3C4358" };
        }
        return new[] { "nada", "", "", "#9AA4BA", "#3C4358" };
    }
    public static IEnumerable<string> Menu() { return Sys.Val("papel", "meu") == "proprio" ? Lista.Concat(new[] { "Escolhido nos ajustes|proprio" }) : Lista; }
    public static Brush Cor(string id) { string[] d = De(id); return new LinearGradientBrush((Color)ColorConverter.ConvertFromString(d[3]), (Color)ColorConverter.ConvertFromString(d[4]), 60); }
    public static string Dados { get { return Casa.Dados; } }
    static string Atual { get { return Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop", "WallPaper", "") as string; } }
    public static IEnumerable<string> Infos()
    {
        yield return "info|exe|" + Path.Combine(Casa.App, "SQLOS.exe"); yield return "info|unica|SQLOS_unica"; yield return "info|sair|SQLOS_sair"; yield return "info|junto|" + (Casa.Junto ? "1" : "0");
        yield return "edit|Desligada|nao"; yield return "edit|Qualquer música|todas"; yield return "edit|Minha lista|lista";
    }
    public static void Junto(bool v) { Casa.Junto = v; }
    // pastas das paginas que sabem mostrar a letra
    public static IEnumerable<string> Pastas() { string[] d = De(Sys.Val("papel", "meu")); if (d[0] == "pagina") yield return Path.GetDirectoryName(d[1]); }

    public static void Comecar()
    {
        try { File.Delete(Casa.Arq("fundo-musica.txt")); } catch (IOException) { } string id = Sys.Val("papel", "meu"); SemLively();   // musica-fotos e so um rascunho: o desinstalador leva junto
        if (id != Sys.Val("papel_atual", "meu") || id != "meu" && Motor.Val("tipo", "") == "") Set(id); else if (id != "meu") Motor.Ligar();
    }

    public static void Set(string id)
    {
        string antes = Sys.Val("papel_atual", "meu"), foto = Casa.Arq("papel-antes"); if (id == "meu" && antes == "meu") { Sys.SetVal("papel", id); return; }
        if (antes == "meu")
        {
            string f = Atual; if (File.Exists(foto)) File.Delete(foto);
            try { if (File.Exists(f)) File.Copy(f, foto, true); } catch { }
            Sys.SetVal("papel_antes", f != null && f.IndexOf("TranscodedWallpaper", StringComparison.OrdinalIgnoreCase) < 0 ? f : "");   // esse o Windows sobrescreve: vale a copia
        }
        Sys.SetVal("papel", id); Sys.SetVal("papel_atual", id); string orig = Sys.Val("papel_antes", "");
        if (id == "meu") { Motor.Usar("nada", ""); SystemParametersInfo(20, 0, File.Exists(orig) ? orig : File.Exists(foto) ? foto : "", 3); return; }
        if (id == "proprio") { Motor.Ligar(); return; }   // o app ja escreveu o que e
        string[] d = De(id); if (File.Exists(d[2])) SystemParametersInfo(20, 0, d[2], 3); Agora.Off(); Motor.Usar(d[0], d[1]);
    }

    // ---------- ate a versao 1.2 o fundo animado usava o Lively Wallpaper ----------
    static string Lively
    {
        get { return new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.LocalApplicationData }.SelectMany(f => { string p = Environment.GetFolderPath(f); return new[] { Path.Combine(p, @"Lively Wallpaper\Lively.exe"), Path.Combine(p, @"Programs\Lively Wallpaper\Lively.exe") }; }).FirstOrDefault(File.Exists); }
    }
    static string Biblioteca
    {
        get
        {
            string b = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Lively Wallpaper"), d = Path.Combine(b, "Library");
            try { Match m = Regex.Match(File.ReadAllText(Path.Combine(b, "Settings.json")), "\"WallpaperDir\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)+)\""); if (m.Success) d = m.Groups[1].Value.Replace("\\\\", "\\"); } catch { } return Path.Combine(d, "wallpapers");
        }
    }
    static void SemLively()   // fecha o fundo antigo uma vez, para nao ficarem dois
    {
        if (Sys.Val("motor", "") == "1") return; Sys.SetVal("motor", "1"); string live = Lively; if (live == null || Sys.Val("papel_atual", "meu") == "meu" || !new[] { "rosa", "fogo" }.Any(x => Directory.Exists(Path.Combine(Biblioteca, "sqlos-" + x)))) return;
        try { Process.Start(new ProcessStartInfo(live, "closewp --monitor -1") { UseShellExecute = false }); } catch { }
    }

    // usado pelo desinstalador: so apaga o que o proprio SQL OS criou
    public static void Limpar()
    {
        try { if (Directory.Exists(Casa.Arq("musica-fotos"))) Directory.Delete(Casa.Arq("musica-fotos"), true); } catch { } Set("meu"); Motor.Parar(); System.Threading.Thread.Sleep(1500);
        foreach (string id in new[] { "rosa", "fogo" }) { string p = Path.Combine(Biblioteca, "sqlos-" + id), a = Path.Combine(Casa.App, "papeis", id, "agora.js"); try { if (Directory.Exists(p)) Directory.Delete(p, true); if (File.Exists(a)) File.Delete(a); } catch { } }
        string w = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SQLOS"); foreach (string n in new[] { "web-fundo", "web-ajustes" }) try { if (Directory.Exists(Path.Combine(w, n))) Directory.Delete(Path.Combine(w, n), true); } catch { }
        try { if (Directory.Exists(w) && !Directory.EnumerateFileSystemEntries(w).Any()) Directory.Delete(w); } catch { }
    }
}

partial class Dock
{
    static bool Colore { get { string e = Estilo; return e == "solido" || e == "tingido" || e == "claro"; } }
    void Fundo(string id) { Papel.Set(id); All(); }

    // icone de uma janela no visual do tema, para o Alt+Tab
    internal Grid Mini(IntPtr h, string exe, double size)
    {
        Item it = null; foreach (Item x in items) if (x.Wins.Contains(h)) { it = x; break; }
        if (it == null) it = exe.EndsWith("\\explorer.exe", StringComparison.OrdinalIgnoreCase) ? new Item { Glyph = "ED25" } : new Item { IconFile = exe };
        double s = S, z = Z; try { S = size; Z = S / 54; return Face(it); } finally { S = s; Z = z; }
    }
    internal static Color Destaque { get { return UsaCor ? Tinta : Colors.White; } }
    // vidro escuro do Alt+Tab: o papel de parede desfocado, na cor do tema
    internal static Brush Vidraca(double x, double y, double w, double h)
    {
        Color t = UsaCor ? Mix(Tinta, Colors.Black, .74) : Color.FromRgb(18, 18, 20); System.Windows.Media.Imaging.BitmapSource b = Frost(t, .66); if (b == null) return new SolidColorBrush(t);
        var r = new ImageBrush(b) { ViewboxUnits = BrushMappingMode.Absolute, Stretch = Stretch.Fill, Viewbox = new System.Windows.Rect(Math.Max(0, x / FK), Math.Max(0, y / FK), w / FK, h / FK) }; RenderOptions.SetBitmapScalingMode(r, BitmapScalingMode.HighQuality); return r;
    }
}
