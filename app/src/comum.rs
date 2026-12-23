// O que o fundo e o app de ajustes dividem: pasta de dados, arquivos chave=valor, avisos entre programas e WebView2.
#![allow(dead_code)]
use std::{collections::BTreeMap, fs, path::{Path, PathBuf}, sync::mpsc};
use webview2_com::{Microsoft::Web::WebView2::Win32::*, *};
use windows::{core::*, Win32::{Foundation::*, System::Threading::*, UI::WindowsAndMessaging::*}};

pub const EV_MUDA: &str = "SQLOS_fundo_muda";
pub const EV_SAIR: &str = "SQLOS_fundo_sair";
pub const MX_FUNDO: &str = "SQLOS_fundo_unico";

/// --janela: roda numa janela fora da tela, com outros nomes, sem tocar na area de trabalho. Serve para testar.
pub fn teste() -> bool { std::env::args().any(|x| x == "--janela") }
pub fn nome(n: &str) -> String { if teste() { format!("{n}_teste") } else { n.into() } }

pub fn w(s: &str) -> Vec<u16> { s.encode_utf16().chain([0]).collect() }
pub fn p(v: &[u16]) -> PCWSTR { PCWSTR(v.as_ptr()) }

/// Pasta das preferencias: --pasta X, depois SQLOS_DADOS, depois %APPDATA%\SQLOS.
pub fn dados() -> PathBuf {
    let a: Vec<String> = std::env::args().collect();
    let d = a.iter().position(|x| x == "--pasta").and_then(|i| a.get(i + 1)).map(PathBuf::from)
        .or_else(|| std::env::var_os("SQLOS_DADOS").filter(|x| !x.is_empty()).map(PathBuf::from))
        .unwrap_or_else(|| PathBuf::from(std::env::var_os("APPDATA").unwrap_or_default()).join("SQLOS"));
    let _ = fs::create_dir_all(&d); d
}
pub fn aqui() -> PathBuf { std::env::current_exe().ok().and_then(|x| x.parent().map(|x| x.to_path_buf())).unwrap_or_default() }
pub fn navegador(nome: &str) -> PathBuf { PathBuf::from(std::env::var_os("LOCALAPPDATA").unwrap_or_default()).join("SQLOS").join(nome) }

pub fn texto(f: &Path) -> String { fs::read_to_string(f).map(|s| s.trim_start_matches('\u{feff}').to_string()).unwrap_or_default() }

/// Arquivo chave=valor que guarda a ordem das linhas.
#[derive(Clone, Default, PartialEq)] pub struct Kv(pub Vec<(String, String)>);
impl Kv {
    pub fn ler(f: &Path) -> Kv { Kv(texto(f).lines().filter_map(|l| l.split_once('=')).map(|(a, b)| (a.trim().to_string(), b.trim().to_string())).collect()) }
    pub fn val<'a>(&'a self, k: &str, def: &'a str) -> &'a str { self.0.iter().rev().find(|x| x.0 == k).map(|x| x.1.as_str()).unwrap_or(def) }
    pub fn num(&self, k: &str, def: f32, min: f32, max: f32) -> f32 { self.val(k, "").parse::<f32>().ok().filter(|v| v.is_finite()).unwrap_or(def).clamp(min, max) }
    pub fn por(&mut self, k: &str, v: &str) { let v = v.replace(['\r', '\n'], " "); match self.0.iter_mut().find(|x| x.0 == k) { Some(x) => x.1 = v, None => self.0.push((k.into(), v)) } }
    pub fn gravar(&self, f: &Path) -> std::io::Result<()> { gravar(f, &self.0.iter().map(|(a, b)| format!("{a}={b}\r\n")).collect::<String>()) }
}
/// Grava num arquivo novo e troca de uma vez: quem estiver lendo nunca ve pela metade.
pub fn gravar(f: &Path, t: &str) -> std::io::Result<()> { let n = f.with_extension("novo"); fs::write(&n, t)?; for _ in 0..12 { if fs::rename(&n, f).is_ok() { return Ok(()); } std::thread::sleep(std::time::Duration::from_millis(25)); } fs::rename(&n, f) }

pub fn json(s: &str) -> String {
    let mut o = String::from("\"");
    for c in s.chars() { match c { '"' => o += "\\\"", '\\' => o += "\\\\", '\n' => o += "\\n", '\r' => {} c if (c as u32) < 32 || c == '\u{2028}' || c == '\u{2029}' => o += &format!("\\u{:04x}", c as u32), c => o.push(c) } }
    o.push('"'); o
}
pub fn json_kv(k: &Kv) -> String { let m: BTreeMap<_, _> = k.0.iter().map(|x| (&x.0, &x.1)).collect(); format!("{{{}}}", m.iter().map(|(a, b)| format!("{}:{}", json(a), json(b))).collect::<Vec<_>>().join(",")) }

pub fn rodando(mutex: &str) -> bool { unsafe { match OpenMutexW(SYNCHRONIZATION_SYNCHRONIZE, false, p(&w(mutex))) { Ok(h) => { let _ = CloseHandle(h); true } Err(_) => false } } }
pub fn avisar(evento: &str) -> bool { unsafe { match OpenEventW(EVENT_MODIFY_STATE, false, p(&w(evento))) { Ok(h) => { let r = SetEvent(h).is_ok(); let _ = CloseHandle(h); r } Err(_) => false } } }

pub fn hex(s: &str) -> Option<[f32; 3]> { let s = s.strip_prefix('#')?; if s.len() != 6 || !s.is_ascii() { return None; } let n = u32::from_str_radix(s, 16).ok()?; Some([(n >> 16 & 255) as f32 / 255.0, (n >> 8 & 255) as f32 / 255.0, (n & 255) as f32 / 255.0]) }

// ---------- WebView2 ----------
pub fn criar_web(h: HWND, pasta: &Path, extra: &str) -> std::result::Result<(ICoreWebView2Controller, ICoreWebView2), String> {
    let e = |x: webview2_com::Error| format!("{x:?}");
    unsafe {
        let op = CoreWebView2EnvironmentOptions::default(); op.set_additional_browser_arguments(extra.to_string()); op.set_language("pt-BR".into());
        let op: ICoreWebView2EnvironmentOptions = op.into(); let ud = w(&pasta.to_string_lossy());
        let (tx, rx) = mpsc::channel();
        CreateCoreWebView2EnvironmentCompletedHandler::wait_for_async_operation(
            Box::new(move |hd| CreateCoreWebView2EnvironmentWithOptions(PCWSTR::null(), PCWSTR(ud.as_ptr()), &op, &hd).map_err(webview2_com::Error::WindowsError)),
            Box::new(move |r, env| { r?; let _ = tx.send(env); Ok(()) })).map_err(e)?;
        let env = rx.recv().ok().flatten().ok_or("o WebView2 não abriu")?;
        let (tx, rx) = mpsc::channel();
        CreateCoreWebView2ControllerCompletedHandler::wait_for_async_operation(
            Box::new(move |hd| env.CreateCoreWebView2Controller(h, &hd).map_err(webview2_com::Error::WindowsError)),
            Box::new(move |r, c| { r?; let _ = tx.send(c); Ok(()) })).map_err(e)?;
        let c = rx.recv().ok().flatten().ok_or("o WebView2 não abriu")?; let v = c.CoreWebView2().map_err(|x| x.to_string())?;
        if let Ok(s) = v.Settings() { let _ = s.SetAreDefaultContextMenusEnabled(false); let _ = s.SetIsStatusBarEnabled(false); let _ = s.SetIsZoomControlEnabled(false); let _ = s.SetAreDevToolsEnabled(false); }
        Ok((c, v))
    }
}
pub fn rodar_js(v: &ICoreWebView2, js: &str) { unsafe { let _ = v.ExecuteScript(p(&w(js)), &ExecuteScriptCompletedHandler::create(Box::new(|_, _| Ok(())))); } }

/// Confere se uma pagina ainda desenha: pede um quadro e ve se a conta de quadros anda. Pega a pagina que travou sem cair.
#[derive(Default, Clone)] pub struct Pulso(std::rc::Rc<(std::cell::RefCell<String>, std::cell::Cell<bool>, std::cell::Cell<u32>)>);
impl Pulso {
    pub fn zerar(&self) { self.0.2.set(0); }
    /// Chame a cada poucos segundos com a pagina a vista. Verdadeiro depois de 3 vezes seguidas sem quadro novo.
    pub fn parou(&self, v: &ICoreWebView2) -> bool {
        if self.0.1.replace(false) || !alguem_usando() { self.zerar(); } else { self.0.2.set(self.0.2.get() + 1); }
        if self.0.2.get() >= 3 { return true; } let s = self.0.clone();
        unsafe { let _ = v.ExecuteScript(w!("(()=>{requestAnimationFrame(()=>{window.__sq=(window.__sq||0)+1});return window.__sq||0})()"), &ExecuteScriptCompletedHandler::create(Box::new(move |_, r| { let igual = *s.0.borrow() == r; if !igual { s.1.set(true); *s.0.borrow_mut() = r; } Ok(()) }))); } false
    }
}
/// Teclado ou mouse mexeu no ultimo minuto (com o monitor apagado as paginas param de desenhar, e isso nao e defeito).
pub fn alguem_usando() -> bool { unsafe { let mut l = windows::Win32::UI::Input::KeyboardAndMouse::LASTINPUTINFO { cbSize: 8, dwTime: 0 }; teste() || windows::Win32::UI::Input::KeyboardAndMouse::GetLastInputInfo(&mut l).as_bool() && windows::Win32::System::SystemInformation::GetTickCount().wrapping_sub(l.dwTime) < 60_000 } }

pub fn caixa(t: &str) { unsafe { MessageBoxW(None, p(&w(t)), w!("SQL OS"), MB_ICONINFORMATION); } }
