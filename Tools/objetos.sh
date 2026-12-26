# Graba en la tablet el clip de los nueve objetos. bash Tools/objetos.sh <carpeta>
export MSYS_NO_PATHCONV=1
A="C:/_Proyectos privados/_herramientas/android-sdk/platform-tools/adb.exe"; D="-s L144650KKHG22110"; S=$1
rm -rf $S; mkdir -p $S
"$A" $D shell 'input keyevent 224; svc power stayon true; content insert --uri content://settings/system --bind name:s:accelerometer_rotation --bind value:i:0; settings put system user_rotation 0'
"$A" $D shell am start -a android.intent.action.VIEW -d http://192.168.0.207:8081/vacio -n com.android.chrome/com.google.android.apps.chrome.Main >/dev/null; sleep 6
"$A" $D forward tcp:9333 localabstract:chrome_devtools_remote >/dev/null; node Tools/limpiar.js >/dev/null; node Tools/cdp.js 9333 goto about:blank; sleep 8
EXTRA="&verbose=1" timeout 420 node Tools/video.js objetos $S
"$A" $D shell 'svc power stayon false; content insert --uri content://settings/system --bind name:s:accelerometer_rotation --bind value:i:1; settings put system user_rotation 0'
"$A" $D forward --remove tcp:9333
