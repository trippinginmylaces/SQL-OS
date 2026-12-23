// Mede so o volume do que esta tocando (um numero de 0 a 1). Nao grava nem escuta o som.
use windows::Win32::{Media::Audio::{Endpoints::IAudioMeterInformation, *}, System::Com::*};
pub struct Medidor(IAudioMeterInformation);
impl Medidor {
    pub fn novo() -> Option<Medidor> { unsafe { let e: IMMDeviceEnumerator = CoCreateInstance(&MMDeviceEnumerator, None, CLSCTX_ALL).ok()?; let d = e.GetDefaultAudioEndpoint(eRender, eConsole).ok()?; Some(Medidor(d.Activate(CLSCTX_ALL, None).ok()?)) } }
    pub fn pico(&self) -> f32 { unsafe { self.0.GetPeakValue().unwrap_or(0.0).clamp(0.0, 1.0) } }
}
