#!/usr/bin/env bash
# Multiplayer check: one host and N-1 joiners on this PC, off-screen, over the LAN transport. They sync the world,
# make characters together and play a short script on their own turns; afterwards every copy's world fingerprints
# (logged after each action) are compared.
#   Tools/mprun.sh BUILD_DIR OUT_DIR [PLAYERS] [SEED]
# Logs: OUT_DIR/host.txt, OUT_DIR/join1.txt, ...
set -u
BIN="$1"; OUT="$2"; N="${3:-2}"; SEED="${4:-777}"
HERE="$(cd "$(dirname "$0")" && pwd)"
mkdir -p "$OUT"; rm -f "$OUT"/host* "$OUT"/join* "$OUT"/code.txt
win() { cygpath -w "$1" 2>/dev/null || echo "$1"; }
cd "$BIN"
export LIGHTREALM_SAVE_DIR="$(win "$OUT/saves")"; mkdir -p "$OUT/saves"
CODE="$(win "$OUT/code.txt")"
LIGHTREALM_UISHOT="$(win "$OUT/shot.png")" LIGHTREALM_UITEST=mphost LIGHTREALM_MP_PLAYERS=$N LIGHTREALM_DET_SEED=$SEED LIGHTREALM_MP_CODE="$CODE" LIGHTREALM_UITEST_LOG="$(win "$OUT/host.txt")" timeout ${MPRUN_TIMEOUT:-1500} ./Lightrealm.exe > "$OUT/host.err" 2>&1 &
PIDS="$!"
for i in $(seq 1 $((N-1))); do
  LIGHTREALM_UISHOT="$(win "$OUT/shot.png")" LIGHTREALM_UITEST=mpjoin LIGHTREALM_MP_INDEX=$i LIGHTREALM_MP_CODE="$CODE" LIGHTREALM_UITEST_LOG="$(win "$OUT/join$i.txt")" timeout ${MPRUN_TIMEOUT:-1500} ./Lightrealm.exe > "$OUT/join$i.err" 2>&1 &
  PIDS="$PIDS $!"
done
wait $PIDS
for f in "$OUT"/host.txt "$OUT"/join*.txt; do echo "=== $(basename "$f")"; grep -E "END|FAIL|PASS|world built|matching world|lobby open|chat|desync|locking|my character|step |group|final|threw|Couldn't|failed" "$f" | head -60; done
for f in "$OUT"/*.crash.txt; do [ -f "$f" ] && { echo "=== CRASH $(basename "$f")"; head -40 "$f"; }; done
python "$(win "$HERE/mpcompare.py")" "$(win "$OUT")"
exit 0
