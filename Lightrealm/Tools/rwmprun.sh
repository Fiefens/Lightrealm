#!/usr/bin/env bash
# Realmwalker multiplayer check: one host and N-1 joiners on this PC, off-screen, over the LAN transport, play a
# three-realm campaign together (see Tests/RealmMpTest.cs). DROP=1 makes joiner 1 disconnect and rejoin in realm 2;
# BADVERSION=1 adds one more joiner on a different game version, which must be refused.
#   Tools/rwmprun.sh BUILD_DIR OUT_DIR [PLAYERS]
# Logs: OUT_DIR/host.txt, OUT_DIR/join1.txt, ...; then every copy's fingerprints are compared.
set -u
BIN="$1"; OUT="$2"; N="${3:-2}"
HERE="$(cd "$(dirname "$0")" && pwd)"
mkdir -p "$OUT"; rm -rf "$OUT"/host* "$OUT"/join* "$OUT"/bad* "$OUT"/code.txt "$OUT"/saves
win() { cygpath -w "$1" 2>/dev/null || echo "$1"; }
cd "$BIN"
export LIGHTREALM_SAVE_DIR="$(win "$OUT/saves")"; mkdir -p "$OUT/saves"
CODE="$(win "$OUT/code.txt")"
LIGHTREALM_UITEST=rwmphost LIGHTREALM_MP_PLAYERS=$N LIGHTREALM_MP_DROP=${DROP:-1} LIGHTREALM_MP_CODE="$CODE" LIGHTREALM_UITEST_LOG="$(win "$OUT/host.txt")" timeout 1500 ./Lightrealm.exe > "$OUT/host.err" 2>&1 &
PIDS="$!"
for i in $(seq 1 $((N-1))); do
  LIGHTREALM_UITEST=rwmpjoin LIGHTREALM_MP_PLAYERS=$N LIGHTREALM_MP_DROP=${DROP:-1} LIGHTREALM_MP_INDEX=$i LIGHTREALM_MP_CODE="$CODE" LIGHTREALM_UITEST_LOG="$(win "$OUT/join$i.txt")" timeout 1500 ./Lightrealm.exe > "$OUT/join$i.err" 2>&1 &
  PIDS="$PIDS $!"
done
if [ "${BADVERSION:-0}" = "1" ]; then
  LIGHTREALM_UITEST=rwmpjoin LIGHTREALM_MP_BADVERSION=1 LIGHTREALM_MP_INDEX=9 LIGHTREALM_MP_CODE="$CODE" LIGHTREALM_UITEST_LOG="$(win "$OUT/badversion.txt")" timeout 600 ./Lightrealm.exe > "$OUT/bad.err" 2>&1 &
  PIDS="$PIDS $!"
fi
wait $PIDS
for f in "$OUT"/host.txt "$OUT"/join*.txt "$OUT"/badversion.txt; do [ -f "$f" ] || continue; echo "=== $(basename "$f")"; grep -E "PASS|FAIL|RESULT|END|APPLY ERROR|IDLE|STUCK|threw|desync" "$f" | head -60; done
for f in "$OUT"/*.crash.txt; do [ -f "$f" ] && { echo "=== CRASH $(basename "$f")"; head -40 "$f"; }; done
python "$(win "$HERE/mpcompare.py")" "$(win "$OUT")"
exit 0
