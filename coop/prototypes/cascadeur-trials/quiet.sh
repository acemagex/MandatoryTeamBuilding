# source this before any calculation: it refuses while the PC is in somebody's whole-computer turn or stands still
l=$(git config --local --get mtb.slotList) || { echo "the setting mtb.slotList is missing in this clone (docs/running-the-game.md), so nobody knows whether the PC is free"; return 1; }
s=$(node "$l" slots 2>&1) || { echo "slots can't be read"; return 1; }
grep -qE "^ *(pack|bare|build)[-0-9]* +(whole|client) by|STANDS STILL" <<< "$s" && { echo "NOT NOW: $(grep -m1 -oE '(whole|client) by.*|.*STANDS STILL.*' <<< "$s" | cut -c1-160)"; return 1; }; true
