# Which part of AutoPhysics turned the wrist by 150 degrees on 2026-12-23? One part after another, always from the same saved scene.
# From the root of the worktree, in Git Bash, and only with an agreed place on the PC (docs/running-the-game.md):   bash prototypes/cascadeur-trials/wrist.sh <time by which the PC must be free, 19:05>
# It works in local/cascadeur/trials/wrist, with the scripts of commit 2c0288f and copies of the suit and its rig. "all" has to bring the fault back, or the trial proves nothing.
[ -n "$1" ] || { echo "say until when the PC is ours, such as 19:05"; exit 1; }
T="$(cygpath -m "$PWD")/prototypes/cascadeur-trials"; cd local/cascadeur/trials/wrist || exit 1
source prototypes/suit-moves/make.sh; place "$1"
# these old scripts have no word for closing Cascadeur yet; and their solve.py keeps hold of a closed scene, which crashed it on 2026-12-24, so it starts afresh after the poses
close_suit() { casc_runs || return 0; tidy; powershell -NoProfile -c "\$p = Get-Process cascadeur -ErrorAction SilentlyContinue; if (\$p) { [void]\$p.CloseMainWindow(); if (-not \$p.WaitForExit(20000)) { 'Cascadeur is STILL OPEN: look for a question on its screen' } }"; }
filters() { say 500 filters c py "$T/filters.py" "$1"; }
one() { local name=$1 on=$2; free || return 1; [ -s "$LOC/w-$name.glb" ] && { echo "$name is there already"; return 0; }; tidy; sleep 2
  say 200 open c scene "{\"action\":\"open\",\"path\":\"$LOC/patout.casc\"}" --timeout 200 && sleep 2 && filters "{\"on\":$on}" && physics && export_move "w-$name" && mv "$LOC/w-$name.scene.glb" "$LOC/w-$name.glb"; }
open_suit || exit 1
R=0
if [ ! -s "$LOC/w-plain.glb" ]; then rm -f "$LOC/patout.casc"; fresh && lay patout && export_move w-plain && mv "$LOC/w-plain.scene.glb" "$LOC/w-plain.glb" && { close_suit; sleep 3; open_suit; } || R=1; fi
C='"Physics corrector"'
[ $R = 0 ] && while IFS='|' read -r name on; do one "$name" "$on" < /dev/null || { R=1; break; }; done <<L
all|[$C,"Smooth trajectory","Smooth rotation","Compensation motion","Separation of motion","Secondary motion","Penetration cleaning"]
corrector|[$C]
secondary|[$C,"Secondary motion"]
compensation|[$C,"Compensation motion"]
separation|[$C,"Separation of motion"]
smooth-turn|[$C,"Smooth rotation"]
smooth-path|[$C,"Smooth trajectory"]
penetration|[$C,"Penetration cleaning"]
L
close_suit
"$BPY" "$T/turns.py" "$LOC/w-plain.glb" $(for f in all corrector secondary compensation separation smooth-turn smooth-path penetration; do [ -s "$LOC/w-$f.glb" ] && echo "$f=$LOC/w-$f.glb"; done)
exit $R
