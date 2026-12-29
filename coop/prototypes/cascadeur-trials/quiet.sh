# source this before any calculation: it refuses while the PC is in somebody's whole-computer turn or stands still
s=$(node "$APPDATA/PrismLauncher/instances/Faetouched/tools/headless-test.js" slots 2>&1) || { echo "slots can't be read"; return 1; }
grep -qE "^ *(pack|bare|build)[-0-9]* +whole by|STANDS STILL" <<< "$s" && { echo "NOT NOW: $(grep -m1 -oE 'whole by.*|.*STANDS STILL.*' <<< "$s" | cut -c1-160)"; return 1; }; true
