# Mide en la tablet, sin grabar: pantalla partida (las dos divisiones) y modo internet. bash Tools/bench.sh <etiqueta>
export MSYS_NO_PATHCONV=1
A="C:/_Proyectos privados/_herramientas/android-sdk/platform-tools/adb.exe"; D="-s L144650KKHG22110"; S=D:/Temp/claude/s/479811685771/scratchpad; OUT=$S/bench_$1
cerrar() { powershell -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='chrome.exe'\" | ?{\$_.CommandLine -match 'pcmedir'} | %{Stop-Process -Id \$_.ProcessId -Force -ErrorAction SilentlyContinue}"; }
abrir() { "$A" $D shell am start -a android.intent.action.VIEW -d http://192.168.0.207:8081/vacio -n com.android.chrome/com.google.android.apps.chrome.Main >/dev/null; sleep 6; "$A" $D forward tcp:9333 localabstract:chrome_devtools_remote >/dev/null; node Tools/limpiar.js >/dev/null; node Tools/cdp.js 9333 goto about:blank; sleep 8; }
"$A" $D shell 'svc power stayon true; content insert --uri content://settings/system --bind name:s:accelerometer_rotation --bind value:i:0; settings put system user_rotation 0'
rm -rf $OUT
for m in ${2:-split online}; do
  abrir
  if [ $m = online ]; then "/c/Program Files/Google/Chrome/Application/chrome.exe" --headless=new --remote-debugging-port=9334 --user-data-dir=$S/pcmedir --window-size=1280,720 --enable-gpu --use-angle=d3d11 --ignore-gpu-blocklist --mute-audio about:blank >/dev/null 2>&1 & sleep 4; fi
  NOREC=1 timeout 560 node Tools/video.js $m $OUT | grep -E "fin de la pelea|FALLO|pantalla|rror" | cut -c1-80
  cerrar
done
python - $OUT <<'PY'
import json, sys, os
for m in ('split','online'):
    f=os.path.join(sys.argv[1], m+'.json')
    if not os.path.exists(f): continue
    r=json.load(open(f))
    for k,v in (('izq_der',r.get('izq_der')),('arriba_abajo',r.get('arriba_abajo')),('internet',{'perf':r.get('tablet')} if m=='online' else None)):
        if v and v['perf']: p=v['perf']; d=r.get(k+'_dibujos') or r.get('dibujos') or {}; print(f"{k:13} fps {p['fps']:5}  p50 {p['p50']:6}  p95 {p['p95']:6}  dibujos {d.get('dibujosPorFrame')}  tris {d.get('trisPorFrame')}")
PY
