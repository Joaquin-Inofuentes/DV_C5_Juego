#!/usr/bin/env bash
# Regenera Docs/graficas desde el codigo del juego: Sim --check, medir_audio.py y plot.py.
# Necesita: dotnet 8 (o el Mono de Unity, ver UNITY_MONO), ffmpeg y Python con numpy y matplotlib.
#   PYTHON=/ruta/python          interprete a usar (por defecto python3)
#   UNITY_MONO=/ruta/MonoBleedingEdge   solo si no hay dotnet
set -uo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
root="$(cd "$here/../.." && pwd)"
py="${PYTHON:-python3}"
tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT
status=0

if command -v dotnet >/dev/null 2>&1; then
    dotnet build "$here/Sim.csproj" -c Release -nologo -v quiet -clp:ErrorsOnly -o "$here/bin/out" || exit 2
    sim=(dotnet "$here/bin/out/Sim.dll")
else
    mono="${UNITY_MONO:-}"
    [ -n "$mono" ] && [ -x "$mono/bin/mono" ] || { echo "No hay dotnet. Definir UNITY_MONO=<Editor>/Data/MonoBleedingEdge" >&2; exit 2; }
    "$mono/bin/mono" "$mono/lib/mono/4.5/csc.exe" -nologo -optimize -out:"$tmp/sim.exe" \
        "$here/Sim.cs" "$root"/Assets/_Redes/Scripts/Balance/*.cs || exit 2
    sim=("$mono/bin/mono" "$tmp/sim.exe")
fi

"${sim[@]}" --check "$tmp" || status=1
[ -f "$tmp/constantes.csv" ] || exit 2
"$py" "$here/medir_audio.py" "$tmp" || status=1
[ -f "$tmp/audio.csv" ] || exit 2
"$py" "$here/plot.py" "$root/Docs/graficas" "$tmp" || exit 2
exit $status
