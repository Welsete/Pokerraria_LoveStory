#!/bin/bash
# O Prologo inteiro, do zero: os quadros de cada plano, a musica e a montagem. Se parar no meio, continua de onde estava.
# Uns 70 minutos em 2 nucleos, sem placa de video. Rodar na raiz do repo:
#   PY=/caminho/do/python/com/bpy bash tools/lovestory/blender/filme.sh <pasta de trabalho> [altura] [amostras]
# PY: Python com bpy 5, opencv-python-headless e numpy. O python3 comum precisa de numpy, scipy, opencv e OpenEXR.
# Rascunho para ver o movimento: altura 436. Para testar um quadro so: $PY plano1.py /tmp/p1 436 8 20
set -e
D=$(mkdir -p "$1" && cd "$1" && pwd); H=${2:-800}; S=${3:-8}; PY=${PY:-python3}; cd "$(dirname "$0")"
quadros() { # plano, ultimo quadro (12 por segundo)
  local falta=""; for i in $(seq 0 $2); do [ -s $D/p$1/$(printf %04d $i).png ] || falta="$falta,$i"; done
  if [ -n "$falta" ]; then $PY -W ignore plano$1.py $D/p$1 $H $S ${falta:1}; fi
}
[ -s $D/p1/lugares.json ] || $PY -W ignore plano1.py $D/p1 $H $S 0 mascara
[ -s $D/p2/frente_fenda.exr ] || $PY -W ignore plano2.py $D/p2 $((H * 13 / 8)) $((S * 2))
[ -s $D/p3/faiscas.json ] || $PY -W ignore plano3.py $D/p3 $H $S 0 faiscas
[ -s $D/p4/lugares.json ] || $PY -W ignore plano4.py $D/p4 $H $S 0 lugares
quadros 1 59 & quadros 4 45; quadros 3 28; wait
python3 som.py $D/som.wav
python3 monta.py $D $D/filme.mkv 1408 640
echo "Pronto. Para por no jogo: python3 tools/lovestory/convert_film.py $D/filme.mkv Prologue --liso --som $D/som.wav --ate 14.8"
