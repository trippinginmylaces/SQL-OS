// Le a lista de ajustes, anota como estava, aplica e desfaz. O arquivo de volta e igual ao da versao C#.
use crate::win::*;
use std::{fs, os::windows::fs::MetadataExt, path::PathBuf, ptr::null_mut, time::{Duration, Instant, SystemTime}};

const LISTA: &str = include_str!("../../ajustes.txt");
const ALTO: Guid = Guid { a: 0x8c5e7fda, b: 0xe8bf, c: 0x4a96, d: [0x9a, 0x85, 0xa6, 0xe2, 0x3a, 0x8c, 0x63, 0x5c] };
const HKCU: H = 0x8000_0001u32 as i32 as isize as H;
// chave que comeca com HKLM\ vale para o PC todo (o app usa nos ajustes extras; os niveis so mexem no usuario)
fn raiz(c: &str) -> (H, &str) { match c.strip_prefix(r"HKLM\") { Some(x) => (0x8000_0002u32 as i32 as isize as H, x), None => (HKCU, c) } }

pub enum Item { Reg { chave: &'static str, nome: &'static str, forma: &'static str, valor: &'static str }, Visual(&'static str, i32), Energia }

fn linhas() -> impl Iterator<Item = &'static str> { LISTA.lines().filter(|l| !l.is_empty() && !l.starts_with('#')) }
fn nivel_de(l: &str) -> i32 { l.as_bytes()[1] as i32 - 48 }
pub fn grupos(n: i32) -> Vec<&'static str> { linhas().filter(|l| l.starts_with('@') && nivel_de(l) == n).filter_map(|l| l.split('|').nth(1)).collect() }
fn itens(ate: i32) -> Vec<Item> {
    let (mut n, mut v) = (1, vec![]);
    for l in linhas() {
        if l.starts_with('@') { n = nivel_de(l); continue; }
        if n > ate { continue; }
        let p: Vec<&'static str> = l.split('|').collect();
        match p[0] {
            "r" => v.push(Item::Reg { chave: p[1], nome: p[2], forma: p[3], valor: p[4] }),
            "v" => v.push(Item::Visual(p[1], p[2].parse().unwrap_or(0))),
            "e" => v.push(Item::Energia),
            _ => {}
        }
    }
    v
}

pub fn arquivo() -> Result<PathBuf, String> {
    let d = match std::env::var_os("SQLOS_DADOS").filter(|x| !x.is_empty()) { Some(x) => PathBuf::from(x), None => PathBuf::from(std::env::var_os("APPDATA").ok_or("sem pasta APPDATA")?).join("SQLOS") };
    fs::create_dir_all(&d).map_err(|e| e.to_string())?;
    Ok(d.join("turbo-antes.txt"))
}
pub fn atual() -> i32 { arquivo().ok().and_then(|a| fs::read_to_string(a).ok()).and_then(|t| t.lines().next()?.strip_prefix("nivel|")?.trim().parse().ok()).unwrap_or(0) }

pub fn gb() -> f64 { unsafe { let mut m: Mem = std::mem::zeroed(); m.tam = std::mem::size_of::<Mem>() as u32; GlobalMemoryStatusEx(&mut m); m.total as f64 / 1073741824.0 } }
pub fn nucleos() -> usize { std::thread::available_parallelism().map(|x| x.get()).unwrap_or(1) }
pub fn sugestao() -> i32 { let g = gb(); if g < 4.5 || nucleos() <= 2 { 3 } else if g < 8.5 { 2 } else { 1 } }
fn tem_bateria() -> bool { unsafe { let mut b: Bat = std::mem::zeroed(); GetSystemPowerStatus(&mut b) == 0 || b.flag & 128 == 0 } }

// ---------- efeitos visuais ----------
fn cod(n: &str) -> u32 { match n { "janelas" => 0x48, "area" => 0x1042, "sombra" => 0x1024, "menus" => 0x103E, _ => 0 } }
fn ver(n: &str) -> Result<i32, String> {
    let (mut a, mut v) = ([8i32, 0], 0i32);
    let ok = unsafe { if n == "janelas" { SystemParametersInfoW(cod(n), 8, a.as_mut_ptr() as H, 0) } else { SystemParametersInfoW(cod(n), 0, &mut v as *mut i32 as H, 0) } };
    if ok == 0 { return Err(format!("não li o efeito {n}")); }
    Ok((v != 0 || a[1] != 0) as i32)
}
fn por(n: &str, v: i32) -> Result<(), String> {
    let mut a = [8i32, v];
    let ok = unsafe { if n == "janelas" { SystemParametersInfoW(cod(n) + 1, 8, a.as_mut_ptr() as H, 1) } else { SystemParametersInfoW(cod(n) + 1, 0, v as isize as H, 1) } };
    if ok == 0 { Err(format!("não mudei o efeito {n}")) } else { Ok(()) }
}

// ---------- energia ----------
fn plano() -> Option<Guid> { unsafe { let mut p: *mut Guid = null_mut(); if PowerGetActiveScheme(null_mut(), &mut p) != 0 || p.is_null() { return None; } let g = *p; LocalFree(p as H); Some(g) } }
fn guid_texto(g: &Guid) -> String { format!("{:08x}-{:04x}-{:04x}-{:02x}{:02x}-{}", g.a, g.b, g.c, g.d[0], g.d[1], g.d[2..].iter().map(|x| format!("{x:02x}")).collect::<String>()) }
fn guid_de(t: &str) -> Option<Guid> {
    let s: String = t.trim().chars().filter(|c| *c != '-').collect(); if s.len() != 32 || !s.is_ascii() { return None; }
    let n = u128::from_str_radix(&s, 16).ok()?; Some(Guid { a: (n >> 96) as u32, b: (n >> 80) as u16, c: (n >> 64) as u16, d: (n as u64).to_be_bytes() })
}

// ---------- registro: None quando o valor tem um tipo inesperado (ai o ajuste e pulado) ----------
pub fn antes(chave: &str, nome: &str) -> Option<String> {
    let c = format!("r|{chave}|{nome}|");
    unsafe {
        let (rz, cam) = raiz(chave); let mut k: H = null_mut(); if RegOpenKeyExW(rz, w(cam).as_ptr(), 0, 1, &mut k) != 0 { return Some(c + "-|"); }
        let (mut t, mut buf, nm) = (0u32, vec![0u16; 2048], w(nome)); let mut n = 4096u32;
        let r = RegQueryValueExW(k, nm.as_ptr(), null_mut(), &mut t, buf.as_mut_ptr() as *mut u8, &mut n); RegCloseKey(k);
        if r == 2 { return Some(c + "-|"); } if r != 0 { return None; }
        if t == 4 && n == 4 { return Some(format!("{c}d|{}", buf[0] as u32 | (buf[1] as u32) << 16)); }
        if t != 1 { return None; }
        buf.truncate(n as usize / 2); while buf.last() == Some(&0) { buf.pop(); }
        let s = String::from_utf16(&buf).ok()?; if s.contains(['\r', '\n']) { None } else { Some(format!("{c}s|{s}")) }
    }
}
pub fn gravar(chave: &str, nome: &str, forma: &str, valor: &str) -> Result<(), String> {
    let (rz, cam) = raiz(chave); let (ch, nm) = (w(cam), w(nome)); let mut k: H = null_mut();
    unsafe {
        if forma == "-" {
            let r = RegOpenKeyExW(rz, ch.as_ptr(), 0, 2, &mut k); if r == 2 { return Ok(()); } if r != 0 { return Err(format!("registro: erro {r}")); }
            let r = RegDeleteValueW(k, nm.as_ptr()); RegCloseKey(k); return if r == 0 || r == 2 { Ok(()) } else { Err(format!("registro: erro {r}")) };
        }
        let r = RegCreateKeyExW(rz, ch.as_ptr(), 0, null_mut(), 0, 2, null_mut(), &mut k, null_mut()); if r != 0 { return Err(format!("registro: erro {r}")); }
        let r = if forma == "d" { match valor.parse::<u32>() { Ok(v) => RegSetValueExW(k, nm.as_ptr(), 0, 4, &v as *const u32 as *const u8, 4), Err(_) => 13 } } else { let s = w(valor); RegSetValueExW(k, nm.as_ptr(), 0, 1, s.as_ptr() as *const u8, s.len() as u32 * 2) };
        RegCloseKey(k); if r == 0 { Ok(()) } else { Err(format!("registro: erro {r}")) }
    }
}
// Avisa as janelas abertas em paralelo e espera no maximo 1,5 s: programa travado nao segura o app
pub fn avisar() {
    let (tx, rx) = std::sync::mpsc::channel(); let fim = Instant::now() + Duration::from_millis(1500);
    for s in ["ImmersiveColorSet", "TraySettings", "Policy"] { let tx = tx.clone(); std::thread::spawn(move || { let (t, mut r) = (w(s), 0usize); unsafe { SendMessageTimeoutW(0xffff as H, 0x1A, 0, t.as_ptr() as isize, 2, 100, &mut r); } let _ = tx.send(()); }); }
    for _ in 0..3 { if rx.recv_timeout(fim.saturating_duration_since(Instant::now())).is_err() { break; } }
}

// Primeiro anota como estava, depois muda. Trocar de nivel desfaz o anterior antes.
pub fn aplicar(nivel: i32) -> Result<(), String> {
    let arq = arquivo()?; if arq.exists() { desfazer()?; }
    let (mut velho, mut fazer) = (vec![format!("nivel|{nivel}")], vec![]);
    for i in itens(nivel) {
        let a = match &i { Item::Reg { chave, nome, .. } => antes(chave, nome), Item::Visual(n, _) => Some(format!("v|{n}|{}", ver(n)?)), Item::Energia => if tem_bateria() { None } else { plano().map(|g| format!("e|{}", guid_texto(&g))) } };
        if let Some(a) = a { velho.push(a); fazer.push(i); }
    }
    let tmp = arq.with_extension("txt.novo"); fs::write(&tmp, velho.join("\r\n") + "\r\n").and_then(|_| fs::rename(&tmp, &arq)).map_err(|e| e.to_string())?;
    for i in fazer { match i { Item::Reg { chave, nome, forma, valor } => gravar(chave, nome, forma, valor)?, Item::Visual(n, v) => por(n, v)?, Item::Energia => unsafe { PowerSetActiveScheme(null_mut(), &ALTO); } } } // alguns PCs nao tem esse plano: fica como estava
    avisar(); Ok(())
}

pub fn desfazer() -> Result<bool, String> {
    let arq = arquivo()?; if !arq.exists() { return Ok(false); }
    let t = fs::read_to_string(&arq).map_err(|e| e.to_string())?; let mut erro = None;
    // de tras para frente: o interruptor geral dos efeitos volta antes dos outros
    for l in t.lines().rev() {
        let p: Vec<&str> = l.splitn(5, '|').collect();
        let r = match p.as_slice() { ["r", c, n, f, v] => gravar(c, n, f, v), ["v", n, v] => por(n, v.parse().unwrap_or(1)), ["e", g] => { if let Some(g) = guid_de(g) { unsafe { PowerSetActiveScheme(null_mut(), &g); } } Ok(()) } _ => Ok(()) };
        if let Err(e) = r { erro = Some(e); }
    }
    avisar(); if let Some(e) = erro { return Err(e); }
    fs::remove_file(arq).map_err(|e| e.to_string())?; Ok(true)
}

// Apaga da pasta temporaria do usuario so arquivos parados ha mais de 7 dias. Nao entra em atalhos de pasta.
pub fn limpar() -> u64 {
    let (mut total, mut fila) = (0, vec![std::env::temp_dir()]); let Some(lim) = SystemTime::now().checked_sub(Duration::from_secs(7 * 86400)) else { return 0 };
    while let Some(d) = fila.pop() {
        for e in fs::read_dir(d).into_iter().flatten().flatten() {
            let Ok(m) = fs::symlink_metadata(e.path()) else { continue }; if m.file_attributes() & 0x400 != 0 { continue; }
            if m.is_dir() { fila.push(e.path()); continue; }
            if matches!((m.modified(), m.created()), (Ok(a), Ok(b)) if a < lim && b < lim) && fs::remove_file(e.path()).is_ok() { total += m.len(); }
        }
    }
    total
}
