// SQL OS Turbo (versao Rust). Mesma lista de ajustes e mesmo arquivo de volta da versao C#. Sem administrador e sem servico.
// Linha de comando: /nivel 1|2|3   /desfazer   /limpar   (saida 0 = deu certo)
#![windows_subsystem = "windows"]
mod motor;
mod win;
use std::{cell::RefCell, process::exit, ptr::{null, null_mut}, sync::Mutex};
use win::*;

const NOMES: [&str; 4] = ["", "PC normal", "PC fraco", "PC ultra fraco"];
const SUB: [&str; 4] = ["", "Fica bonito igual, só tira o que atrapalha.", "Menos efeitos e menos coisa rodando escondida.", "Visual simples, tudo pelo desempenho."];
const LARG: f32 = 844.0;
const PRONTO: u32 = 0x8001;
const ESTILO: u32 = 0x00CA_0000; // titulo, menu do sistema e minimizar

struct Tela { sel: i32, sug: i32, atual: i32, ocupado: bool, sobre: usize, texto: String, info: String, areas: Vec<(RectF, usize)> }
thread_local!(static TELA: RefCell<Option<Tela>> = const { RefCell::new(None) });
static RESULTADO: Mutex<String> = Mutex::new(String::new());

fn main() {
    let a: Vec<String> = std::env::args().skip(1).collect(); let sai = |r: Result<(), String>| -> ! { exit(r.is_err() as i32) };
    if let Some(i) = a.iter().position(|x| x == "/nivel") { match a.get(i + 1).and_then(|x| x.parse().ok()) { Some(n @ 1..=3) => sai(motor::aplicar(n)), _ => exit(2) } }
    if a.iter().any(|x| x == "/desfazer") { sai(motor::desfazer().map(|_| ())) }
    if a.iter().any(|x| x == "/limpar") { motor::limpar(); exit(0) }
    unsafe { janela() }
}

// ---------- desenho ----------
struct Papel { g: H, pinta: bool }
impl Papel {
    unsafe fn texto(&self, s: &str, z: f32, forte: bool, cor: u32, r: RectF) -> RectF {
        let (t, mut fam, mut f, mut m) = (w(s), null_mut(), null_mut(), RectF::default()); let nome = w(if forte { "Segoe UI Semibold" } else { "Segoe UI" });
        if GdipCreateFontFamilyFromName(nome.as_ptr(), null_mut(), &mut fam) != 0 { GdipCreateFontFamilyFromName(w("Arial").as_ptr(), null_mut(), &mut fam); }
        GdipCreateFont(fam, z, 0, 2, &mut f); GdipMeasureString(self.g, t.as_ptr(), -1, f, &r, null_mut(), &mut m, null_mut(), null_mut());
        if self.pinta { let mut b = null_mut(); GdipCreateSolidFill(cor, &mut b); GdipDrawString(self.g, t.as_ptr(), -1, f, &r, null_mut(), b); GdipDeleteBrush(b); }
        GdipDeleteFont(f); GdipDeleteFontFamily(fam); m
    }
    unsafe fn caixa(&self, r: RectF, raio: f32, fundo: u32, borda: u32) {
        if !self.pinta { return; } let (mut p, d) = (null_mut(), raio * 2.0); GdipCreatePath(0, &mut p);
        for (x, y, a) in [(r.x, r.y, 180.0), (r.x + r.w - d, r.y, 270.0), (r.x + r.w - d, r.y + r.h - d, 0.0), (r.x, r.y + r.h - d, 90.0)] { GdipAddPathArc(p, x, y, d, d, a, 90.0); }
        GdipClosePathFigure(p); let mut b = null_mut(); GdipCreateSolidFill(fundo, &mut b); GdipFillPath(self.g, b, p); GdipDeleteBrush(b);
        if borda != 0 { let mut n = null_mut(); GdipCreatePen1(borda, 2.0, 2, &mut n); GdipDrawPath(self.g, n, p); GdipDeletePen(n); } GdipDeletePath(p);
    }
}
fn rf(x: f32, y: f32, w: f32, h: f32) -> RectF { RectF { x, y, w, h } }

// Desenha (ou so mede) a tela inteira e devolve a altura. Guarda as areas de clique.
unsafe fn tela(p: &Papel, t: &mut Tela) -> f32 {
    const BR: u32 = 0xFFFF_FFFF; const M: f32 = 28.0; let mut areas = vec![];
    p.texto("SQL OS Turbo", 26.0, true, BR, rf(M - 5.0, 18.0, 600.0, 60.0)); p.texto(&t.info, 14.0, false, 0xAAFF_FFFF, rf(M - 3.0, 56.0, LARG - 2.0 * M, 40.0));
    let (y0, cw) = (94.0, (LARG - 2.0 * M - 24.0) / 3.0); let mut alt = 0.0f32;
    for passo in 0..2 {
        let q = Papel { g: p.g, pinta: p.pinta && passo == 1 };
        for n in 1..4i32 {
            let x = M + (n - 1) as f32 * (cw + 12.0); let sel = n == t.sel;
            if passo == 1 { let r = rf(x, y0, cw, alt); q.caixa(r, 16.0, if sel { 0x280A_84FF } else if t.sobre == n as usize { 0x1AFF_FFFF } else { 0x0EFF_FFFF }, if sel { 0xFF0A_84FF } else { 0x1AFF_FFFF }); areas.push((r, n as usize)); }
            let (tx, tw) = (x + 13.0, cw - 24.0); let selo = if n == t.atual { "Aplicado" } else if n == t.sug { "Sugerido" } else { "" };
            if !selo.is_empty() { q.texto(selo, 12.0, false, 0xFF64_B0FF, rf(tx, y0 + 12.0, tw, 20.0)); }
            q.texto(NOMES[n as usize], 19.0, true, BR, rf(tx, y0 + 28.0, tw, 30.0)); q.texto(SUB[n as usize], 13.0, false, 0xA0FF_FFFF, rf(tx, y0 + 57.0, tw, 40.0));
            let mut y = y0 + 106.0; if n > 1 { y += q.texto("Tudo do anterior, e mais:", 13.0, false, 0xD7FF_FFFF, rf(tx, y, tw, 40.0)).h + 5.0; }
            for l in motor::grupos(n) { q.texto("•", 13.0, false, 0xD7FF_FFFF, rf(tx, y, 14.0, 20.0)); y += q.texto(l, 13.0, false, 0xD7FF_FFFF, rf(tx + 11.0, y, tw - 11.0, 80.0)).h + 5.0; }
            alt = alt.max(y - y0 + 8.0);
        }
    }
    let y = y0 + alt + 14.0; p.texto(&t.texto, 13.5, false, 0xC8FF_FFFF, rf(M - 2.0, y, LARG - 2.0 * M, 40.0));
    let (mut x, by) = (M, y + 40.0);
    for (i, s) in ["Aplicar", "Desfazer tudo", "Limpar temporários", "O que abre com o Windows"].iter().enumerate() {
        let (id, forte) = (i + 10, i == 0); let tw = Papel { g: p.g, pinta: false }.texto(s, 14.0, true, 0, rf(0.0, 0.0, 400.0, 40.0)).w; let r = rf(x, by, tw + 30.0, 40.0); let sobre = t.sobre == id;
        p.caixa(r, 12.0, match (forte, sobre) { (true, false) => 0xFFF5_F5F5, (true, true) => 0xFFCF_CFCF, (false, false) => 0x22FF_FFFF, _ => 0x36FF_FFFF }, 0);
        p.texto(s, 14.0, true, if forte { 0xFF12_1214 } else { BR }, rf(x + 15.0, by + 10.0, tw + 6.0, 24.0)); areas.push((r, id)); x += r.w + 10.0;
    }
    t.areas = areas; by + 40.0 + 24.0
}
unsafe fn medir(t: &mut Tela) -> f32 { let d = GetDC(null_mut()); let mut g = null_mut(); GdipCreateFromHDC(d, &mut g); GdipSetTextRenderingHint(g, 5); let a = tela(&Papel { g, pinta: false }, t); GdipDeleteGraphics(g); ReleaseDC(null_mut(), d); a }
unsafe fn com<R>(f: impl FnOnce(&mut Tela) -> R) -> Option<R> { TELA.with(|t| t.try_borrow_mut().ok().and_then(|mut t| t.as_mut().map(f))) }
unsafe fn escala(h: H) -> f32 { GetDpiForWindow(h) as f32 / 96.0 }

unsafe fn pintar(h: H) {
    let mut ps: Pintura = std::mem::zeroed(); let dc = BeginPaint(h, &mut ps); let mut r = Rect::default(); GetClientRect(h, &mut r);
    if r.r > 0 && r.b > 0 {
        let (mut b, mut g, mut o) = (null_mut(), null_mut(), null_mut()); GdipCreateBitmapFromScan0(r.r, r.b, 0, 0x0026_200A, null_mut(), &mut b); GdipGetImageGraphicsContext(b, &mut g);
        GdipGraphicsClear(g, 0xFF18_181B); GdipSetSmoothingMode(g, 4); GdipSetTextRenderingHint(g, 5); GdipScaleWorldTransform(g, escala(h), escala(h), 0);
        com(|t| tela(&Papel { g, pinta: true }, t)); GdipCreateFromHDC(dc, &mut o); GdipDrawImageRectI(o, b, 0, 0, r.r, r.b); GdipDeleteGraphics(o); GdipDeleteGraphics(g); GdipDisposeImage(b);
    }
    EndPaint(h, &ps);
}

// ---------- acoes ----------
unsafe fn rodar(h: H, antes: &str, f: impl FnOnce() -> Result<String, String> + Send + 'static) {
    com(|t| { t.ocupado = true; t.texto = antes.into(); }); InvalidateRect(h, null(), 0); let alvo = h as usize;
    std::thread::spawn(move || { let r = f().unwrap_or_else(|e| format!("Não deu certo: {e}")); if let Ok(mut m) = RESULTADO.lock() { *m = r; } unsafe { PostMessageW(alvo as H, PRONTO, 0, 0); } });
}
unsafe fn clicar(h: H, id: usize) {
    if com(|t| t.ocupado).unwrap_or(true) { return; }
    match id {
        1..=3 => { com(|t| t.sel = id as i32); InvalidateRect(h, null(), 0); }
        10 => { let n = com(|t| t.sel).unwrap_or(1); rodar(h, "Aplicando...", move || motor::aplicar(n).map(|_| format!("{} aplicado. Alguns efeitos só mudam depois de sair e entrar de novo no Windows.", NOMES[n as usize]))); }
        11 => rodar(h, "Desfazendo...", || motor::desfazer().map(|x| if x { "Pronto, voltou como estava antes." } else { "Não tem nada para desfazer." }.into())),
        12 => if MessageBoxW(h, w("Apagar os arquivos temporários parados há mais de 7 dias? Isso não dá para desfazer.").as_ptr(), w("SQL OS Turbo").as_ptr(), 0x24) == 6 { rodar(h, "Limpando...", || Ok(format!("Limpeza feita: {:.1} MB liberados.", motor::limpar() as f64 / 1048576.0).replacen('.', ",", 1))) },
        13 => { ShellExecuteW(h, w("open").as_ptr(), w("ms-settings:startupapps").as_ptr(), null(), null(), 1); }
        _ => {}
    }
}
unsafe fn embaixo(h: H, l: isize) -> usize {
    let (e, x, y) = (escala(h), (l & 0xffff) as i16 as f32, ((l >> 16) & 0xffff) as i16 as f32); let (x, y) = (x / e, y / e);
    com(|t| t.areas.iter().find(|(r, _)| x >= r.x && x < r.x + r.w && y >= r.y && y < r.y + r.h).map(|a| a.1)).flatten().unwrap_or(0)
}
unsafe fn tamanho(h: H, dpi: u32) -> (i32, i32) {
    let alt = com(|t| medir(t)).unwrap_or(500.0); let e = dpi as f32 / 96.0; let mut r = Rect { l: 0, t: 0, r: (LARG * e) as i32, b: (alt * e) as i32 }; AdjustWindowRectExForDpi(&mut r, ESTILO, 0, 0, dpi); let _ = h; (r.r - r.l, r.b - r.t)
}

unsafe extern "system" fn proc_(h: H, m: u32, wp: usize, l: isize) -> isize {
    match m {
        0x0F => { pintar(h); 0 }
        0x14 => 1,
        0x200 => { let a = embaixo(h, l); if com(|t| std::mem::replace(&mut t.sobre, a) != a) == Some(true) { InvalidateRect(h, null(), 0); } 0 }
        0x20 if l & 0xffff == 1 => { let s = com(|t| t.sobre).unwrap_or(0); SetCursor(LoadCursorW(null_mut(), if s > 0 { 32649 } else { 32512 })); 1 }
        0x202 => { clicar(h, embaixo(h, l)); 0 }
        PRONTO => { let r = RESULTADO.lock().map(|x| x.clone()).unwrap_or_default(); com(|t| { t.ocupado = false; t.texto = r; t.atual = motor::atual(); }); InvalidateRect(h, null(), 0); 0 }
        0x2E0 => { let r = &*(l as *const Rect); let (a, b) = tamanho(h, (wp & 0xffff) as u32); SetWindowPos(h, null_mut(), r.l, r.t, a, b, 0x14); 0 }
        0x02 => { PostQuitMessage(0); 0 }
        _ => DefWindowProcW(h, m, wp, l),
    }
}

unsafe fn janela() {
    SetProcessDpiAwarenessContext(-4); let mut tk = 0; GdiplusStartup(&mut tk, &GdipIni { v: 1, f: null_mut(), a: 0, b: 0 }, null_mut());
    let (sug, atual) = (motor::sugestao(), motor::atual()); let info = format!("Seu PC: {:.0} GB de memória, {} núcleos lógicos. Sugestão: {}.", motor::gb(), motor::nucleos(), NOMES[sug as usize]);
    TELA.with(|t| *t.borrow_mut() = Some(Tela { sel: if (1..4).contains(&atual) { atual } else { sug }, sug, atual, ocupado: false, sobre: 0, texto: "Escolha um nível e clique em Aplicar. Dá para desfazer quando quiser.".into(), info, areas: vec![] }));
    let (inst, nome, tit) = (GetModuleHandleW(null()), w("SQLOSTurbo"), w("SQL OS Turbo")); let ico = LoadIconW(inst, 1);
    RegisterClassExW(&Classe { tam: std::mem::size_of::<Classe>() as u32, estilo: 0, proc_, e1: 0, e2: 0, inst, icone: ico, cursor: null_mut(), fundo: null_mut(), menu: null(), nome: nome.as_ptr(), icone2: ico });
    const PADRAO: i32 = i32::MIN; let h = CreateWindowExW(0, nome.as_ptr(), tit.as_ptr(), ESTILO, PADRAO, PADRAO, 800, 500, null_mut(), null_mut(), inst, null_mut()); if h.is_null() { exit(1) }
    let (a, b) = tamanho(h, GetDpiForWindow(h)); SetWindowPos(h, null_mut(), 0, 0, a, b, 0x16); ShowWindow(h, 5);
    let mut m: Msg = std::mem::zeroed(); while GetMessageW(&mut m, null_mut(), 0, 0) > 0 { DispatchMessageW(&m); }
}
