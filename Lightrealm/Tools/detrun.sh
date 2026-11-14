#!/usr/bin/env bash
# Determinism check: runs the game's determinism test twice from the same seed, then compares the two runs step by
# step. Run B differs in ways that must not matter: random extra frames between actions, and a save + reload on the
# world map before the script.
#   Tools/detrun.sh BUILD_DIR OUT_DIR [SEED]
# BUILD_DIR holds a built Lightrealm.exe (e.g. bin/Debug/net6.0). Results: OUT_DIR/A*.txt, OUT_DIR/B*.txt and the
# comparison on stdout. Each run takes a few minutes.
set -u
BIN="$1"; OUT="$2"; SEED="${3:-777}"
HERE="$(cd "$(dirname "$0")" && pwd)"
mkdir -p "$OUT"; rm -f "$OUT"/A* "$OUT"/B*
cd "$BIN"
win() { cygpath -w "$1" 2>/dev/null || echo "$1"; }
LIGHTREALM_UITEST=determinism LIGHTREALM_DET_SEED=$SEED LIGHTREALM_DET_OUT="$(win "$OUT/A")" timeout 1200 ./Lightrealm.exe > /dev/null 2>&1 &
PA=$!
LIGHTREALM_UITEST=determinism LIGHTREALM_DET_SEED=$SEED LIGHTREALM_DET_JITTER=${JITTER:-20} LIGHTREALM_DET_RELOAD=1 LIGHTREALM_DET_OUT="$(win "$OUT/B")" timeout 1200 ./Lightrealm.exe > /dev/null 2>&1
wait $PA
python "$(win "$HERE/detcompare.py")" "$(win "$OUT/A")" "$(win "$OUT/B")"
echo
sed -n '/ROLLS OUTSIDE ACTIONS/,$p' "$OUT/B.txt"
