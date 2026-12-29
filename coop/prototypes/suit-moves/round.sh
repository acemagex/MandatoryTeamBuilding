# One round of moves as one command: Cascadeur, then Blender, both closed at the end. Only when the PC has a place for us (docs/running-the-game.md).
#   START_BY=13:30 UNTIL=14:00 bash prototypes/suit-moves/round.sh 1        (a number from ROUNDS in moves.py, the moves themselves, or both: 2 drift patout)
# START_BY: nothing opens after it. UNTIL: nothing new starts after it, and 2.5 minutes later a Blender that still draws is ended, so leave 3 minutes to the real end. BUILDS_OK=1: don't wait for builds, when that is agreed. BESIDE="words from the slot list": wait for that turn, and stop when it ends.
# It starts with 8 GB free and stops below 4, or when the owner opens a game. Every move and video is kept as it finishes: after a stop, the same line goes on where it was.
: "${START_BY:?say START_BY=hh:mm}" "${UNTIL:?say UNTIL=hh:mm}" "${1:?which round}"
cd "$(dirname "$0")/../.." && source prototypes/suit-moves/make.sh || exit 1
STOP="$LOC/stop.txt"; DONE="$LOC/round.done"; LOW="$LOC/low.txt"; rm -f "$STOP" "$DONE" "$LOW"; tell() { echo "[$(date +%H:%M:%S)] $*"; }
mem() { powershell -NoProfile -c "[int]((Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory/1024)" | tr -d '\r'; }
beside() { [ -z "$BESIDE" ] || node "$PACK/tools/headless-test.js" slots 2>/dev/null | grep -F "$BESIDE" | grep -v waiting | grep -q "whole by"; }
builds() { [ -z "$BUILDS_OK" ] && tasklist | grep -iE "^(dotnet|csc|VBCSCompiler)\.exe"; }
game() { tasklist | grep -ioE "^(PathOfExile|Shipbreaker|javaw|Hardspace)[^ ]*"; }     # the owner's, or a test in one: it goes first
MOVES_NOW=; for a in "$@"; do case $a in [0-9]*) MOVES_NOW="$MOVES_NOW $(plan round $a)";; *) MOVES_NOW="$MOVES_NOW $a";; esac; done; MOVES_NOW=$(echo $MOVES_NOW); [ -n "$MOVES_NOW" ] || exit 1; late=$(clock "$START_BY") && place "$UNTIL" || exit 1; tell "moves: $MOVES_NOW"
casc_runs && { tell "a Cascadeur I did not start is open: not touching anything"; exit 1; }
tasklist | grep -qi "^blender.exe" && { tell "a Blender I did not start is open: not touching anything"; exit 1; }
while :; do [ "$(date +%s)" -lt $late ] || { tell "it didn't fit before $START_BY: nothing opened"; exit 1; }; m=$(mem); if beside && [ "$m" -ge 8192 ] && ! builds && ! game; then break; fi; tell "waiting, $m MB free"; sleep 10; done
tell "START, $m MB free"
# the watch: it ends only a Blender that draws with the film.py of this worktree
( low=999999; miss=0; while [ ! -e "$DONE" ]; do m=$(mem); [ "$m" -lt $low ] && { low=$m; echo $low > "$LOW"; }
  end=; [ "$m" -lt 4096 ] && end="memory at $m MB"; [ "$(date +%s)" -ge $((OURS_UNTIL + 150)) ] && end="a video still ran 2.5 minutes after $UNTIL"
  if [ -n "$end" ]; then echo "$end" > "$STOP"; powershell -NoProfile -c "Get-CimInstance Win32_Process -Filter \"Name='blender.exe'\" | Where-Object { \$_.CommandLine -like '*$(basename "$HERE")*film.py*' } | ForEach-Object { Stop-Process -Id \$_.ProcessId -Force }"; fi
  g=$(game) && echo "somebody opened $g" > "$STOP"; if beside; then miss=0; else miss=$((miss+1)); [ $miss -ge 2 ] && echo "the turn beside us has ended" > "$STOP"; fi; sleep 5; done ) & W=$!
free() { [ -e "$STOP" ] && { echo "STOPPED: $(cat "$STOP")"; return 1; }; [ "$(date +%s)" -lt "$OURS_UNTIL" ] || { echo "OUR TIME IS UP"; return 1; }; }
count() { local m n=0; for m in $MOVES_NOW; do made $m && n=$((n+1)); done; echo $n; }
# When Cascadeur crashes, open it again and go on: as long as each opening makes at least one move more
while :; do had=$(count); through $MOVES_NOW && break; casc_runs && break; [ "$(count)" -gt "$had" ] && free || break; tell "Cascadeur is gone, $(count) moves are made: opening it again"; done
casc_runs && { tell "Cascadeur is still open: closing it again"; close_suit; }
if casc_runs; then tell "CASCADEUR DOES NOT CLOSE, so no Blender"; else tell "Blender from here"; show $MOVES_NOW; fi
touch "$DONE"; wait $W; tasklist | grep -iE "^cascadeur|^blender" || tell "BOTH CLOSED"; tell "least free memory: $(cat "$LOW") MB"; [ -e "$STOP" ] && cat "$STOP"; rm -f "$DONE" "$STOP" "$LOW"
for m in $MOVES_NOW; do made $m && judge $(names $m) | grep -E "^==|LOOK|WRONG|stretches"; done; exit 0
