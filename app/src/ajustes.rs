// SQL OS Ajustes: a janela de configuracao. A tela e HTML (ui/index.html, embutida no exe) e so existe enquanto o app esta aberto.
// Ele grava opcoes.txt e fundo.txt; a dock percebe e aplica na hora.
#![windows_subsystem = "windows"]
mod comum;
mod cuida;
mod extras;
mod mini;
#[allow(dead_code)] mod ritmo;
mod tocando;
#[path = "../../turbo/rust/src/motor.rs"] mod motor;
#[path = "../../turbo/rust/src/win.rs"] #[allow(dead_code)] mod win;
mod uso;
use comum::*;
use std::{cell::{Cell, RefCell}, collections::VecDeque, path::{Path, PathBuf}, sync::Mutex};
use webview2_com::{Microsoft::Web::WebView2::Win32::*, *};
use windows::{core::*, Win32::{Foundation::*, Graphics::{Dwm::*, Gdi::*}, System::{Com::*, LibraryLoader::GetModuleHandleW, Threading::*, WinRT::EventRegistrationToken}, UI::{HiDpi::*, Input::KeyboardAndMouse::ReleaseCapture, Shell::{Common::COMDLG_FILTERSPEC, *}, WindowsAndMessaging::*}}};

const HTML: &str = include_str!("../ui/index.html");
const CENAS: [(&str, &[u8]); 6] = [("seda", include_bytes!("../ui/cenas/seda.jpg")), ("aurora", include_bytes!("../ui/cenas/aurora.jpg")), ("ondas", include_bytes!("../ui/cenas/ondas.jpg")), ("chuva", include_bytes!("../ui/cenas/chuva.jpg")), ("estrelas", include_bytes!("../ui/cenas/estrelas.jpg")), ("chamas", include_bytes!("../ui/cenas/fogo.jpg"))];
const PEDIDO: u32 = WM_APP + 1; const RESPOSTA: u32 = WM_APP + 2; const REABRIR: u32 = WM_APP + 3;

struct App { c: ICoreWebView2Controller, v: ICoreWebView2, pasta: PathBuf, uso: uso::Uso }
thread_local! { static PULSO: Pulso = Pulso::default(); static DENOVO: Cell<bool> = const { Cell::new(false) }; static APP: RefCell<Option<App>> = const { RefCell::new(None) }; static FILA: RefCell<VecDeque<String>> = const { RefCell::new(VecDeque::new()) }; }
static PRONTAS: Mutex<Vec<String>> = Mutex::new(Vec::new()); static PROCS: Mutex<Option<cuida::Lista>> = Mutex::new(None);

fn main() {
    // tarefas sem janela: parte de administrador e limpeza de memoria pedida pela dock
    let inicio = std::time::Instant::now(); let ar: Vec<String> = std::env::args().collect(); if ar.get(1).map(|x| x == "--memoria").unwrap_or(false) { cuida::enxugar(); return; }
    if ar.get(1).map(|x| x == "--admin").unwrap_or(false) { let r = cuida::rodar_admin(&dados(), ar.get(2).map(|x| x.as_str()).unwrap_or("")); std::process::exit(r.is_err() as i32); }
    unsafe {
        let _ = SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2); let _ = CoInitializeEx(None, COINIT_APARTMENTTHREADED);
        let nome = w(&nome("SQLOSAjustes")); let titulo = w("Ajustes do SQL OS");
        let mx = CreateMutexW(None, true, p(&w(&comum::nome("SQLOS_ajustes_unico")))); if mx.is_err() || GetLastError() == ERROR_ALREADY_EXISTS { if let Ok(h) = FindWindowW(p(&nome), None) { if IsIconic(h).as_bool() { let _ = ShowWindow(h, SW_RESTORE); } let _ = SetForegroundWindow(h); } return; }
        let inst = GetModuleHandleW(None).unwrap_or_default(); let ico = LoadIconW(inst, PCWSTR(1 as _)).unwrap_or_default();
        RegisterClassExW(&WNDCLASSEXW { cbSize: std::mem::size_of::<WNDCLASSEXW>() as u32, lpfnWndProc: Some(proc_), hInstance: inst.into(), hIcon: ico, hIconSm: ico, hCursor: LoadCursorW(None, IDC_ARROW).unwrap_or_default(), hbrBackground: CreateSolidBrush(COLORREF(if escuro() { 0x000000 } else { 0xF7F2F2 })), lpszClassName: p(&nome), ..Default::default() });
        let Ok(h) = CreateWindowExW(WS_EX_APPWINDOW, p(&nome), p(&titulo), WS_THICKFRAME | WS_SYSMENU | WS_MINIMIZEBOX | WS_MAXIMIZEBOX | WS_CLIPCHILDREN, 0, 0, 800, 600, None, None, inst, None) else { return };
        let mut a = RECT::default(); let _ = SystemParametersInfoW(SPI_GETWORKAREA, 0, Some(&mut a as *mut _ as *mut _), SYSTEM_PARAMETERS_INFO_UPDATE_FLAGS(0)); let e = GetDpiForWindow(h) as f32 / 96.0;
        let (lw, lh) = (((1080.0 * e) as i32).min(a.right - a.left - 20), ((760.0 * e) as i32).min(a.bottom - a.top - 20));
        let _ = SetWindowPos(h, None, if teste() { -3000 } else { a.left + (a.right - a.left - lw) / 2 }, a.top + (a.bottom - a.top - lh) / 2, lw, lh, SWP_FRAMECHANGED | SWP_NOZORDER);
        let _ = DwmExtendFrameIntoClientArea(h, &windows::Win32::UI::Controls::MARGINS { cxLeftWidth: 0, cxRightWidth: 0, cyTopHeight: 1, cyBottomHeight: 0 });
        let _ = DwmSetWindowAttribute(h, DWMWA_WINDOW_CORNER_PREFERENCE, &2i32 as *const _ as *const _, 4); let _ = ShowWindow(h, if teste() { SW_SHOWNOACTIVATE } else { SW_SHOW }); if !teste() { let _ = SetForegroundWindow(h); }
        let (c, v) = match criar_web(h, &navegador("web-ajustes"), "--disable-features=CalculateNativeWinOcclusion --disable-background-networking") { Ok(x) => x, Err(_) => { caixa("O app de ajustes precisa do WebView2, que já vem no Windows 11 e na maioria dos Windows 10.\n\nBaixe em: developer.microsoft.com/microsoft-edge/webview2\n\nEnquanto isso, as mesmas opções estão no botão direito da dock."); return; } };
        if let Ok(x) = c.cast::<ICoreWebView2Controller2>() { let _ = x.SetDefaultBackgroundColor(if escuro() { COREWEBVIEW2_COLOR { A: 255, R: 0, G: 0, B: 0 } } else { COREWEBVIEW2_COLOR { A: 255, R: 242, G: 242, B: 247 } }); }
        let mut tk = EventRegistrationToken::default(); let _ = v.add_WebMessageReceived(&WebMessageReceivedEventHandler::create(Box::new(move |_, a| {
            if let Some(a) = a { let mut s = PWSTR::null(); if a.TryGetWebMessageAsString(&mut s).is_ok() { let t = take_pwstr(s); FILA.with(|f| f.borrow_mut().push_back(t)); let _ = PostMessageW(h, PEDIDO, WPARAM(0), LPARAM(0)); } } Ok(()) })), &mut tk);
        // a tela nunca sai do HTML embutido
        let _ = v.add_NewWindowRequested(&NewWindowRequestedEventHandler::create(Box::new(|_, a| { if let Some(a) = a { let _ = a.SetHandled(true); } Ok(()) })), &mut tk);
        // se quem desenha a tela cair, a janela abre de novo sozinha em vez de ficar preta
        let _ = v.add_ProcessFailed(&ProcessFailedEventHandler::create(Box::new(move |_, a| { let mut q = COREWEBVIEW2_PROCESS_FAILED_KIND::default(); if let Some(a) = a { let _ = a.ProcessFailedKind(&mut q); }
            if [COREWEBVIEW2_PROCESS_FAILED_KIND_BROWSER_PROCESS_EXITED, COREWEBVIEW2_PROCESS_FAILED_KIND_RENDER_PROCESS_EXITED, COREWEBVIEW2_PROCESS_FAILED_KIND_RENDER_PROCESS_UNRESPONSIVE].contains(&q) { let _ = PostMessageW(h, REABRIR, WPARAM(0), LPARAM(0)); } Ok(()) })), &mut tk);
        let pasta = dados(); APP.with(|x| *x.borrow_mut() = Some(App { c, v: v.clone(), pasta, uso: uso::Uso::default() })); caber(h);
        let _ = v.NavigateToString(p(&w(&HTML.replace("/*RELOGIO*/", include_str!("../ui/relogio.js"))))); SetTimer(h, 1, 4000, None);
        let mut m = MSG::default(); while GetMessageW(&mut m, None, 0, 0).0 > 0 { let _ = TranslateMessage(&m); DispatchMessageW(&m); }
        if let Some(a) = APP.with(|x| x.borrow_mut().take()) { let _ = a.c.Close(); }
        // no maximo uma vez por minuto, para nunca ficar abrindo sem parar
        if DENOVO.with(|x| x.get()) { if let Ok(m) = mx { let _ = CloseHandle(m); } if inicio.elapsed().as_secs() > 60 || !ar.iter().any(|x| x == "--denovo") { if let Ok(e) = std::env::current_exe() { let mut l: Vec<String> = ar[1..].iter().filter(|x| *x != "--denovo").cloned().collect(); l.push("--denovo".into()); let _ = std::process::Command::new(e).args(l).spawn(); } } }
    }
}
fn escuro() -> bool { motor_reg(r"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme") == Some(0) }
fn motor_reg(c: &str, n: &str) -> Option<u32> { unsafe { let mut k = std::ptr::null_mut(); if win::RegOpenKeyExW(0x8000_0001u32 as i32 as isize as win::H, w(c).as_ptr(), 0, 1, &mut k) != 0 { return None; } let (mut t, mut v, mut z) = (0u32, 0u32, 4u32); let r = win::RegQueryValueExW(k, w(n).as_ptr(), std::ptr::null_mut(), &mut t, &mut v as *mut _ as *mut u8, &mut z); win::RegCloseKey(k); if r == 0 && t == 4 { Some(v) } else { None } } }

fn com<R>(f: impl FnOnce(&mut App) -> R) -> Option<R> { APP.with(|x| x.try_borrow_mut().ok().and_then(|mut a| a.as_mut().map(f))) }
// chamadas ao navegador podem fazer chegar outra mensagem no meio; por isso o App nunca fica emprestado durante elas
fn tela() -> Option<(ICoreWebView2Controller, ICoreWebView2)> { com(|a| (a.c.clone(), a.v.clone())) }
unsafe fn caber(h: HWND) { if IsIconic(h).as_bool() { return; } if let Some((c, _)) = tela() { let mut r = RECT::default(); let _ = GetClientRect(h, &mut r); let _ = c.SetBounds(r); let _ = c.SetIsVisible(true); } }
fn dizer(j: &str) { if let Some((_, v)) = tela() { unsafe { let _ = v.PostWebMessageAsJson(p(&w(j))); } } }

unsafe extern "system" fn proc_(h: HWND, m: u32, a: WPARAM, b: LPARAM) -> LRESULT {
    match m {
        // sem a barra de titulo do Windows; maximizado nao passa da area livre
        WM_NCCALCSIZE if a.0 == 1 => { if IsZoomed(h).as_bool() { let r = &mut (*(b.0 as *mut NCCALCSIZE_PARAMS)).rgrc[0]; let mut i = MONITORINFO { cbSize: std::mem::size_of::<MONITORINFO>() as u32, ..Default::default() }; if GetMonitorInfoW(MonitorFromWindow(h, MONITOR_DEFAULTTONEAREST), &mut i).as_bool() { *r = i.rcWork; } } LRESULT(0) }
        WM_NCACTIVATE => LRESULT(1),
        WM_SIZE if a.0 == SIZE_MINIMIZED as usize => { if let Some((c, _)) = tela() { let _ = c.SetIsVisible(false); } LRESULT(0) }
        WM_SIZE => { caber(h); dizer(&format!("{{\"max\":{}}}", a.0 == SIZE_MAXIMIZED as usize)); LRESULT(0) }
        WM_GETMINMAXINFO => { let e = GetDpiForWindow(h) as f32 / 96.0; let i = &mut *(b.0 as *mut MINMAXINFO); i.ptMinTrackSize = POINT { x: (860.0 * e) as i32, y: (560.0 * e) as i32 }; LRESULT(0) }
        WM_DPICHANGED => { let r = &*(b.0 as *const RECT); let _ = SetWindowPos(h, None, r.left, r.top, r.right - r.left, r.bottom - r.top, SWP_NOZORDER | SWP_NOACTIVATE); LRESULT(0) }
        WM_MOVE => { if let Some((c, _)) = tela() { let _ = c.NotifyParentWindowPositionChanged(); } LRESULT(0) }
        WM_TIMER => { let q = PULSO.with(|x| x.clone()); if IsIconic(h).as_bool() { q.zerar(); } else if let Some((_, v)) = tela() { if q.parou(&v) { let _ = PostMessageW(h, REABRIR, WPARAM(0), LPARAM(0)); } } LRESULT(0) }
        REABRIR => { DENOVO.with(|x| x.set(true)); let _ = DestroyWindow(h); LRESULT(0) }
        WM_ACTIVATE => { if a.0 & 0xffff != 0 && !IsIconic(h).as_bool() { caber(h); if let Some((c, _)) = tela() { let _ = c.MoveFocus(COREWEBVIEW2_MOVE_FOCUS_REASON_PROGRAMMATIC); } dizer("{\"voltou\":1}"); } LRESULT(0) }
        PEDIDO => { while let Some(t) = FILA.with(|f| f.borrow_mut().pop_front()) { pedido(h, &t); } LRESULT(0) }
        RESPOSTA => { let v = PRONTAS.lock().map(|mut x| std::mem::take(&mut *x)).unwrap_or_default(); for j in v { dizer(&j); } LRESULT(0) }
        WM_DESTROY => { PostQuitMessage(0); LRESULT(0) }
        _ => DefWindowProcW(h, m, a, b),
    }
}
/// Trabalho demorado fora da tela; a resposta volta em JSON.
fn fora(h: HWND, f: impl FnOnce() -> String + Send + 'static) { let alvo = h.0 as usize; std::thread::spawn(move || { unsafe { let _ = CoInitializeEx(None, COINIT_APARTMENTTHREADED); } let j = f(); if let Ok(mut p) = PRONTAS.lock() { p.push(j); } unsafe { let _ = PostMessageW(HWND(alvo as *mut _), RESPOSTA, WPARAM(0), LPARAM(0)); } }); }

// ---------- pedidos da tela: palavras separadas por tab ----------
unsafe fn pedido(h: HWND, t: &str) {
    let a: Vec<&str> = t.split('\t').collect(); let pasta = com(|x| x.pasta.clone()).unwrap_or_default(); let arg = |i: usize| a.get(i).copied().unwrap_or("");
    match a[0] {
        "pronto" => { let j = CENAS.iter().map(|(n, b)| format!("{}:\"data:image/jpeg;base64,{}\"", json(n), mini::b64(b))).collect::<Vec<_>>().join(","); dizer(&format!("{{\"cenas\":{{{j}}}}}")); estado(&pasta); }
        "estado" => estado(&pasta),
        "op" => { let f = pasta.join("opcoes.txt"); let mut k = Kv::ler(&f); for c in a[1..].chunks_exact(2) { k.por(c[0], c[1]); } resposta(k.gravar(&f)); }
        "fundo" => { mudar_fundo(&pasta, &a[1..]); estado(&pasta); }
        "papel" => { let f = pasta.join("opcoes.txt"); let mut k = Kv::ler(&f); k.por("papel", arg(1)); resposta(k.gravar(&f)); }
        "escolher" => { let (nome, filtro) = match arg(1) { "video" => ("Vídeos", "*.mp4;*.m4v;*.mov;*.wmv;*.webm;*.mkv;*.avi"), "imagem" => ("Imagens", "*.jpg;*.jpeg;*.png;*.bmp"), _ => ("Página", "*.html;*.htm") };
            if let Some(f) = abrir_arquivo(h, nome, filtro) { let n = if arg(1) == "pagina" { f.parent().and_then(|x| x.file_name()) } else { f.file_stem() }.map(|x| x.to_string_lossy().to_string()).unwrap_or_default(); guardar(&pasta, arg(1), &n, &f.to_string_lossy()); usar(&pasta, arg(1), &f.to_string_lossy()); estado(&pasta); } }
        "link" => { let u = arg(1).trim(); if u.starts_with("https://") || u.starts_with("http://") { let yt = ritmo::youtube(u).is_some(); if yt { let f = pasta.join("fundo.txt"); let mut k = Kv::ler(&f); k.por("link_ajuste", "0"); let _ = k.gravar(&f); } let n = if yt { "YouTube" } else { u.split('/').nth(2).unwrap_or("Site") }; guardar(&pasta, "pagina", n, u); usar(&pasta, "pagina", u); estado(&pasta); } else { dizer("{\"aviso\":\"O link precisa começar com https://\"}"); } }
        // papel de cada musica: a tela manda a lista inteira
        "mp" => { let s: String = a[1..].iter().filter(|l| l.split('|').count() >= 5).map(|l| format!("{}\r\n", l.replace(['\r', '\n'], " "))).collect(); resposta(gravar(&pasta.join("musica-papel.txt"), &s)); }
        "tocando" => { let k = arg(1).to_string(); fora(h, move || tocando::agora(&k)); }
        "arquivo" => { let t = arg(1); let (nome, filtro) = if t == "video" { ("Vídeos", "*.mp4;*.m4v;*.mov;*.wmv;*.webm;*.mkv;*.avi") } else { ("Imagens", "*.jpg;*.jpeg;*.png;*.bmp") };
            if let Some(f) = abrir_arquivo(h, nome, filtro) { let c = f.to_string_lossy().to_string(); guardar(&pasta, t, &f.file_stem().map(|x| x.to_string_lossy().to_string()).unwrap_or_default(), &c); estado(&pasta); dizer(&format!("{{\"arquivo\":[{},{}]}}", json(t), json(&c))); } }
        "usar" => { usar(&pasta, arg(1), arg(2)); estado(&pasta); }
        "tirar" => { let f = pasta.join("fundos.txt"); let t: String = texto(&f).lines().filter(|l| l.splitn(3, '|').nth(2) != Some(arg(1))).map(|l| format!("{l}\r\n")).collect(); resposta(gravar(&f, &t)); estado(&pasta); }
        "mini" => { let (f, l, al) = (arg(1).to_string(), arg(2).parse().unwrap_or(64), arg(3).parse().unwrap_or(64)); fora(h, move || match mini::imagem(&expandir(&f), l, al) { Some((w, h, d)) => format!("{{\"mini\":{},\"w\":{w},\"h\":{h},\"d\":\"{d}\"}}", json(&f)), None => format!("{{\"mini\":{}}}", json(&f)) }); }
        // apps da dock: a tela manda a lista inteira na ordem nova
        "apps" => { let f = pasta.join("apps.txt"); let mut s: String = texto(&f).lines().filter(|l| l.starts_with('#')).map(|l| format!("{l}\r\n")).collect(); for l in &a[1..] { if l.contains('|') { s += &format!("{}\r\n", l.replace(['\r', '\n'], " ")); } } resposta(gravar(&f, &format!("\u{feff}{s}"))); }
        "fixar" => if let Some(f) = abrir_arquivo(h, "Programas", "*.exe;*.lnk") { dizer(&format!("{{\"fixar\":{}}}", json(&linha_app(&f)))); },
        "uso" => if let Some(j) = com(|x| x.uso.medir()) { dizer(&j); dizer(&format!("{{\"me\":{}}}", json(texto(&pasta.join("fundo-estado.txt")).trim()))); let k = Kv::ler(&pasta.join("opcoes.txt")); dizer(&format!("{{\"cor\":{{{}}}}}", ["paleta", "icone", "estilo", "cor_papel", "teclas_ruins", "papel", "mesa_admin", "mesa_faltam"].iter().map(|n| format!("{}:{}", json(n), json(k.val(n, "")))).collect::<Vec<_>>().join(","))); },
        "dock" => { let l = listas(&pasta); let inf = |n: &str, d: &str| l.iter().find(|x| x[0] == "info" && x[1] == n).map(|x| x[2].clone()).unwrap_or(d.into());
            if arg(1) == "abrir" { let e = PathBuf::from(inf("exe", &aqui().join("SQLOS.exe").to_string_lossy())); abrir(&e.to_string_lossy()); } else { avisar(&inf("sair", "SQLOS_sair")); }
            let pp = pasta.clone(); let _ = pp; fora(h, || { std::thread::sleep(std::time::Duration::from_millis(1600)); "{\"voltou\":1}".into() }); }
        "abrir" => { let u = arg(1); if u.starts_with("ms-settings:") || u.starts_with("https://github.com/") { abrir(u); } else if u == "pasta" { abrir(&pasta.to_string_lossy()); } else if u == "musicas" { abrir(&pasta.join("musicas.txt").to_string_lossy()); } }
        "turbo" => { let n = arg(1).to_string(); fora(h, move || { let r = match n.as_str() { "desfazer" => motor::desfazer().map(|x| if x { "Pronto, voltou como estava antes." } else { "Não tem nada para desfazer." }.to_string()), "limpar" => Ok(format!("{:.1} MB liberados.", motor::limpar() as f64 / 1048576.0).replacen('.', ",", 1)), x => motor::aplicar(x.parse().unwrap_or(1)).map(|_| "Aplicado. Alguns efeitos só mudam depois de sair e entrar no Windows.".to_string()) }; format!("{{\"turbo\":{},\"texto\":{}}}", motor::atual(), json(&r.unwrap_or_else(|e| format!("Não deu certo: {e}")))) }); }
        // memoria, processos, inicio, limpeza, apps do Windows e ajustes extras: sempre fora da tela
        "mem" => dizer(&cuida::memoria()),
        "procs" => fora(h, || PROCS.lock().map(|mut x| x.get_or_insert_with(Default::default).medir()).unwrap_or("{}".into())),
        "enxugar" => { let tudo = arg(1) == "tudo"; fora(h, move || { let a = cuida::enxugar(); let r = if tudo { cuida::admin(&pasta, "memoria") } else { Ok(()) }; avisa(&match r { Err(e) => format!("Não deu certo: {e}"), _ if tudo => "Memória e cache limpos.".into(), _ if a >= 1024 => format!("{:.1} GB liberados.", a as f64 / 1024.0).replacen('.', ",", 1), _ if a > 0 => format!("{a} MB liberados."), _ => "Já estava limpa, nada para liberar.".into() }) }); }
        "parar" => { let (c, f) = (arg(1).to_string(), arg(2) == "forcar"); fora(h, move || match cuida::parar(&c, f) { Ok(true) => avisa("Fechado."), Ok(false) => format!("{{\"teimoso\":{}}}", json(&c)), Err(e) => avisa(&format!("Não fechei: {e}")) }); }
        "inicio" => fora(h, cuida::inicio),
        "inicio_muda" => { let (i, l) = (arg(1).to_string(), arg(2) == "1"); fora(h, move || match cuida::mudar_inicio(&pasta, &i, l) { Ok(()) => avisa(if l { "Vai abrir com o Windows." } else { "Não abre mais com o Windows." }), Err(e) => avisa(&format!("Não deu certo: {e}")) }); }
        "lixo" => fora(h, cuida::lixo),
        "limpar" => { let q: Vec<String> = a[1..].iter().map(|x| x.to_string()).collect(); fora(h, move || { let n = cuida::limpar(&q.iter().map(|x| x.as_str()).collect::<Vec<_>>()) as f64 / 1048576.0; avisa(&if n >= 1024.0 { format!("{:.1} GB liberados.", n / 1024.0) } else { format!("{n:.0} MB liberados.") }.replacen('.', ",", (n >= 1024.0) as usize)) }); }
        "blo" => fora(h, move || cuida::vieram(&pasta)),
        "remover" => { let q: Vec<String> = a[1..].iter().map(|x| x.to_string()).collect(); fora(h, move || { let (n, f) = cuida::remover(&pasta, &q.iter().map(|x| x.as_str()).collect::<Vec<_>>()); let s = if n == 1 { "1 app removido.".to_string() } else { format!("{n} apps removidos.") }; avisa(&if f.is_empty() { s } else { format!("{s} O Windows não deixou tirar: {}.", f.join(", ")) }) }); }
        "devolver" => { let q = arg(1).to_string(); fora(h, move || avisa(if cuida::devolver(&pasta, &q) { "O app voltou." } else { "Abri a Loja na página dele para instalar." })); }
        "extras" => fora(h, move || extras::lista(&pasta)),
        "extra" => { let l = arg(1) == "1"; let q: Vec<String> = a[2..].iter().map(|x| x.to_string()).collect(); fora(h, move || match extras::mudar(&pasta, &q.iter().map(|x| x.as_str()).collect::<Vec<_>>(), l) { Ok(()) => avisa(if l { "Ligado. Alguns só valem depois de reiniciar." } else { "Voltou como era." }), Err(e) => avisa(&format!("Não deu certo: {e}")) }); }
        "extras_volta" => fora(h, move || match extras::desfazer(&pasta) { Ok(0) => avisa("Não tem nada para desfazer."), Ok(_) => avisa("Pronto, voltou como estava antes."), Err(e) => avisa(&format!("Não deu certo: {e}")) }),
        "limpeza_disco" => abrir(&extras::sistema("cleanmgr.exe").to_string_lossy()),
        "janela" => match arg(1) {
            "arrastar" => { let _ = ReleaseCapture(); SendMessageW(h, WM_NCLBUTTONDOWN, WPARAM(HTCAPTION as usize), LPARAM(0)); }
            "borda" => { let _ = ReleaseCapture(); SendMessageW(h, WM_NCLBUTTONDOWN, WPARAM(arg(2).parse::<usize>().unwrap_or(0).clamp(10, 17)), LPARAM(0)); }
            "min" => { let _ = ShowWindow(h, SW_MINIMIZE); } "max" => { let _ = ShowWindow(h, if IsZoomed(h).as_bool() { SW_RESTORE } else { SW_MAXIMIZE }); } "fechar" => { let _ = DestroyWindow(h); } _ => {} },
        _ => {}
    }
}
/// Aviso no fim de um trabalho; a tela tambem entende que ele acabou.
fn avisa(t: &str) -> String { format!("{{\"feito\":1,\"aviso\":{}}}", json(t)) }
fn resposta(r: std::io::Result<()>) { if let Err(e) = r { dizer(&format!("{{\"aviso\":{}}}", json(&format!("Não consegui salvar: {e}")))); } }
unsafe fn abrir(o: &str) { ShellExecuteW(None, w!("open"), p(&w(o)), None, None, SW_SHOWNORMAL); }
pub fn expandir(s: &str) -> String { let mut o = String::new(); let mut r = s; while let Some(i) = r.find('%') { o += &r[..i]; r = &r[i + 1..]; match r.find('%') { Some(j) => { match std::env::var(&r[..j]) { Ok(v) => o += &v, Err(_) => { o.push('%'); o += &r[..j]; o.push('%'); } } r = &r[j + 1..]; } None => o.push('%') } } o + r }

unsafe fn abrir_arquivo(h: HWND, nome: &str, filtro: &str) -> Option<PathBuf> {
    let d: IFileOpenDialog = CoCreateInstance(&FileOpenDialog, None, CLSCTX_ALL).ok()?; let (n, f) = (w(nome), w(filtro)); d.SetFileTypes(&[COMDLG_FILTERSPEC { pszName: p(&n), pszSpec: p(&f) }]).ok()?; d.SetOptions(FOS_FORCEFILESYSTEM | FOS_FILEMUSTEXIST | FOS_NODEREFERENCELINKS).ok()?;
    d.Show(h).ok()?; let s = d.GetResult().ok()?.GetDisplayName(SIGDN_FILESYSPATH).ok()?; let t = s.to_string().ok()?; CoTaskMemFree(Some(s.0 as *const _)); Some(PathBuf::from(t))
}
fn linha_app(f: &Path) -> String {
    let nome = f.file_stem().map(|x| x.to_string_lossy().replace('|', " ")).unwrap_or_default(); let alvo = if f.extension().map(|x| x.eq_ignore_ascii_case("lnk")).unwrap_or(false) { mini::alvo_do_atalho(f).unwrap_or_else(|| f.to_path_buf()) } else { f.to_path_buf() };
    format!("{nome}|{}|{}", f.display(), alvo.file_name().map(|x| x.to_string_lossy().to_lowercase()).unwrap_or_default())
}

// ---------- fundo ----------
fn mudar_fundo(pasta: &Path, kv: &[&str]) { let f = pasta.join("fundo.txt"); let mut k = Kv::ler(&f); for c in kv.chunks_exact(2) { k.por(c[0], c[1]); } resposta(k.gravar(&f)); if !avisar(EV_MUDA) && k.val("ligado", "1") == "1" && k.val("tipo", "nada") != "nada" { ligar_fundo(pasta); } }
fn ligar_fundo(pasta: &Path) { let e = aqui().join("SQLOS-Fundo.exe"); if e.exists() { let _ = std::process::Command::new(e).arg("--pasta").arg(pasta).spawn(); } }
fn guardar(pasta: &Path, tipo: &str, nome: &str, alvo: &str) { let f = pasta.join("fundos.txt"); let t = texto(&f); if t.lines().any(|l| l.splitn(3, '|').nth(2) == Some(alvo)) { return; } resposta(gravar(&f, &format!("{}{tipo}|{}|{alvo}\r\n", t.lines().map(|l| format!("{l}\r\n")).collect::<String>(), nome.replace('|', " ")))); }
fn usar(pasta: &Path, tipo: &str, alvo: &str) {
    // a dock guarda o papel antigo da pessoa antes da primeira troca; por isso ela vai na frente
    let f = pasta.join("opcoes.txt"); let mut k = Kv::ler(&f); let ja = k.val("papel", "") == "proprio"; let ff = pasta.join("fundo.txt"); let mut n = Kv::ler(&ff); for (a, b) in [("ligado", "1"), ("tipo", tipo), ("alvo", alvo)] { n.por(a, b); } resposta(n.gravar(&ff));
    if ja { if !avisar(EV_MUDA) { ligar_fundo(pasta); } } else { k.por("papel", "proprio"); resposta(k.gravar(&f)); }
}

// ---------- estado que a tela mostra ----------
fn listas(pasta: &Path) -> Vec<Vec<String>> { texto(&pasta.join("listas.txt")).lines().map(|l| l.split('|').map(|x| x.to_string()).collect::<Vec<_>>()).filter(|v| v.len() >= 3).collect() }
fn estado(pasta: &Path) {
    let l = listas(pasta); let arr = |x: Vec<String>| format!("[{}]", x.join(",")); let linha = |v: &[String]| arr(v.iter().map(|s| json(s)).collect());
    let unica = l.iter().find(|x| x[0] == "info" && x[1] == "unica").map(|x| x[2].clone()).unwrap_or("SQLOS_unica".into());
    let apps = arr(texto(&pasta.join("apps.txt")).lines().filter(|x| !x.starts_with('#') && x.split('|').count() >= 3).map(json).collect()); let fundos = arr(texto(&pasta.join("fundos.txt")).lines().filter(|x| x.split('|').count() >= 3).map(json).collect());
    let mp = arr(texto(&pasta.join("musica-papel.txt")).lines().filter(|x| x.split('|').count() >= 5).map(json).collect()); let grupos = arr((1..4).map(|n| arr(motor::grupos(n).iter().map(|x| json(x)).collect())).collect());
    dizer(&format!("{{\"estado\":{{\"op\":{},\"fundo\":{},\"listas\":{},\"apps\":{apps},\"fundos\":{fundos},\"mp\":{mp},\"dock\":{},\"motor\":{},\"motor_estado\":{},\"versao\":{},\"turbo\":{{\"atual\":{},\"sug\":{},\"gb\":{:.0},\"nucleos\":{},\"grupos\":{grupos}}}}}}}",
        json_kv(&Kv::ler(&pasta.join("opcoes.txt"))), json_kv(&Kv::ler(&pasta.join("fundo.txt"))), arr(l.iter().map(|v| linha(v)).collect()), rodando(&unica), rodando(MX_FUNDO), json(texto(&pasta.join("fundo-estado.txt")).trim()), json(env!("CARGO_PKG_VERSION")), motor::atual(), motor::sugestao(), motor::gb(), motor::nucleos()));
}
