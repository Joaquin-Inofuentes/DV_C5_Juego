# En la tablet: en linea contra la PC, pantalla partida y los casos de 8 jugadores. bash Tools/tablet.sh <carpeta>
export MSYS_NO_PATHCONV=1
A="C:/_Proyectos privados/_herramientas/android-sdk/platform-tools/adb.exe"; D="-s L144650KKHG22110"; S=$1
rm -rf $S; mkdir -p $S
cerrar() { powershell -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='chrome.exe'\" | ?{\$_.CommandLine -match 'pcmedir'} | %{Stop-Process -Id \$_.ProcessId -Force -ErrorAction SilentlyContinue}"; }
abrir() { "$A" $D shell am force-stop com.android.chrome; sleep 2; "$A" $D shell am start -a android.intent.action.VIEW -d http://192.168.0.207:8081/vacio -n com.android.chrome/com.google.android.apps.chrome.Main >/dev/null; sleep 6; "$A" $D forward tcp:9333 localabstract:chrome_devtools_remote >/dev/null; node Tools/limpiar.js >/dev/null; node Tools/cdp.js 9333 goto about:blank; sleep 8; }
"$A" $D shell 'input keyevent 224; svc power stayon true; content insert --uri content://settings/system --bind name:s:accelerometer_rotation --bind value:i:0; settings put system user_rotation 0'
"$A" $D shell cat /sys/class/thermal/thermal_zone0/temp
abrir; "/c/Program Files/Google/Chrome/Application/chrome.exe" --headless=new --remote-debugging-port=9334 --user-data-dir=$S/pcmedir --window-size=1280,720 --enable-gpu --use-angle=d3d11 --ignore-gpu-blocklist --mute-audio about:blank >/dev/null 2>&1 & sleep 4
echo "== en linea"; EXTRA="&modo=1&jug=2" NOREC=1 timeout 500 node Tools/video.js online $S | grep -E "FALLO|fin de la pelea|\"fps\"|\"p95\"" | cut -c1-90; cerrar
abrir; echo "== partida"; EXTRA="&modo=1&jug=2&bots=0" NOREC=1 timeout 500 node Tools/video.js split $S | grep -E "FALLO|fin de la pelea|\"fps\"|\"p95\"" | cut -c1-90
for c in equipos8:1:8 zombies:4:4; do abrir; echo "== $c"; TAB_PORT=9333 timeout 400 node Tools/modos.js $S $c 35 | grep -E "arranco|perf|errores|Error"; done
"$A" $D shell cat /sys/class/thermal/thermal_zone0/temp
"$A" $D shell 'svc power stayon false; content insert --uri content://settings/system --bind name:s:accelerometer_rotation --bind value:i:1; settings put system user_rotation 0'
"$A" $D forward --remove tcp:9333
