#!/usr/bin/env bash
# The game's own server client against a real LightrealmServer (dev sign-in, fresh data folder).
#   Tools/servercheck.sh BUILD_DIR OUT_DIR
set -u
BIN="$1"; OUT="$2"
HERE="$(cd "$(dirname "$0")" && pwd)"
SERVER="$HERE/../../LightrealmServer/bin/Debug/net8.0/LightrealmServer.dll"
win() { cygpath -w "$1" 2>/dev/null || echo "$1"; }
rm -rf "$OUT"; mkdir -p "$OUT/data" "$OUT/saves"
PORT=5093
LR_URLS="http://localhost:$PORT" LR_DATA="$(win "$OUT/data")" LR_AUTH=dev LR_ADMIN_STEAMID=76561190000000001 LR_BACKUP_HOURS=0 \
  dotnet "$(win "$SERVER")" > "$OUT/server.txt" 2>&1 &
SPID=$!
for i in $(seq 1 50); do curl -s "http://localhost:$PORT/api/health" >/dev/null && break; sleep 0.3; done
cd "$BIN"
LIGHTREALM_SERVER="http://localhost:$PORT" LIGHTREALM_ADMIN_STEAMID=76561190000000001 LIGHTREALM_SAVE_DIR="$(win "$OUT/saves")" \
  LIGHTREALM_UITEST=servercheck LIGHTREALM_UITEST_LOG="$(win "$OUT/log.txt")" timeout 300 ./Lightrealm.exe > "$OUT/game.err" 2>&1
kill $SPID 2>/dev/null; wait $SPID 2>/dev/null
cat "$OUT/log.txt"
