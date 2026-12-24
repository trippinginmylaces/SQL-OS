// Conversa com o app de ajustes (SQLOS-Ajustes.exe) e com o motor do papel de parede (SQLOS-Fundo.exe).
// Os tres programas dividem a mesma pasta: opcoes.txt, apps.txt e fundo.txt. Quem muda um arquivo e percebido pelos outros.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Threading;
using Microsoft.Win32;

static class Motor
{
    static string Exe(string n) { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, n); }
    static string Arq { get { return Path.Combine(Papel.Dados, "fundo.txt"); } }
    static bool Avisar(string e) { EventWaitHandle h; if (!EventWaitHandle.TryOpenExisting(e, out h)) return false; using (h) h.Set(); return true; }
    static bool Vivo { get { Mutex m; if (!Mutex.TryOpenExisting("SQLOS_fundo_unico", out m)) return false; m.Dispose(); return true; } }
    static List<string> Linhas() { try { return File.Exists(Arq) ? File.ReadAllLines(Arq, Encoding.UTF8).ToList() : new List<string>(); } catch (IOException) { return new List<string>(); } }
    public static string Val(string k, string def) { string l = Linhas().LastOrDefault(x => x.StartsWith(k + "=")); return l == null ? def : l.Substring(k.Length + 1).Trim(); }
    static bool Quer { get { return Val("ligado", "1") != "0" && Val("tipo", "nada") != "nada"; } }

    // troca so o conteudo; relogio, cor e o resto continuam como a pessoa deixou
    public static void Usar(string tipo, string alvo)
    {
        var l = Linhas(); var novo = new[] { "ligado=" + (tipo == "nada" ? "0" : "1"), "tipo=" + tipo, "alvo=" + alvo };
        l.RemoveAll(x => x.StartsWith("parado=") || x.StartsWith("ligado=") || x.StartsWith("tipo=") || x.StartsWith("alvo=")); try { File.WriteAllLines(Arq, novo.Concat(l)); } catch (IOException) { } Ligar();
    }
    public static void Ligar()
    {
        bool avisou = Avisar("SQLOS_fundo_muda"); if (!Quer || !File.Exists(Exe("SQLOS-Fundo.exe"))) return; if (!avisou) { Rodar("SQLOS-Fundo.exe"); return; }
        // se ele estava justamente fechando, abre de novo
        ThreadPool.QueueUserWorkItem(delegate { Thread.Sleep(1500); if (!Vivo && Quer) Rodar("SQLOS-Fundo.exe"); });
    }
    // papel emprestado enquanto a musica toca; tipo "" devolve o da pessoa. inicio = instante em que a musica comecou, para o video entrar no ponto certo
    public static void Musica(string tipo, string alvo, double inicio, double seg)
    {
        try { File.WriteAllLines(Path.Combine(Papel.Dados, "fundo-musica.txt"), new[] { "tipo=" + tipo, "alvo=" + alvo, "inicio=" + Math.Round(inicio), "fusao=" + Math.Round(seg * 1000) }); } catch (IOException) { }
        if (Avisar("SQLOS_fundo_muda") || tipo == "") return; if (File.Exists(Exe("SQLOS-Fundo.exe"))) Rodar("SQLOS-Fundo.exe");
    }
    public static void Por(string k, string v) { var l = Linhas(); l.RemoveAll(x => x.StartsWith(k + "=")); l.Add(k + "=" + v); try { File.WriteAllLines(Arq, l); } catch (IOException) { } Avisar("SQLOS_fundo_muda"); }
    public static void Parar() { Avisar("SQLOS_fundo_sair"); }
    static bool Rodar(string e) { try { Process.Start(new ProcessStartInfo(Exe(e), "--pasta \"" + Papel.Dados.TrimEnd('\\') + "\"") { UseShellExecute = false }); return true; } catch { return false; } }
    public static void Memoria() { try { Process.Start(new ProcessStartInfo(Exe("SQLOS-Ajustes.exe"), "--memoria") { UseShellExecute = false }); } catch (System.ComponentModel.Win32Exception) { } }
    // sem o app, o menu de sempre continua valendo 
    public static void Ajustes() { if (!File.Exists(Exe("SQLOS-Ajustes.exe")) || !Rodar("SQLOS-Ajustes.exe")) Dock.Me.Options(); }
}

partial class Dock
{
    FileSystemWatcher olho; readonly DispatcherTimer calma = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) }; DateTime appsEm; bool outroFundo;

    // o que existe para escolher, para o app desenhar as telas
    static void Listas()
    {
        var l = new List<string>(Papel.Infos()); l.AddRange(Temas.Select(x => "tema|" + x)); l.AddRange(Estilos.Select(x => "estilo|" + x)); l.AddRange(Cores.Select(x => "cor|" + x)); l.AddRange(Vidro.Cores.Select(x => "topo|" + x));
        foreach (string p in Papel.Lista) l.Add("papel|" + p + "|" + string.Join("|", Papel.De(p.Split('|')[1]))); try { l.AddRange(Mesa.Listas()); } catch { } try { File.WriteAllLines(Path.Combine(Papel.Dados, "listas.txt"), l); } catch (IOException) { }
    }
    static DateTime Hora(string f) { return File.GetLastWriteTimeUtc(Path.Combine(Papel.Dados, f)); }

    public void Vigiar()
    {
        Listas(); appsEm = Hora("apps.txt"); calma.Tick += delegate { calma.Stop(); Conferir(); };
        Action mexeu = delegate { Dispatcher.BeginInvoke(new Action(delegate { calma.Stop(); calma.Start(); })); };
        olho = new FileSystemWatcher(Papel.Dados, "*.txt") { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName }; olho.Changed += delegate { mexeu(); }; olho.Created += delegate { mexeu(); }; olho.Renamed += delegate { mexeu(); }; olho.EnableRaisingEvents = true;
        // o papel de parede mudou: o vidro da dock e refeito com a imagem nova
        SystemEvents.UserPreferenceChanged += delegate(object o, UserPreferenceChangedEventArgs e) { if (e.Category == UserPreferenceCategory.Desktop) { outroFundo = true; mexeu(); } };
        Papel.Comecar(); var ram = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) }; ram.Tick += delegate { Memoria(); }; ram.Start(); Atalhos(); Combinar(false); Mesa.Comecar();
    }

    // opcao "Limpar sozinho": quem limpa e o app de ajustes, sem janela, e ele fecha em seguida
    DateTime limpou;
    void Memoria()
    {
        double lim = Sys.Num("mem_auto", 0, 0, 95); if (lim < 50 || Sys.Ram() < lim || (DateTime.Now - limpou).TotalMinutes < 10 || Sys.IsFull(Native.GetForegroundWindow())) return;
        limpou = DateTime.Now; Motor.Memoria();
    }

    void Conferir() 
    {
        if (Sys.Over != null) { calma.Start(); return; }   // a previa do menu esta aberta
        List<string> m; try { m = Sys.Reler(); } catch (IOException) { calma.Start(); return; }
        Func<string, bool> tem = k => k.Split(' ').Any(m.Contains);
        if (tem("junto")) { Papel.Junto(Sys.Val("junto", "1") != "0"); Sys.Tirar("junto"); Listas(); }
        if (tem("barra")) Swap(); if (tem("barra_topo topo_info")) TopBar.Me.Fit(); if (tem("ilha")) Program.IslandOnOff(); if (tem("alttab")) AltTab.On = Sys.Opt("alttab"); if (tem("iniciar")) Inicio.On = Sys.Opt("iniciar"); if (tem("letra") && Island.Me != null) Island.Me.FindLyrics(true);
        if (tem("icone estilo barra_cor topo_cor papel tema")) Largar();
        if (tem("papel")) Papel.Set(Sys.Val("papel", Papel.Lista[0].Split('|')[1]));
        if (CorAuto && tem("icone tema") && !tem("cor_papel")) Gravar("cor_papel", "nao"); if (m.Any(k => k.StartsWith("tecla_"))) Atalhos();   // escolheu a cor na mao: para de tirar do papel
        bool f = outroFundo; outroFundo = false; if (f) frosts.Clear(); if (f || tem("cor_papel")) Combinar(tem("cor_papel"));
        if (f || tem("icone estilo barra_cor")) All(); else { if (tem("fundo tamanho zoom")) Restyle(); if (tem("topo_cor")) Skins(); }
        if (tem("dock_fixa")) Reserve(); DateTime a = Hora("apps.txt"); if (a != appsEm) { appsEm = a; try { Reload(); } catch (IOException) { appsEm = DateTime.MinValue; calma.Start(); } }
    }
}