# Compila o motor do papel de parede e o app de ajustes (Rust). Precisa do cargo: https://rustup.rs
$ErrorActionPreference = 'Stop'
$aqui = $PSScriptRoot; $raiz = Split-Path $aqui; $saida = Join-Path $raiz 'saida'; New-Item -ItemType Directory -Force $saida | Out-Null
if (-not (Get-Command cargo -ErrorAction SilentlyContinue)) { throw 'cargo nao encontrado. Instale o Rust em https://rustup.rs' }
# sem o caminho da pasta de quem compilou dentro dos exes
$casa = if ($env:CARGO_HOME) { $env:CARGO_HOME } else { "$env:USERPROFILE\.cargo" }; $tools = if ($env:RUSTUP_HOME) { $env:RUSTUP_HOME } else { "$env:USERPROFILE\.rustup" }
$env:CARGO_ENCODED_RUSTFLAGS = "--remap-path-prefix=$raiz=sqlos", "--remap-path-prefix=$casa=cargo", "--remap-path-prefix=$tools=rustup" -join [char]31
$alvo = if ($env:SQLOS_ALVO) { $env:SQLOS_ALVO } else { "$saida\app" }
& cargo build --release --manifest-path "$aqui\Cargo.toml" --target-dir $alvo
if ($LASTEXITCODE) { throw 'o app nao compilou' }
foreach ($p in @('sqlos-fundo', 'SQLOS-Fundo'), @('sqlos-ajustes', 'SQLOS-Ajustes')) { Copy-Item "$alvo\release\$($p[0]).exe" "$saida\$($p[1]).exe" -Force; & "$raiz\instalador\icone.ps1" "$saida\$($p[1]).exe" "$raiz\instalador\sqlos.ico"; if ($p[1] -eq 'SQLOS-Fundo') { & "$raiz\instalador\manifesto.ps1" "$saida\$($p[1]).exe" } }
# carregador do WebView2, da Microsoft; vem junto do pacote webview2-com-sys
$dll = Get-ChildItem "$alvo\release\build" -Recurse -Filter WebView2Loader.dll | Where-Object { $_.Directory.Name -eq 'x64' } | Select-Object -First 1; if (-not $dll) { throw 'WebView2Loader.dll nao encontrado' }
Copy-Item $dll.FullName "$saida\WebView2Loader.dll" -Force