# powershell -File Tools/modos.ps1 <carpeta> "caso caso ..." <segundos>   (un Chrome nuevo por caso)
param($out, $cases, $seconds = 30)
$profile = Join-Path $env:TEMP "modos-chrome"
foreach ($case in $cases -split " ") {
  Get-CimInstance Win32_Process -Filter "Name='chrome.exe'" | ?{ $_.CommandLine -match 'modos-chrome' } | %{ Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
  Start-Sleep 1
  Start-Process "C:\Program Files\Google\Chrome\Application\chrome.exe" -ArgumentList "--headless=new","--remote-debugging-port=9334","--user-data-dir=$profile","--window-size=1024,600","--enable-gpu","--use-angle=d3d11","--ignore-gpu-blocklist","--mute-audio","about:blank"
  Start-Sleep 3
  if ($case -eq "sala") { node "$PSScriptRoot\sala.js" $out } else { node "$PSScriptRoot\modos.js" $out $case $seconds }
}
Get-CimInstance Win32_Process -Filter "Name='chrome.exe'" | ?{ $_.CommandLine -match 'modos-chrome' } | %{ Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
