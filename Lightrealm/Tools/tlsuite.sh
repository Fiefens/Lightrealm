#!/usr/bin/env bash
# Multiplayer Timeline suite: every fuzz mode with the Timeline on (plus one with it off), two at a time, then one
# summary: per run, whether every copy stayed identical, failures, crashes, and which game screens it reached; and
# for the whole suite, which screens no run reached (so a gap in coverage shows instead of passing silently).
#   Tools/tlsuite.sh BUILD_DIR OUT_DIR [TURNS]
set -u
BIN="$1"; OUT="$2"; T="${3:-150}"
HERE="$(cd "$(dirname "$0")" && pwd)"
mkdir -p "$OUT"
win() { cygpath -w "$1" 2>/dev/null || echo "$1"; }

# name | players | environment
RUNS=(
  "plain|2|LIGHTREALM_FUZZ_SEED=5"
  "plain3|3|LIGHTREALM_FUZZ_SEED=6"
  "hostile|2|LIGHTREALM_FUZZ_HOSTILE=1 LIGHTREALM_FUZZ_IMMORTAL=1 LIGHTREALM_FUZZ_SEED=9"
  "pathers|2|LIGHTREALM_FUZZ_HOSTILE=1 LIGHTREALM_FUZZ_PATHERS=1 LIGHTREALM_FUZZ_IMMORTAL=1 LIGHTREALM_FUZZ_SEED=10"
  "edge|2|LIGHTREALM_FUZZ_DISTURB=1 LIGHTREALM_FUZZ_IMMORTAL=1 LIGHTREALM_FUZZ_SEED=3"
  "journey|3|LIGHTREALM_FUZZ_JOURNEY=1 LIGHTREALM_FUZZ_IMMORTAL=1 LIGHTREALM_FUZZ_SEED=4"
  "chaos|3|LIGHTREALM_FUZZ_CHAOS=1 LIGHTREALM_FUZZ_DROPS=1 LIGHTREALM_FUZZ_IMMORTAL=1 LIGHTREALM_FUZZ_SEED=7"
  "drops|3|LIGHTREALM_FUZZ_DROPS=1 LIGHTREALM_FUZZ_IMMORTAL=1 LIGHTREALM_FUZZ_SEED=11"
  "weird|2|LIGHTREALM_FUZZ_WEIRD=1 LIGHTREALM_FUZZ_IMMORTAL=1 LIGHTREALM_FUZZ_SEED=12"
  "leave|3|LIGHTREALM_FUZZ_LEAVE=1 LIGHTREALM_FUZZ_IMMORTAL=1 LIGHTREALM_FUZZ_SEED=13"
  "killone|2|LIGHTREALM_FUZZ_KILLONE=1 LIGHTREALM_FUZZ_SEED=14"
  "lonewalk|3|LIGHTREALM_FUZZ_LONEWALK=1 LIGHTREALM_FUZZ_IMMORTAL=1 LIGHTREALM_FUZZ_SEED=22"
  "travel|2|LIGHTREALM_FUZZ_TRAVEL=1 LIGHTREALM_FUZZ_SEED=41"
  "travel3|3|LIGHTREALM_FUZZ_TRAVEL=1 LIGHTREALM_FUZZ_SEED=42"
  "states|2|LIGHTREALM_FUZZ_STATES=1 LIGHTREALM_FUZZ_SEED=31"
  "states3|3|LIGHTREALM_FUZZ_STATES=1 LIGHTREALM_FUZZ_SEED=32"
  "off|2|LIGHTREALM_TIMELINE=0 LIGHTREALM_FUZZ_HOSTILE=1 LIGHTREALM_FUZZ_IMMORTAL=1 LIGHTREALM_FUZZ_SEED=9"
)

run() {
  IFS='|' read -r name n envs <<< "$1"
  ( env $envs LIGHTREALM_MP_FUZZ=$T bash "$HERE/mprun.sh" "$BIN" "$OUT/$name" "$n" > "$OUT/$name.log" 2>&1 )
}

i=0
for r in "${RUNS[@]}"; do
  run "$r" &
  i=$((i+1))
  if [ $((i % 2)) -eq 0 ]; then wait; fi
done
wait
python "$(win "$HERE/tlsuite_summary.py")" "$(win "$OUT")" "${RUNS[@]%%|*}"
