// SQL OS Fundo: papel de parede animado, leve, atras dos icones da area de trabalho.
// Video e cenas sao desenhados direto na placa de video. So paginas (HTML ou site) usam o WebView2 do Windows.
// Linha de comando: --pasta <dados>   |   --foto <cena> <arquivo.bmp> [largura altura]
#![windows_subsystem = "windows"]
mod comum;
mod mesa;
mod palco;
mod ritmo;
mod som;
use comum::*;
use std::{cell::{Cell, RefCell}, path::{Path, PathBuf}, rc::Rc, time::{Duration, Instant}};
use webview2_com::Microsoft::Web::WebView2::Win32::*;
use windows::{core::*, Win32::{Foundation::*, System::{Com::*, Threading::*}, UI::WindowsAndMessaging::*}};

#[derive(Clone, Copy, PartialEq, Debug)] enum Fim { Sair, Refazer }

enum Conteudo { Palco(Box<palco::Palco>), Web { c: ICoreWebView2Controller, v: ICoreWebView2, foto: Option<Instant>, ouve: Rc<Cell<bool>>, s: Rc<Sono> } }

/// O que se sabe da pagina. Dormir demora e termina depois: se mandarem acordar no meio, quem termina de dormir acorda ela de novo.
#[derive(Default)] struct Sono { quer: Cell<bool>, indo: Cell<bool>, abriu: Cell<bool>, caiu: RefCell<Option<&'static str>>, pulso: Pulso }

struct Tudo { pasta: PathBuf, muda: HANDLE, sair: HANDLE, relogio: HANDLE }

struct Janela(HWND); impl Drop for Janela { fn drop(&mut self) { unsafe { let _ = DestroyWindow(self.0); } } }
/// O fundo que esta saindo: continua por cima ate o novo carregar e entao some aos poucos.
struct Velho { c: Conteudo, j: Janela, parado: bool }
impl Drop for Velho { fn drop(&mut self) { if let Conteudo::Web { c, .. } = &self.c { unsafe { let _ = c.Close(); } } } }
impl Velho { unsafe fn alfa(&self, a: f32) {
    let ex = GetWindowLongW(self.j.0, GWL_EXSTYLE) as u32; if ex & WS_EX_LAYERED.0 == 0 { SetWindowLongW(self.j.0, GWL_EXSTYLE, (ex | WS_EX_LAYERED.0) as i32); }
    let _ = SetLayeredWindowAttributes(self.j.0, COLORREF(0), (a.clamp(0.0, 1.0) * 255.0) as u8, LWA_ALPHA);
} }

/// As escolhas da pessoa. A dock pode emprestar outro papel por um tempo (musica tocando) em fundo-musica.txt, sem mexer no que foi escolhido.
fn escolhas(pasta: &Path) -> Kv {
    let mut k = Kv::ler(&pasta.join("fundo.txt")); let m = Kv::ler(&pasta.join("fundo-musica.txt")); if m.0.is_empty() { return k; }
    k.por("fusao", m.val("fusao", "")); let (tipo, alvo) = (m.val("tipo", ""), m.val("alvo", "")); if tipo.is_empty() || alvo.is_empty() { return k; }
    // com o fundo desligado na chave nada entra; quem usa o papel comum do Windows recebe o da musica por cima
    let nada = k.val("tipo", "nada") == "nada"; if k.val("ligado", "1") == "0" && !nada || tipo != "cena" && !alvo.starts_with("http") && !Path::new(alvo).exists() { return k; }
    if tipo == "video" && m.num("inicio", 0.0, 0.0, f32::MAX) > 0.0 { k.por("inicio", m.val("inicio", "")); k.por("som", "0"); }
    if tipo != k.val("tipo", "") || alvo != k.val("alvo", "") { k.por("ligado", "1"); k.por("tipo", tipo); k.por("alvo", alvo); k.por("emprestado", "1"); }
    k
}

fn main() {
    let a: Vec<String> = std::env::args().collect(); let pasta = dados();
    unsafe {
        let _ = windows::Win32::UI::HiDpi::SetProcessDpiAwarenessContext(windows::Win32::UI::HiDpi::DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        let _ = CoInitializeEx(None, COINIT_APARTMENTTHREADED);
        if let Some(i) = a.iter().position(|x| x == "--foto") {
            let n = |k: usize, d: u32| a.get(i + k).and_then(|x| x.parse().ok()).unwrap_or(d);
            let r = palco::foto(a.get(i + 1).map(|x| x.as_str()).unwrap_or("seda"), Path::new(a.get(i + 2).map(|x| x.as_str()).unwrap_or("cena.bmp")), n(3, 1280), n(4, 800));
            if let Err(e) = &r { estado(&pasta, &format!("erro|{}", e.message())); } std::process::exit(r.is_err() as i32);
        }
        let mx = CreateMutexW(None, true, p(&w(&nome(MX_FUNDO)))); if mx.is_err() || GetLastError() == ERROR_ALREADY_EXISTS { avisar(&nome(EV_MUDA)); return; }
        let ev = |n: &str| CreateEventW(None, false, false, p(&w(&nome(n)))).unwrap_or_default();
        let relogio = CreateWaitableTimerExW(None, None, 2, TIMER_ALL_ACCESS.0).or_else(|_| CreateWaitableTimerExW(None, None, 0, TIMER_ALL_ACCESS.0)).unwrap_or_default(); // 2 = alta precisao
        let t = Tudo { pasta, muda: ev(EV_MUDA), sair: ev(EV_SAIR), relogio }; let mut erros = 0; let mut velho = None;
        loop {
            let ini = Instant::now();
            match sessao(&t, &mut velho) {
                Ok(Fim::Sair) => { if let Some(v) = &velho { for i in 0..24 { v.alfa(1.0 - i as f32 / 24.0); std::thread::sleep(Duration::from_millis(16)); } } break; }
                Ok(Fim::Refazer) => { erros = 0; }
                Err(e) => { estado(&t.pasta, &format!("erro|{e}")); erros = if ini.elapsed() > Duration::from_secs(60) { 1 } else { erros + 1 };
                    // depois de 3 tentativas espera a pessoa mudar alguma coisa, sem ficar gastando
                    let ms = if erros >= 3 { INFINITE } else { 2000 }; if WaitForMultipleObjects(&[t.sair, t.muda], false, ms) == WAIT_OBJECT_0 { break; } }
            }
        }
        let _ = std::fs::remove_file(t.pasta.join("fundo-estado.txt"));
    }
}

fn estado(pasta: &Path, s: &str) { let _ = gravar(&pasta.join("fundo-estado.txt"), s); }

unsafe extern "system" fn proc_(h: HWND, m: u32, a: WPARAM, b: LPARAM) -> LRESULT { if m == WM_ERASEBKGND { return LRESULT(1); } DefWindowProcW(h, m, a, b) }

/// Uma sessao vai de um conteudo ate a pessoa trocar por outro, a tela mudar ou o explorer reiniciar.
unsafe fn sessao(t: &Tudo, velho: &mut Option<Velho>) -> std::result::Result<Fim, String> {
    let mut k = escolhas(&t.pasta); let emprestado = k.val("emprestado", "") == "1"; let (tipo, alvo) = (k.val("tipo", "nada").to_string(), k.val("alvo", "").to_string());
    if k.val("ligado", "1") == "0" || tipo == "nada" { return Ok(Fim::Sair); }
    if tipo == "imagem" && !emprestado { mesa::papel(Path::new(&alvo)); return Ok(Fim::Sair); }
    let e = |x: Error| x.message().to_string();
    let so_teste = teste(); let pai = if so_teste { FindWindowW(w!("SQLOSFundoPai"), None).unwrap_or_default() } else { mesa::atras_dos_icones().ok_or("não achei a área de trabalho")? }; let (x, y, lw, lh) = mesa::monitor();
    let inst = windows::Win32::System::LibraryLoader::GetModuleHandleW(None).map_err(e)?; let nome = w("SQLOSFundo");
    RegisterClassW(&WNDCLASSW { lpfnWndProc: Some(proc_), hInstance: inst.into(), lpszClassName: p(&nome), ..Default::default() });
    let mut o = POINT { x, y }; if so_teste { o = POINT::default(); } else { let _ = windows::Win32::Graphics::Gdi::ScreenToClient(pai, &mut o); }
    let h = CreateWindowExW(WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW, p(&nome), w!("SQL OS Fundo"), if pai.is_invalid() { WS_POPUP } else { WS_CHILD } | WS_CLIPCHILDREN, if pai.is_invalid() { -lw - 200 } else { o.x }, o.y, lw, lh, pai, None, inst, None).map_err(e)?;
    let fecha = Janela(h);
    if !so_teste { mesa::por_atras(h, pai); }
    if velho.as_ref().map(|v| !IsWindow(v.j.0).as_bool()).unwrap_or(false) { *velho = None; }   // o explorer reiniciou e levou a janela junto
    if let Some(v) = &*velho { let _ = SetWindowPos(h, v.j.0, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE); }

    // video do YouTube: a pagina recebe o que esta tocando para andar junto
    let ritmo = (tipo == "pagina" && ritmo::youtube(&alvo).is_some()).then(ritmo::Ritmo::novo); let mut diario = Instant::now();
    let mut c = if tipo == "pagina" { let s = Rc::new(Sono::default()); let (c, v) = web(h, &alvo, &k, lw, lh, &s)?; Conteudo::Web { c, v, s, foto: (!emprestado && mesa::precisa_foto(&t.pasta, &alvo)).then(Instant::now), ouve: Rc::new(Cell::new(false)) } }
        else { Conteudo::Palco(Box::new(palco::Palco::novo(h, lw as u32, lh as u32, &tipo, &alvo, &k).map_err(e)?)) };
    // a pagina so aparece depois de carregada; ate la fica a imagem parada, e nao um clarao branco
    let mut aberta = false; let mut mostrou = tipo != "pagina"; if mostrou { let _ = ShowWindow(h, SW_SHOWNA); } estado(&t.pasta, "ok|"); let mut pulso = Instant::now(); let mut some: Option<Instant> = None;
    let medidor = som::Medidor::novo(); let (mut parado, mut som_, mut vigia, mut nivel) = (false, 0f32, Instant::now(), Instant::now()); let mut foto = tipo != "pagina" && !emprestado && mesa::precisa_foto(&t.pasta, &alvo); let inicio = Instant::now(); let (mut perguntou, mut ligado_som, mut acerta) = (false, false, false);
    let liga = |fps: f32| { let _ = SetWaitableTimer(t.relogio, &-10_000i64, (1000.0 / fps.max(1.0)) as i32, None, None, false); };
    let fps = |k: &Kv, c: &Conteudo, parado: bool| if parado { 2.5 } else { match c { Conteudo::Palco(_) => k.num("fps", 30.0, 10.0, 60.0), Conteudo::Web { ouve, .. } => if ouve.get() && k.val("reage", "1") == "1" { 15.0 } else { 2.5 } } };
    liga(fps(&k, &c, parado));
    let r = loop {
        let q = MsgWaitForMultipleObjectsEx(Some(&[t.sair, t.muda, t.relogio]), 5000, QS_ALLINPUT, MWMO_INPUTAVAILABLE);
        let mut m = MSG::default(); while PeekMessageW(&mut m, None, 0, 0, PM_REMOVE).as_bool() { let _ = TranslateMessage(&m); DispatchMessageW(&m); }
        if q == WAIT_OBJECT_0 { break Fim::Sair; }
        // troca suave: o velho some aos poucos por cima do novo
        if velho.is_some() && mostrou {
            let q = *some.get_or_insert_with(|| { let _ = SetWaitableTimer(t.relogio, &-10_000i64, 16, None, None, false); Instant::now() });
            let x = (q.elapsed().as_secs_f32() - 0.35) / (k.num("fusao", 700.0, 0.0, 10_000.0) / 1000.0).max(0.01);
            if x >= 1.0 || parado || velho.as_ref().map(|v| v.parado).unwrap_or(true) { *velho = None; some = None; liga(fps(&k, &c, parado)); } else if x >= 0.0 { if let Some(v) = &*velho { v.alfa(1.0 - x * x * (3.0 - 2.0 * x)); } }
        }
        if q.0 == WAIT_OBJECT_0.0 + 1 {
            let n = escolhas(&t.pasta); if n == k { continue; }
            // trocar o conteudo refaz tudo; o resto entra na hora
            if ["tipo", "alvo", "ligado", "qualidade"].iter().any(|x| n.val(x, "") != k.val(x, "")) { break Fim::Refazer; }
            k = n; match &mut c { Conteudo::Palco(s) => s.ajustar(&k), Conteudo::Web { v, .. } => { ajustar_web(v, &k); relogio_web(v, &k); if ritmo.is_some() { link_web(v, &k); } } } liga(fps(&k, &c, parado)); vigia = Instant::now() - Duration::from_secs(1); parado_ja(&mut c);
        }
        if let Conteudo::Web { s, v, .. } = &c {
            if s.abriu.replace(false) { relogio_web(v, &k); if ritmo.is_some() { link_web(v, &k); } aberta = true; }
            if let Some(j) = ritmo.as_ref().filter(|_| aberta && !parado).and_then(|x| x.novidade()) { rodar_js(v, &format!("window.AGORA&&AGORA({j})")); }
            if so_teste && ritmo.is_some() && diario.elapsed() > Duration::from_millis(900) { diario = Instant::now(); let f = t.pasta.join("link-teste.txt"); let _ = v.ExecuteScript(w!("window.LINK?LINK():0"), &webview2_com::ExecuteScriptCompletedHandler::create(Box::new(move |_, r| { let _ = std::fs::write(&f, r); Ok(()) }))); }
            if let Some(x) = s.caiu.borrow_mut().take() { return Err(x.into()); }
            if !mostrou && (aberta || inicio.elapsed() > Duration::from_secs(8)) { mostrou = true; let _ = ShowWindow(h, SW_SHOWNA); }
        }
        if vigia.elapsed() > Duration::from_millis(400) {
            vigia = Instant::now(); if !IsWindow(h).as_bool() || !so_teste && !IsWindow(pai).as_bool() || mesa::monitor() != (x, y, lw, lh) { std::thread::sleep(Duration::from_millis(600)); break Fim::Refazer; }
            let quer = !foto && !matches!(&c, Conteudo::Web { foto: Some(_), .. }) && inicio.elapsed() > Duration::from_secs(3) && (k.val("parado", "0") == "1" || mesa::pausar(k.val("pausa", "cobrir"), k.val("pausa_bateria", "1") == "1"));
            if quer != parado { parado = quer; match &mut c { Conteudo::Palco(s) => s.pausar(parado), Conteudo::Web { c, v, s, .. } => { pausar_web(c, v, s, parado); if !parado { relogio_web(v, &k); if ritmo.is_some() { link_web(v, &k); } } } } pulso = Instant::now(); if let Conteudo::Web { s, .. } = &c { s.pulso.zerar(); } liga(fps(&k, &c, parado)); estado(&t.pasta, if parado { "pausado|" } else { "ok|" }); }
        }
        if parado { continue; }
        if acerta && some.is_none() { acerta = false; liga(fps(&k, &c, parado)); }
        if k.val("reage", "1") == "1" { som_ += (medidor.as_ref().map(|m| m.pico()).unwrap_or(0.0) - som_) * 0.35; } else { som_ = 0.0; }
        match &mut c {
            Conteudo::Palco(s) => { s.quadro(som_).map_err(e)?; if let Some(x) = s.erro() { return Err(x); }
                if foto && s.pronto() && inicio.elapsed() > Duration::from_millis(1500) { foto = false; let f = mesa::nome_foto(&t.pasta); if s.fotografar(&f).is_ok() { mesa::guardar_foto(&t.pasta, &alvo, &f); } } }
            Conteudo::Web { v, foto, ouve, s, .. } => {
                // de tempos em tempos confere se ela ainda desenha; se parou, abre de novo em vez de deixar a tela branca
                if mostrou && pulso.elapsed() > Duration::from_secs(4) { pulso = Instant::now(); if s.pulso.parou(v) { return Err("a página parou de responder".into()); } }
                // so manda o volume para a pagina que tem o que fazer com ele
                if !perguntou && inicio.elapsed() > Duration::from_secs(3) { perguntou = true; let o = ouve.clone(); let _ = v.ExecuteScript(w!("typeof livelyAudioListener"), &webview2_com::ExecuteScriptCompletedHandler::create(Box::new(move |_, r| { o.set(r.contains("function")); Ok(()) }))); }
                if ouve.get() != ligado_som { ligado_som = ouve.get(); acerta = true; }
                if ligado_som && (som_ > 0.004 || nivel.elapsed() > Duration::from_secs(1)) { nivel = Instant::now(); rodar_js(v, &format!("window.livelyAudioListener&&livelyAudioListener(Array(128).fill({:.3}))", som_ * 0.8)); }
                if foto.map(|x| x.elapsed() > Duration::from_secs(5)).unwrap_or(false) { *foto = None; fotografar_web(v, &t.pasta, &alvo); }
            }
        }
    };
    // so guarda o velho quando foi troca de conteudo; se a tela mudou de tamanho, ele nao serve mais
    let v = Velho { c, j: fecha, parado }; let igual = r == Fim::Refazer && IsWindow(h).as_bool() && mesa::monitor() == (x, y, lw, lh);
    *velho = if igual && mostrou { Some(v) } else { drop(v); None };
    Ok(r)
}
fn parado_ja(c: &mut Conteudo) { if let Conteudo::Palco(s) = c { s.sujar(); } }

// ---------- paginas ----------
unsafe fn web(h: HWND, alvo: &str, k: &Kv, lw: i32, lh: i32, s: &Rc<Sono>) -> std::result::Result<(ICoreWebView2Controller, ICoreWebView2), String> {
    let e = |x: Error| x.message().to_string();
    let (c, v) = criar_web(h, &navegador("web-fundo"), "--autoplay-policy=no-user-gesture-required --disable-features=CalculateNativeWinOcclusion,msSmartScreenProtection --renderer-process-limit=2 --disable-background-networking")?;
    c.SetBounds(RECT { left: 0, top: 0, right: lw, bottom: lh }).map_err(e)?; let _ = c.SetIsVisible(true);
    let f = Path::new(alvo); let local = !alvo.starts_with("http"); let mut tk = Default::default();
    let s2 = s.clone(); let _ = v.add_ProcessFailed(&webview2_com::ProcessFailedEventHandler::create(Box::new(move |_, a| { let mut q = COREWEBVIEW2_PROCESS_FAILED_KIND::default(); if let Some(a) = a { let _ = a.ProcessFailedKind(&mut q); }
        if [COREWEBVIEW2_PROCESS_FAILED_KIND_BROWSER_PROCESS_EXITED, COREWEBVIEW2_PROCESS_FAILED_KIND_RENDER_PROCESS_EXITED, COREWEBVIEW2_PROCESS_FAILED_KIND_RENDER_PROCESS_UNRESPONSIVE].contains(&q) { *s2.caiu.borrow_mut() = Some("a página caiu"); } Ok(()) })), &mut tk);
    // site sem internet mostra o aviso dele; arquivo do PC que nao abre e erro
    let s2 = s.clone(); let _ = v.add_NavigationCompleted(&webview2_com::NavigationCompletedEventHandler::create(Box::new(move |_, a| { let mut ok = BOOL(1); if let Some(a) = a { let _ = a.IsSuccess(&mut ok); } if ok.as_bool() || !local { s2.abriu.set(true); } else if !s2.abriu.get() { *s2.caiu.borrow_mut() = Some("a página não abriu"); } Ok(()) })), &mut tk);
    let url = if let Some((id, alto)) = ritmo::youtube(alvo) {
        // so o video, nao o site inteiro: uma pagina nossa com o player do YouTube dentro
        let dir = dados().join("link"); let _ = std::fs::create_dir_all(&dir); std::fs::write(dir.join("index.html"), include_str!("../ui/link.html")).map_err(|x| x.to_string())?;
        v.cast::<ICoreWebView2_3>().map_err(e)?.SetVirtualHostNameToFolderMapping(w!("fundo.sqlos"), p(&w(&dir.to_string_lossy())), COREWEBVIEW2_HOST_RESOURCE_ACCESS_KIND_ALLOW).map_err(e)?;
        format!("https://fundo.sqlos/index.html?v={id}&alto={}", alto as u8)
    } else if alvo.starts_with("https://") || alvo.starts_with("http://") { alvo.to_string() } else {
        let dir = f.parent().ok_or("caminho da página errado")?; if !f.exists() { return Err("a página não existe mais nesse lugar".into()); }
        // a pasta vira um site so deste PC: assim a pagina consegue ler os arquivos dela
        v.cast::<ICoreWebView2_3>().map_err(e)?.SetVirtualHostNameToFolderMapping(w!("fundo.sqlos"), p(&w(&dir.to_string_lossy())), COREWEBVIEW2_HOST_RESOURCE_ACCESS_KIND_ALLOW).map_err(e)?;
        format!("https://fundo.sqlos/{}", f.file_name().unwrap_or_default().to_string_lossy().replace(' ', "%20").replace('#', "%23"))
    };
    ajustar_web(&v, k); v.Navigate(p(&w(&url))).map_err(e)?; Ok((c, v))
}
/// Desenha ou arruma o relogio dentro da pagina. So as linhas do relogio vao para la.
fn relogio_web(v: &ICoreWebView2, k: &Kv) {
    let r = Kv(k.0.iter().filter(|x| x.0.starts_with("relogio")).cloned().collect()); let vazio = r.0.is_empty();
    rodar_js(v, &if vazio { "window.__sqrel&&__sqrel({})".to_string() } else { format!("(()=>{{{}\n{}\n__sqrel({})}})()", include_str!("../ui/relogio.js"), include_str!("../ui/relogio-pagina.js"), json_kv(&r)) });
}
fn link_web(v: &ICoreWebView2, k: &Kv) { let r = Kv(k.0.iter().filter(|x| x.0 == "som" || x.0.starts_with("link_")).cloned().collect()); rodar_js(v, &format!("window.CFG&&CFG({})", json_kv(&r))); }
unsafe fn ajustar_web(v: &ICoreWebView2, k: &Kv) { if let Ok(x) = v.cast::<ICoreWebView2_8>() { let _ = x.SetIsMuted(k.num("som", 0.0, 0.0, 100.0) < 1.0); } }
unsafe fn pausar_web(c: &ICoreWebView2Controller, v: &ICoreWebView2, s: &Rc<Sono>, para: bool) {
    s.quer.set(para); if !para { acordar(c, v); return; }
    let _ = c.SetIsVisible(false); nivel(v, COREWEBVIEW2_MEMORY_USAGE_TARGET_LEVEL_LOW); if s.indo.replace(true) { return; }
    let (c2, v2, s2) = (c.clone(), v.clone(), s.clone()); let fim = webview2_com::TrySuspendCompletedHandler::create(Box::new(move |_, _| { s2.indo.set(false); if !s2.quer.get() { acordar(&c2, &v2); } Ok(()) }));
    if v.cast::<ICoreWebView2_3>().and_then(|x| x.TrySuspend(&fim)).is_err() { s.indo.set(false); }
}
unsafe fn acordar(c: &ICoreWebView2Controller, v: &ICoreWebView2) { if let Ok(x) = v.cast::<ICoreWebView2_3>() { let _ = x.Resume(); } nivel(v, COREWEBVIEW2_MEMORY_USAGE_TARGET_LEVEL_NORMAL); let _ = c.SetIsVisible(false); let _ = c.SetIsVisible(true); }
unsafe fn nivel(v: &ICoreWebView2, n: COREWEBVIEW2_MEMORY_USAGE_TARGET_LEVEL) { if let Ok(x) = v.cast::<ICoreWebView2_19>() { let _ = x.SetMemoryUsageTargetLevel(n); } }
unsafe fn fotografar_web(v: &ICoreWebView2, pasta: &Path, alvo: &str) {
    use windows::Win32::UI::Shell::SHCreateStreamOnFileEx;
    // a pagina pode trazer a propria imagem parada
    if let Some(d) = Path::new(alvo).parent() { for n in ["estatico.jpg", "estatico.png"] { let f = d.join(n); if f.exists() { mesa::papel(&f); mesa::guardar_foto(pasta, alvo, &f); return; } } }
    let f = mesa::nome_foto(pasta).with_extension("jpg"); let (pasta, alvo, f2) = (pasta.to_path_buf(), alvo.to_string(), f.clone());
    if let Ok(s) = SHCreateStreamOnFileEx(p(&w(&f.to_string_lossy())), (STGM_CREATE | STGM_WRITE | STGM_SHARE_DENY_WRITE).0, 0, true, None) {
        let s2 = s.clone(); let _ = v.CapturePreview(COREWEBVIEW2_CAPTURE_PREVIEW_IMAGE_FORMAT_JPEG, &s, &webview2_com::CapturePreviewCompletedHandler::create(Box::new(move |r| { let _ = s2.Commit(STGC_DEFAULT); drop(s2); if r.is_ok() { mesa::guardar_foto(&pasta, &alvo, &f2); } Ok(()) })));
    }
}
