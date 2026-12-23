# Compila o DockPC e o instalador usando so o compilador que ja vem no Windows. Resultado em .\saida
$ErrorActionPreference = 'Stop'
$raiz = $PSScriptRoot; $saida = Join-Path $raiz 'saida'; $fw = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"; $wm = "$env:windir\System32\WinMetadata"
New-Item -ItemType Directory -Force $saida | Out-Null

$wpf = 'WPF\PresentationCore', 'WPF\PresentationFramework', 'WPF\WindowsBase', 'System.Xaml' | ForEach-Object { "/r:$fw\$_.dll" }
$extra = 'WPF\UIAutomationTypes', 'Microsoft.VisualBasic', 'System.Runtime', 'System.Runtime.WindowsRuntime', 'System.Runtime.InteropServices.WindowsRuntime', 'System.Threading.Tasks', 'System.IO' | ForEach-Object { "/r:$fw\$_.dll" }
$winrt = 'ApplicationModel', 'Data', 'Foundation', 'Media', 'Storage', 'UI' | ForEach-Object { "/r:$wm\Windows.$_.winmd" }
$comum = '/nologo', '/target:winexe', '/optimize+', '/codepage:65001', '/nowarn:1701,1702,4014', "/win32icon:$raiz\instalador\dockpc.ico"

& "$fw\csc.exe" $comum $wpf $extra $winrt "/out:$saida\DockPC.exe" "$raiz\src\*.cs"
if ($LASTEXITCODE) { throw 'DockPC.exe nao compilou' }

$dentro = @("/resource:$saida\DockPC.exe,app/DockPC.exe")
Get-ChildItem "$raiz\papeis" -Directory | ForEach-Object { $p = $_.Name; Get-ChildItem $_.FullName -File | ForEach-Object { $dentro += "/resource:$($_.FullName),app/papeis/$p/$($_.Name)" } }
$dentro += "/resource:$raiz\papeis\letra.js,app/papeis/rosa/letra.js", "/resource:$raiz\papeis\letra.js,app/papeis/fogo/letra.js"
& "$fw\csc.exe" $comum $wpf $dentro "/out:$saida\DockPC-Setup.exe" "$raiz\instalador\Setup.cs"
if ($LASTEXITCODE) { throw 'o instalador nao compilou' }
Get-ChildItem "$saida\*.exe" | ForEach-Object { "{0}  {1:n0} KB  SHA256 {2}" -f $_.Name, ($_.Length / 1KB), (Get-FileHash $_.FullName).Hash }
