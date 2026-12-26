#!/bin/bash
# Compila el build web (reintenta los cuelgues de Unity). Uso: bash Tools/build.sh <log>
LOG="$1"
for i in 1 2 3; do
  "/c/Program Files/Unity/Hub/Editor/2022.3.62f1/Editor/Unity.exe" -batchmode -quit -projectPath "C:\\_Proyectos privados\\DV_C5_Redes_WebGL" -buildTarget WebGL -executeMethod TabletBuild.Build $BUILD_ARGS -logFile "$LOG"
  code=$?; echo "intento $i exit $code"
  if grep -q "error CS" "$LOG"; then grep "error CS" "$LOG" | sort -u | head -30; exit 1; fi
  [ $code = 0 ] && break
done
grep "\[TABLET\] build\|\[TABLET\] ciudad" "$LOG"
