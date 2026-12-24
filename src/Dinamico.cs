// Tema da musica: no play a dock, a barra de cima e o fundo mudam devagar para o papel dela; parou, voltam para o da pessoa.
// Nada disso e gravado: e uma camada por cima das escolhas (Sys.Musica).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

partial class Dock
{
    public const string Modos = "Lenta|lenta;Bem lenta|muito;Rápida|rapida;Desligada|nao";
    static string tocando = "", largada = ""; static double enviado; static DateTime parou = DateTime.MaxValue; static bool suave; internal static bool Mexendo; internal static string FotoMusica;
    static DispatcherTimer fimSuave; readonly List<FrameworkElement> velhos = new List<FrameworkElement>();

    static double Tempo { get { switch (Sys.Val("dinamico", "lenta")) { case "nao": return 0; case "rapida": return 1.2; case "muito": return 7; } return 3.5; } }

    // chamada umas duas vezes por segundo com a musica que esta tocando: q = tem tema pronto, p = a pessoa escolheu um papel para ela
    public static async void Tocar(string q, Musicas.Par p, double agora)
    {
        if (Me == null) return; bool off = Tempo == 0 && !tocando.StartsWith("par:"); if (p != null) { q = "par:" + p.Linha; off = false; } else if (Tempo == 0) q = "";
        double ini = p != null && p.Tipo == "video" && p.Junto ? Musicas.Inicio(q, agora) - p.Acerto * 1000 : 0; if (q != "" && q != largada) largada = ""; if (q != "" && q == largada) return;
        if (q == tocando) { parou = DateTime.MaxValue; if (ini > 0 && enviado > 0 && Math.Abs(ini - enviado) > 120) { enviado = ini; Motor.Musica(p.Tipo, p.Alvo, ini, Math.Max(.6, Tempo)); } return; }
        if (q == "" && !off) { if (parou == DateTime.MaxValue) parou = DateTime.Now; if ((DateTime.Now - parou).TotalSeconds < 2.5) return; }   // trocar de faixa ou pausar rapidinho nao faz piscar
        if (Mexendo || Sys.Over != null || Me.menuOpen || Sys.IsFull(Native.GetForegroundWindow())) return;
        if (p != null)
        {
            parou = DateTime.MaxValue; tocando = q; enviado = 0; string[] r = await Task.Run(() => Musicas.Preparar(p)); if (tocando != q) return; double s = Tempo == 0 ? .6 : Tempo;
            enviado = ini; Motor.Musica(p.Tipo, p.Alvo, ini, s);
            Me.Suave(s, delegate { FotoMusica = r[0]; Sys.Musica = null; if (r[1] != "") Sys.Musica = Kv("icone", r[1], "estilo", Colore ? Estilo : "tingido", "barra_cor", "icone", "topo_cor", "icone"); }); return;
        }
        parou = DateTime.MaxValue; string l = q == "" ? null : Temas.FirstOrDefault(x => { string[] w = x.Split('|'); return w.Length > 5 && w[5] == q; }); if (q != "" && l == null) return;
        tocando = q; double seg = off ? 1.2 : Tempo; string[] v = l == null ? null : l.Split('|'), d = l == null ? null : Papel.De(q);
        Motor.Musica(d == null ? "" : d[0], d == null ? "" : d[1], 0, seg);
        Me.Suave(seg, delegate { FotoMusica = d == null ? null : d[2]; Sys.Musica = v == null ? null : Kv("icone", v[1], "estilo", v[2], "barra_cor", v[3], "topo_cor", v[4]); });
    }

    // a pessoa escolheu outro visual no meio da musica: vale a escolha dela ate a proxima
    internal static void Largar() { if (tocando == "") return; largada = tocando; tocando = ""; FotoMusica = null; Sys.Musica = null; Motor.Musica("", "", 0, .8); }

    // guarda o visual de agora, aplica o novo e deixa o velho sumir aos poucos por cima
    void Suave(double seg, Action muda)
    {
        Brush b0 = bar.Background; TopBar t = TopBar.Me; Island il = Island.Me; Brush t0 = t == null ? null : t.Fundo, i0 = il == null ? null : il.Fundo;
        Panel2.Suave(muda, seg); suave = trying = true; try { All(); } finally { suave = trying = false; }
        Mexendo = true; bar.Background = Mistura(b0, bar.Background, bar.Width, bar.Height, seg, false);
        if (t != null) t.Fundo = Mistura(t0, t.Fundo, t.ActualWidth, t.ActualHeight, seg, false); if (il != null) il.Mudar(i0, seg);
        foreach (FrameworkElement e in velhos) e.BeginAnimation(OpacityProperty, Anda(1, 0, seg));
        if (fimSuave != null) fimSuave.Stop(); fimSuave = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seg + .15) }; fimSuave.Tick += delegate { fimSuave.Stop(); Fim(); }; fimSuave.Start();
    }
    void Fim() { foreach (FrameworkElement e in velhos) root.Children.Remove(e); velhos.Clear(); Mexendo = false; Glass(); Place(); Skins(); }

    // o icone velho fica na frente do novo, no mesmo lugar, so para sumir
    void Guardar(FrameworkElement velho, Item it) { velho.RenderTransform = it.Tile.RenderTransform; velho.IsHitTestVisible = false; Panel.SetZIndex(velho, 2); root.Children.Add(velho); velhos.Add(velho); }

    static DoubleAnimation Anda(double a, double b, double seg) { var x = new DoubleAnimation(a, b, TimeSpan.FromSeconds(seg)) { EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } }; Timeline.SetDesiredFrameRate(x, 30); return x; }
    internal static Brush Mistura(Brush a, Brush b, double w, double h, double seg, bool cheio)
    {
        var r = new RectangleGeometry(new Rect(0, 0, Math.Max(1, double.IsNaN(w) ? 1 : w), Math.Max(1, double.IsNaN(h) ? 1 : h))); var g = new DrawingGroup();
        // cheio: o de baixo ja esta inteiro; se nao, um entra enquanto o outro sai, para o vidro nao escurecer no meio
        var n = new DrawingGroup(); n.Children.Add(new GeometryDrawing(b, null, r)); if (!cheio) n.BeginAnimation(DrawingGroup.OpacityProperty, Anda(0, 1, seg)); g.Children.Add(n);
        if (a != null) { var v = new DrawingGroup(); v.Children.Add(new GeometryDrawing(a, null, r)); v.BeginAnimation(DrawingGroup.OpacityProperty, Anda(1, 0, seg)); g.Children.Add(v); }
        return new DrawingBrush(g) { Stretch = Stretch.Fill };
    }
}

partial class Island
{
    public Brush Fundo { get { Brush b = pill.Background == null ? null : pill.Background.Clone(); if (b != null) b.Opacity = 1; return b; } }
    public void Mudar(Brush de, double seg) { Brush n = Fundo; if (n == null) return; pill.Background = Dock.Mistura(de, n, pill.ActualWidth, pill.ActualHeight, seg, true); Apply(); }
}