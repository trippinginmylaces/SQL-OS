// Menu de opcoes: icone em cada linha, miniaturas e previa ao passar o mouse.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

partial class Dock
{
    // ---------- previa ----------
    readonly DispatcherTimer wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) }; bool waitReady, trying; Dictionary<string, string> next;

    void Try(Dictionary<string, string> kv)   // null = volta ao que estava
    {
        if (!waitReady) { waitReady = true; wait.Tick += delegate { wait.Stop(); if (Sys.Over == next) return; Sys.Over = next; Show2(); }; }
        next = kv; wait.Stop(); wait.Start();
    }
    void Show2() { trying = true; try { Restyle(); Skins(); } finally { trying = false; } }
    void EndTry() { next = null; Dispatcher.BeginInvoke(new Action(delegate { wait.Stop(); if (Sys.Over == null) return; Sys.Over = null; Show2(); }), DispatcherPriority.Background); }

    static Dictionary<string, string> Kv(params string[] a) { var d = new Dictionary<string, string>(); for (int i = 0; i + 1 < a.Length; i += 2) d[a[i]] = a[i + 1]; return d; }

    // ---------- desenhos do menu ----------
    static FrameworkElement Gl(int c) { var t = Ui.Glyph(c, 15); t.Width = 24; t.TextAlignment = TextAlignment.Center; return t; }
    static FrameworkElement Sw(Brush b, double w = 20, double h = 20) { return new Border { Width = w, Height = h, CornerRadius = new CornerRadius(Math.Min(w, h) * .5), Background = b, BorderBrush = Ui.A(80), BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center }; }
    static FrameworkElement Sw(string hex) { return Sw(new SolidColorBrush(Hex(hex, Colors.White))); }
    static FrameworkElement Box(FrameworkElement e, double w) { var g = new Grid { Width = w }; e.HorizontalAlignment = HorizontalAlignment.Center; e.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(e); return g; }

    // tres apps seus, desenhados como ficariam com aquela escolha
    FrameworkElement Strip(Dictionary<string, string> kv)
    {
        var old = Sys.Over; double s = S, z = Z; var p = new StackPanel { Orientation = Orientation.Horizontal }; Brush back;
        try
        {
            Sys.Over = kv; S = 21; Z = S / 54; string bc = Sys.Val("barra_cor", "branca");
            foreach (Item it in items.Where(i => i.Pinned && string.IsNullOrEmpty(i.Glyph)).Take(3)) { Grid f = Face(it); f.Margin = new Thickness(2, 0, 2, 0); f.Cursor = null; p.Children.Add(f); }
            back = new SolidColorBrush(bc == "branca" ? (UsaCor ? Mix(Tinta, Colors.White, .3) : Color.FromRgb(122, 122, 128)) : bc == "icone" && UsaCor ? Mix(Tinta, Colors.Black, .5) : Color.FromRgb(10, 10, 11));
        }
        finally { Sys.Over = old; S = s; Z = z; }
        return new Border { Child = p, Background = back, CornerRadius = new CornerRadius(9), Padding = new Thickness(3), BorderBrush = Ui.A(46), BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center };
    }

    static object Head(FrameworkElement pic, string name, string now = null)
    {
        var d = new DockPanel { LastChildFill = true }; if (pic != null) { pic.Margin = new Thickness(0, 0, 11, 0); d.Children.Add(pic); }
        if (now != null) { var v = Ui.Text(now, 12, 120); v.Margin = new Thickness(26, 0, 0, 0); DockPanel.SetDock(v, System.Windows.Controls.Dock.Right); d.Children.Add(v); }
        d.Children.Add(new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center }); return d;
    }

    // uma escolha: passar o mouse mostra, clicar guarda
    MenuItem Choice(MenuItem p, FrameworkElement pic, string name, bool on, Dictionary<string, string> kv, bool look, bool live, Action done)
    {
        var i = new MenuItem { Header = Head(pic, name), IsChecked = on };
        if (live) { i.MouseEnter += delegate { Try(kv); }; i.MouseLeave += delegate { Try(null); }; }
        i.Click += delegate { wait.Stop(); Sys.Over = null; foreach (var k in kv) Sys.SetVal(k.Key, k.Value); if (look) Sys.SetVal("tema", "-"); if (look || kv.ContainsKey("tema") || kv.ContainsKey("papel") || kv.ContainsKey("topo_cor")) Largar(); done(); };
        p.Items.Add(i); return i;
    }
    void All() { Restyle(); Skins(); }

    MenuItem Group(ContextMenu m, int glyph, string name, string key, string def, string[] opt, Func<string, FrameworkElement> pic, bool look, bool live, Action done)
    {
        string now = Sys.Val(key, def), nn = ""; foreach (string o in opt) if (o.Split('|')[1] == now) nn = o.Split('|')[0].Split('(')[0].Trim();
        var p = new MenuItem { Header = Head(Gl(glyph), name, nn) }; foreach (string o in opt) { string[] v = o.Split('|'); Choice(p, pic(v[1]), v[0], v[1] == now, Kv(key, v[1]), look, live, done); }
        m.Items.Add(p); return p;
    }

    static void Sec(ContextMenu m, string t) { m.Items.Add(new Separator { Tag = t, Style = (Style)look["sec"] }); }
    static void Toggle(ContextMenu m, int glyph, string name, bool on, Action a) { var x = new MenuItem { Header = Head(Gl(glyph), name), IsChecked = on }; x.Click += delegate { a(); }; m.Items.Add(x); }

    static Dictionary<string, string> CorKv(string c)
    {
        var d = Kv("icone", c); if (!Colore) d["estilo"] = "solido"; if (Sys.Val("barra_cor", "branca") == "branca") d["barra_cor"] = "icone"; return d;
    }

    // o menu mostra as escolhas da pessoa, nao as da musica
    void Fill(ContextMenu m) { var g = Sys.Musica; Sys.Musica = null; try { Encher(m); } finally { Sys.Musica = g; } }
    void Encher(ContextMenu m)
    {
        m.Closed += delegate { EndTry(); };
        Toggle(m, 0xE713, "Abrir os ajustes...", false, delegate { Motor.Ajustes(); });
        if (!Sys.WinBar)
        {
            Sec(m, "VISUAL DA DOCK"); string cur = Sys.Val("icone", "#F2F2F7"), tema = Sys.Val("tema", "iOS"); bool uses = Colore, known = false;
            var th = new MenuItem { Header = Head(Gl(0xE771), "Tema", tema == "-" ? "Seu" : tema) };
            foreach (string l in Temas) { string[] v = l.Split('|'); var kv = Kv("tema", v[0], "icone", v[1], "estilo", v[2], "barra_cor", v[3]); if (v.Length > 4) kv["topo_cor"] = v[4]; Choice(th, Strip(kv), v[0], v[0] == tema, kv, false, true, delegate { if (v.Length > 5) Papel.Set(v[5]); All(); }); }
            m.Items.Add(th);
            Group(m, 0xE71D, "Estilo dos ícones", "estilo", "cor", Estilos, v => Strip(Kv("estilo", v)), true, true, All);
            string cn = ""; foreach (string l in Cores) if (uses && l.EndsWith("|" + cur)) { cn = l.Split('|')[0]; known = true; }
            var co = new MenuItem { Header = Head(Gl(0xE790), "Cor dos ícones", cn) };
            foreach (string l in Cores) { string[] v = l.Split('|'); Choice(co, Strip(CorKv(v[1])), v[0], uses && v[1] == cur, CorKv(v[1]), true, true, All); }
            var more = new MenuItem { Header = Head(Box(Gl(0xEF3C), 83), "Outra cor..."), IsChecked = uses && !known }; more.Click += delegate { OwnColor(cur); }; co.Items.Add(more); m.Items.Add(co);
            Group(m, 0xEB42, "Cor da barra", "barra_cor", "branca", new[] { "Clara|branca", "Escura|preta", "Da cor dos ícones|icone" }, v => Sw(new SolidColorBrush(v == "branca" ? Color.FromRgb(205, 205, 210) : v == "preta" ? Color.FromRgb(12, 12, 13) : Tinta), 34, 18), true, true, All);
            Group(m, 0xE8B9, "Fundo da dock", "fundo", "vidro", new[] { "Vidro fosco|vidro", "Transparente|claro", "Sem fundo|nenhum" }, v => Sw(v == "vidro" ? Ui.A(120) : v == "claro" ? Ui.A(34) : Brushes.Transparent, 34, 18), false, true, Restyle);
            Group(m, 0xE740, "Tamanho", "tamanho", "54", new[] { "Mini|36", "Pequena|44", "Normal|54", "Grande|66", "Enorme|78" }, v => { double q = double.Parse(v) / 78 * 24; return Box(new Border { Width = q, Height = q, CornerRadius = new CornerRadius(q * .26), Background = Ui.A(210) }, 26); }, false, true, Restyle);
            Group(m, 0xE8A3, "Zoom ao passar o mouse", "zoom", "1.55", new[] { "Sem zoom|1", "Leve|1.25", "Normal|1.55", "Forte|1.85" }, v => Zoomed(double.Parse(v, System.Globalization.CultureInfo.InvariantCulture)), false, false, Restyle);
        }
        Group(m, 0xE91B, "Papel de parede", "papel", "meu", Papel.Menu().ToArray(), v => Sw(Papel.Cor(v), 34, 18), false, false, delegate { Fundo(Sys.Val("papel", "meu")); });
        Group(m, 0xE8D2, "Letra animada no fundo", "edit", "nao", new[] { "Desligada|nao", "Em qualquer música|todas", "Só nas da minha lista|lista" }, v => Gl(v == "nao" ? 0xE74F : v == "todas" ? 0xE8D6 : 0xE8FD), false, false, delegate { });
        Sec(m, "BARRA DE CIMA");
        Group(m, 0xE706, "Cor da barra de cima", "topo_cor", "musica", Vidro.Cores, TopPic, false, true, Skins);
        Group(m, 0xE8D6, "Letra da música", "letra", "apps", new[] { "Spotify e apps de música|apps", "Também no navegador|todos", "Desligada|nao" }, v => Gl(v == "apps" ? 0xE8D6 : v == "todos" ? 0xE774 : 0xE74F), false, false, delegate { if (Island.Me != null) Island.Me.FindLyrics(true); });
        Group(m, 0xE9D9, "Informações em cima", "topo_info", "mini", TopBar.Infos.Split(';'), v => Gl(v == "mini" ? 0xE9D9 : v == "tudo" ? 0xE8FD : 0xE74F), false, false, delegate { TopBar.Me.Fit(); });
        Toggle(m, 0xE74A, "Mostrar barra de cima", Sys.Opt("barra_topo"), delegate { Sys.SetOpt("barra_topo", !Sys.Opt("barra_topo")); TopBar.Me.Fit(); });
        Toggle(m, 0xEA8F, "Dynamic Island", Sys.Opt("ilha"), delegate { Sys.SetOpt("ilha", !Sys.Opt("ilha")); Program.IslandOnOff(); });
        Sec(m, "GERAL");
        Group(m, 0xE90E, "Barra de baixo", "barra", "dock", new[] { "Minha dock|dock", "Barra do Windows|windows" }, v => Gl(v == "dock" ? 0xE90E : 0xE782), false, false, Swap);
        Toggle(m, 0xE718, "Dock sempre visível", Sys.DockFixed, delegate { Sys.DockFixed = !Sys.DockFixed; Reserve(); });
        Toggle(m, 0xE7C4, "Alt+Tab novo", AltTab.On, delegate { AltTab.On = !AltTab.On; Sys.SetOpt("alttab", AltTab.On); }); Toggle(m, 0xECAA, "Tela de apps", Inicio.On, delegate { Inicio.On = !Inicio.On; Sys.SetOpt("iniciar", Inicio.On); });
        Toggle(m, 0xE768, "Animação ao abrir apps", Sys.Opt("animar"), delegate { Sys.SetOpt("animar", !Sys.Opt("animar")); });
        Toggle(m, 0xE7E8, "Abrir junto com o Windows", Casa.Junto, delegate { Casa.Junto = !Casa.Junto; });
        Toggle(m, 0xE8FD, "Editar lista de músicas", false, delegate { Process.Start("notepad.exe", "\"" + System.IO.Path.Combine(dir, "musicas.txt") + "\""); });
        Toggle(m, 0xE70F, "Editar apps da dock", false, delegate { Process.Start("notepad.exe", "\"" + System.IO.Path.Combine(dir, "apps.txt") + "\""); });
        Toggle(m, 0xE711, "Sair da dock", false, delegate { Application.Current.Shutdown(); });
    }

    static FrameworkElement Zoomed(double z)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, Height = 24 }; foreach (double k in new[] { 1, z, 1 }) p.Children.Add(new Border { Width = 11 * k, Height = 11 * k, CornerRadius = new CornerRadius(3 * k), Background = Ui.A((byte)(k > 1 ? 235 : 150)), Margin = new Thickness(1.5, 0, 1.5, 3), VerticalAlignment = VerticalAlignment.Bottom }); return Box(p, 48);
    }
    static FrameworkElement TopPic(string v)
    {
        if (v == "musica") return Box(Gl(0xE8D6), 34); Brush b = v == "preta" ? new SolidColorBrush(Color.FromRgb(8, 8, 8)) : v == "vidro" ? Ui.A(80) : new SolidColorBrush(Tinta);
        if (v == "arcoiris") { var g = new LinearGradientBrush { EndPoint = new Point(1, 0) }; for (int i = 0; i <= 6; i++) g.GradientStops.Add(new GradientStop(Hue(i * 52), i / 6.0)); b = g; } return Sw(b, 34, 18);
    }

    void OwnColor(string cur)
    {
        Color c = Hex(cur, Colors.White);
        using (var front = new System.Windows.Forms.Form { TopMost = true, ShowInTaskbar = false, Opacity = 0, FormBorderStyle = System.Windows.Forms.FormBorderStyle.None, Size = new System.Drawing.Size(1, 1), StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen, Text = "SQL OS Cor" })
        using (var d = new System.Windows.Forms.ColorDialog { FullOpen = true, Color = System.Drawing.Color.FromArgb(c.R, c.G, c.B) })
        {
            front.Show(); Sys.Focus(front.Handle);   // por cima de tudo e ja com o foco
            if (d.ShowDialog(front) != System.Windows.Forms.DialogResult.OK) return;
            foreach (var k in CorKv("#" + d.Color.R.ToString("X2") + d.Color.G.ToString("X2") + d.Color.B.ToString("X2"))) Sys.SetVal(k.Key, k.Value); Sys.SetVal("tema", "-"); Largar(); All();
        }
    }
}
