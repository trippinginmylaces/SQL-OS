# Poe um .ico dentro de um exe pronto. Uso: icone.ps1 programa.exe icone.ico
param([string]$Exe, [string]$Ico)
$ErrorActionPreference = 'Stop'
Add-Type -Name Recurso -Namespace SqlOs -MemberDefinition @"
[DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] public static extern IntPtr BeginUpdateResourceW(string f, bool apaga);
[DllImport("kernel32.dll", SetLastError=true)] public static extern bool UpdateResourceW(IntPtr h, IntPtr tipo, IntPtr nome, ushort lang, byte[] d, int n);
[DllImport("kernel32.dll", SetLastError=true)] public static extern bool EndUpdateResourceW(IntPtr h, bool cancela);
"@
$b = [IO.File]::ReadAllBytes($Ico); $n = [BitConverter]::ToUInt16($b, 4); $grupo = New-Object Collections.Generic.List[byte]; $grupo.AddRange([byte[]]$b[0..5])
$h = [SqlOs.Recurso]::BeginUpdateResourceW($Exe, $false); if ($h -eq [IntPtr]::Zero) { throw 'nao abri o exe para por o icone' }
for ($i = 0; $i -lt $n; $i++) {
    $o = 6 + 16 * $i; $tam = [BitConverter]::ToInt32($b, $o + 8); $pos = [BitConverter]::ToInt32($b, $o + 12); $img = New-Object byte[] $tam; [Array]::Copy($b, $pos, $img, 0, $tam)
    if (-not [SqlOs.Recurso]::UpdateResourceW($h, [IntPtr]3, [IntPtr]($i + 1), 0, $img, $tam)) { throw 'icone' }
    $grupo.AddRange([byte[]]$b[$o..($o + 11)]); $grupo.AddRange([BitConverter]::GetBytes([uint16]($i + 1)))
}
$g = $grupo.ToArray(); if (-not [SqlOs.Recurso]::UpdateResourceW($h, [IntPtr]14, [IntPtr]1, 0, $g, $g.Length)) { throw 'icone' }
if (-not [SqlOs.Recurso]::EndUpdateResourceW($h, $false)) { throw 'icone nao gravou' }