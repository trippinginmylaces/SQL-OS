// Papel de parede. So muda quando a pessoa escolhe, e o que ela tinha antes fica guardado para voltar.
// Com o Lively Wallpaper instalado o fundo e animado; sem ele, entra a versao parada.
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
    public static readonly string[] Lista = { "O meu, como estava|meu", "Rosa 3D|rosa", "Fogo|fogo" };

    static string Lively
    {
        get { return new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.LocalApplicationData }.SelectMany(f => { string p = Environment.GetFolderPath(f); return new[] { Path.Combine(p, @"Lively Wallpaper\Lively.exe"), Path.Combine(p, @"Programs\Lively Wallpaper\Lively.exe") }; }).FirstOrDefault(File.Exists); }
    }
    // o Lively so aceita o que esta na biblioteca dele, e a pessoa pode ter mudado essa pasta
    static string Biblioteca
    {
        get
        {
            string b = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Lively Wallpaper"), d = Path.Combine(b, "Library");
            try { Match m = Regex.Match(File.ReadAllText(Path.Combine(b, "Settings.json")), "\"WallpaperDir\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)+)\""); if (m.Success) d = m.Groups[1].Value.Replace("\\\\", "\\"); } catch { } return Path.Combine(d, "wallpapers");
        }
    }
    static string Lib(string id) { return Path.Combine(Biblioteca, "dockpc-" + id); }
    public static IEnumerable<string> Pastas() { string id = Sys.Val("papel", "meu"); if (id != "meu") yield return Lib(id); }

    public static void Set(string id)
    {
        string antes = Sys.Val("papel_atual", "meu"), foto = Casa.Arq("papel-antes"); if (id == "meu" && antes == "meu") { Sys.SetVal("papel", id); return; }
        if (antes == "meu")
        {
            string f = Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop", "WallPaper", "") as string; if (File.Exists(foto)) File.Delete(foto);
            try { if (File.Exists(f)) File.Copy(f, foto, true); } catch { }
            Sys.SetVal("papel_antes", f != null && f.IndexOf("TranscodedWallpaper", StringComparison.OrdinalIgnoreCase) < 0 ? f : "");   // esse o Windows sobrescreve: vale a copia
        }
        Sys.SetVal("papel", id); Sys.SetVal("papel_atual", id); string live = Lively;
        string orig = Sys.Val("papel_antes", ""); if (id == "meu") { SystemParametersInfo(20, 0, File.Exists(orig) ? orig : File.Exists(foto) ? foto : "", 3); if (live != null) Rodar(live, "closewp --monitor -1"); return; }
        string de = Path.Combine(Casa.App, "papeis", id), still = Path.Combine(de, "estatico.jpg"); if (File.Exists(still)) SystemParametersInfo(20, 0, still, 3);
        if (live == null || !Directory.Exists(de)) return;
        try { string para = Lib(id); Directory.CreateDirectory(para); foreach (string f in Directory.GetFiles(de)) File.Copy(f, Path.Combine(para, Path.GetFileName(f)), true); Agora.Off(); Rodar(live, "setwp --file \"" + para + "\""); } catch { }
    }
    static void Rodar(string exe, string a) { try { Process.Start(new ProcessStartInfo(exe, a) { UseShellExecute = false }); } catch { } }

    // usado pelo desinstalador
    public static void Limpar() { Set("meu"); System.Threading.Thread.Sleep(1500); foreach (string o in Lista) { string p = Lib(o.Split('|')[1]); try { if (Directory.Exists(p)) Directory.Delete(p, true); } catch { } } }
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
