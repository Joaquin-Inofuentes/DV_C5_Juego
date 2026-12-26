# Graba en la tablet todos los modos y mapas. bash Tools/showcase.sh <carpeta> [segmentos]
# La tablet queda con la pantalla encendida y la rotacion fija; restaurar al final (ver bench.sh).
export MSYS_NO_PATHCONV=1
A="C:/_Proyectos privados/_herramientas/android-sdk/platform-tools/adb.exe"; D="-s L144650KKHG22110"; S=$1
cerrar() { powershell -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='chrome.exe'\" | ?{\$_.CommandLine -match 'pcmedir'} | %{Stop-Process -Id \$_.ProcessId -Force -ErrorAction SilentlyContinue}"; }
abrir() { "$A" $D shell am start -a android.intent.action.VIEW -d http://192.168.0.207:8081/vacio -n com.android.chrome/com.google.android.apps.chrome.Main >/dev/null; sleep 6; "$A" $D forward tcp:9333 localabstract:chrome_devtools_remote >/dev/null; node Tools/limpiar.js >/dev/null; node Tools/cdp.js 9333 goto about:blank; sleep 8; }
"$A" $D shell 'svc power stayon true; content insert --uri content://settings/system --bind name:s:accelerometer_rotation --bind value:i:0; settings put system user_rotation 0'
# nombre modo mapa
for seg in ${2:-online0:online:0 online2:online:2 split1:split:1 split3:split:3 split4:split:4 split5:split:5}; do
  IFS=: read -r name mode map <<< "$seg"
  for try in 1 2; do
    rm -rf $S/$name; mkdir -p $S/$name; abrir
    if [ $mode = online ]; then cerrar; "/c/Program Files/Google/Chrome/Application/chrome.exe" --headless=new --remote-debugging-port=9334 --user-data-dir=$S/pcmedir-$name-$try --window-size=1280,720 --enable-gpu --use-angle=d3d11 --ignore-gpu-blocklist --mute-audio about:blank >/dev/null 2>&1 & sleep 4; EXTRA="&verbose=1" PC_EXTRA="&mapa=$map" timeout 560 node Tools/video.js $mode $S/$name > $S/$name.out 2>&1
    else EXTRA="&verbose=1&mapa=$map" timeout 560 node Tools/video.js $mode $S/$name > $S/$name.out 2>&1; fi
    code=$?; cerrar
    echo "$name intento $try salida $code"; [ $code = 0 ] && break
    grep FALLO $S/$name.out | head -3; sleep 45
  done
done
