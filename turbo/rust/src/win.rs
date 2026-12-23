// Funcoes do Windows usadas pelo app, declaradas direto (sem biblioteca de fora).
#![allow(non_snake_case)]
use std::ffi::c_void;
pub type H = *mut c_void;
pub fn w(s: &str) -> Vec<u16> { s.encode_utf16().chain([0]).collect() }

#[repr(C)] #[derive(Clone, Copy)] pub struct Guid { pub a: u32, pub b: u16, pub c: u16, pub d: [u8; 8] }
#[repr(C)] pub struct Mem { pub tam: u32, pub uso: u32, pub total: u64, pub resto: [u64; 6] }
#[repr(C)] pub struct Bat { pub ac: u8, pub flag: u8, pub pct: u8, pub sis: u8, pub a: u32, pub b: u32 }
#[repr(C)] #[derive(Clone, Copy, Default)] pub struct Rect { pub l: i32, pub t: i32, pub r: i32, pub b: i32 }
#[repr(C)] #[derive(Clone, Copy, Default)] pub struct RectF { pub x: f32, pub y: f32, pub w: f32, pub h: f32 }
#[repr(C)] pub struct Classe { pub tam: u32, pub estilo: u32, pub proc_: unsafe extern "system" fn(H, u32, usize, isize) -> isize, pub e1: i32, pub e2: i32, pub inst: H, pub icone: H, pub cursor: H, pub fundo: H, pub menu: *const u16, pub nome: *const u16, pub icone2: H }
#[repr(C)] pub struct Msg { pub h: H, pub m: u32, pub w: usize, pub l: isize, pub t: u32, pub x: i32, pub y: i32, pub p: u32 }
#[repr(C)] pub struct Pintura { pub dc: H, pub apaga: i32, pub r: Rect, pub a: i32, pub b: i32, pub c: [u8; 32] }
#[repr(C)] pub struct GdipIni { pub v: u32, pub f: H, pub a: i32, pub b: i32 }

#[cfg_attr(target_env = "msvc", link(name = "kernel32", kind = "raw-dylib"))] extern "system" {
    pub fn GetModuleHandleW(n: *const u16) -> H; pub fn GlobalMemoryStatusEx(m: *mut Mem) -> i32; pub fn GetSystemPowerStatus(b: *mut Bat) -> i32; pub fn LocalFree(p: H) -> H;
}
#[cfg_attr(target_env = "msvc", link(name = "advapi32", kind = "raw-dylib"))] extern "system" {
    pub fn RegOpenKeyExW(k: H, s: *const u16, o: u32, a: u32, r: *mut H) -> i32; pub fn RegQueryValueExW(k: H, n: *const u16, r: *mut u32, t: *mut u32, d: *mut u8, c: *mut u32) -> i32;
    pub fn RegCreateKeyExW(k: H, s: *const u16, r: u32, c: *mut u16, o: u32, a: u32, sec: H, res: *mut H, d: *mut u32) -> i32; pub fn RegSetValueExW(k: H, n: *const u16, r: u32, t: u32, d: *const u8, c: u32) -> i32;
    pub fn RegDeleteValueW(k: H, n: *const u16) -> i32; pub fn RegCloseKey(k: H) -> i32;
}
#[cfg_attr(target_env = "msvc", link(name = "powrprof", kind = "raw-dylib"))] extern "system" { pub fn PowerGetActiveScheme(k: H, g: *mut *mut Guid) -> u32; pub fn PowerSetActiveScheme(k: H, g: *const Guid) -> u32; }
#[cfg_attr(target_env = "msvc", link(name = "shell32", kind = "raw-dylib"))] extern "system" { pub fn ShellExecuteW(h: H, v: *const u16, f: *const u16, p: *const u16, d: *const u16, s: i32) -> H; }
#[cfg_attr(target_env = "msvc", link(name = "user32", kind = "raw-dylib"))] extern "system" {
    pub fn SystemParametersInfoW(a: u32, p: u32, v: H, f: u32) -> i32; pub fn SendMessageTimeoutW(h: H, m: u32, w: usize, l: isize, f: u32, t: u32, r: *mut usize) -> isize;
    pub fn RegisterClassExW(c: *const Classe) -> u16; pub fn CreateWindowExW(e: u32, c: *const u16, n: *const u16, s: u32, x: i32, y: i32, w: i32, h: i32, p: H, m: H, i: H, l: H) -> H;
    pub fn DefWindowProcW(h: H, m: u32, w: usize, l: isize) -> isize; pub fn GetMessageW(m: *mut Msg, h: H, a: u32, b: u32) -> i32; pub fn DispatchMessageW(m: *const Msg) -> isize; pub fn PostQuitMessage(c: i32); pub fn PostMessageW(h: H, m: u32, w: usize, l: isize) -> i32;
    pub fn LoadCursorW(i: H, n: usize) -> H; pub fn LoadIconW(i: H, n: usize) -> H; pub fn SetCursor(c: H) -> H; pub fn BeginPaint(h: H, p: *mut Pintura) -> H; pub fn EndPaint(h: H, p: *const Pintura) -> i32; pub fn InvalidateRect(h: H, r: *const Rect, e: i32) -> i32;
    pub fn GetClientRect(h: H, r: *mut Rect) -> i32; pub fn AdjustWindowRectExForDpi(r: *mut Rect, s: u32, m: i32, e: u32, d: u32) -> i32; pub fn SetWindowPos(h: H, a: H, x: i32, y: i32, w: i32, t: i32, f: u32) -> i32; pub fn ShowWindow(h: H, c: i32) -> i32;
    pub fn GetDpiForWindow(h: H) -> u32; pub fn SetProcessDpiAwarenessContext(c: isize) -> i32; pub fn GetDC(h: H) -> H; pub fn ReleaseDC(h: H, d: H) -> i32; pub fn MessageBoxW(h: H, t: *const u16, c: *const u16, f: u32) -> i32;
}
#[cfg_attr(target_env = "msvc", link(name = "gdiplus", kind = "raw-dylib"))] extern "system" {
    pub fn GdiplusStartup(t: *mut usize, i: *const GdipIni, o: H) -> i32; pub fn GdipCreateFromHDC(d: H, g: *mut H) -> i32; pub fn GdipDeleteGraphics(g: H) -> i32; pub fn GdipCreateBitmapFromScan0(w: i32, h: i32, s: i32, f: i32, d: H, b: *mut H) -> i32;
    pub fn GdipGetImageGraphicsContext(i: H, g: *mut H) -> i32; pub fn GdipDisposeImage(i: H) -> i32; pub fn GdipDrawImageRectI(g: H, i: H, x: i32, y: i32, w: i32, h: i32) -> i32; pub fn GdipGraphicsClear(g: H, c: u32) -> i32;
    pub fn GdipSetSmoothingMode(g: H, m: i32) -> i32; pub fn GdipSetTextRenderingHint(g: H, m: i32) -> i32; pub fn GdipScaleWorldTransform(g: H, x: f32, y: f32, o: i32) -> i32;
    pub fn GdipCreateSolidFill(c: u32, b: *mut H) -> i32; pub fn GdipDeleteBrush(b: H) -> i32; pub fn GdipCreatePen1(c: u32, w: f32, u: i32, p: *mut H) -> i32; pub fn GdipDeletePen(p: H) -> i32;
    pub fn GdipCreatePath(m: i32, p: *mut H) -> i32; pub fn GdipAddPathArc(p: H, x: f32, y: f32, w: f32, h: f32, a: f32, s: f32) -> i32; pub fn GdipClosePathFigure(p: H) -> i32; pub fn GdipFillPath(g: H, b: H, p: H) -> i32; pub fn GdipDrawPath(g: H, n: H, p: H) -> i32; pub fn GdipDeletePath(p: H) -> i32;
    pub fn GdipCreateFontFamilyFromName(n: *const u16, c: H, f: *mut H) -> i32; pub fn GdipDeleteFontFamily(f: H) -> i32; pub fn GdipCreateFont(f: H, s: f32, e: i32, u: i32, o: *mut H) -> i32; pub fn GdipDeleteFont(f: H) -> i32;
    pub fn GdipMeasureString(g: H, s: *const u16, n: i32, f: H, r: *const RectF, m: H, o: *mut RectF, c: *mut i32, l: *mut i32) -> i32; pub fn GdipDrawString(g: H, s: *const u16, n: i32, f: H, r: *const RectF, m: H, b: H) -> i32;
}
