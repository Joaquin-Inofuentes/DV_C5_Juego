# Version anterior (puerto 8082) contra la actual (8081) en la tablet, sin registro. bash Tools/compara.sh <carpeta_build_anterior> <salida>
node Tools/serve.js "$1" 8082 >/dev/null 2>&1 & SRV=$!
sleep 2
echo "#### ANTES"; PUERTO=8082 bash Tools/medir.sh $2/antes "equipos8:1:8 zombies:4:4 duelo:1:2"
kill $SRV
echo "#### AHORA"; PROFILE=1 bash Tools/medir.sh $2/ahora "equipos8:1:8"
