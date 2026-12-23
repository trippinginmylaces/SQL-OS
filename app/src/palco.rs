// Desenho na placa de video: cenas (cenas.hlsl), video (Media Foundation, decodificado pela placa) e o relogio.
use crate::comum::*;
use std::{path::Path, sync::{atomic::{AtomicU32, Ordering}, Arc}, time::Instant};
use windows::{core::*, Win32::{Foundation::*, Graphics::{Direct2D::{Common::*, *}, Direct3D::{Fxc::*, *}, Direct3D11::*, DirectWrite::*, Dxgi::{Common::*, *}}, Media::MediaFoundation::*, System::{Com::*, SystemInformation::GetLocalTime}}};

const HLSL: &str = include_str!("cenas.hlsl");
/// nome da cena e a cor que ela usa quando a pessoa nao escolheu outra
pub const CENAS: [(&str, &str); 6] = [("seda", "#5B6CFF"), ("aurora", "#2BE0A0"), ("ondas", "#3E8BFF"), ("chuva", "#4FA8FF"), ("estrelas", "#7C6BFF"), ("fogo", "#FF7A2A")];

#[repr(C)] #[derive(Clone, Copy, Default)] struct Consts { res: [f32; 2], t: f32, amp: f32, cor: [f32; 3], escuro: f32, rel: [f32; 4], tem: f32, nada: [f32; 3] }

#[implement(IMFMediaEngineNotify)] struct Notas(Arc<AtomicU32>); // 1 = tem quadro, 2.. = erro
impl IMFMediaEngineNotify_Impl for Notas_Impl { fn EventNotify(&self, ev: u32, a: usize, _: u32) -> Result<()> { if ev == MF_MEDIA_ENGINE_EVENT_ERROR.0 as u32 { self.0.store(10 + a as u32, Ordering::SeqCst); } else if ev == MF_MEDIA_ENGINE_EVENT_LOADEDDATA.0 as u32 { self.0.store(1, Ordering::SeqCst); } Ok(()) } }

struct Filme { m: IMFMediaEngine, estado: Arc<AtomicU32>, tex: ID3D11Texture2D, w: u32, h: u32, encaixe: String }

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
        let teto = match k.val("qualidade", "media") { "alta" => 1440, "leve" => 540, _ => 810 }; let f = if tipo == "video" { 1.0 } else { (teto as f32 / h as f32).min(1.0) }; let (cw, ch) = (((w as f32 * f) as u32).max(16), ((h as f32 * f) as u32).max(16));
        let (ctex, crtv, csrv) = textura(&dev, cw, ch)?;
        let b = compila("vs", s!("vs_5_0"))?; let mut vs = None; dev.CreateVertexShader(bytes(&b), None, Some(&mut vs))?;
        let ps = |n: &str| -> Result<ID3D11PixelShader> { let b = compila(n, s!("ps_5_0"))?; let mut p = None; dev.CreatePixelShader(bytes(&b), None, Some(&mut p))?; p.ok_or_else(|| E_FAIL.into()) };
        let nome = CENAS.iter().find(|x| x.0 == alvo).map(|x| x.0).unwrap_or("seda"); let cena = if tipo == "video" { None } else { Some(ps(&format!("cena_{nome}"))?) }; let junta = ps("cena_junta")?;
        let (mut am, mut cb) = (None, None); dev.CreateSamplerState(&D3D11_SAMPLER_DESC { Filter: D3D11_FILTER_MIN_MAG_MIP_LINEAR, AddressU: D3D11_TEXTURE_ADDRESS_CLAMP, AddressV: D3D11_TEXTURE_ADDRESS_CLAMP, AddressW: D3D11_TEXTURE_ADDRESS_CLAMP, MaxLOD: f32::MAX, ..Default::default() }, Some(&mut am))?;
        dev.CreateBuffer(&D3D11_BUFFER_DESC { ByteWidth: std::mem::size_of::<Consts>() as u32, Usage: D3D11_USAGE_DEFAULT, BindFlags: D3D11_BIND_CONSTANT_BUFFER.0 as u32, ..Default::default() }, None, Some(&mut cb))?;
        let filme = if tipo == "video" { Some(filme(&dev, alvo, &ctex, k)?) } else { None };
        let mut s = Palco { dev, ctx, tela, alvo: alvo_v, w, h, vs: vs.ok_or(E_FAIL)?, cena, junta, am: am.ok_or(E_FAIL)?, cb: cb.ok_or(E_FAIL)?, ctex, crtv, csrv, cw, ch, filme, rel: None, rel_de: (99, String::new()), k: k.clone(), cor: [0.0; 3], t: 40.0, antes: Instant::now(), amp: 0.0, sujo: true, desenhou: false };
        s.ajustar(k); Ok(s)
    }

    pub unsafe fn ajustar(&mut self, k: &Kv) {
        self.k = k.clone(); let def = CENAS.iter().find(|x| x.0 == k.val("alvo", "")).map(|x| x.1).unwrap_or("#5B6CFF"); self.cor = hex(k.val("cena_cor", "")).or_else(|| hex(def)).unwrap_or([0.4, 0.4, 1.0]); self.sujo = true;
        if let Some(f) = &mut self.filme { som_do_filme(&f.m, k); let _ = f.m.SetPlaybackRate(k.num("ritmo", 100.0, 25.0, 200.0) as f64 / 100.0); f.encaixe = k.val("encaixe", "cobrir").into(); }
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
        let novo = match &self.filme { Some(f) => f.quadro()?, None => true }; self.relogio()?; if !novo && !self.sujo { return Ok(()); } if novo { self.desenhou = true; } self.sujo = false;
        let mut c = Consts { res: [self.cw as f32, self.ch as f32], t: self.t, amp: self.amp, cor: self.cor, escuro: self.k.num("escurecer", 0.0, 0.0, 80.0) / 100.0, ..Default::default() }; if let Some((_, r)) = &self.rel { c.rel = *r; c.tem = 1.0; }
        self.ctx.UpdateSubresource(&self.cb, 0, None, &c as *const _ as *const _, 0, 0);
        if let Some(p) = &self.cena { self.passe(&self.crtv, self.cw, self.ch, p, &[]); }
        self.passe(&self.alvo, self.w, self.h, &self.junta, &[Some(self.csrv.clone()), self.rel.as_ref().map(|x| x.0.clone())]);
        if let Some(s) = &self.tela { s.Present(0, DXGI_PRESENT(0)).ok()?; } Ok(())
    }

    // ---------- relogio: desenhado uma vez por minuto ----------
    unsafe fn relogio(&mut self) -> Result<()> {
        let h = GetLocalTime(); let estilo = self.k.val("relogio", "lado").to_string(); let marca = (h.wMinute, format!("{estilo}|{}|{}|{}", self.k.val("relogio_cor", "#FFFFFF"), self.k.val("relogio_tam", "100"), self.k.val("relogio_pos", "esq")));
        if marca == self.rel_de { return Ok(()); } self.rel_de = marca; self.sujo = true; self.rel = None; if estilo == "nao" { return Ok(()); }
        const DIA: [&str; 7] = ["Domingo", "Segunda-feira", "Terça-feira", "Quarta-feira", "Quinta-feira", "Sexta-feira", "Sábado"]; const MES: [&str; 12] = ["janeiro", "fevereiro", "março", "abril", "maio", "junho", "julho", "agosto", "setembro", "outubro", "novembro", "dezembro"];
        let u = self.h as f32 / 100.0 * self.k.num("relogio_tam", 100.0, 50.0, 160.0) / 100.0; let cor = hex(self.k.val("relogio_cor", "#FFFFFF")).unwrap_or([1.0; 3]); let (dia, data) = (DIA[h.wDayOfWeek as usize % 7], format!("{} de {}", h.wDay, MES[(h.wMonth as usize + 11) % 12]));
        let linha = estilo == "linha"; let (lw, lh) = if linha { (u * 64.0, u * 27.0) } else { (u * 34.0, u * 46.0) }; let (tw, th) = ((lw.min(self.w as f32)) as u32, (lh.min(self.h as f32)) as u32);
        let (tex, _, srv) = textura(&self.dev, tw, th)?; let f: ID2D1Factory = D2D1CreateFactory(D2D1_FACTORY_TYPE_SINGLE_THREADED, None)?; let dw: IDWriteFactory = DWriteCreateFactory(DWRITE_FACTORY_TYPE_SHARED)?;
        let rt = f.CreateDxgiSurfaceRenderTarget(&tex.cast::<IDXGISurface>()?, &D2D1_RENDER_TARGET_PROPERTIES { pixelFormat: D2D1_PIXEL_FORMAT { format: DXGI_FORMAT_B8G8R8A8_UNORM, alphaMode: D2D1_ALPHA_MODE_PREMULTIPLIED }, dpiX: 96.0, dpiY: 96.0, ..Default::default() })?; rt.SetTextAntialiasMode(D2D1_TEXT_ANTIALIAS_MODE_GRAYSCALE);
        let pinc = |r: f32, g: f32, b: f32, a: f32| rt.CreateSolidColorBrush(&D2D1_COLOR_F { r, g, b, a }, None); let (tinta, branco, sombra) = (pinc(cor[0], cor[1], cor[2], 1.0)?, pinc(1.0, 1.0, 1.0, 1.0)?, pinc(0.0, 0.0, 0.0, 0.035)?);
        let texto = |s: &str, z: f32, peso: i32, y: f32, tinta: &ID2D1SolidColorBrush| -> Result<()> {
            let ft = dw.CreateTextFormat(w!("Segoe UI"), None, DWRITE_FONT_WEIGHT(peso), DWRITE_FONT_STYLE_NORMAL, DWRITE_FONT_STRETCH_NORMAL, z, w!("pt-BR"))?; if linha { ft.SetTextAlignment(DWRITE_TEXT_ALIGNMENT_CENTER)?; } ft.SetWordWrapping(DWRITE_WORD_WRAPPING_NO_WRAP)?;
            let t: Vec<u16> = s.encode_utf16().collect(); let l = dw.CreateTextLayout(&t, &ft, tw as f32 - u * 3.0, th as f32)?; let _ = l.cast::<IDWriteTextLayout1>().map(|l| l.SetCharacterSpacing(0.0, if z > u * 6.0 { -z * 0.045 } else { 0.0 }, 0.0, DWRITE_TEXT_RANGE { startPosition: 0, length: t.len() as u32 }));
            let o = |dx: f32, dy: f32| D2D_POINT_2F { x: u * 1.5 + dx, y: y + dy };
            for r in [0.25f32, 0.55, 0.95] { for i in 0..10 { let a = i as f32 * 0.628; rt.DrawTextLayout(o(a.cos() * u * r, a.sin() * u * r + u * 0.12), &l, &sombra, D2D1_DRAW_TEXT_OPTIONS_NONE); } }
            rt.DrawTextLayout(o(0.0, 0.0), &l, tinta, D2D1_DRAW_TEXT_OPTIONS_NONE); Ok(())
        };
        rt.BeginDraw(); rt.Clear(Some(&D2D1_COLOR_F::default()));
        if linha { texto(&format!("{dia}, {data}"), u * 2.9, 600, u * 1.2, &branco)?; texto(&format!("{:02}:{:02}", h.wHour, h.wMinute), u * 16.5, 700, u * 2.2, &tinta)?; }
        else { texto(&format!("{:02}", h.wHour), u * 17.0, 700, -u * 3.0, &branco)?; texto(&format!("{:02}", h.wMinute), u * 17.0, 700, u * 12.3, &tinta)?; texto(dia, u * 2.7, 700, u * 35.8, &branco)?; texto(&data, u * 2.1, 600, u * 39.6, &branco)?; }
        rt.EndDraw(None, None)?;
        let (fw, fh) = (tw as f32 / self.w as f32, th as f32 / self.h as f32); let px = match self.k.val("relogio_pos", "esq") { "dir" => 1.0 - fw - 0.02, "centro" => (1.0 - fw) / 2.0, _ => 0.03 }; let py = if linha { 0.085 } else { (1.0 - fh) / 2.0 }; self.rel = Some((srv, [px, py, fw, fh])); Ok(())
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
    Ok(Filme { m, estado, tex: tex.clone(), w: d.Width, h: d.Height, encaixe: String::new() })
}
impl Filme {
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
