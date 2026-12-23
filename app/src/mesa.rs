// Area de trabalho: o lugar atras dos icones, o que esta por cima e a versao parada do fundo.
use crate::comum::*;
use std::path::{Path, PathBuf};
use windows::{core::*, Win32::{Foundation::*, Graphics::{Dwm::*, Gdi::*}, System::{Power::*, StationsAndDesktops::*}, UI::WindowsAndMessaging::*}};

unsafe extern "system" fn acha(h: HWND, l: LPARAM) -> BOOL {
    if FindWindowExW(h, None, w!("SHELLDLL_DefView"), None).is_ok() { if let Ok(x) = FindWindowExW(None, h, w!("WorkerW"), None) { *(l.0 as *mut HWND) = x; } } true.into()
}
/// Pede ao explorer a janela que fica entre o papel de parede e os icones.
pub unsafe fn atras_dos_icones() -> Option<HWND> {
    let g = FindWindowW(w!("Progman"), None).ok()?; let mut r = 0usize; SendMessageTimeoutW(g, 0x052C, WPARAM(0xD), LPARAM(1), SMTO_NORMAL, 1000, Some(&mut r));
    let mut h = HWND::default(); let _ = EnumWindows(Some(acha), LPARAM(&mut h as *mut _ as isize)); if !h.is_invalid() { return Some(h); }
    // Windows 11 novo: o WorkerW mora dentro do Progman
    Some(FindWindowExW(g, None, w!("WorkerW"), None).unwrap_or(g))
}
pub unsafe fn por_atras(h: HWND, pai: HWND) { if let Ok(v) = FindWindowExW(pai, None, w!("SHELLDLL_DefView"), None) { let _ = SetWindowPos(h, v, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE); } }

pub fn monitor() -> (i32, i32, i32, i32) {
    unsafe { let mut i = MONITORINFO { cbSize: std::mem::size_of::<MONITORINFO>() as u32, ..Default::default() }; let _ = GetMonitorInfoW(MonitorFromPoint(POINT { x: 0, y: 0 }, MONITOR_DEFAULTTOPRIMARY), &mut i); let r = i.rcMonitor; (r.left, r.top, (r.right - r.left).max(1), (r.bottom - r.top).max(1)) }
}

// ---------- pausa ----------
fn classe(h: HWND) -> String { unsafe { let mut b = [0u16; 64]; let n = GetClassNameW(h, &mut b); String::from_utf16_lossy(&b[..n as usize]) } }
fn da_mesa(c: &str) -> bool { matches!(c, "Progman" | "WorkerW" | "Shell_TrayWnd" | "Shell_SecondaryTrayWnd" | "Windows.UI.Core.CoreWindow" | "") }
struct Busca { area: RECT, achou: bool }
unsafe extern "system" fn cobre(h: HWND, l: LPARAM) -> BOOL {
    let b = &mut *(l.0 as *mut Busca); if !IsWindowVisible(h).as_bool() || IsIconic(h).as_bool() { return true.into(); }
    let mut r = RECT::default(); if GetWindowRect(h, &mut r).is_err() { return true.into(); } let a = &b.area;
    let (lw, lh) = ((r.right.min(a.right) - r.left.max(a.left)).max(0) as i64, (r.bottom.min(a.bottom) - r.top.max(a.top)).max(0) as i64);
    if lw * lh * 100 < (a.right - a.left) as i64 * (a.bottom - a.top) as i64 * 95 { return true.into(); }
    let ex = GetWindowLongW(h, GWL_EXSTYLE) as u32; if ex & (WS_EX_TRANSPARENT.0 | WS_EX_NOACTIVATE.0) != 0 || da_mesa(&classe(h)) { return true.into(); }
    let mut c = 0u32; if DwmGetWindowAttribute(h, DWMWA_CLOAKED, &mut c as *mut _ as *mut _, 4).is_ok() && c != 0 { return true.into(); }
    b.achou = true; false.into()
}
/// "cobrir": uma janela tapa a tela. "foco": qualquer programa na frente. "nunca": so com a tela bloqueada.
pub fn pausar(modo: &str, bateria: bool) -> bool {
    unsafe {
        match OpenInputDesktop(DESKTOP_CONTROL_FLAGS(0), false, DESKTOP_READOBJECTS) { Ok(d) => { let _ = CloseDesktop(d); } Err(_) => return true }
        if bateria { let mut s = SYSTEM_POWER_STATUS::default(); if GetSystemPowerStatus(&mut s).is_ok() && s.ACLineStatus == 0 { return true; } }
        if modo == "nunca" { return false; } if modo == "sempre" && teste() { return true; }
        if modo == "foco" { let f = GetForegroundWindow(); if !f.is_invalid() && !IsIconic(f).as_bool() && !da_mesa(&classe(f)) && GetWindowLongW(f, GWL_EXSTYLE) as u32 & WS_EX_NOACTIVATE.0 == 0 { return true; } }
        let mut area = RECT::default(); let _ = SystemParametersInfoW(SPI_GETWORKAREA, 0, Some(&mut area as *mut _ as *mut _), SYSTEM_PARAMETERS_INFO_UPDATE_FLAGS(0));
        let mut b = Busca { area, achou: false }; let _ = EnumWindows(Some(cobre), LPARAM(&mut b as *mut _ as isize)); b.achou
    }
}

// ---------- versao parada: aparece antes do fundo abrir, na tela de bloqueio de energia e no vidro da dock ----------
pub fn papel(f: &Path) { unsafe { if f.exists() && !teste() { let mut v = w(&f.to_string_lossy()); let _ = SystemParametersInfoW(SPI_SETDESKWALLPAPER, 0, Some(v.as_mut_ptr() as *mut _), SPIF_UPDATEINIFILE | SPIF_SENDCHANGE); } } }
fn nota(p: &Path) -> PathBuf { p.join("fundo-parado.txt") }
fn atual() -> String { unsafe { let mut b = [0u16; 520]; let _ = SystemParametersInfoW(SPI_GETDESKWALLPAPER, b.len() as u32, Some(b.as_mut_ptr() as *mut _), SYSTEM_PARAMETERS_INFO_UPDATE_FLAGS(0)); String::from_utf16_lossy(&b[..b.iter().position(|x| *x == 0).unwrap_or(0)]) } }
/// Falta a foto deste fundo? Se ja existe, so garante que ela e o papel de parede do Windows.
pub fn precisa_foto(pasta: &Path, alvo: &str) -> bool {
    let t = texto(&nota(pasta)); let mut l = t.lines(); if l.next() != Some(alvo) { return true; }
    match l.next().map(Path::new) { Some(f) if f.exists() => { if !atual().eq_ignore_ascii_case(&f.to_string_lossy()) { papel(f); } false } _ => true }
}
/// O nome muda a cada foto, senao a dock acha que e a mesma imagem.
pub fn nome_foto(pasta: &Path) -> PathBuf { let n = std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).map(|x| x.as_secs()).unwrap_or(0); pasta.join(format!("fundo-parado-{n}.bmp")) }
pub fn guardar_foto(pasta: &Path, alvo: &str, f: &Path) {
    papel(f); let velho = texto(&nota(pasta)).lines().nth(1).map(PathBuf::from); let _ = gravar(&nota(pasta), &format!("{alvo}\r\n{}\r\n", f.display()));
    if let Some(v) = velho { if v != f && v.parent() == Some(pasta) && v.file_name().map(|n| n.to_string_lossy().starts_with("fundo-parado-")).unwrap_or(false) { let _ = std::fs::remove_file(v); } }
}
