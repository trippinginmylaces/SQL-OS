// No Rust "gnu" liga direto nas DLLs do Windows, assim nao precisa do Visual Studio nem de outra ferramenta.
// No "msvc" quem resolve e o raw-dylib em src/win.rs.
fn main() {
    println!("cargo:rerun-if-changed=../ajustes.txt");
    if std::env::var("CARGO_CFG_TARGET_ENV").as_deref() == Ok("gnu") {
        let win = std::env::var("SystemRoot").unwrap_or_else(|_| "C:\\Windows".into());
        for d in ["kernel32", "advapi32", "powrprof", "shell32", "user32", "gdiplus"] { println!("cargo:rustc-link-arg={win}\\System32\\{d}.dll"); }
    }
}
