// Memoria, processos, o que abre com o Windows, limpeza de arquivos e apps que vieram com o Windows.
// Nada aqui roda sozinho: a tela pede, e o que e do Windows, do antivirus ou de outra conta fica travado.
use crate::{comum::*, extras, win};
use std::{collections::{BTreeMap, HashMap, HashSet}, fs, os::windows::fs::MetadataExt, path::{Path, PathBuf}, time::{Duration, Instant, SystemTime}};
use windows::{core::*, ApplicationModel::Package, Management::Deployment::{DeploymentOptions, PackageManager}, Win32::{Foundation::*, Security::*, Storage::FileSystem::*, System::{Diagnostics::ToolHelp::*, ProcessStatus::*, RemoteDesktop::ProcessIdToSessionId, Threading::*}, UI::{Shell::*, WindowsAndMessaging::*}}};

// ---------- memoria ----------
#[link(name = "ntdll")] extern "system" { fn NtSetSystemInformation(c: i32, d: *const i32, n: u32) -> i32; }
fn livre() -> (u64, u64) { unsafe { let mut m: win::Mem = std::mem::zeroed(); m.tam = std::mem::size_of::<win::Mem>() as u32; win::GlobalMemoryStatusEx(&mut m); (m.total, m.resto[0]) } }
pub fn memoria() -> String {
    let (total, disp) = livre(); let mut i = PERFORMANCE_INFORMATION { cb: std::mem::size_of::<PERFORMANCE_INFORMATION>() as u32, ..Default::default() }; let cache = unsafe { if K32GetPerformanceInfo(&mut i, i.cb).as_bool() { (i.SystemCache * i.PageSize) as u64 } else { 0 } };
    format!("{{\"mem\":{{\"total\":{},\"disp\":{},\"cache\":{}}}}}", total >> 20, disp >> 20, (cache >> 20).min(disp >> 20))
}
/// Pede para cada programa devolver a memoria que nao esta usando agora. O da frente fica de fora para nao engasgar.
pub fn enxugar() -> u64 {
    let antes = livre().1; let mut frente = 0u32; unsafe { GetWindowThreadProcessId(GetForegroundWindow(), Some(&mut frente)); }
    let eu = std::process::id(); for (id, _, _) in processos() { if id < 8 || id == eu || id == frente { continue; } unsafe { if let Ok(h) = OpenProcess(PROCESS_SET_QUOTA | PROCESS_QUERY_LIMITED_INFORMATION, false, id) { let _ = K32EmptyWorkingSet(h); let _ = CloseHandle(h); } } }
    std::thread::sleep(Duration::from_millis(400)); livre().1.saturating_sub(antes) >> 20
}
/// So com administrador: grava as paginas alteradas e esvazia o cache de arquivos.
fn esvaziar_cache() -> std::result::Result<(), String> {
    unsafe {
        let mut t = HANDLE::default(); OpenProcessToken(GetCurrentProcess(), TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY, &mut t).map_err(|e| e.message())?; let mut l = LUID::default(); LookupPrivilegeValueW(None, w!("SeProfileSingleProcessPrivilege"), &mut l).map_err(|e| e.message())?;
        let tp = TOKEN_PRIVILEGES { PrivilegeCount: 1, Privileges: [LUID_AND_ATTRIBUTES { Luid: l, Attributes: SE_PRIVILEGE_ENABLED }] }; let _ = AdjustTokenPrivileges(t, false, Some(&tp), 0, None, None); let _ = CloseHandle(t);
        for c in [3i32, 4] { let r = NtSetSystemInformation(80, &c, 4); if r < 0 { return Err(format!("o Windows respondeu {r:#x}")); } } Ok(())
    }
}

// ---------- pedir administrador ----------
/// Abre este mesmo exe como administrador para uma tarefa so, e espera. A pergunta azul e do Windows.
pub fn admin(pasta: &Path, tarefa: &str) -> std::result::Result<(), String> {
    if unsafe { IsUserAnAdmin().as_bool() } { return rodar_admin(pasta, tarefa); }
    unsafe {
        let exe = w(&std::env::current_exe().map_err(|e| e.to_string())?.to_string_lossy()); let ar = w(&format!("--admin \"{tarefa}\" --pasta \"{}\"", pasta.to_string_lossy().trim_end_matches('\\')));
        let mut i = SHELLEXECUTEINFOW { cbSize: std::mem::size_of::<SHELLEXECUTEINFOW>() as u32, fMask: SEE_MASK_NOCLOSEPROCESS | SEE_MASK_NOASYNC, lpVerb: w!("runas"), lpFile: p(&exe), lpParameters: p(&ar), nShow: SW_HIDE.0, ..Default::default() };
        if ShellExecuteExW(&mut i).is_err() || i.hProcess.is_invalid() { return Err("o Windows não recebeu a permissão de administrador".into()); }
        WaitForSingleObject(i.hProcess, 60_000); let mut c = 1u32; let _ = GetExitCodeProcess(i.hProcess, &mut c); let _ = CloseHandle(i.hProcess); if c == 0 { Ok(()) } else { Err("uma parte não mudou".into()) }
    }
}
pub fn rodar_admin(pasta: &Path, t: &str) -> std::result::Result<(), String> {
    let v: Vec<&str> = t.splitn(3, ' ').collect();
    match v.as_slice() { ["memoria"] => esvaziar_cache(), ["extras", l, ids] => extras::como_admin(pasta, *l == "1", ids), ["inicio", l, id] => aprovar(id, *l == "1"), _ => Err("pedido desconhecido".into()) }
}

// ---------- processos ----------
fn processos() -> Vec<(u32, u32, String)> { unsafe { let mut v = vec![]; if let Ok(s) = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0) { let mut e = PROCESSENTRY32W { dwSize: std::mem::size_of::<PROCESSENTRY32W>() as u32, ..Default::default() }; let mut ok = Process32FirstW(s, &mut e).is_ok(); while ok { let n = e.szExeFile.iter().position(|x| *x == 0).unwrap_or(0); v.push((e.th32ProcessID, e.th32ParentProcessID, String::from_utf16_lossy(&e.szExeFile[..n]))); ok = Process32NextW(s, &mut e).is_ok(); } let _ = CloseHandle(s); } v } }
unsafe fn caminho(h: HANDLE) -> Option<String> { let mut b = [0u16; 1024]; let mut n = 1024u32; QueryFullProcessImageNameW(h, PROCESS_NAME_WIN32, PWSTR(b.as_mut_ptr()), &mut n).ok()?; Some(String::from_utf16_lossy(&b[..n as usize])) }
fn sessao(id: u32) -> u32 { unsafe { let mut s = 0; if ProcessIdToSessionId(id, &mut s).is_ok() { s } else { 0 } } }
/// Pasta do Windows, do antivirus, o motor do WebView2 (varios apps dividem) e o proprio SQL OS: nao da para parar por aqui.
fn travado(cam: &str) -> bool {
    let c = cam.to_lowercase(); let win = std::env::var("SystemRoot").unwrap_or("C:\\Windows".into()).to_lowercase(); let nosso = aqui().to_string_lossy().to_lowercase();
    c.starts_with(&format!("{win}\\")) || c.contains("\\windows defender") || c.ends_with("\\msedgewebview2.exe") || (!nosso.is_empty() && c.starts_with(&format!("{nosso}\\")))
}
fn com_janela() -> HashSet<u32> {
    unsafe extern "system" fn cada(h: HWND, l: LPARAM) -> BOOL { if IsWindowVisible(h).as_bool() && GetWindowTextLengthW(h) > 0 && GetWindow(h, GW_OWNER).map(|x| x.is_invalid()).unwrap_or(true) && GetWindowLongW(h, GWL_EXSTYLE) as u32 & WS_EX_TOOLWINDOW.0 == 0 { let mut id = 0; GetWindowThreadProcessId(h, Some(&mut id)); (*(l.0 as *mut HashSet<u32>)).insert(id); } true.into() }
    let mut s = HashSet::new(); unsafe { let _ = EnumWindows(Some(cada), LPARAM(&mut s as *mut _ as isize)); } s
}
fn nome_do(cam: &str) -> String {
    unsafe {
        let base = Path::new(cam).file_stem().map(|x| x.to_string_lossy().to_string()).unwrap_or_default(); let f = w(cam); let n = GetFileVersionInfoSizeW(p(&f), None); if n == 0 { return base; } let mut b = vec![0u8; n as usize]; if GetFileVersionInfoW(p(&f), 0, n, b.as_mut_ptr() as *mut _).is_err() { return base; }
        let (mut q, mut t) = (std::ptr::null_mut(), 0u32); if !VerQueryValueW(b.as_ptr() as *const _, w!("\\VarFileInfo\\Translation"), &mut q, &mut t).as_bool() || t < 4 { return base; } let l = std::slice::from_raw_parts(q as *const u16, 2);
        let c = w(&format!("\\StringFileInfo\\{:04x}{:04x}\\FileDescription", l[0], l[1])); if !VerQueryValueW(b.as_ptr() as *const _, p(&c), &mut q, &mut t).as_bool() || t < 2 { return base; }
        let s = String::from_utf16_lossy(std::slice::from_raw_parts(q as *const u16, t as usize)); let s = s.trim_matches(|c: char| c == '\0' || c.is_whitespace()); if s.is_empty() || s.len() > 60 { base } else { s.to_string() }
    }
}
#[repr(C)] #[derive(Default)] struct Conta { ex: PROCESS_MEMORY_COUNTERS_EX, privada: usize, compart: u64 }
unsafe fn gasto(h: HANDLE) -> (u64, u64) {
    let mut m = Conta::default(); let mut mem = 0; if K32GetProcessMemoryInfo(h, &mut m as *mut _ as *mut PROCESS_MEMORY_COUNTERS, std::mem::size_of::<Conta>() as u32).as_bool() { mem = m.privada as u64; } else if K32GetProcessMemoryInfo(h, &mut m as *mut _ as *mut PROCESS_MEMORY_COUNTERS, std::mem::size_of::<PROCESS_MEMORY_COUNTERS_EX>() as u32).as_bool() { mem = m.ex.WorkingSetSize as u64; }
    let mut f = [FILETIME::default(); 4]; let [a, b, k, u] = &mut f; let cpu = if GetProcessTimes(h, a, b, k, u).is_ok() { [f[2], f[3]].iter().map(|f| (f.dwHighDateTime as u64) << 32 | f.dwLowDateTime as u64).sum() } else { 0 }; (mem, cpu)
}
struct Grupo { mem: u64, cpu: u64, ids: Vec<u32>, janela: bool }
#[derive(Default)] pub struct Lista { antes: Option<(Instant, HashMap<u32, u64>)>, nomes: HashMap<String, String> }
impl Lista {
    pub fn medir(&mut self) -> String {
        let (minha, jan) = (sessao(std::process::id()), com_janela()); let mut g: BTreeMap<String, (String, Grupo)> = BTreeMap::new(); let mut cpus = HashMap::new(); let mut presos = 0;
        for (id, _, _) in processos() { if id < 8 { continue; } unsafe {
            let Ok(h) = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, id) else { presos += 1; continue }; let c = caminho(h); let mut crit = BOOL(0); let _ = IsProcessCritical(h, &mut crit); let (mem, cpu) = gasto(h); let _ = CloseHandle(h);
            let Some(c) = c.filter(|c| sessao(id) == minha && !crit.as_bool() && !travado(c)) else { presos += 1; continue };
            let antes = self.antes.as_ref().and_then(|x| x.1.get(&id)).copied().unwrap_or(cpu); cpus.insert(id, cpu); let e = &mut g.entry(c.to_lowercase()).or_insert((c, Grupo { mem: 0, cpu: 0, ids: vec![], janela: false })).1; e.mem += mem; e.cpu += cpu.saturating_sub(antes); e.ids.push(id); e.janela |= jan.contains(&id); } }
        let agora = Instant::now(); let seg = self.antes.as_ref().map(|x| agora.duration_since(x.0).as_secs_f64()).unwrap_or(0.0); let nuc = crate::motor::nucleos() as f64; self.antes = Some((agora, cpus));
        let mut v: Vec<_> = g.into_values().collect(); v.sort_by(|a, b| b.1.mem.cmp(&a.1.mem));
        let j: Vec<String> = v.iter().map(|(c, x)| { let n = self.nomes.entry(c.clone()).or_insert_with(|| nome_do(c)); let pct = if seg > 0.3 { x.cpu as f64 / 1e7 / seg / nuc * 100.0 } else { 0.0 }; format!("[{},{},{},{:.1},{},{}]", json(n), json(c), x.mem >> 20, pct, x.ids.len(), x.janela) }).collect();
        format!("{{\"procs\":[{}],\"presos\":{presos}}}", j.join(","))
    }
}
/// Primeiro pede para fechar, como clicar no X. So encerra na marra quem nao tem janela ou quando a pessoa mandou forcar.
pub fn parar(cam: &str, forcar: bool) -> std::result::Result<bool, String> {
    if travado(cam) { return Err("esse o Windows precisa".into()); }
    unsafe extern "system" fn cada(h: HWND, l: LPARAM) -> BOOL { let v = &*(l.0 as *const Vec<u32>); let mut id = 0; GetWindowThreadProcessId(h, Some(&mut id)); if v.contains(&id) && IsWindowVisible(h).as_bool() && GetWindow(h, GW_OWNER).map(|x| x.is_invalid()).unwrap_or(true) { let _ = PostMessageW(h, WM_CLOSE, WPARAM(0), LPARAM(0)); } true.into() }
    let minha = sessao(std::process::id());
    let vivos = || -> Vec<u32> { processos().iter().filter(|x| x.0 >= 8 && sessao(x.0) == minha).filter(|x| unsafe { OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, x.0).ok().map(|h| { let c = caminho(h); let _ = CloseHandle(h); c }).flatten().map(|c| c.eq_ignore_ascii_case(cam)).unwrap_or(false) }).map(|x| x.0).collect() };
    let ids = vivos(); if ids.is_empty() { return Ok(true); } let jan = com_janela();
    if !forcar && ids.iter().any(|i| jan.contains(i)) { unsafe { let _ = EnumWindows(Some(cada), LPARAM(&ids as *const _ as isize)); } for _ in 0..20 { std::thread::sleep(Duration::from_millis(200)); if vivos().is_empty() { return Ok(true); } } return Ok(false); }
    let mut negado = false; for id in ids { unsafe { match OpenProcess(PROCESS_TERMINATE | PROCESS_SYNCHRONIZE, false, id) { Ok(h) => { let _ = TerminateProcess(h, 1); WaitForSingleObject(h, 1500); let _ = CloseHandle(h); } Err(_) => negado = !vivos().is_empty() } } }
    if negado { Err("ele foi aberto como administrador, feche por ele mesmo".into()) } else { Ok(vivos().is_empty()) }
}

// ---------- o que abre com o Windows: o mesmo liga e desliga do Gerenciador de Tarefas ----------
const RUN: &str = r"Software\Microsoft\Windows\CurrentVersion\Run"; const RUN32: &str = r"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run"; const APR: &str = r"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved";
fn raiz(pc: bool) -> win::H { (if pc { 0x8000_0002u32 } else { 0x8000_0001 }) as i32 as isize as win::H }
/// (nome, bytes) de todos os valores de uma chave.
fn valores(pc: bool, chave: &str) -> Vec<(String, u32, Vec<u8>)> {
    use windows::Win32::System::Registry::*; let mut v = vec![]; unsafe { let mut k = HKEY::default(); if RegOpenKeyExW(HKEY(raiz(pc)), p(&w(chave)), 0, KEY_READ, &mut k) != ERROR_SUCCESS { return v; }
        for i in 0.. { let (mut n, mut z, mut t) = ([0u16; 512], 512u32, 0u32); let mut d = vec![0u8; 8192]; let mut q = 8192u32; let r = RegEnumValueW(k, i, PWSTR(n.as_mut_ptr()), &mut z, None, Some(&mut t), Some(d.as_mut_ptr()), Some(&mut q)); if r == ERROR_MORE_DATA { continue; } if r != ERROR_SUCCESS { break; } d.truncate(q as usize); v.push((String::from_utf16_lossy(&n[..z as usize]), t, d)); } let _ = RegCloseKey(k); } v
}
/// De uma linha de comando para o programa dela.
fn programa(c: &str) -> String { let c = c.trim(); if let Some(r) = c.strip_prefix('"') { return r.split('"').next().unwrap_or("").to_string(); } let b = c.to_lowercase(); match b.find(".exe") { Some(i) if b.is_char_boundary(i + 4) && c.is_char_boundary(i + 4) => c[..i + 4].to_string(), _ => c.split(' ').next().unwrap_or("").to_string() } }
fn pasta_inicio(pc: bool) -> PathBuf { PathBuf::from(std::env::var_os(if pc { "ProgramData" } else { "APPDATA" }).unwrap_or_default()).join(r"Microsoft\Windows\Start Menu\Programs\Startup") }
pub fn inicio() -> String {
    let apr: HashMap<String, bool> = [false, true].iter().flat_map(|pc| ["Run", "Run32", "StartupFolder"].iter().flat_map(move |s| valores(*pc, &format!(r"{APR}\{s}")).into_iter().map(move |(n, _, d)| (format!("{}/{s}/{n}", *pc as u8), d.first().map(|b| b & 1 == 0).unwrap_or(true))))).collect();
    let mut v = vec![]; let mut por = |id: String, nome: String, alvo: String, pc: bool| { let on = apr.get(&id).copied().unwrap_or(true); v.push(format!("[{},{},{},{on},{pc}]", json(&id), json(&nome), json(&alvo))); };
    for (pc, ch, s) in [(false, RUN, "Run"), (true, RUN, "Run"), (true, RUN32, "Run32")] { for (n, t, d) in valores(pc, ch) { if (t != 1 && t != 2) || n.is_empty() { continue; } let u: Vec<u16> = d.chunks_exact(2).map(|c| u16::from_le_bytes([c[0], c[1]])).take_while(|c| *c != 0).collect(); let a = crate::expandir(&programa(&String::from_utf16_lossy(&u))); let ex = Path::new(&a).exists(); por(format!("{}/{s}/{n}", pc as u8), if ex { let d = nome_do(&a); if d.is_empty() { n.clone() } else { d } } else { n.clone() }, if ex { a } else { String::new() }, pc); } }
    for pc in [false, true] { for e in fs::read_dir(pasta_inicio(pc)).into_iter().flatten().flatten() { let f = e.file_name().to_string_lossy().to_string(); if f.eq_ignore_ascii_case("desktop.ini") { continue; } por(format!("{}/StartupFolder/{f}", pc as u8), Path::new(&f).file_stem().map(|x| x.to_string_lossy().to_string()).unwrap_or(f.clone()), e.path().to_string_lossy().to_string(), pc); } }
    format!("{{\"inicio\":[{}]}}", v.join(","))
}
/// id = 0 ou 1 (PC todo) / Run, Run32 ou StartupFolder / nome. Nao apaga nada, so marca como desligado.
pub fn aprovar(id: &str, liga: bool) -> std::result::Result<(), String> {
    use windows::Win32::System::Registry::*; let c: Vec<&str> = id.splitn(3, '/').collect(); let [pc, s, n] = c.as_slice() else { return Err("pedido estranho".into()) }; if !["Run", "Run32", "StartupFolder"].contains(s) || n.is_empty() { return Err("pedido estranho".into()); }
    let mut d = [0u8; 12]; d[0] = if liga { 2 } else { 3 }; if !liga { let t = unsafe { windows::Win32::System::SystemInformation::GetSystemTimeAsFileTime() }; d[4..8].copy_from_slice(&t.dwLowDateTime.to_le_bytes()); d[8..].copy_from_slice(&t.dwHighDateTime.to_le_bytes()); }
    unsafe { let mut k = HKEY::default(); let r = RegCreateKeyExW(HKEY(raiz(*pc == "1")), p(&w(&format!(r"{APR}\{s}"))), 0, None, REG_OPTION_NON_VOLATILE, KEY_SET_VALUE, None, &mut k, None); if r != ERROR_SUCCESS { return Err(format!("registro: erro {}", r.0)); } let r = RegSetValueExW(k, p(&w(n)), 0, REG_BINARY, Some(&d)); let _ = RegCloseKey(k); if r == ERROR_SUCCESS { Ok(()) } else { Err(format!("registro: erro {}", r.0)) } }
}
pub fn mudar_inicio(pasta: &Path, id: &str, liga: bool) -> std::result::Result<(), String> { if id.contains('"') { return Err("nome com aspas".into()); } if id.starts_with("1/") { admin(pasta, &format!("inicio {} {id}", liga as u8)) } else { aprovar(id, liga) } }

// ---------- limpeza de arquivos ----------
fn local(p: &str) -> PathBuf { PathBuf::from(std::env::var_os("LOCALAPPDATA").unwrap_or_default()).join(p) }
/// (codigo, pastas, dias parado para poder apagar)
fn lixos() -> Vec<(&'static str, Vec<PathBuf>, u64)> { vec![("temp", vec![std::env::temp_dir()], 7), ("erros", vec![local("CrashDumps"), local(r"Microsoft\Windows\WER\ReportArchive"), local(r"Microsoft\Windows\WER\ReportQueue")], 0), ("video", vec![local("D3DSCache"), local(r"NVIDIA\DXCache"), local(r"NVIDIA\GLCache"), local(r"AMD\DxCache"), local(r"AMD\DxcCache")], 7)] }
/// Soma (ou apaga) so arquivos parados ha tantos dias. Nao entra em atalhos de pasta.
fn varrer(d: &[PathBuf], dias: u64, apaga: bool) -> u64 {
    let (mut total, mut fila) = (0, d.to_vec()); let Some(lim) = SystemTime::now().checked_sub(Duration::from_secs(dias * 86400)) else { return 0 };
    while let Some(d) = fila.pop() { if d.as_os_str().is_empty() || d.parent().is_none() { continue; } for e in fs::read_dir(d).into_iter().flatten().flatten() { let Ok(m) = fs::symlink_metadata(e.path()) else { continue }; if m.file_attributes() & 0x400 != 0 { continue; } if m.is_dir() { fila.push(e.path()); continue; }
        if matches!((m.modified(), m.created()), (Ok(a), Ok(b)) if a <= lim && b <= lim) && (!apaga || fs::remove_file(e.path()).is_ok()) { total += m.len(); } } } total
}
fn lixeira() -> u64 { unsafe { let mut i = SHQUERYRBINFO { cbSize: std::mem::size_of::<SHQUERYRBINFO>() as u32, ..Default::default() }; if SHQueryRecycleBinW(None, &mut i).is_ok() { i.i64Size.max(0) as u64 } else { 0 } } }
pub fn lixo() -> String { let mut v: Vec<String> = lixos().iter().map(|(n, d, k)| format!("[\"{n}\",{}]", varrer(d, *k, false) >> 10)).collect(); v.push(format!("[\"lixeira\",{}]", lixeira() >> 10)); format!("{{\"lixo\":[{}]}}", v.join(",")) }
pub fn limpar(quais: &[&str]) -> u64 { let mut t = 0; for (n, d, k) in lixos() { if quais.contains(&n) { t += varrer(&d, k, true); } } if quais.contains(&"lixeira") { let a = lixeira(); if a > 0 && unsafe { SHEmptyRecycleBinW(None, None, 7) }.is_ok() { t += a.saturating_sub(lixeira()); } } t }

// ---------- apps que vieram com o Windows (nome do pacote | nome | 1 = quase ninguem usa) ----------
const VIERAM: &[(&str, &str, u8)] = &[("Microsoft.549981C3F5F10", "Cortana", 1), ("Microsoft.Getstarted", "Dicas", 1), ("Microsoft.WindowsFeedbackHub", "Hub de Comentários", 1), ("Microsoft.Microsoft3DViewer", "Visualizador 3D", 1), ("Microsoft.Print3D", "Print 3D", 1), ("Microsoft.MSPaint", "Paint 3D", 1), ("Microsoft.MixedReality.Portal", "Portal de Realidade Misturada", 1), ("Microsoft.BingNews", "Notícias", 1), ("Microsoft.MicrosoftSolitaireCollection", "Paciência (Solitaire)", 1), ("Microsoft.WindowsMaps", "Mapas", 1), ("Microsoft.People", "Pessoas", 1), ("Microsoft.Wallet", "Pagamentos", 1), ("Microsoft.OneConnect", "Planos móveis", 1), ("Microsoft.SkypeApp", "Skype", 1), ("Microsoft.Messaging", "Mensagens", 1), ("Microsoft.Windows.DevHome", "Dev Home", 1), ("king.com.CandyCrushSaga", "Candy Crush Saga", 1), ("king.com.CandyCrushSodaSaga", "Candy Crush Soda", 1),
    ("Microsoft.BingWeather", "Clima", 0), ("Microsoft.MicrosoftOfficeHub", "Central do Office", 0), ("Microsoft.Office.OneNote", "OneNote do Windows 10", 0), ("microsoft.windowscommunicationsapps", "Email e Calendário", 0), ("Microsoft.OutlookForWindows", "Outlook novo", 0), ("Microsoft.YourPhone", "Vincular ao Celular", 0), ("Microsoft.ZuneMusic", "Groove / Reprodutor de Mídia", 0), ("Microsoft.ZuneVideo", "Filmes e TV", 0), ("Microsoft.XboxApp", "Xbox (antigo)", 0), ("Microsoft.GamingApp", "Xbox", 0), ("Clipchamp.Clipchamp", "Clipchamp", 0), ("MicrosoftTeams", "Teams pessoal", 0), ("MSTeams", "Teams", 0), ("Microsoft.Todos", "To Do", 0), ("Microsoft.PowerAutomateDesktop", "Power Automate", 0), ("Microsoft.Copilot", "Copilot", 0), ("MicrosoftCorporationII.MicrosoftFamily", "Family Safety", 0), ("MicrosoftCorporationII.QuickAssist", "Assistência Rápida", 0), ("Disney.37853FC22B2CE", "Disney+", 0), ("BytedancePte.Ltd.TikTok", "TikTok", 0), ("Facebook.Facebook", "Facebook", 0), ("Facebook.Instagram", "Instagram", 0)];
fn pacotes() -> Result<Vec<Package>> { let m = PackageManager::new()?; let i = m.FindPackagesByUserSecurityId(&HSTRING::new())?.First()?; let mut v = vec![]; while i.HasCurrent()? { let p = i.Current()?; if p.Id()?.Name().map(|n| VIERAM.iter().any(|x| n == x.0)).unwrap_or(false) { v.push(p); } i.MoveNext()?; } Ok(v) }
fn arq_fora(pasta: &Path) -> PathBuf { pasta.join("apps-removidos.txt") }
fn foras(pasta: &Path) -> Vec<(String, String)> { texto(&arq_fora(pasta)).lines().filter_map(|l| l.split_once('|')).map(|(a, b)| (a.to_string(), b.to_string())).collect() }
fn gravar_foras(pasta: &Path, v: &[(String, String)]) { let _ = gravar(&arq_fora(pasta), &v.iter().map(|(a, b)| format!("{a}|{b}\r\n")).collect::<String>()); }
pub fn vieram(pasta: &Path) -> String {
    let v = pacotes().unwrap_or_default(); let mut tem = vec![]; let mut j = vec![];
    for x in &VIERAM.iter().collect::<Vec<_>>() { for k in &v { let Ok(id) = k.Id() else { continue }; if id.Name().map(|n| n != x.0).unwrap_or(true) { continue; } let fam = id.FamilyName().unwrap_or_default().to_string(); let ico = k.GetAppListEntries().and_then(|l| l.GetAt(0)).and_then(|e| e.AppUserModelId()).map(|a| format!(r"shell:AppsFolder\{a}")).unwrap_or_default(); j.push(format!("[{},{},{},{}]", json(&fam), json(x.1), x.2, json(&ico))); tem.push(fam); } }
    let f: Vec<(String, String)> = foras(pasta).into_iter().filter(|(a, _)| !tem.contains(a)).collect(); format!("{{\"blo\":[{}],\"fora\":[{}]}}", j.join(","), f.iter().map(|(a, b)| format!("[{},{}]", json(a), json(b))).collect::<Vec<_>>().join(","))
}
/// Tira so da conta desta pessoa. Fica anotado para poder voltar.
pub fn remover(pasta: &Path, fams: &[&str]) -> (usize, Vec<String>) {
    let (mut n, mut falhou) = (0, vec![]); let mut f = foras(pasta); let Ok(m) = PackageManager::new() else { return (0, vec!["o Windows não respondeu".into()]) };
    for k in pacotes().unwrap_or_default() { let Ok(id) = k.Id() else { continue }; let fam = id.FamilyName().unwrap_or_default().to_string(); if !fams.contains(&fam.as_str()) { continue; } let nome = VIERAM.iter().find(|x| id.Name().map(|n| n == x.0).unwrap_or(false)).map(|x| x.1).unwrap_or("App").to_string();
        let r = id.FullName().and_then(|c| m.RemovePackageAsync(&c)).and_then(|o| o.get()).and_then(|r| r.ExtendedErrorCode()).map(|c| c.is_ok()).unwrap_or(false);
        if r { n += 1; f.retain(|x| x.0 != fam); f.push((fam, nome)); gravar_foras(pasta, &f); } else { falhou.push(nome); } }
    (n, falhou)
}
/// true = voltou na hora; false = a copia nao esta mais no PC e a Loja abriu na pagina dele.
pub fn devolver(pasta: &Path, fam: &str) -> bool {
    let mut f = foras(pasta); if !f.iter().any(|x| x.0 == fam) { return false; }
    let ok = PackageManager::new().and_then(|m| m.RegisterPackageByFamilyNameAndOptionalPackagesAsync(&HSTRING::from(fam), None, DeploymentOptions::None, None, None)).and_then(|o| o.get()).is_ok() && pacotes().unwrap_or_default().iter().any(|k| k.Id().and_then(|i| i.FamilyName()).map(|n| n == fam).unwrap_or(false));
    if ok { f.retain(|x| x.0 != fam); gravar_foras(pasta, &f); } else { unsafe { ShellExecuteW(None, w!("open"), p(&w(&format!("ms-windows-store://pdp/?PFN={fam}"))), None, None, SW_SHOWNORMAL); } } ok
}

#[cfg(test)]
mod testes {
    use super::*;
    #[test] fn linhas_de_comando() { for (a, b) in [(r#""C:\Um App\a.exe" --x"#, r"C:\Um App\a.exe"), (r"C:\Um App\a.exe -x", r"C:\Um App\a.exe"), ("rundll32 x", "rundll32")] { assert_eq!(programa(a), b); } }
    #[test] fn limpa_so_o_velho() {
        let d = std::env::temp_dir().join("sqlos-teste-limpa"); let _ = fs::remove_dir_all(&d); fs::create_dir_all(d.join("sub")).unwrap(); fs::write(d.join("novo.txt"), "12345").unwrap(); fs::write(d.join("sub").join("outro.txt"), "123").unwrap();
        assert_eq!(varrer(&[d.clone()], 7, false), 0); assert_eq!(varrer(&[d.clone()], 7, true), 0); assert!(d.join("novo.txt").exists()); std::thread::sleep(Duration::from_millis(30));
        assert_eq!(varrer(&[d.clone()], 0, false), 8); assert!(d.join("novo.txt").exists(), "medir nao apaga"); assert_eq!(varrer(&[d.clone()], 0, true), 8); assert!(!d.join("novo.txt").exists()); assert_eq!(varrer(&[PathBuf::new(), PathBuf::from("C:\\")], 0, false), 0, "raiz e vazio nunca"); let _ = fs::remove_dir_all(&d);
    }
    #[test] fn trava_o_windows() { assert!(travado(r"C:\Windows\explorer.exe") && travado(r"c:\windows\System32\lsass.exe") && travado(r"C:\ProgramData\Microsoft\Windows Defender\Platform\1\MsMpEng.exe") && travado(r"C:\Program Files (x86)\Microsoft\EdgeWebView\Application\1\msedgewebview2.exe")); assert!(!travado(r"C:\Jogos\jogo.exe")); assert!(parar(r"C:\Windows\explorer.exe", true).is_err()); }
    #[test] fn para_so_o_alvo() {
        // copia propria do ping, para nao encostar em nada da pessoa
        let d = std::env::temp_dir().join("sqlos-teste-para"); let _ = fs::create_dir_all(&d); let a = d.join("alvo-sqlos.exe"); let b = d.join("outro-sqlos.exe"); for x in [&a, &b] { fs::copy(extras::sistema("ping.exe"), x).unwrap(); }
        let abre = |x: &PathBuf| std::process::Command::new(x).args(["-n", "60", "127.0.0.1"]).stdout(std::process::Stdio::null()).spawn().unwrap(); let (mut x, mut y, mut z) = (abre(&a), abre(&a), abre(&b)); std::thread::sleep(Duration::from_millis(500));
        let l = Lista::default().medir(); assert!(l.contains("alvo-sqlos.exe") && l.contains("outro-sqlos.exe"), "aparece na lista"); assert!(!l.to_lowercase().contains("\\\\windows\\\\explorer.exe"));
        assert_eq!(parar(&a.to_string_lossy(), false), Ok(true)); assert!(x.try_wait().unwrap().is_some() && y.try_wait().unwrap().is_some()); assert!(z.try_wait().unwrap().is_none(), "o outro continua"); let _ = z.kill(); let _ = z.wait(); std::thread::sleep(Duration::from_millis(200)); let _ = fs::remove_dir_all(&d);
    }
    #[test] fn inicio_vai_e_volta() { aprovar("0/Run/SQLOS-Teste", false).unwrap(); let v = |b: u8| valores(false, &format!(r"{APR}\Run")).iter().any(|x| x.0 == "SQLOS-Teste" && x.2.len() == 12 && x.2[0] == b); assert!(v(3)); aprovar("0/Run/SQLOS-Teste", true).unwrap(); assert!(v(2)); assert!(aprovar("0/Outra/x", false).is_err()); crate::motor::gravar(&format!(r"{APR}\Run"), "SQLOS-Teste", "-", "").unwrap(); assert!(!v(2)); }
    #[test] fn listas_abrem() { let d = std::env::temp_dir(); println!("{}", memoria()); println!("{}", inicio()); println!("{}", lixo()); println!("{}", vieram(&d)); println!("{}", extras::lista(&d)); let mut l = Lista::default(); l.medir(); std::thread::sleep(Duration::from_millis(600)); println!("{}", l.medir()); }
}
