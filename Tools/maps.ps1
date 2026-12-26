# Juega cada mapa en un Chrome headless nuevo (reusar el navegador deja de entregar toques).
# powershell -File Tools/maps.ps1 <carpetaSalida> [mapas] [segundos]
param($out, $maps = "1,2,3,4,5", $seconds = 20, $script = "maps.js")
function Stop-Test { Get-CimInstance Win32_Process -Filter "Name='chrome.exe'" | Where-Object { $_.CommandLine -like '*chrome-mapas*' } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
  Get-CimInstance Win32_Process -Filter "Name='chrome.exe'" | Where-Object { $_.CommandLine -like '*chrome9334*' } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue } }
$i = 0
foreach ($m in $maps.Split(',')) {
  Stop-Test; Start-Sleep -Seconds 1; $i++
  Start-Process 'C:\Program Files\Google\Chrome\Application\chrome.exe' -ArgumentList '--headless=new', '--remote-debugging-port=9334', "--user-data-dir=$env:TEMP\chrome-mapas-$i-$PID", '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--mute-audio', '--no-first-run', 'about:blank'
  Start-Sleep -Seconds 4
  node "$PSScriptRoot\$script" $out $m $seconds
}
Stop-Test
