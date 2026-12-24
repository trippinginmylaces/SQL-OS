// O que esta tocando e em que ponto, para o video do link andar junto. Vem do proprio Windows, nada e gravado.
use crate::comum::json;
use std::{sync::mpsc::{channel, Receiver, TryRecvError}, time::Duration};
use windows::{Media::Control::*, Win32::System::Com::*};

type Gerente = GlobalSystemMediaTransportControlsSessionManager;
fn ler(g: &Gerente) -> windows::core::Result<String> {
    let mut melhor = None;
    for s in g.GetSessions()? {
        // o som do proprio fundo nao conta
        let de = s.SourceAppUserModelId().map(|x| x.to_string().to_lowercase()).unwrap_or_default(); if de.contains("sqlos-fundo") || de.contains("webview2") { continue; }
        let toca = s.GetPlaybackInfo().and_then(|x| x.PlaybackStatus()).map(|x| x == GlobalSystemMediaTransportControlsSessionPlaybackStatus::Playing).unwrap_or(false);
        if toca { melhor = Some((s, true)); break; } if melhor.is_none() { melhor = Some((s, false)); }
    }
    let Some((s, toca)) = melhor else { return Ok("null".into()) };
    let p = s.TryGetMediaPropertiesAsync()?.get()?; let t = s.GetTimelineProperties()?; let seg = |x: windows::Foundation::TimeSpan| x.Duration as f64 / 1e7;
    let em = t.LastUpdatedTime()?.UniversalTime / 10_000 - 11_644_473_600_000;   // de 1601 para 1970, em milissegundos
    Ok(format!("{{\"t\":{},\"a\":{},\"toca\":{toca},\"pos\":{:.3},\"len\":{:.3},\"em\":{em}}}", json(&p.Title()?.to_string()), json(&p.Artist()?.to_string()), seg(t.Position()?), seg(t.EndTime()?) - seg(t.StartTime()?)))
}

pub struct Ritmo(Receiver<String>);
impl Ritmo {
    /// Pergunta fora da tela, umas duas vezes por segundo, enquanto alguem estiver ouvindo.
    pub fn novo() -> Ritmo {
        let (tx, rx) = channel(); std::thread::spawn(move || {
            unsafe { let _ = CoInitializeEx(None, COINIT_MULTITHREADED); } let mut g: Option<Gerente> = None; let mut antes = String::new();
            loop {
                if g.is_none() { g = Gerente::RequestAsync().and_then(|x| x.get()).ok(); }
                let j = match g.as_ref().map(ler) { Some(Ok(j)) => j, _ => { g = None; "null".into() } };
                if j != antes { antes = j.clone(); if tx.send(j).is_err() { return; } } else if tx.send(String::new()).is_err() { return; }
                std::thread::sleep(Duration::from_millis(450));
            }
        }); Ritmo(rx)
    }
    /// O recado mais novo, se algo mudou desde a ultima vez.
    pub fn novidade(&self) -> Option<String> { let mut u = None; loop { match self.0.try_recv() { Ok(x) => if !x.is_empty() { u = Some(x); }, Err(TryRecvError::Empty | TryRecvError::Disconnected) => return u } } }
}

/// O codigo do video num link do YouTube, e se ele e em pe (Shorts).
pub fn youtube(u: &str) -> Option<(String, bool)> {
    let r = u.trim().strip_prefix("https://").or_else(|| u.trim().strip_prefix("http://"))?; let (casa, resto) = r.split_once('/')?;
    let casa = casa.to_lowercase(); let casa = casa.trim_start_matches("www.").trim_start_matches("m.").trim_start_matches("music."); let (cam, perg) = resto.split_once('?').unwrap_or((resto, ""));
    let id = |s: &str| { let s: String = s.chars().take_while(|c| c.is_ascii_alphanumeric() || *c == '-' || *c == '_').collect(); (s.len() == 11).then_some(s) };
    match casa {
        "youtu.be" => id(cam).map(|x| (x, false)),
        "youtube.com" | "youtube-nocookie.com" => { if cam.trim_end_matches('/') == "watch" { return perg.split('#').next()?.split('&').find_map(|x| x.strip_prefix("v=")).and_then(id).map(|x| (x, false)); }
            let (a, b) = cam.split_once('/')?; if ["shorts", "embed", "live", "v"].contains(&a) { id(b).map(|x| (x, a == "shorts")) } else { None } }
        _ => None,
    }
}

#[cfg(test)] mod testes {
    use super::youtube;
    #[test] fn links() {
        let bom = |u: &str, alto: bool| assert_eq!(youtube(u), Some(("aB3_dE-6hI9".into(), alto)), "{u}");
        bom("https://youtu.be/aB3_dE-6hI9", false); bom("https://youtu.be/aB3_dE-6hI9?si=abc&t=10", false); bom("https://www.youtube.com/watch?v=aB3_dE-6hI9", false); bom("https://www.youtube.com/watch?list=RD1&v=aB3_dE-6hI9&index=2", false);
        bom("https://m.youtube.com/watch?v=aB3_dE-6hI9#x", false); bom("https://music.youtube.com/watch?v=aB3_dE-6hI9&si=1", false); bom("https://www.youtube.com/shorts/aB3_dE-6hI9?feature=share", true); bom("http://youtube.com/embed/aB3_dE-6hI9", false);
        for u in ["https://www.youtube.com/", "https://www.youtube.com/@canal", "https://www.youtube.com/watch?v=curto", "https://exemplo.com/watch?v=aB3_dE-6hI9", "https://youtube.com.golpe.com/watch?v=aB3_dE-6hI9", "C:\\a\\b.html", ""] { assert_eq!(youtube(u), None, "{u}"); }
    }
}
