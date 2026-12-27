# Cada grupo en su propio Chrome, en paralelo. powershell -File Tools/recorrido.ps1 <carpeta> "perfil|caso caso" ...
param($out, [Parameter(ValueFromRemainingArguments=$true)]$groups)
New-Item -ItemType Directory -Force $out | Out-Null
$i = 0; $jobs = @()
foreach ($g in $groups) {
  $perfil, $casos = $g -split "\|"
  $port = 9360 + $i; $profile = Join-Path $env:TEMP "rec-chrome-$i"
  Start-Process "C:\Program Files\Google\Chrome\Application\chrome.exe" -ArgumentList "--headless=new","--remote-debugging-port=$port","--user-data-dir=$profile","--window-size=960,540","--enable-gpu","--use-angle=d3d11","--ignore-gpu-blocklist","--mute-audio","--disable-background-timer-throttling","--disable-renderer-backgrounding","about:blank"
  Start-Sleep 5
  $jobs += Start-Process node -ArgumentList (@("`"$PSScriptRoot\recorrido.js`"", $port, "`"$out`"", $perfil) + ($casos -split " ")) -NoNewWindow -PassThru -RedirectStandardOutput "$out\grupo$i.txt" -RedirectStandardError "$out\grupo$i.err"
  Start-Sleep 3; $i++
}
$jobs | Wait-Process
Get-CimInstance Win32_Process -Filter "Name='chrome.exe'" | ?{ $_.CommandLine -match 'rec-chrome' } | %{ Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
Get-Content "$out\grupo*.txt"; Get-Content "$out\grupo*.err"
