# Mide en la tablet. bash Tools/medir.sh <carpeta> "caso caso" [segundos]   (PROFILE=1 guarda el perfil de CPU)
export MSYS_NO_PATHCONV=1
A="C:/_Proyectos privados/_herramientas/android-sdk/platform-tools/adb.exe"; D="-s L144650KKHG22110"; S=$1; mkdir -p $S
"$A" $D shell 'input keyevent 224; svc power stayon true; content insert --uri content://settings/system --bind name:s:accelerometer_rotation --bind value:i:0; settings put system user_rotation 0'
for c in $2; do
  "$A" $D shell am force-stop com.android.chrome; sleep 2; "$A" $D shell am start -a android.intent.action.VIEW -d http://192.168.0.207:8081/vacio -n com.android.chrome/com.google.android.apps.chrome.Main >/dev/null; sleep 6
  "$A" $D forward tcp:9333 localabstract:chrome_devtools_remote >/dev/null; node Tools/limpiar.js >/dev/null; node Tools/cdp.js 9333 goto about:blank; sleep 8
  echo "== $c temp $("$A" $D shell cat /sys/class/thermal/thermal_zone0/temp | tr -d '\r')"
  TAB_PORT=9333 timeout 500 node Tools/modos.js $S $c ${3:-35} | grep -E "arranco|perf|errores|Error"
done
"$A" $D shell 'svc power stayon false; content insert --uri content://settings/system --bind name:s:accelerometer_rotation --bind value:i:1; settings put system user_rotation 0'
"$A" $D forward --remove tcp:9333
