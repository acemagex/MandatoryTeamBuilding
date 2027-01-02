# Short words for driving Cascadeur from Git Bash: source prototypes/suit-moves/casc.sh   (from the root of the worktree)
# It uses the modpack's bridge as it is, read only. `busy` says whether a session has the PC to itself: look before every heavy step (docs/running-the-game.md).
export PYTHONDONTWRITEBYTECODE=1     # no __pycache__ in the repository: the check before a merge refuses it
PACK="$(git config --local --get mtb.slotList)"; PACK="${PACK%/tools/*}"; [ -n "$PACK" ] || echo "the setting mtb.slotList is missing in this clone (docs/running-the-game.md), so nothing here works"; HERE="$(cygpath -m "$PWD")"; LOC="$HERE/local/cascadeur"; MOVES="$HERE/prototypes/suit-moves"
BPY="$PROGRAMFILES/Blender Foundation/Blender 5.1/5.1/python/bin/python.exe"; BLENDER="$PROGRAMFILES/Blender Foundation/Blender 5.1/blender.exe"
busy() { local l; l=$(node "$PACK/tools/headless-test.js" slots 2>/dev/null) || { echo "the slot list doesn't answer: take the PC for busy"; return 0; }; echo "$l" | grep -m1 -E '^ *(pack|bare|build)[-0-9]* +(whole|client) by'; }
free() { if busy; then echo "NOT NOW"; return 1; fi; }
c() { node "$PACK/tools/cascadeur.js" "$@"; }
cpy() { local s="$1" a="$2"; shift; [ $# -gt 0 ] && shift; [ -n "$a" ] || a='{}'; c py "$MOVES/$s" "$a" "$@"; }
# film <clip> <out> [...]: draws beside the old picture or video and swaps them when it is whole, so a stop halfway spoils nothing
film() { local from="$1" out="$2" part="${2%.*}.part.${2##*.}" r; shift 2; r=$("$BLENDER" -b --factory-startup -P "$MOVES/film.py" -- "$LOC/suit.glb" "$from" "$part" "$@" 2>&1 | grep -E "Error|error|Traceback|POSE|drawn|line [0-9]"); echo "$r"
  if echo "$r" | grep -q "^drawn" && [ -s "$part" ]; then mv -f "$part" "$out"; else rm -f "$part"; echo "NOT DRAWN: $out"; return 1; fi; }
