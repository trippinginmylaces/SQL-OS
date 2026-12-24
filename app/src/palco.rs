// Desenho na placa de video: cenas (cenas.hlsl), video (Media Foundation, decodificado pela placa) e o relogio.
use crate::comum::*;
use std::{path::Path, sync::{atomic::{AtomicU32, Ordering}, Arc}, time::Instant};
use windows::{core::*, Win32::{Foundation::*, Graphics::{Imaging::*, Direct2D::{Common::*, *}, Direct3D::{Fxc::*, *}, Direct3D11::*, DirectWrite::*, Dxgi::{Common::*, *}}, Media::MediaFoundation::*, System::{Com::*, SystemInformation::GetLocalTime}}};

const HLSL: &str = include_str!("cenas.hlsl");
/// nome da cena e a cor que ela usa quando a pessoa nao escolheu outra
pub const CENAS: [(&str, &str); 6] = [("seda", "#5B6CFF"), ("aurora", "#2BE0A0"), ("ondas", "#3E8BFF"), ("chuva", "#4FA8FF"), ("estrelas", "#7C6BFF"), ("fogo", "#FF7A2A")];

#[repr(C)] #[derive(Clone, Copy, Default)] struct Consts { res: [f32; 2], t: f32, amp: f32, cor: [f32; 3], escuro: f32, rel: [f32; 4], tem: f32, nada: [f32; 3] }

#[implement(IMFMediaEngineNotify)] struct Notas(Arc<AtomicU32>); // 1 = tem quadro, 2.. = erro
impl IMFMediaEngineNotify_Impl for Notas_Impl { fn EventNotify(&self, ev: u32, a: usize, _: u32) -> Result<()> { if ev == MF_MEDIA_ENGINE_EVENT_ERROR.0 as u32 { self.0.store(10 + a as u32, Ordering::SeqCst); } else if ev == MF_MEDIA_ENGINE_EVENT_LOADEDDATA.0 as u32 { self.0.store(1, Ordering::SeqCst); } Ok(()) } }

struct Filme { olhou: std::cell::Cell<Instant>, pulo: std::cell::Cell<(f64, u32)>, m: IMFMediaEngine, estado: Arc<AtomicU32>, tex: ID3D11Texture2D, w: u32, h: u32, encaixe: String }

pub struct Palco {
    dev: ID3D11Device, ctx: ID3D11DeviceContext, tela: Option<IDXGISwapChain1>, alvo: ID3D11RenderTargetView, w: u32, h: u32,
    vs: ID3D11VertexShader, cena: Option<ID3D11PixelShader>, junta: ID3D11PixelShader, am: ID3D11SamplerState, cb: ID3D11Buffer,
    ctex: ID3D11Texture2D, crtv: ID3D11RenderTargetView, csrv: ID3D11ShaderResourceView, cw: u32, ch: u32,
    filme: Option<Filme>, rel: Option<(ID3D11ShaderResourceView, [f32; 4])>, rel_de: (u16, String), k: Kv, cor: [f32; 3], t: f32, antes: Instant, amp: f32, sujo: bool, desenhou: bool,
}

unsafe fn compila(ent: &str, alvo: PCSTR) -> Result<ID3DBlob> {
    let (mut b, mut e) = (None, None); let ent = format!("{ent}\0");
    let r = D3DCompile(HLSL.as_ptr() as *const _, HLSL.len(), None, None, None, PCSTR(ent.as_ptr()), alvo, D3DCOMPILE_OPTIMIZATION_LEVEL3, 0, &mut b, Some(&mut e));
    if let Err(x) = r { let m = e.map(|e| String::from_utf8_lossy(bytes(&e)).to_string()).unwrap_or_default(); return Err(Error::new(x.code(), format!("cena {ent}: {m}"))); }
    b.ok_or_else(|| E_FAIL.into())
}
unsafe fn bytes(b: &ID3DBlob) -> &[u8] { std::slice::from_raw_parts(b.GetBufferPointer() as *const u8, b.GetBufferSize()) }

unsafe fn textura(d: &ID3D11Device, w: u32, h: u32) -> Result<(ID3D11Texture2D, ID3D11RenderTargetView, ID3D11ShaderResourceView)> {
    let (mut t, mut r, mut s) = (None, None, None);
    d.CreateTexture2D(&D3D11_TEXTURE2D_DESC { Width: w, Height: h, MipLevels: 1, ArraySize: 1, Format: DXGI_FORMAT_B8G8R8A8_UNORM, SampleDesc: DXGI_SAMPLE_DESC { Count: 1, Quality: 0 }, Usage: D3D11_USAGE_DEFAULT, BindFlags: (D3D11_BIND_RENDER_TARGET | D3D11_BIND_SHADER_RESOURCE).0 as u32, ..Default::default() }, None, Some(&mut t))?;
    let t = t.ok_or(E_FAIL)?; d.CreateRenderTargetView(&t, None, Some(&mut r))?; d.CreateShaderResourceView(&t, None, Some(&mut s))?; Ok((t, r.ok_or(E_FAIL)?, s.ok_or(E_FAIL)?))
}

impl Palco {
    pub unsafe fn novo(janela: HWND, w: u32, h: u32, tipo: &str, alvo: &str, k: &Kv) -> Result<Palco> {
        let (mut dev, mut ctx) = (None, None);
        for d in [D3D_DRIVER_TYPE_HARDWARE, D3D_DRIVER_TYPE_WARP] { if D3D11CreateDevice(None, d, None, D3D11_CREATE_DEVICE_BGRA_SUPPORT | D3D11_CREATE_DEVICE_VIDEO_SUPPORT, Some(&[D3D_FEATURE_LEVEL_11_0]), D3D11_SDK_VERSION, Some(&mut dev), None, Some(&mut ctx)).is_ok() { break; } }
        let (dev, ctx): (ID3D11Device, ID3D11DeviceContext) = (dev.ok_or_else(|| Error::new(E_FAIL, "a placa de vídeo não tem DirectX 11"))?, ctx.ok_or(E_FAIL)?);
        let (tela, alvo_v) = if janela.is_invalid() { (None, textura(&dev, w, h)?.1) } else {
            let f: IDXGIFactory2 = CreateDXGIFactory1()?;
            let s = f.CreateSwapChainForHwnd(&dev, janela, &DXGI_SWAP_CHAIN_DESC1 { Width: w, Height: h, Format: DXGI_FORMAT_B8G8R8A8_UNORM, SampleDesc: DXGI_SAMPLE_DESC { Count: 1, Quality: 0 }, BufferUsage: DXGI_USAGE_RENDER_TARGET_OUTPUT, BufferCount: 2, SwapEffect: DXGI_SWAP_EFFECT_FLIP_DISCARD, AlphaMode: DXGI_ALPHA_MODE_IGNORE, ..Default::default() }, None, None)?;
            let _ = f.MakeWindowAssociation(janela, DXGI_MWA_NO_ALT_ENTER); let b: ID3D11Texture2D = s.GetBuffer(0)?; let mut r = None; dev.CreateRenderTargetView(&b, None, Some(&mut r))?; (Some(s), r.ok_or(E_FAIL)?)
        };
        // a cena e calculada menor e esticada: quase nao da para ver e gasta bem menos. O relogio continua nitido.
        let teto = match k.val("qualidade", "media") { "alta" => 1440, "leve" => 540, _ => 810 }; let parada = tipo == "imagem"; let f = if tipo == "video" || parada { 1.0 } else { (teto as f32 / h as f32).min(1.0) }; let (cw, ch) = (((w as f32 * f) as u32).max(16), ((h as f32 * f) as u32).max(16));
        let (ctex, crtv, csrv) = textura(&dev, cw, ch)?;
        let b = compila("vs", s!("vs_5_0"))?; let mut vs = None; dev.CreateVertexShader(bytes(&b), None, Some(&mut vs))?;
        let ps = |n: &str| -> Result<ID3D11PixelShader> { let b = compila(n, s!("ps_5_0"))?; let mut p = None; dev.CreatePixelShader(bytes(&b), None, Some(&mut p))?; p.ok_or_else(|| E_FAIL.into()) };
        let nome = CENAS.iter().find(|x| x.0 == alvo).map(|x| x.0).unwrap_or("seda"); let cena = if tipo == "video" || parada { None } else { Some(ps(&format!("cena_{nome}"))?) }; let junta = ps("cena_junta")?;
        let (mut am, mut cb) = (None, None); dev.CreateSamplerState(&D3D11_SAMPLER_DESC { Filter: D3D11_FILTER_MIN_MAG_MIP_LINEAR, AddressU: D3D11_TEXTURE_ADDRESS_CLAMP, AddressV: D3D11_TEXTURE_ADDRESS_CLAMP, AddressW: D3D11_TEXTURE_ADDRESS_CLAMP, MaxLOD: f32::MAX, ..Default::default() }, Some(&mut am))?;
        dev.CreateBuffer(&D3D11_BUFFER_DESC { ByteWidth: std::mem::size_of::<Consts>() as u32, Usage: D3D11_USAGE_DEFAULT, BindFlags: D3D11_BIND_CONSTANT_BUFFER.0 as u32, ..Default::default() }, None, Some(&mut cb))?;
        if parada { imagem(&ctx, &ctex, alvo, cw, ch, k)?; }
        let filme = if tipo == "video" { Some(filme(&dev, alvo, &ctex, k)?) } else { None };
        let mut s = Palco { dev, ctx, tela, alvo: alvo_v, w, h, vs: vs.ok_or(E_FAIL)?, cena, junta, am: am.ok_or(E_FAIL)?, cb: cb.ok_or(E_FAIL)?, ctex, crtv, csrv, cw, ch, filme, rel: None, rel_de: (99, String::new()), k: k.clone(), cor: [0.0; 3], t: 40.0, antes: Instant::now(), amp: 0.0, sujo: true, desenhou: false };
        s.ajustar(k); Ok(s)
    }

    pub unsafe fn ajustar(&mut self, k: &Kv) {
        self.k = k.clone(); let def = CENAS.iter().find(|x| x.0 == k.val("alvo", "")).map(|x| x.1).unwrap_or("#5B6CFF"); self.cor = hex(k.val("cena_cor", "")).or_else(|| hex(def)).unwrap_or([0.4, 0.4, 1.0]); self.sujo = true;
        if let Some(f) = &mut self.filme { som_do_filme(&f.m, k); if k.val("inicio", "").is_empty() { let _ = f.m.SetPlaybackRate(k.num("ritmo", 100.0, 25.0, 200.0) as f64 / 100.0); } f.encaixe = k.val("encaixe", "cobrir").into(); }
    }
    pub fn sujar(&mut self) { self.sujo = true; }
    pub unsafe fn pausar(&mut self, para: bool) { self.antes = Instant::now(); if let Some(f) = &self.filme { let _ = if para { f.m.Pause() } else { f.m.Play() }; } if para { if let Ok(d) = self.dev.cast::<IDXGIDevice3>() { self.ctx.ClearState(); d.Trim(); } } }
    pub fn pronto(&self) -> bool { self.desenhou }
    pub fn erro(&self) -> Option<String> { let e = self.filme.as_ref()?.estado.load(Ordering::SeqCst); if e < 10 { return None; } Some(match e - 10 { 3 => "o vídeo está estragado ou o Windows não tem o codec dele. Tente um MP4 (H.264)", 4 => "não consegui abrir o vídeo. Veja se o arquivo ainda está no lugar ou tente um MP4 (H.264)", _ => "o vídeo parou de tocar" }.into()) }

    unsafe fn passe(&self, alvo: &ID3D11RenderTargetView, w: u32, h: u32, ps: &ID3D11PixelShader, srv: &[Option<ID3D11ShaderResourceView>]) {
        let c = &self.ctx; c.OMSetRenderTargets(Some(&[Some(alvo.clone())]), None); c.RSSetViewports(Some(&[D3D11_VIEWPORT { Width: w as f32, Height: h as f32, MaxDepth: 1.0, ..Default::default() }]));
        c.IASetPrimitiveTopology(D3D_PRIMITIVE_TOPOLOGY_TRIANGLELIST); c.VSSetShader(&self.vs, None); c.PSSetShader(ps, None); c.PSSetConstantBuffers(0, Some(&[Some(self.cb.clone())])); c.PSSetSamplers(0, Some(&[Some(self.am.clone())])); c.PSSetShaderResources(0, Some(srv)); c.Draw(3, 0); c.PSSetShaderResources(0, Some(&[None, None]));
    }
    pub unsafe fn quadro(&mut self, som: f32) -> Result<()> {
        let dt = self.antes.elapsed().as_secs_f32().min(0.2); self.antes = Instant::now(); self.t += dt * self.k.num("ritmo", 100.0, 25.0, 200.0) / 100.0; self.amp += (som - self.amp) * 0.25;
        let novo = match &self.filme { Some(f) => { f.junto(&self.k); f.quadro()? } None => self.cena.is_some() || !self.desenhou }; self.relogio()?; if !novo && !self.sujo { return Ok(()); } if novo { self.desenhou = true; } self.sujo = false;
        let mut c = Consts { res: [self.cw as f32, self.ch as f32], t: self.t, amp: self.amp, cor: self.cor, escuro: self.k.num("escurecer", 0.0, 0.0, 80.0) / 100.0, ..Default::default() }; if let Some((_, r)) = &self.rel { c.rel = *r; c.tem = 1.0; }
        self.ctx.UpdateSubresource(&self.cb, 0, None, &c as *const _ as *const _, 0, 0);
        if let Some(p) = &self.cena { self.passe(&self.crtv, self.cw, self.ch, p, &[]); }
        self.passe(&self.alvo, self.w, self.h, &self.junta, &[Some(self.csrv.clone()), self.rel.as_ref().map(|x| x.0.clone())]);
        if let Some(s) = &self.tela { s.Present(0, DXGI_PRESENT(0)).ok()?; } Ok(())
    }

    /// Numeros de ponta redonda, da mesma tabela do ui/relogio.js. Devolve o desenho, a largura e a grossura; esc = tamanho de 1 unidade.
    unsafe fn numeros(f: &ID2D1Factory, t: &str, peso: f32, alto: f32, fixo: bool, esc: f32) -> Result<(ID2D1PathGeometry, f32, f32)> {
        let js = include_str!("../ui/relogio.js"); let tab = js.split_once("DIG = `").and_then(|x| x.1.split_once('`')).map(|x| x.0).unwrap_or("");
        let s = 5.0 + (peso - 200.0) * 17.0 / 700.0; let (kx, ky) = ((100.0 - s) / 100.0 * 1.2, (100.0 * alto - s) / 100.0); let mut x = s / 2.0; let g = f.CreatePathGeometry()?; let k = g.Open()?; let mut aberto = false;
        for ch in t.chars() {
            let Some(l) = tab.lines().map(str::trim).find(|l| l.starts_with(ch)) else { continue }; let c: Vec<&str> = l.split('|').collect(); let larg: f32 = c[1].parse().unwrap_or(50.0); let cel = if fixo && ch != ':' { 54.0 } else { larg }; let dx = x + (cel - larg) / 2.0 * kx;
            let mut it = c[2].split(' ').peekable(); while let Some(op) = it.next() {
                let mut pts = vec![]; while let Some(a) = it.peek().and_then(|v| v.parse::<f32>().ok()) { it.next(); let b = it.next().and_then(|v| v.parse::<f32>().ok()).unwrap_or(0.0); pts.push(D2D_POINT_2F { x: (a * kx + dx) * esc, y: (b * ky + s / 2.0) * esc }); }
                match op { "M" => { if aberto { k.EndFigure(D2D1_FIGURE_END_OPEN); } k.BeginFigure(pts[0], D2D1_FIGURE_BEGIN_HOLLOW); aberto = true; } "L" => k.AddLine(pts[0]), "C" => k.AddBezier(&D2D1_BEZIER_SEGMENT { point1: pts[0], point2: pts[1], point3: pts[2] }), _ => { k.EndFigure(D2D1_FIGURE_END_CLOSED); aberto = false; } }
            }
            if aberto { k.EndFigure(D2D1_FIGURE_END_OPEN); aberto = false; } x += cel * kx + s + 9.0;
        }
        k.Close()?; Ok((g, (x - 9.0 - s / 2.0) * esc, s * esc))
    }
    // ---------- relogio: desenhado uma vez por minuto (ou por segundo, se a pessoa quiser os segundos) ----------
    // as medidas sao as mesmas do ui/relogio.js: u e 1% da altura da tela
    unsafe fn relogio(&mut self) -> Result<()> {
        let k = &self.k; let h = GetLocalTime(); let seg = k.val("relogio_seg", "0") == "1"; let marca = (h.wMinute * 60 + if seg { h.wSecond } else { 0 }, k.0.iter().filter(|x| x.0.starts_with("relogio")).map(|x| format!("{}={};", x.0, x.1)).collect::<String>());
        if marca == self.rel_de { return Ok(()); } let estilo = match k.val("relogio", "lado") { "tema" | "" => "lado", x => x }.to_string(); if estilo == "nao" { self.rel_de = marca; self.sujo = true; self.rel = None; return Ok(()); }
        const DIA: [&str; 7] = ["Domingo", "Segunda-feira", "Terça-feira", "Quarta-feira", "Quinta-feira", "Sexta-feira", "Sábado"]; const MES: [&str; 12] = ["janeiro", "fevereiro", "março", "abril", "maio", "junho", "julho", "agosto", "setembro", "outubro", "novembro", "dezembro"];
        let u = self.h as f32 / 100.0 * k.num("relogio_tam", 100.0, 40.0, 200.0) / 100.0; let branco = [1.0f32; 3]; let (tinta, base) = (hex(k.val("relogio_cor", "")).unwrap_or(branco), hex(k.val("relogio_base", "")).unwrap_or(branco)); let opac = k.num("relogio_opac", 100.0, 15.0, 100.0) / 100.0; let peso = k.num("relogio_peso", 700.0, 200.0, 900.0) as i32; let com_sombra = k.val("relogio_sombra", "1") != "0"; let com_data = k.val("relogio_data", "1") != "0"; let fonte = w(match k.val("relogio_fonte", "") { "" | "iOS" => "Segoe UI", x => x }); let redonda = matches!(k.val("relogio_fonte", ""), "" | "iOS"); let vidro = k.val("relogio_vidro", "0") == "1"; let esticado = if redonda { k.num("relogio_alto", 100.0, 100.0, 220.0) / 100.0 } else { 1.0 };
        let (dia, data) = (DIA[h.wDayOfWeek as usize % 7].to_string(), format!("{} de {}", h.wDay, MES[(h.wMonth as usize + 11) % 12])); let hora = if k.val("relogio_12", "0") == "1" { format!("{}", (h.wHour + 11) % 12 + 1) } else { format!("{:02}", h.wHour) }; let (min, s) = (format!("{:02}", h.wMinute), format!("{:02}", h.wSecond));
        // cada linha: texto, tamanho, peso, cor, altura que ocupa, espaco antes, recuo
        type L = (String, f32, i32, [f32; 3], f32, f32, f32); let g = |t: String, z: f32, c: [f32; 3]| -> L { (t, z * u, peso, c, if redonda { z * u * (0.72 * esticado + 0.18) } else { z * u * 0.9 }, 0.0, 0.0) }; let inteira = |antes: f32| -> L { (format!("{dia}, {data}"), 2.8 * u, 600, base, 2.8 * u, antes * u, 0.0) }; let mut ls: Vec<L> = vec![]; let disco = if estilo == "ponteiros" { 32.0 * u } else { 0.0 };
        match estilo.as_str() {
            "linha" | "baixo" => { let t = g(if seg { format!("{hora}:{min}:{s}") } else { format!("{hora}:{min}") }, 20.0, tinta); if estilo == "linha" { if com_data { ls.push(inteira(0.0)); } ls.push((t.0, t.1, t.2, t.3, t.4, if com_data { 0.2 * u } else { 0.0 }, 0.0)); } else { ls.push(t); if com_data { ls.push(inteira(0.6)); } } }
            "ponteiros" => if com_data { ls.push(inteira(2.2)); },
            _ => { ls.push(g(hora, 17.0, base)); ls.push(g(min, 17.0, tinta)); if seg { ls.push(g(s, 17.0, base)); } if com_data { ls.push((dia, 2.7 * u, 700, base, 2.7 * u * 1.35, 2.6 * u, 0.6 * u)); ls.push((data, 2.1 * u, 600, base, 2.1 * u * 1.35, 0.0, 0.6 * u)); } }
        }
        let dw: IDWriteFactory = DWriteCreateFactory(DWRITE_FACTORY_TYPE_SHARED)?; let borda = 2.4 * u; let (mut larg, mut alt) = (disco, disco); let mut prontas = vec![]; let mut grandes = vec![]; let f: ID2D1Factory = D2D1CreateFactory(D2D1_FACTORY_TYPE_SINGLE_THREADED, None)?; let red = f.CreateStrokeStyle(&D2D1_STROKE_STYLE_PROPERTIES { startCap: D2D1_CAP_STYLE_ROUND, endCap: D2D1_CAP_STYLE_ROUND, lineJoin: D2D1_LINE_JOIN_ROUND, miterLimit: 1.0, ..Default::default() }, None)?;
        for (t, z, ps, c, a, antes, rec) in &ls {
            if redonda && *z > u * 6.0 { let (g, lw, gr) = Self::numeros(&f, t, peso as f32, esticado, seg, 0.0072 * z)?; alt += antes; grandes.push((g, *c, lw, alt + 0.09 * z, gr)); alt += a; larg = larg.max(lw); continue; }
            let ft = dw.CreateTextFormat(p(&fonte), None, DWRITE_FONT_WEIGHT(*ps), DWRITE_FONT_STYLE_NORMAL, DWRITE_FONT_STRETCH_NORMAL, *z, w!("pt-BR"))?; ft.SetWordWrapping(DWRITE_WORD_WRAPPING_NO_WRAP)?; let t: Vec<u16> = t.encode_utf16().collect(); let l = dw.CreateTextLayout(&t, &ft, 100_000.0, 10_000.0)?;
            if *z > u * 6.0 { let _ = l.cast::<IDWriteTextLayout1>().map(|l| l.SetCharacterSpacing(0.0, -z * 0.045, 0.0, DWRITE_TEXT_RANGE { startPosition: 0, length: t.len() as u32 })); }
            let mut m = DWRITE_TEXT_METRICS::default(); l.GetMetrics(&mut m)?; alt += antes; prontas.push((l, *c, m.width + rec, alt + (a - m.height) / 2.0, *rec)); alt += a; larg = larg.max(m.width + rec);
        }
        let (tw, th) = (((larg + borda * 2.0).ceil().min(self.w as f32)).max(8.0) as u32, ((alt + borda * 2.0).ceil().min(self.h as f32)).max(8.0) as u32); let (tex, _, srv) = textura(&self.dev, tw, th)?;
        let rt = f.CreateDxgiSurfaceRenderTarget(&tex.cast::<IDXGISurface>()?, &D2D1_RENDER_TARGET_PROPERTIES { pixelFormat: D2D1_PIXEL_FORMAT { format: DXGI_FORMAT_B8G8R8A8_UNORM, alphaMode: D2D1_ALPHA_MODE_PREMULTIPLIED }, dpiX: 96.0, dpiY: 96.0, ..Default::default() })?; rt.SetTextAntialiasMode(D2D1_TEXT_ANTIALIAS_MODE_GRAYSCALE);
        let pinc = |c: [f32; 3], a: f32| rt.CreateSolidColorBrush(&D2D1_COLOR_F { r: c[0], g: c[1], b: c[2], a: a * opac }, None); let sombra = pinc([0.0; 3], 0.035)?;
        rt.BeginDraw(); rt.Clear(Some(&D2D1_COLOR_F::default()));
        for (l, c, lw, y, rec) in &prontas {
            let x = borda + if estilo == "lado" { *rec } else { (larg - lw) / 2.0 }; let o = |dx: f32, dy: f32| D2D_POINT_2F { x: x + dx, y: borda + y + dy };
            if com_sombra { for r in [0.25f32, 0.55, 0.95] { for i in 0..10 { let a = i as f32 * 0.628; rt.DrawTextLayout(o(a.cos() * u * r, a.sin() * u * r + u * 0.12), l, &sombra, D2D1_DRAW_TEXT_OPTIONS_NONE); } } } rt.DrawTextLayout(o(0.0, 0.0), l, &pinc(*c, 1.0)?, D2D1_DRAW_TEXT_OPTIONS_NONE);
        }
        let luz = |y1: f32, y2: f32| -> Result<ID2D1LinearGradientBrush> { let c = |p: f32, a: f32| D2D1_GRADIENT_STOP { position: p, color: D2D1_COLOR_F { r: 1.0, g: 1.0, b: 1.0, a: a * opac } }; let st = rt.CreateGradientStopCollection(&[c(0.0, 0.95), c(0.5, 0.4), c(1.0, 0.85)], D2D1_GAMMA_2_2, D2D1_EXTEND_MODE_CLAMP)?; rt.CreateLinearGradientBrush(&D2D1_LINEAR_GRADIENT_BRUSH_PROPERTIES { startPoint: D2D_POINT_2F { x: 0.0, y: y1 }, endPoint: D2D_POINT_2F { x: 0.0, y: y2 } }, None, &st) };
        let leva = |x: f32, y: f32| rt.SetTransform(&windows::Foundation::Numerics::Matrix3x2 { M11: 1.0, M12: 0.0, M21: 0.0, M22: 1.0, M31: x, M32: y });
        for (g, c, lw, y, gr) in &grandes {
            leva(borda + if estilo == "lado" { 0.0 } else { (larg - lw) / 2.0 }, borda + y); if com_sombra { for i in 1..6 { rt.DrawGeometry(g, &pinc([0.0; 3], if vidro { 0.022 } else { 0.045 })?, gr + i as f32 * 0.55 * u, &red); } } rt.DrawGeometry(g, &pinc(*c, if vidro { 0.42 } else { 1.0 })?, *gr, &red);
            if vidro { let fora = f.CreatePathGeometry()?; let k = fora.Open()?; g.Widen(gr * 0.94, &red, None, 0.1, &k)?; k.Close()?; let so = f.CreatePathGeometry()?; let k = so.Open()?; fora.Outline(None, 0.1, &k)?; k.Close()?; let b = so.GetBounds(None)?; rt.DrawGeometry(&so, &luz(b.top, b.bottom)?, gr * 0.06, None); }
        }
        leva(0.0, 0.0);
        if disco > 0.0 {
            // mostrador do widget Relogio: disco, 12 numeros, ponteiros de ponta redonda
            let (cx, cy, e) = (borda + larg / 2.0, borda + disco / 2.0, disco / 100.0); let claro = base[0] * 0.3 + base[1] * 0.59 + base[2] * 0.11 > 0.5; let tin = if vidro || !claro { branco } else { [0.043, 0.043, 0.051] }; let dest = pinc(hex(k.val("relogio_cor", "")).unwrap_or([1.0, 0.584, 0.0]), 1.0)?; let (cheio, fraco, forte) = (pinc(tin, 1.0)?, pinc(tin, 0.3)?, pinc(tin, 0.9)?);
            let bola = |r: f32| D2D1_ELLIPSE { point: D2D_POINT_2F { x: cx, y: cy }, radiusX: r * e, radiusY: r * e }; if com_sombra { for i in 1..7 { rt.FillEllipse(&bola(50.0 + i as f32 * 0.9), &pinc([0.0; 3], if vidro { 0.02 } else { 0.05 })?); } } rt.FillEllipse(&bola(50.0), &pinc(base, if vidro { 0.26 } else { 1.0 })?); if vidro { rt.DrawEllipse(&bola(49.6), &luz(cy - disco / 2.0, cy + disco / 2.0)?, 0.8 * e, None); }
            let risco = |a: f32, r1: f32, r2: f32, g: f32, b: &ID2D1SolidColorBrush| { let (sn, cs) = a.to_radians().sin_cos(); let pt = |r: f32| D2D_POINT_2F { x: cx + sn * r * e, y: cy - cs * r * e }; rt.DrawLine(pt(r1), pt(r2), b, g * e, &red); }; for i in 0..60 { risco(i as f32 * 6.0, 45.4, 47.4, 0.7, if i % 5 == 0 { &forte } else { &fraco }); }
            for i in 1..13 { let z = 0.083 * e; let (g, lw, gr) = Self::numeros(&f, &i.to_string(), 400.0 + (peso as f32 - 200.0) * 0.5, 1.0, false, z)?; let (sn, cs) = (i as f32 * 30.0).to_radians().sin_cos(); leva(cx + sn * 37.5 * e - lw / 2.0, cy - cs * 37.5 * e - 50.0 * z); rt.DrawGeometry(&g, &cheio, gr, &red); } leva(0.0, 0.0);
            let mi = h.wMinute as f32; for (a, r) in [((h.wHour % 12) as f32 * 30.0 + mi / 2.0, 25.0), (mi * 6.0, 41.0)] { risco(a, 0.0, 9.0, 1.6, &cheio); risco(a, 9.0, r, 4.2, &cheio); } rt.FillEllipse(&bola(2.5), &cheio); if seg { risco(h.wSecond as f32 * 6.0, -8.0, 45.0, 0.9, &dest); } rt.FillEllipse(&bola(1.6), &dest);
        }
        rt.EndDraw(None, None)?;
        // o lugar e do meio do relogio; a borda da sombra nao conta
        let (fw, fh, bx, by) = (tw as f32 / self.w as f32, th as f32 / self.h as f32, borda / self.w as f32, borda / self.h as f32); let (vw, vh) = (fw - bx * 2.0, fh - by * 2.0); let alto = estilo == "linha" || estilo == "baixo"; let livre = !k.val("relogio_x", "").is_empty() && !k.val("relogio_y", "").is_empty();
        let (x, y) = if livre { (k.num("relogio_x", 50.0, 0.0, 100.0) / 100.0, k.num("relogio_y", 50.0, 0.0, 100.0) / 100.0) } else { (match match k.val("relogio_pos", "") { "" | "livre" => if alto { "centro" } else { "esq" }, x => x } { "dir" => 0.964 - vw / 2.0, "centro" => 0.5, _ => 0.036 + vw / 2.0 }, if alto { 0.09 + vh / 2.0 } else { 0.5 }) };
        let dentro = |v: f32, t: f32| if t >= 1.0 { 0.5 } else { v.clamp(t / 2.0, 1.0 - t / 2.0) }; let r = [dentro(x, vw) - fw / 2.0, dentro(y, vh) - fh / 2.0, fw, fh]; self.rel = Some((srv, r)); self.rel_de = marca; self.sujo = true; Ok(())
    }
    /// A cena sem o relogio, num BMP.
    pub unsafe fn fotografar(&self, f: &Path) -> Result<()> {
        let mut d = D3D11_TEXTURE2D_DESC::default(); self.ctex.GetDesc(&mut d); d.Usage = D3D11_USAGE_STAGING; d.BindFlags = 0; d.CPUAccessFlags = D3D11_CPU_ACCESS_READ.0 as u32; d.MiscFlags = 0; let mut t = None; self.dev.CreateTexture2D(&d, None, Some(&mut t))?; let t = t.ok_or(E_FAIL)?; self.ctx.CopyResource(&t, &self.ctex);
        let mut m = D3D11_MAPPED_SUBRESOURCE::default(); self.ctx.Map(&t, 0, D3D11_MAP_READ, 0, Some(&mut m))?; let (w, h) = (self.cw as usize, self.ch as usize); let passo = (w * 3 + 3) & !3; let mut b = Vec::with_capacity(54 + passo * h);
        b.extend(b"BM"); for v in [(54 + passo * h) as u32, 0, 54, 40, w as u32, h as u32, 1 | 24 << 16, 0, (passo * h) as u32, 2835, 2835, 0, 0] { b.extend(v.to_le_bytes()); }
        for y in (0..h).rev() { let l = std::slice::from_raw_parts((m.pData as *const u8).add(y * m.RowPitch as usize), w * 4); for x in l.chunks_exact(4) { b.extend(&x[..3]); } b.resize(b.len() + passo - w * 3, 0); }
        self.ctx.Unmap(&t, 0); std::fs::write(f, b).map_err(|e| Error::new(E_FAIL, e.to_string()))
    }
}
impl Drop for Palco { fn drop(&mut self) { if let Some(f) = &self.filme { unsafe { let _ = f.m.Shutdown(); } } } }

// ---------- video ----------
unsafe fn som_do_filme(m: &IMFMediaEngine, k: &Kv) { let v = k.num("som", 0.0, 0.0, 100.0); let _ = m.SetMuted(v < 1.0); let _ = m.SetVolume(v as f64 / 100.0); }
unsafe fn filme(dev: &ID3D11Device, alvo: &str, tex: &ID3D11Texture2D, k: &Kv) -> Result<Filme> {
    if !Path::new(alvo).exists() { return Err(Error::new(E_FAIL, "o vídeo não está mais nesse lugar")); }
    let _ = dev.cast::<ID3D11Multithread>()?.SetMultithreadProtected(true); MFStartup(MF_VERSION, MFSTARTUP_FULL)?;
    let (mut tk, mut dm) = (0, None); MFCreateDXGIDeviceManager(&mut tk, &mut dm)?; let dm = dm.ok_or(E_FAIL)?; dm.ResetDevice(dev, tk)?;
    let estado = Arc::new(AtomicU32::new(0)); let nt: IMFMediaEngineNotify = Notas(estado.clone()).into(); let mut at = None; MFCreateAttributes(&mut at, 3)?; let at = at.ok_or(E_FAIL)?;
    at.SetUnknown(&MF_MEDIA_ENGINE_CALLBACK, &nt)?; at.SetUnknown(&MF_MEDIA_ENGINE_DXGI_MANAGER, &dm)?; at.SetUINT32(&MF_MEDIA_ENGINE_VIDEO_OUTPUT_FORMAT, DXGI_FORMAT_B8G8R8A8_UNORM.0 as u32)?;
    let f: IMFMediaEngineClassFactory = CoCreateInstance(&CLSID_MFMediaEngineClassFactory, None, CLSCTX_ALL)?; let m = f.CreateInstance(0, &at)?;
    som_do_filme(&m, k); m.SetLoop(true)?; m.SetAutoPlay(true)?; m.SetSource(&BSTR::from(alvo))?; m.Play()?; let mut d = D3D11_TEXTURE2D_DESC::default(); tex.GetDesc(&mut d);
    Ok(Filme { olhou: std::cell::Cell::new(Instant::now()), pulo: std::cell::Cell::new((0.12, 0)), m, estado, tex: tex.clone(), w: d.Width, h: d.Height, encaixe: String::new() })
}
/// Uma foto, no mesmo tamanho da tela e com o mesmo encaixe do video.
unsafe fn imagem(ctx: &ID3D11DeviceContext, tex: &ID3D11Texture2D, alvo: &str, w: u32, h: u32, k: &Kv) -> Result<()> {
    let f: IWICImagingFactory = CoCreateInstance(&CLSID_WICImagingFactory, None, CLSCTX_ALL)?; let q = f.CreateDecoderFromFilename(p(&w_(alvo)), None, GENERIC_READ, WICDecodeMetadataCacheOnDemand)?.GetFrame(0)?; let (mut iw, mut ih) = (0, 0); q.GetSize(&mut iw, &mut ih)?;
    let (ex, ey) = (w as f32 / iw.max(1) as f32, h as f32 / ih.max(1) as f32); let (ex, ey) = match k.val("encaixe", "cobrir") { "esticar" => (ex, ey), "caber" => (ex.min(ey), ex.min(ey)), _ => (ex.max(ey), ex.max(ey)) }; let (nw, nh) = (((iw as f32 * ex).round() as u32).max(1), ((ih as f32 * ey).round() as u32).max(1));
    let c = f.CreateFormatConverter()?; c.Initialize(&q, &GUID_WICPixelFormat32bppBGRA, WICBitmapDitherTypeNone, None, 0.0, WICBitmapPaletteTypeCustom)?; let z = f.CreateBitmapScaler()?; z.Initialize(&c, nw, nh, WICBitmapInterpolationModeFant)?;
    let (cw, ch) = (nw.min(w), nh.min(h)); let r = WICRect { X: ((nw - cw) / 2) as i32, Y: ((nh - ch) / 2) as i32, Width: cw as i32, Height: ch as i32 }; let mut d = vec![0u8; (cw * ch * 4) as usize]; z.CopyPixels(&r, cw * 4, &mut d)?;
    let (x, y) = ((w - cw) / 2, (h - ch) / 2); let mut tudo = vec![0u8; (w * h * 4) as usize]; for l in 0..ch as usize { let o = ((y as usize + l) * w as usize + x as usize) * 4; tudo[o..o + cw as usize * 4].copy_from_slice(&d[l * cw as usize * 4..(l + 1) * cw as usize * 4]); }
    ctx.UpdateSubresource(tex, 0, None, tudo.as_ptr() as *const _, w * 4, 0); Ok(())
}
fn w_(s: &str) -> Vec<u16> { crate::comum::w(s) }
impl Filme {
    /// Mantem o video no mesmo ponto da musica. Depois de encostar ele anda sozinho; so pula de novo se a musica pular.
    unsafe fn junto(&self, k: &Kv) {
        let Ok(ini) = k.val("inicio", "").parse::<f64>() else { return }; if self.estado.load(Ordering::SeqCst) != 1 || self.olhou.get().elapsed().as_millis() < 500 || self.m.IsSeeking().as_bool() { return; } self.olhou.set(Instant::now());
        let dur = self.m.GetDuration(); if !dur.is_finite() || dur < 1.0 { return; } let agora = std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).map(|x| x.as_secs_f64()).unwrap_or(0.0);
        let mut d = (agora - ini / 1000.0).rem_euclid(dur) - self.m.GetCurrentTime(); if d > dur / 2.0 { d -= dur; } else if d < -dur / 2.0 { d += dur; }
        if teste() { let _ = std::fs::write(dados().join("junto.txt"), format!("{} {d:.2}", texto(&dados().join("junto.txt")))); }
        // o pulo tambem leva um tempo, que muda de video para video: mede quanto e ja conta com ele no proximo
        let (mut folga, vezes) = self.pulo.get(); if vezes > 0 && d.abs() < 4.0 { folga = (folga + d).clamp(0.0, 4.0); }
        if d.abs() > if vezes < 4 { 0.09 } else { 0.6 } { let _ = self.m.SetCurrentTime((agora - ini / 1000.0 + folga).rem_euclid(dur)); self.pulo.set((folga, if d.abs() > 4.0 { 1 } else { vezes + 1 })); } else if vezes > 0 { self.pulo.set((folga, if vezes < 4 { 0 } else { 4 })); }
    }
    unsafe fn quadro(&self) -> Result<bool> {
        if self.estado.load(Ordering::SeqCst) != 1 { return Ok(false); } // OnVideoStreamTick devolve S_FALSE quando nao ha quadro novo
        let mut pts = 0i64; if (Interface::vtable(&self.m).OnVideoStreamTick)(self.m.as_raw(), &mut pts) != S_OK { return Ok(false); }
        let (mut vw, mut vh) = (0, 0); self.m.GetNativeVideoSize(Some(&mut vw), Some(&mut vh))?; let (tw, th) = (self.w as f32, self.h as f32); let (va, ta) = (vw.max(1) as f32 / vh.max(1) as f32, tw / th);
        let (mut o, mut d) = (MFVideoNormalizedRect { left: 0.0, top: 0.0, right: 1.0, bottom: 1.0 }, RECT { left: 0, top: 0, right: self.w as i32, bottom: self.h as i32 });
        match self.encaixe.as_str() {
            "esticar" => {}
            "caber" => if va > ta { let h = (tw / va) as i32; d.top = (self.h as i32 - h) / 2; d.bottom = d.top + h; } else { let w = (th * va) as i32; d.left = (self.w as i32 - w) / 2; d.right = d.left + w; },
            _ => if va > ta { let s = (1.0 - ta / va) / 2.0; o.left = s; o.right = 1.0 - s; } else { let s = (1.0 - va / ta) / 2.0; o.top = s; o.bottom = 1.0 - s; },
        }
        self.m.TransferVideoFrame(&self.tex, Some(&o), &d, Some(&MFARGB { rgbBlue: 0, rgbGreen: 0, rgbRed: 0, rgbAlpha: 255 }))?; Ok(true)
    }
}

pub unsafe fn foto(cena: &str, f: &Path, w: u32, h: u32) -> Result<()> { let k = Kv(vec![("qualidade".into(), "alta".into()), ("relogio".into(), "nao".into()), ("alvo".into(), cena.into())]); let mut p = Palco::novo(HWND::default(), w, h, "cena", cena, &k)?; p.t = 47.0; p.quadro(0.0)?; p.fotografar(f) }
