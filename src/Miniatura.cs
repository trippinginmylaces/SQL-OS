// Miniaturas dos navegadores e parecidos: eles apagam a propria imagem ao minimizar.
// Fica so na memoria; nada e gravado em disco. Jogos em tela cheia nao sao tocados.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

static class Snap
{
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int w, int h);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr dc, int m);
    [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, int sw, int sh, uint op);

    static readonly Dictionary<IntPtr, BitmapSource> pics = new Dictionary<IntPtr, BitmapSource>(); static DispatcherTimer timer; static bool busy;

    public static bool Browser(IntPtr h) { return Native.ClassOf(h) == "Chrome_WidgetWin_1"; }
    public static BitmapSource Get(IntPtr h) { BitmapSource b; return pics.TryGetValue(h, out b) ? b : null; }
    public static void Start() { timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(4) }; timer.Tick += delegate { Tick(); }; timer.Start(); }

    static async void Tick()
    {
        IntPtr h = Native.GetForegroundWindow(); if (busy || h == IntPtr.Zero || !Browser(h) || Native.IsIconic(h) || Sys.IsFull(h)) return; busy = true;
        try
        {
            BitmapSource b = await Task.Run(() => Take(h)); if (b != null && !Native.IsIconic(h)) pics[h] = b;
            foreach (IntPtr x in pics.Keys.Where(k => !Native.IsWindow(k)).ToList()) pics.Remove(x);
        }
        catch { }
        finally { busy = false; }
    }

    static BitmapSource Take(IntPtr h)
    {
        Native.RECT r; if (!Native.GetWindowRect(h, out r)) return null; int w = r.R - r.L, t = r.B - r.T; if (w < 60 || t < 60) return null;
        double k = Math.Min(1, 520.0 / w); int sw = (int)(w * k), sh = (int)(t * k);
        IntPtr sc = GetDC(IntPtr.Zero), a = CreateCompatibleDC(sc), b = CreateCompatibleDC(sc), ba = CreateCompatibleBitmap(sc, w, t), bb = CreateCompatibleBitmap(sc, sw, sh), oa = SelectObject(a, ba), ob = SelectObject(b, bb);
        try
        {
            if (!PrintWindow(h, a, 2)) return null; SetStretchBltMode(b, 4); StretchBlt(b, 0, 0, sw, sh, a, 0, 0, w, t, 0x00CC0020); SelectObject(b, ob);
            var s = new FormatConvertedBitmap(Imaging.CreateBitmapSourceFromHBitmap(bb, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()), System.Windows.Media.PixelFormats.Bgr32, null, 0); var c = new WriteableBitmap(s); c.Freeze(); return c;
        }
        finally { SelectObject(a, oa); SelectObject(b, ob); DeleteObject(ba); DeleteObject(bb); DeleteDC(a); DeleteDC(b); ReleaseDC(IntPtr.Zero, sc); }
    }
}