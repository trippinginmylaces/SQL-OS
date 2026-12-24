// Entrega a musica e a letra para a animacao do papel de parede. Desligado por padrao.
// Com a opcao desligada nada e gravado; ligada, os dados ficam so num arquivo deste PC.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

static class Agora
{
    static string song = "", by = "", key = ""; static bool on; static double start, length; static List<Lyrics.Line> lines; static DateTime retry;

    static bool Quer(string t, string a)
    {
        string m = Sys.Val("edit", "nao"); if (t.Length == 0 || a.Length == 0 || m == "nao") return false; if (m == "todas") return true; string f = Casa.Arq("musicas.txt"); if (!File.Exists(f)) return false;
        return File.ReadAllLines(f, Encoding.UTF8).Where(l => !l.StartsWith("#")).Select(l => l.Split('|')).Any(p => p.Length == 2 && p[0].Trim().Length > 0 && string.Equals(p[0].Trim(), t.Trim(), StringComparison.OrdinalIgnoreCase) && a.IndexOf(p[1].Trim(), StringComparison.OrdinalIgnoreCase) >= 0);
    }

    public static async void Tick(string title, string artist, bool allowed, bool playing, double now, double len)
    {
        try
        {
            Dock.Tocar("", playing ? Musicas.De(title, artist) : null, now);
            if (!allowed || Sys.Val("papel", "meu") == "meu" || !Quer(title, artist)) { if (song != "") Off(); return; }
            string k = title + "|" + artist + "|" + Math.Round(len); if (k != key) { key = k; lines = null; retry = DateTime.MinValue; }
            double st = (DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds - now * 1000;
            if (title != song || artist != by || playing != on || Math.Abs(len - length) > 1 || playing && Math.Abs(st - start) > 350) { song = title; by = artist; on = playing; start = st; length = len; Save(); }
            if (lines != null || DateTime.Now < retry) return;
            retry = DateTime.Now.AddSeconds(20); var l = await Lyrics.Get(title, artist, len); if (k != key || l == null) return; lines = l; Save();
        }
        catch { }
    }

    public static void Off() { song = by = key = ""; on = false; lines = null; Save(); }

    static void Save()
    {
        var o = new Dictionary<string, object>(); o["song"] = song; o["artist"] = by; o["playing"] = on; o["start"] = Math.Round(start); o["len"] = length; var ls = new List<object>();
        if (lines != null) foreach (var l in lines) { var x = new Dictionary<string, object>(); x["t"] = l.At; x["s"] = l.Text; ls.Add(x); }
        o["lines"] = ls; string js = "AGORA(" + new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(o) + ");";
        foreach (string p in Papel.Pastas()) try { if (Directory.Exists(p)) File.WriteAllText(Path.Combine(p, "agora.js"), js); } catch { }
    }
}
