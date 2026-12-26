# Varias partidas en paralelo. powershell -File Tools/bal.ps1 <carpeta> "caso caso" "caso caso" ...  (un Chrome por grupo)
param($out, [Parameter(ValueFromRemainingArguments=$true)]$groups)
New-Item -ItemType Directory -Force $out | Out-Null
$i = 0; $jobs = @()
foreach ($g in $groups) {
  $port = 9340 + $i; $profile = Join-Path $env:TEMP "bal-chrome-$i"
  Start-Process "C:\Program Files\Google\Chrome\Application\chrome.exe" -ArgumentList "--headless=new","--remote-debugging-port=$port","--user-data-dir=$profile","--window-size=1024,600","--enable-gpu","--use-angle=d3d11","--ignore-gpu-blocklist","--mute-audio","--disable-background-timer-throttling","--disable-renderer-backgrounding","about:blank"
  Start-Sleep 5
  $jobs += Start-Process node -ArgumentList (@("`"$PSScriptRoot\bal.js`"", $port, "`"$out`"") + ($g -split " ")) -NoNewWindow -PassThru -RedirectStandardOutput "$out\grupo$i.txt" -RedirectStandardError "$out\grupo$i.err"
  Start-Sleep 4; $i++
}
$jobs | Wait-Process
Get-CimInstance Win32_Process -Filter "Name='chrome.exe'" | ?{ $_.CommandLine -match 'bal-chrome' } | %{ Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
Get-Content "$out\grupo*.txt"; Get-Content "$out\grupo*.err"
