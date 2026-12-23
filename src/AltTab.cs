// Alt+Tab com previa das janelas e a tecla Windows. So olha Alt, Tab, Esc, setas e se a tecla Windows veio sozinha; nao grava nada.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

class AltTab : Window
{
    delegate IntPtr HookProc(int c, IntPtr w, IntPtr l);
    [StructLayout(LayoutKind.Sequential)] struct KB { public uint vk, scan, flags, time; public IntPtr ex; }
    [StructLayout(LayoutKind.Sequential)] struct SIZE { public int W, H; }
    [StructLayout(LayoutKind.Sequential)] struct PROPS { public uint flags; public Native.RECT dst, src; public byte op; [MarshalAs(UnmanagedType.Bool)] public bool vis; [MarshalAs(UnmanagedType.Bool)] public bool client; }
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, HookProc p, IntPtr m, uint t);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int c, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string n);
    [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr h, IntPtr r, bool d);
    [DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int a, int b, int c, int d, int e, int f);
    [DllImport("dwmapi.dll")] static extern int DwmRegisterThumbnail(IntPtr dst, IntPtr src, out IntPtr id);
    [DllImport("dwmapi.dll")] static extern int DwmUnregisterThumbnail(IntPtr id);
    [DllImport("dwmapi.dll")] static extern int DwmQueryThumbnailSourceSize(IntPtr id, out SIZE s);
    [DllImport("dwmapi.dll")] static extern int DwmUpdateThumbnailProperties(IntPtr id, ref PROPS p);

    const double CW = 250, CH = 156;
    volatile bool active; HookProc proc; IntPtr hook, me; Dispatcher keys;
    readonly DispatcherTimer show = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(110) }, guard = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) };
    List<KeyValuePair<IntPtr, string>> wins; readonly List<Border> cards = new List<Border>(), boxes = new List<Border>(); readonly List<IntPtr> thumbs = new List<IntPtr>(); int sel; bool open, sticky, armed; public static AltTab Me;

    // botao "janelas abertas": fica na tela ate escolher ou clicar fora
    public void Toggle()
    {
        if (open) { Cancel(); return; }
        wins = Sys.AppWindows(); if (wins.Count == 0) return;
        open = sticky = true; armed = false; sel = 0; Display(); guard.Start();
    }

    public AltTab()
    {
        Me = this; On = Sys.Opt("alttab");
        Title = "SQL OS AltTab"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false; Topmost = true;
        Background = new SolidColorBrush(Color.FromRgb(22, 22, 22)); SizeToContent = SizeToContent.WidthAndHeight;
        me = new WindowInteropHelper(this).EnsureHandle(); Sys.Tool(this);
        show.Tick += delegate { show.Stop(); if (open) Display(); };
        guard.Tick += delegate
        {
            if (sticky)
            {
                bool down = (Sys.GetAsyncKeyState(1) & 0x8001) != 0; if (!down) armed = true;
                if ((armed && down && !IsMouseOver) || (Sys.GetAsyncKeyState(0x1B) & 0x8000) != 0) Cancel();
                return;
            }
            if (open && (Sys.GetAsyncKeyState(0x12) & 0x8000) == 0) Commit(); };
        // thread propria: o teclado nunca espera a interface desenhar
        var t = new Thread(delegate()
        {
            keys = Dispatcher.CurrentDispatcher; proc = OnKey; hook = SetWindowsHookEx(13, proc, GetModuleHandle(null), 0); Dispatcher.Run(); UnhookWindowsHookEx(hook);
        }) { IsBackground = true, Priority = ThreadPriority.AboveNormal };
        t.SetApartmentState(ApartmentState.STA); t.Start();
    }

    public void Stop() { if (keys != null) keys.InvokeShutdown(); }
    void Ui2(Action a) { Dispatcher.BeginInvoke(DispatcherPriority.Send, a); }

    // Tela cheia ou desligado no menu: vale so o do Windows, ate soltar o Alt.
    // Sem isso o segundo Tab abria este junto, pois a tela do Windows ja nao conta como tela cheia.
    public static volatile bool On = true; bool pass;
    bool Ours(bool on, bool full) { if (pass || !on || full) { pass = true; return false; } return true; }

    // tecla Windows sozinha abre a tela de apps; com outra tecla junto (Win+E, Win+L...) nada muda
    bool win, so;
    void TeclaWin(uint vk, bool up)
    {
        if (vk == 0xE8) return; if (vk != 0x5B && vk != 0x5C) { if (!up) so = false; return; }
        if (!up) { if (win) return; win = true; so = Inicio.On && !Sys.WinBar && (Inicio.Aberto || !Sys.IsFull(Native.GetForegroundWindow())); if (so) keys.BeginInvoke(new Action(delegate { Sys.Key(0xE8); })); return; }
        win = false; if (so && Inicio.Me != null) { so = false; Ui2(Inicio.Me.Alternar); }
    }

    IntPtr OnKey(int c, IntPtr w, IntPtr l) 
    {
        if (c == 0)
        {
            var k = (KB)Marshal.PtrToStructure(l, typeof(KB)); bool up = (k.flags & 0x80) != 0, alt = (k.flags & 0x20) != 0; TeclaWin(k.vk, up);
            if (k.vk == 0x12 || k.vk == 0xA4 || k.vk == 0xA5) pass = false;   // Alt apertado ou solto: decide de novo
            if (k.vk == 9 && !up && alt && (Sys.GetAsyncKeyState(0x11) & 0x8000) == 0)
            {
                if (!active)
                {
                    if (!Ours(On, Sys.IsFull(Native.GetForegroundWindow()))) return CallNextHookEx(hook, c, w, l);
                    active = true; Sys.Key(0xE8);   // evita que o Alt sozinho abra o menu do programa
                }
                bool back = (Sys.GetAsyncKeyState(0x10) & 0x8000) != 0; Ui2(delegate { Step(back ? -1 : 1); }); return (IntPtr)1;
            }
            if (active)
            {
                if (k.vk == 9) return (IntPtr)1;
                if (!up && k.vk == 0x1B) { active = false; Ui2(Cancel); return (IntPtr)1; }
                if (k.vk >= 0x25 && k.vk <= 0x28) { if (!up) { int s = k.vk <= 0x26 ? -1 : 1; Ui2(delegate { Step(s); }); } return (IntPtr)1; }
                if (up && (k.vk == 0x12 || k.vk == 0xA4 || k.vk == 0xA5)) { active = false; Ui2(Commit); }
            }
        }
        return CallNextHookEx(hook, c, w, l);
    }

    void Step(int d)
    {
        if (!open)
        {
            wins = Sys.AppWindows(); if (wins.Count == 0) { active = false; return; }
            open = true; sel = wins.Count == 1 || wins[0].Key != Native.GetForegroundWindow() ? (d > 0 ? 0 : wins.Count - 1) : (d > 0 ? 1 : wins.Count - 1);
            show.Start(); guard.Start(); return;
        }
        sel = (sel + d + wins.Count) % wins.Count; Mark();
    }

    void Commit() { if (!open) return; IntPtr h = wins[sel].Key; Cancel(); if (Native.IsWindow(h)) Sys.Focus(h); }

    void Cancel()
    {
        open = sticky = false; active = false; show.Stop(); guard.Stop(); foreach (IntPtr t in thumbs) DwmUnregisterThumbnail(t); thumbs.Clear(); if (IsVisible) Hide();
    }

    void Mark() { for (int i = 0; i < cards.Count; i++) { Color c = Dock.Destaque; cards[i].BorderBrush = i == sel ? new SolidColorBrush(c) : Brushes.Transparent; cards[i].Background = i == sel ? new SolidColorBrush(Color.FromArgb((byte)(c == Colors.White ? 40 : 84), c.R, c.G, c.B)) : Brushes.Transparent; } }

    void Display()
    {
        double sw = SystemParameters.PrimaryScreenWidth, sh = SystemParameters.PrimaryScreenHeight; int cols = Math.Max(1, Math.Min(5, (int)((sw - 160) / (CW + 32))));
        double z = Math.Min(1, (sh - 160) / (Math.Ceiling(wins.Count / (double)cols) * (CH + 66)));   // muitas janelas: cartoes menores
        cards.Clear(); boxes.Clear(); var wrap = new WrapPanel { Margin = new Thickness(18), MaxWidth = cols * (CW * z + 32) + 1 };
        for (int i = 0; i < wins.Count; i++)
        {
            int n = i; var h = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 0, 0, 8), Width = CW * z };
            int own = !wins[i].Value.EndsWith("\\sqlos.exe", StringComparison.OrdinalIgnoreCase) ? 0 : Native.TitleOf(wins[i].Key) == "Ajustes" ? 0xE713 : 0xED25; h.Children.Add(own == 0 ? Dock.Me.Mini(wins[i].Key, wins[i].Value, 20) : (UIElement)Ui.Glyph(own, 16));
            var t = Ui.Text(Native.TitleOf(wins[i].Key), 13); t.Margin = new Thickness(8, 0, 0, 0); t.MaxWidth = CW * z - 34; t.TextTrimming = TextTrimming.CharacterEllipsis; h.Children.Add(t);
            var box = new Border { Width = CW * z, Height = CH * z, CornerRadius = new CornerRadius(8), Background = new SolidColorBrush(Color.FromArgb(70, 0, 0, 0)), Child = own == 0 ? Dock.Me.Mini(wins[i].Key, wins[i].Value, 58) : (UIElement)Ui.Glyph(own, 46) };
            var s = new StackPanel(); s.Children.Add(h); s.Children.Add(box);
            var card = new Border { Child = s, Padding = new Thickness(10), Margin = new Thickness(4), CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(2), Cursor = Cursors.Hand };
            card.MouseLeftButtonDown += delegate { sel = n; Commit(); }; cards.Add(card); boxes.Add(box); wrap.Children.Add(card);
        }
        Content = wrap; Mark(); Left = -9999; Show(); UpdateLayout();
        Left = (sw - ActualWidth) / 2; Top = (sh - ActualHeight) / 2; Background = Dock.Vidraca(Left, Top, ActualWidth, ActualHeight);
        double k = PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11;
        SetWindowRgn(me, CreateRoundRectRgn(0, 0, (int)(ActualWidth * k) + 1, (int)(ActualHeight * k) + 1, 44, 44), true);
        for (int i = 0; i < wins.Count; i++)
        {
            if (Native.IsIconic(wins[i].Key) && Snap.Browser(wins[i].Key))
            {
                var pic = Snap.Get(wins[i].Key); if (pic != null) { boxes[i].Child = new Image { Source = pic, Stretch = Stretch.Uniform }; continue; }
                string x0 = System.IO.Path.GetFileName(wins[i].Value).ToLowerInvariant(); if (x0 == "brave.exe" || x0 == "chrome.exe" || x0 == "msedge.exe") continue;   // sairia preto: fica o icone
            }
            IntPtr id; SIZE q; if (DwmRegisterThumbnail(me, wins[i].Key, out id) != 0) continue; thumbs.Add(id);
            if (DwmQueryThumbnailSourceSize(id, out q) != 0 || q.W < 60 || q.H < 60) continue;   // sem previa: fica o icone
            Point p = boxes[i].TransformToAncestor(this).Transform(new Point(0, 0)); double bw = CW * z * k, bh = CH * z * k, r = Math.Min(bw / q.W, bh / q.H), tw = q.W * r, th = q.H * r;
            int x = (int)(p.X * k + (bw - tw) / 2), y = (int)(p.Y * k + (bh - th) / 2);
            var pr = new PROPS { flags = 1 | 4 | 8, dst = new Native.RECT { L = x, T = y, R = x + (int)tw, B = y + (int)th }, op = 255, vis = true }; DwmUpdateThumbnailProperties(id, ref pr);
        }
        Native.SetWindowPos(me, new IntPtr(-1), 0, 0, 0, 0, 0x13);
    }
}
