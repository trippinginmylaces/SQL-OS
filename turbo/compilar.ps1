# Compila o SQL OS Turbo. A versao C# usa so o compilador do Windows. A versao Rust precisa do cargo (https://rustup.rs) e e pulada se ele nao existir.
$ErrorActionPreference = 'Stop'
$aqui = $PSScriptRoot; $raiz = Split-Path $aqui; $saida = Join-Path $raiz 'saida'; $fw = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"; $ico = "$raiz\instalador\sqlos.ico"
New-Item -ItemType Directory -Force $saida | Out-Null

$ref = 'WPF\PresentationCore', 'WPF\PresentationFramework', 'WPF\WindowsBase', 'System.Xaml' | ForEach-Object { "/r:$fw\$_.dll" }
& "$fw\csc.exe" /nologo /target:winexe /optimize+ /codepage:65001 "/win32icon:$ico" "/resource:$aqui\ajustes.txt,ajustes.txt" $ref "/out:$saida\SQLOS-Turbo.exe" "$aqui\csharp\Turbo.cs"
if ($LASTEXITCODE) { throw 'a versao C# nao compilou' }

if (Get-Command cargo -ErrorAction SilentlyContinue) {
    # sem o caminho da pasta de quem compilou dentro do exe
    $env:CARGO_ENCODED_RUSTFLAGS = "--remap-path-prefix=$aqui=turbo"
    & cargo build --release --manifest-path "$aqui\rust\Cargo.toml" --target-dir "$saida\rust"
    if ($LASTEXITCODE) { throw 'a versao Rust nao compilou' }
    Copy-Item "$saida\rust\release\sqlos-turbo.exe" "$saida\SQLOS-Turbo-Rust.exe" -Force

    # poe o icone no exe
    Add-Type -Name Recurso -Namespace Turbo -MemberDefinition @'
[DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] public static extern IntPtr BeginUpdateResourceW(string f, bool apaga);
[DllImport("kernel32.dll", SetLastError=true)] public static extern bool UpdateResourceW(IntPtr h, IntPtr tipo, IntPtr nome, ushort lang, byte[] d, int n);
[DllImport("kernel32.dll", SetLastError=true)] public static extern bool EndUpdateResourceW(IntPtr h, bool cancela);
'@
    $b = [IO.File]::ReadAllBytes($ico); $n = [BitConverter]::ToUInt16($b, 4); $grupo = New-Object Collections.Generic.List[byte]; $grupo.AddRange([byte[]]$b[0..5])
    $h = [Turbo.Recurso]::BeginUpdateResourceW("$saida\SQLOS-Turbo-Rust.exe", $false); if ($h -eq [IntPtr]::Zero) { throw 'nao abri o exe para por o icone' }
    for ($i = 0; $i -lt $n; $i++) {
        $o = 6 + 16 * $i; $tam = [BitConverter]::ToInt32($b, $o + 8); $pos = [BitConverter]::ToInt32($b, $o + 12); $img = New-Object byte[] $tam; [Array]::Copy($b, $pos, $img, 0, $tam)
        if (-not [Turbo.Recurso]::UpdateResourceW($h, [IntPtr]3, [IntPtr]($i + 1), 0, $img, $tam)) { throw 'icone' }
        $grupo.AddRange([byte[]]$b[$o..($o + 11)]); $grupo.AddRange([BitConverter]::GetBytes([uint16]($i + 1)))
    }
    $g = $grupo.ToArray(); if (-not [Turbo.Recurso]::UpdateResourceW($h, [IntPtr]14, [IntPtr]1, 0, $g, $g.Length)) { throw 'icone' }
    if (-not [Turbo.Recurso]::EndUpdateResourceW($h, $false)) { throw 'icone nao gravou' }
} else { 'cargo nao encontrado: versao Rust pulada' }
Get-ChildItem "$saida\SQLOS-Turbo*.exe" | ForEach-Object { "{0}  {1:n0} KB  SHA256 {2}" -f $_.Name, ($_.Length / 1KB), (Get-FileHash $_.FullName).Hash }
