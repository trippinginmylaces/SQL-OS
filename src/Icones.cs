// Icones redesenhados em vetor para os apps do Windows, no estilo do iPhone: nitidos em qualquer tamanho e em qualquer tema.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;

class Simbolo
{
    public string Nome = "", Letra; public Color A, B, Tinta = Colors.White;

    // cada desenho vive num quadro de 24 x 24. F = cheio, S = traco, numero depois de @ = opacidade; partes separadas por |
    static string N(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }
    static string Bola(double x, double y, double r) { return "M" + N(x - r) + "," + N(y) + " a" + N(r) + "," + N(r) + " 0 1 0 " + N(2 * r) + ",0 a" + N(r) + "," + N(r) + " 0 1 0 " + N(-2 * r) + ",0 Z "; }
    static readonly Dictionary<string, string> D = new Dictionary<string, string> {
        { "email", "F M2.7,5.9 C3.1,5.3 3.6,5 4.3,5 H19.7 C20.4,5 20.9,5.3 21.3,5.9 L13.2,12.7 C12.5,13.3 11.5,13.3 10.8,12.7 Z|F M2,7.7 L9.7,14.1 C11,15.2 13,15.2 14.3,14.1 L22,7.7 V17 A2,2 0 0 1 20,19 H4 A2,2 0 0 1 2,17 Z" },
        { "camera", "F M8.6,4.5 H15.4 L17,7 H20 A2,2 0 0 1 22,9 V18 A2,2 0 0 1 20,20 H4 A2,2 0 0 1 2,18 V9 A2,2 0 0 1 4,7 H7 Z " + Bola(12, 13.3, 4.7) + Bola(12, 13.3, 2.9) },
        { "pasta", "F M2,6 A2,2 0 0 1 4,4 H8.6 A2,2 0 0 1 10,4.6 L11.8,6.4 H20 A2,2 0 0 1 22,8.4 V8.8 H2 Z@.6|F M2,10 H22 V18 A2,2 0 0 1 20,20 H4 A2,2 0 0 1 2,18 Z" },
        { "calculadora", "F M6.5,2 H17.5 A2.5,2.5 0 0 1 20,4.5 V19.5 A2.5,2.5 0 0 1 17.5,22 H6.5 A2.5,2.5 0 0 1 4,19.5 V4.5 A2.5,2.5 0 0 1 6.5,2 Z M7.8,4.8 A.8,.8 0 0 0 7,5.6 V8 A.8,.8 0 0 0 7.8,8.8 H16.2 A.8,.8 0 0 0 17,8 V5.6 A.8,.8 0 0 0 16.2,4.8 Z " + Bola(8.1, 12.3, 1.15) + Bola(12, 12.3, 1.15) + Bola(15.9, 12.3, 1.15) + Bola(8.1, 15.7, 1.15) + Bola(12, 15.7, 1.15) + Bola(15.9, 15.7, 1.15) + Bola(8.1, 19.1, 1.15) + Bola(12, 19.1, 1.15) + Bola(15.9, 19.1, 1.15) },
        { "relogio", "S " + Bola(12, 12, 9.2) + "M12,6.6 V12 L15.8,14.2" },
        { "nuvem", "F M7,19 A5,5 0 0 1 6.3,9.05 A6.5,6.5 0 0 1 18.7,10.5 A4.3,4.3 0 0 1 17.7,19 Z" },
        { "backup", "F M7,20 A5,5 0 0 1 6.3,10.05 A6.5,6.5 0 0 1 18.7,11.5 A4.3,4.3 0 0 1 17.7,20 Z M12,9.6 L8.4,13.4 H10.9 V17.2 H13.1 V13.4 H15.6 Z" },
        { "clima", "F M9.2,3 A5,5 0 0 1 14,6.4 A7,7 0 0 0 7.4,11.6 A6.6,6.6 0 0 0 5.6,12 A5,5 0 0 1 9.2,3 Z@.62|F M8.4,20.6 A4.4,4.4 0 0 1 8,11.85 A5.7,5.7 0 0 1 18.9,13.2 A3.75,3.75 0 0 1 18.2,20.6 Z" },
        { "microfone", "F M12,2 A3.6,3.6 0 0 1 15.6,5.6 V11 A3.6,3.6 0 0 1 8.4,11 V5.6 A3.6,3.6 0 0 1 12,2 Z|S M5.4,11 A6.6,6.6 0 0 0 18.6,11 M12,17.8 V21.4 M8.6,21.4 H15.4" },
        { "fotos", "F M5,3.5 H19 A3,3 0 0 1 22,6.5 V17.5 A3,3 0 0 1 19,20.5 H5 A3,3 0 0 1 2,17.5 V6.5 A3,3 0 0 1 5,3.5 Z M4.6,17.6 H19.4 L15.3,12.1 L12.9,15 L9.3,10 Z " + Bola(16.4, 8.1, 1.7) },
        { "loja", "F M4.6,8 H19.4 A.9,.9 0 0 1 20.3,8.9 L19.6,19.5 A2.2,2.2 0 0 1 17.4,21.5 H6.6 A2.2,2.2 0 0 1 4.4,19.5 L3.7,8.9 A.9,.9 0 0 1 4.6,8 Z|S M8.2,8 V6.3 A3.8,3.8 0 0 1 15.8,6.3 V8" },
        { "adesiva", "F M5.4,3 H18.6 A2.4,2.4 0 0 1 21,5.4 V13.6 H16 A2.4,2.4 0 0 0 13.6,16 V21 H5.4 A2.4,2.4 0 0 1 3,18.6 V5.4 A2.4,2.4 0 0 1 5.4,3 Z|F M15.2,20.6 V16.2 A1,1 0 0 1 16.2,15.2 H20.6 Z@.6" },
        { "notas", "F M6.4,2 H17.6 A2.4,2.4 0 0 1 20,4.4 V19.6 A2.4,2.4 0 0 1 17.6,22 H6.4 A2.4,2.4 0 0 1 4,19.6 V4.4 A2.4,2.4 0 0 1 6.4,2 Z M7.4,6.8 V8.5 H16.6 V6.8 Z M7.4,11.1 V12.8 H16.6 V11.1 Z M7.4,15.4 V17.1 H12.8 V15.4 Z" },
        { "video", "F M5,4.5 H19 A3,3 0 0 1 22,7.5 V16.5 A3,3 0 0 1 19,19.5 H5 A3,3 0 0 1 2,16.5 V7.5 A3,3 0 0 1 5,4.5 Z M9.8,8.3 V15.7 L16.2,12 Z" },
        { "controle", "F M7.6,6 H16.4 C19.5,6 21,8.3 21.8,12.4 C22.6,16.6 21.9,19 20,19 C18.3,19 17.4,17.7 16,16 H8 C6.6,17.7 5.7,19 4,19 C2.1,19 1.4,16.6 2.2,12.4 C3,8.3 4.5,6 7.6,6 Z M7.2,8.6 V10.2 H5.6 V11.8 H7.2 V13.4 H8.8 V11.8 H10.4 V10.2 H8.8 V8.6 Z " + Bola(14.6, 12.4, 1.05) + Bola(17.4, 9.7, 1.05) },
        { "pulso", "S M2.4,12.6 H6.8 L9.6,5 L14.3,19.4 L17.1,12.6 H21.6" },
        { "remoto", "S M4.4,4 H19.6 A1.9,1.9 0 0 1 21.5,5.9 V14.6 A1.9,1.9 0 0 1 19.6,16.5 H4.4 A1.9,1.9 0 0 1 2.5,14.6 V5.9 A1.9,1.9 0 0 1 4.4,4 Z M8,20.4 H16 M10,7.8 L7.6,10.2 L10,12.6 M14,7.8 L16.4,10.2 L14,12.6" },
        { "monitor", "F M4.4,3.5 H19.6 A2.4,2.4 0 0 1 22,5.9 V14.6 A2.4,2.4 0 0 1 19.6,17 H4.4 A2.4,2.4 0 0 1 2,14.6 V5.9 A2.4,2.4 0 0 1 4.4,3.5 Z|S M12,17 V20.5 M8,20.6 H16" },
        { "ajuda", "S M8.2,8.6 A3.9,3.9 0 1 1 14,12.1 C12.6,12.9 12,13.6 12,15.2|F " + Bola(12, 19.4, 1.5) },
        { "escudo", "F M12,2 L4,5 V11 C4,16.4 7.3,20.3 12,22 Z|F M12,2 L20,5 V11 C20,16.4 16.7,20.3 12,22 Z@.6" },
        { "cadeado", "F M7,10 H17 A2.2,2.2 0 0 1 19.2,12.2 V19.3 A2.2,2.2 0 0 1 17,21.5 H7 A2.2,2.2 0 0 1 4.8,19.3 V12.2 A2.2,2.2 0 0 1 7,10 Z " + Bola(12, 15.2, 1.7) + "|S M8,10 V7 A4,4 0 0 1 16,7 V10" },
        { "terminal", "S M4.5,6.5 L10.2,12 L4.5,17.5 M12.6,17.8 H19.6" },
        { "controles", "S M3,6 H21 M3,12 H21 M3,18 H21@.45|F " + Bola(8, 6, 2.7) + "|F " + Bola(15.6, 12, 2.7) + "|F " + Bola(9.6, 18, 2.7) },
        { "tesoura", "S " + Bola(6, 6.2, 2.9) + Bola(6, 17.8, 2.9) + "M8.5,7.9 L20.4,17.6 M8.5,16.1 L20.4,6.4" },
        { "recorte", "S M6.5,2 V15.4 A2.1,2.1 0 0 0 8.6,17.5 H22 M2,6.5 H15.4 A2.1,2.1 0 0 1 17.5,8.6 V22" },
        { "celular", "F M8.4,2 H15.6 A2.4,2.4 0 0 1 18,4.4 V19.6 A2.4,2.4 0 0 1 15.6,22 H8.4 A2.4,2.4 0 0 1 6,19.6 V4.4 A2.4,2.4 0 0 1 8.4,2 Z M10.2,18.2 V19.6 H13.8 V18.2 Z" },
        { "musica", "F " + Bola(6.8, 18, 2.9) + "|F " + Bola(16.8, 15.8, 2.9) + "|F M7.7,6.2 L19.7,3.4 V7.4 L9.7,9.7 V18 H7.7 Z|F M17.7,5 H19.7 V15.8 H17.7 Z" },
        { "paleta", "F M12,2.4 A9.6,9.6 0 1 0 12,21.6 C13.7,21.6 14.3,20.4 13.8,19 C13.2,17.3 14.1,15.9 15.9,15.9 H18.1 A3.5,3.5 0 0 0 21.6,12.4 C21.6,6.9 17.3,2.4 12,2.4 Z " + Bola(6.9, 12.2, 1.45) + Bola(8.7, 7.5, 1.45) + Bola(13.3, 6.2, 1.45) + Bola(17.3, 9.1, 1.45) },
        { "conta", "S M2.6,13.4 L5.4,12 L8.8,19 L12.6,5 H21.4 M14,11 L19.4,17.6 M19.4,11 L14,17.6" },
        { "lixeira", "S M3.6,6 H20.4 M9,6 V4.3 A1.3,1.3 0 0 1 10.3,3 H13.7 A1.3,1.3 0 0 1 15,4.3 V6|F M5,8 H19 L18.2,19.8 A2.2,2.2 0 0 1 16,21.8 H8 A2.2,2.2 0 0 1 5.8,19.8 Z M9.2,10.8 L9.6,18.8 H11 L10.7,10.8 Z M13.3,10.8 L13,18.8 H14.4 L14.8,10.8 Z" },
        { "engrenagem", "G" }, { "calendario", "C" }, { "letra", "L" } };

    // o que cada app vira: parte do caminho ou do codigo ; desenho ; cor de cima ; cor de baixo
    static readonly string[] Regras = {
        @"windowscalculator|\\calc\.exe$|calculatorapp;calculadora;#FFB340;#FF8A00", @"windowscamera;camera;#8E8E96;#55555C", @"\\explorer\.exe$|microsoft\.windows\.explorer$|^glifo:ed25$;pasta;#5CC8FF;#1583F5", @"windowslive\.mail;email;#4FC3FF;#0F6FF0",
        @"outlookforwindows|\\olk\.exe$;email;#3FA2F2;#0A58B8", @"windowslive\.calendar;calendario;#FFFFFF;#F1F1F5", @"windowsalarms;relogio;#3C3C42;#17171A", @"skydrive|\\onedrive\.exe$;nuvem;#4DB2FF;#0A66D8", @"windowsbackup;backup;#5AC2F8;#1C74E0",
        @"bingweather;clima;#58B7FF;#1E6BE0", @"soundrecorder|fac556b9-b17c;microfone;#FF6A61;#E0261E", @"windows\.photos;fotos;#7C8BFF;#C04BE8", @"windowsstore;loja;#38B6FF;#0B63E5", @"stickynotes;adesiva;#FFE066;#FFB800", @"\\notepad\.exe$|windowsnotepad;notas;#FFD34E;#F5A300", @"\\wordpad\.exe$;notas;#6DB5FF;#2467D6",
        @"zunevideo;video;#FF7A9C;#D9254F", @"xboxgamingoverlay|xboxapp|gamingapp;controle;#5BD75B;#168A2C", @"\\taskmgr\.exe$|ec8bbcc0-8df2;pulso;#4C4C54;#1D1D21", @"windows\.remotedesktop|\\mstsc\.exe$;remoto;#59B0FF;#2459D8", @"c9d0e3a5-ee43;notas;#8FA0B8;#4A5870", @"windows\.computer$;monitor;#8FA0B8;#4A5870",
        @"gethelp|quickassist;ajuda;#8D7BFF;#5637E0", @"sechealthui|securityhealth;escudo;#4FA8FF;#1457D0", @"1f07dfaf-6d02|\\secpol\.msc$;cadeado;#9AA0AC;#5C6270", @"\\cmd\.exe$|\\powershell(_ise)?\.exe$|windowsterminal;terminal;#46464D;#141417", @"windows\.controlpanel$|\\control\.exe$;controles;#7C93B2;#3F5578",
        @"\\snippingtool\.exe$;tesoura;#FF8FA8;#E03A68", @"screensketch;recorte;#FF9A6B;#E8502A", @"yourphone;celular;#58C3FF;#1874E8", @"zunemusic|mediaplayer|\\wmplayer\.exe$;musica;#FF6480;#F02850", @"\\mspaint\.exe$|microsoft\.paint;paleta;#FFB35C;#F0533A", @"\\mip\.exe$;conta;#7DD3B0;#1F9E78",
        @"immersivecontrolpanel|\\systemsettings\.exe$|^glifo:e713$;engrenagem;#A8A8AE;#68686E", @"^glifo:e74d$;lixeira;#FCFCFE;#DADAE0" };
    static readonly List<Tuple<Regex, string, Color, Color>> lista = Regras.Select(r => { var p = r.Split(';'); return Tuple.Create(new Regex(p[0], RegexOptions.IgnoreCase), p[1], Dock.Hex(p[2], Colors.Gray), Dock.Hex(p[3], Colors.Gray)); }).ToList();
    static readonly ConcurrentDictionary<string, Simbolo> feitos = new ConcurrentDictionary<string, Simbolo>();

    public static Simbolo De(string chave)
    {
        if (string.IsNullOrEmpty(chave)) return null; Simbolo s; if (feitos.TryGetValue(chave, out s)) return s;
        foreach (var r in lista) if (r.Item1.IsMatch(chave)) { s = new Simbolo { Nome = r.Item2, A = r.Item3, B = r.Item4 }; if (s.Nome == "calendario") s.Tinta = Color.FromRgb(30, 30, 34); if (s.Nome == "lixeira") s.Tinta = Color.FromRgb(120, 120, 128); break; }
        feitos[chave] = s; return s;
    }
    // programa sem icone proprio: a inicial, numa cor que e sempre a mesma para ele
    public static void Inicial(string chave, string nome)
    {
        int h = 17; foreach (char c in nome) h = (h * 31 + c) & 0xFFFFFF; Color q = Dock.Hue(h % 360); feitos[chave] = new Simbolo { Nome = "letra", Letra = nome.Length > 0 ? nome.Substring(0, 1).ToUpper() : "•", A = Dock.Mix(q, Colors.White, .1), B = Dock.Mix(q, Colors.Black, .28) };
    }

    static Geometry Texto(string t, FontWeight w, double alt, double cx, double cy, string fonte = "Segoe UI")
    {
        var f = new FormattedText(t, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily(fonte), FontStyles.Normal, w, FontStretches.Normal), 20, Brushes.White); Geometry g = f.BuildGeometry(new Point(0, 0)).Clone(); Rect b = g.Bounds; if (b.IsEmpty) return g; double k = alt / b.Height;
        var m = new TransformGroup(); m.Children.Add(new TranslateTransform(-b.X - b.Width / 2, -b.Y - b.Height / 2)); m.Children.Add(new ScaleTransform(k, k)); m.Children.Add(new TranslateTransform(cx, cy)); return new GeometryGroup { Children = { g }, Transform = m, FillRule = FillRule.Nonzero };
    }

    public ImageSource Desenho(Color tinta, bool colorido)
    {
        var d = new DrawingGroup(); using (var c = d.Open())
        {
            c.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 24, 24)); var br = new SolidColorBrush(tinta); string q = D[Nome];
            if (q == "G") c.DrawGeometry(br, new Pen(br, .55) { LineJoin = PenLineJoin.Round }, Texto(((char)0xE713).ToString(), FontWeights.Normal, 22, 12, 12, "Segoe MDL2 Assets"));
            else if (q == "L") c.DrawGeometry(br, null, Texto(Letra, FontWeights.SemiBold, 14.5, 12, 12));
            else if (q == "C")
            {
                DateTime h = DateTime.Today; var topo = colorido ? new SolidColorBrush(Color.FromRgb(255, 59, 48)) : new SolidColorBrush(tinta) { Opacity = .72 };
                c.DrawGeometry(topo, null, Texto(h.ToString("ddd", new CultureInfo("pt-BR")).TrimEnd('.').Replace("á", "a").ToUpper(), FontWeights.SemiBold, 4.1, 12, 3.6)); c.DrawGeometry(br, null, Texto(h.Day.ToString(), FontWeights.Light, 13.2, 12, 15.4));
            }
            else foreach (string parte in q.Split('|'))
                {
                    string p = parte; double op = 1; int i = p.IndexOf('@'); if (i > 0) { op = double.Parse(p.Substring(i + 1), CultureInfo.InvariantCulture); p = p.Substring(0, i); }
                    var b = op < 1 ? new SolidColorBrush(tinta) { Opacity = op } : br; var g = Geometry.Parse((p[0] == 'F' ? "F0 " : "") + p.Substring(1).Trim());
                    if (p[0] == 'F') c.DrawGeometry(b, null, g); else c.DrawGeometry(null, new Pen(b, 2.1) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }, g);
                }
        }
        var r = new DrawingImage(d); r.Freeze(); return r;
    }
}
