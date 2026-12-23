// Quanto o fundo animado esta gastando agora: o motor e, se houver pagina, os processos do WebView2 dele.
use std::time::Instant;
use windows::Win32::{Foundation::{CloseHandle, FILETIME}, System::{Diagnostics::ToolHelp::*, ProcessStatus::*, Threading::*}};

#[derive(Default)] pub struct Uso { antes: Option<(Instant, u64)> }
impl Uso {
    pub fn medir(&mut self) -> String {
        unsafe {
            let mut todos = vec![]; if let Ok(s) = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0) { let mut e = PROCESSENTRY32W { dwSize: std::mem::size_of::<PROCESSENTRY32W>() as u32, ..Default::default() }; let mut ok = Process32FirstW(s, &mut e).is_ok(); while ok { let n = e.szExeFile.iter().position(|x| *x == 0).unwrap_or(0); todos.push((e.th32ProcessID, e.th32ParentProcessID, String::from_utf16_lossy(&e.szExeFile[..n]).to_lowercase())); ok = Process32NextW(s, &mut e).is_ok(); } let _ = CloseHandle(s); }
            let mut ids: Vec<u32> = todos.iter().filter(|x| x.2 == "sqlos-fundo.exe").map(|x| x.0).collect(); let mut i = 0; while i < ids.len() { let p = ids[i]; for t in &todos { if t.1 == p && t.2 == "msedgewebview2.exe" && !ids.contains(&t.0) { ids.push(t.0); } } i += 1; }
            let (mut mem, mut cpu) = (0u64, 0u64); for id in &ids { if let Ok(h) = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, *id) {
                let mut m = PROCESS_MEMORY_COUNTERS_EX::default(); if K32GetProcessMemoryInfo(h, &mut m as *mut _ as *mut PROCESS_MEMORY_COUNTERS, std::mem::size_of_val(&m) as u32).as_bool() { mem += m.PrivateUsage as u64; }
                let (mut a, mut b, mut k, mut u) = (FILETIME::default(), FILETIME::default(), FILETIME::default(), FILETIME::default()); if GetProcessTimes(h, &mut a, &mut b, &mut k, &mut u).is_ok() { for f in [k, u] { cpu += (f.dwHighDateTime as u64) << 32 | f.dwLowDateTime as u64; } } let _ = CloseHandle(h); } }
            let agora = Instant::now(); let n = std::thread::available_parallelism().map(|x| x.get()).unwrap_or(1) as f64; let pct = match self.antes { Some((t, c)) if cpu >= c => (cpu - c) as f64 / 1e7 / agora.duration_since(t).as_secs_f64().max(0.1) / n * 100.0, _ => 0.0 }; self.antes = Some((agora, cpu));
            format!("{{\"uso\":{{\"vivo\":{},\"mb\":{},\"cpu\":{:.1}}}}}", !ids.is_empty(), mem / 1048576, pct)
        }
    }
}
