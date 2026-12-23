// Miniaturas e icones pelo proprio Windows, devolvidos como pontos RGBA em base64.
use crate::comum::*;
use std::path::{Path, PathBuf};
use windows::{core::*, Win32::{Foundation::SIZE, Graphics::Gdi::*, System::Com::*, UI::Shell::*}};

pub fn b64(d: &[u8]) -> String {
    const T: &[u8; 64] = b"ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/"; let mut o = String::with_capacity(d.len() * 4 / 3 + 4);
    for c in d.chunks(3) { let n = (c[0] as u32) << 16 | (*c.get(1).unwrap_or(&0) as u32) << 8 | *c.get(2).unwrap_or(&0) as u32; for i in 0..4 { o.push(if i <= c.len() { T[(n >> (18 - 6 * i) & 63) as usize] as char } else { '=' }); } } o
}
pub fn imagem(f: &str, w_: i32, h_: i32) -> Option<(i32, i32, String)> {
    unsafe {
        if !f.starts_with("shell:AppsFolder\\") && !Path::new(f).exists() { return None; }
        let i: IShellItemImageFactory = SHCreateItemFromParsingName(p(&w(f)), None).ok()?; let b = i.GetImage(SIZE { cx: w_.clamp(16, 640), cy: h_.clamp(16, 640) }, if w_ <= 96 { SIIGBF_ICONONLY } else { SIIGBF_BIGGERSIZEOK }).ok()?;
        let mut m = BITMAP::default(); GetObjectW(b, std::mem::size_of::<BITMAP>() as i32, Some(&mut m as *mut _ as *mut _)); let (w, h) = (m.bmWidth, m.bmHeight.abs()); let mut r = None;
        if w > 0 && h > 0 && w <= 4096 && h <= 4096 {
            let mut inf = BITMAPINFO { bmiHeader: BITMAPINFOHEADER { biSize: std::mem::size_of::<BITMAPINFOHEADER>() as u32, biWidth: w, biHeight: -h, biPlanes: 1, biBitCount: 32, ..Default::default() }, ..Default::default() };
            let mut d = vec![0u8; (w * h * 4) as usize]; let dc = GetDC(None); let n = GetDIBits(dc, b, 0, h as u32, Some(d.as_mut_ptr() as *mut _), &mut inf, DIB_RGB_COLORS); ReleaseDC(None, dc);
            if n > 0 { let opaco = d.chunks_exact(4).all(|x| x[3] == 0); for x in d.chunks_exact_mut(4) { x.swap(0, 2); if opaco { x[3] = 255; } else if x[3] > 0 && x[3] < 255 { let a = x[3] as u32; for c in &mut x[..3] { *c = (*c as u32 * 255 / a).min(255) as u8; } } } r = Some((w, h, b64(&d))); }
        }
        let _ = DeleteObject(b); r
    }
}
pub fn alvo_do_atalho(f: &Path) -> Option<PathBuf> { unsafe { let l: IShellLinkW = CoCreateInstance(&ShellLink, None, CLSCTX_ALL).ok()?; l.cast::<IPersistFile>().ok()?.Load(p(&w(&f.to_string_lossy())), STGM_READ).ok()?; let mut b = [0u16; 1024]; l.GetPath(&mut b, std::ptr::null_mut(), 0).ok()?; let n = b.iter().position(|x| *x == 0)?; if n == 0 { None } else { Some(PathBuf::from(String::from_utf16_lossy(&b[..n]))) } } }
