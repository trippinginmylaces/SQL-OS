// A musica que esta tocando agora, perguntada ao proprio Windows. Nada e gravado nem sai do PC.
use crate::{comum::json, mini::b64};
use windows::{Media::Control::*, Storage::Streams::*, Win32::System::Com::*};

fn ler() -> windows::core::Result<Option<(String, String, Option<IRandomAccessStreamReference>)>> {
    let g = GlobalSystemMediaTransportControlsSessionManager::RequestAsync()?.get()?; let mut melhor = None;
    let mut todas: Vec<_> = g.GetCurrentSession().into_iter().collect(); if let Ok(l) = g.GetSessions() { todas.extend(l); }
    for s in todas {
        let toca = s.GetPlaybackInfo().and_then(|x| x.PlaybackStatus()).map(|x| x == GlobalSystemMediaTransportControlsSessionPlaybackStatus::Playing).unwrap_or(false); if melhor.is_some() && !toca { continue; }
        let Ok(p) = s.TryGetMediaPropertiesAsync().and_then(|x| x.get()) else { continue }; let t = p.Title()?.to_string(); if t.is_empty() { continue; }
        melhor = Some((t, p.Artist()?.to_string(), p.Thumbnail().ok())); if toca { break; }
    }
    Ok(melhor)
}
fn capa(r: &IRandomAccessStreamReference) -> windows::core::Result<String> {
    let s = r.OpenReadAsync()?.get()?; let n = s.Size()? as u32; if n == 0 || n > 4_000_000 { return Ok(String::new()); } let d = DataReader::CreateDataReader(&s)?; d.LoadAsync(n)?.get()?; let mut b = vec![0u8; n as usize]; d.ReadBytes(&mut b)?;
    Ok(format!("data:{};base64,{}", if b.starts_with(&[0x89, b'P']) { "image/png" } else { "image/jpeg" }, b64(&b)))
}
/// tem = a musica que a tela ja mostra; a capa so vai quando ela muda.
pub fn agora(tem: &str) -> String {
    let tem = tem.to_string();
    std::thread::spawn(move || {
        unsafe { let _ = CoInitializeEx(None, COINIT_MULTITHREADED); }
        match ler() { Ok(Some((t, a, c))) => { let k = format!("{t}|{a}"); if k == tem { "{}".into() } else { format!("{{\"toca\":{{\"k\":{},\"t\":{},\"a\":{},\"capa\":{}}}}}", json(&k), json(&t), json(&a), json(&c.and_then(|c| capa(&c).ok()).unwrap_or_default())) } } _ if tem.is_empty() => "{}".into(), _ => "{\"toca\":0}".into() }
    }).join().unwrap_or("{}".into())
}
