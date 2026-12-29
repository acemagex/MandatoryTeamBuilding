# The steps in Cascadeur, one word each. From the root of the worktree, in Git Bash:   source prototypes/suit-moves/make.sh
# place 19:05          the PC is ours until then (only when that was agreed): no step starts later. Without it, every step looks at the modpack's slot list
# deciding             opens Cascadeur, the suit, the rig, one tiny clip through the whole route, one picture. Stops at the first step that fails
# move drift 3         one move: poses, physics, export, saved on the way. Then `clips drift` cuts, converts and checks its clips
source prototypes/suit-moves/casc.sh
clock() { local t n; t=$(date -d "$1" +%s) || return 1; n=$(date +%s); [ $((n - t)) -gt 43200 ] && t=$((t + 86400)); [ $((t - n)) -gt 43200 ] && t=$((t - 86400)); echo $t; }      # hh:mm as seconds, the one nearest to now: 00:10 said at 23:50 is still to come
place() { OURS_UNTIL=$(clock "$1") || return 1; export OURS_UNTIL; echo "ours until $1"; }
free() { if [ -n "$OURS_UNTIL" ]; then [ "$(date +%s)" -lt "$OURS_UNTIL" ] || { echo "OUR TIME IS UP"; return 1; }; elif busy; then echo "NOT NOW"; return 1; fi; }
say() { local n=$1 name=$2 r; shift 2; "$@" > "$LOC/$name.out" 2>&1; r=$?; echo "[$(date +%H:%M:%S)] $name $([ $r = 0 ] && echo ok || echo "FAILED ($r)")"; head -c "$n" "$LOC/$name.out"; echo; return $r; }
pick() { python "$MOVES/pick.py" "$LOC/$1.out" "$2"; }
casc_runs() { tasklist | grep -qi cascadeur.exe; }
keep() { say 200 save c scene "{\"action\":\"save\",\"path\":\"$LOC/$1.casc\",\"overwrite\":true}"; }

open_suit() { free || return 1; if casc_runs; then echo "Cascadeur is open already: look whose it is"; say 600 tabs c scene '{"action":"list"}'; return 1; fi
  powershell -NoProfile -c "Start-Process \"\$env:LOCALAPPDATA\\Cascadeur\\cascadeur.exe\"" || return 1; local i; for i in $(seq 1 60); do curl -s -m 2 http://127.0.0.1:8765/health >/dev/null && break; sleep 1; done
  say 500 tabs c scene '{"action":"list"}' || return 1; say 400 dialogs c ui_inspect '{"action":"dialogs"}'; say 200 info c scene '{"action":"info","max_objects":2}' || return 1
  [ "$(pick info export)" = true ] || { echo "THE LICENCE DOES NOT ALLOW EXPORT, or it isn't in the answer: stop and look"; return 1; }; }
build_rig() { free || return 1; say 200 new c scene '{"action":"new"}' && say 700 import c import_export "{\"action\":\"import_model\",\"path\":\"$LOC/suit.glb\",\"enter_rig_mode\":true,\"timeout\":300}" --timeout 320 && say 900 rig cpy rig.py '{}' --timeout 300 || return 1
  python - "$(cygpath -m "$LOC")/rig-points.json" "$(pick rig points)" <<'P' || return 1
import json,sys
p=json.loads(sys.argv[2]); json.dump({'points':p},open(sys.argv[1],'w'),indent=0); print(len(p),'points kept'); sys.exit(not p)
P
  keep suit; }
# closes every tab that holds one of our files in local/cascadeur (the empty one it starts with stays): a scene takes about 200 MB
tidy() { say 0 tabs c scene '{"action":"list"}' >/dev/null || return 1; local i; for i in $(python - "$(cygpath -m "$LOC")/tabs.out" <<'P'
import json,sys
t=open(sys.argv[1],encoding='utf-8').read(); s=json.JSONDecoder().raw_decode(t[t.index('{'):])[0]['scenes']; print(*sorted((x['index'] for x in s if '/local/cascadeur/' in x['path'].replace('\\','/')),reverse=True), end='')
P
  ); do c scene "{\"action\":\"close\",\"scene\":$i,\"discard_changes\":true}" >/dev/null; done; }
# A clean copy of the rig for each move, as keys of the last one would stay. The old tabs close first, and Cascadeur gets a moment:
# closing one right after another had loaded crashed it once (domain_scene.dll, 23 December 2026).
fresh() { free || return 1; tidy; sleep 2; say 200 open c scene "{\"action\":\"open\",\"path\":\"$LOC/suit.casc\"}" --timeout 200 && sleep 2; }
weightless() { say 900 gravity cpy probe_gravity.py '{"set":0}'; }
lay() { free || return 1; local a="\"move\":\"$1\",\"repeat\":${2:-1}" f last; say 300 frames cpy solve.py "{$a,\"step\":\"frames\"}" || return 1; f=$(pick frames keys) && last=$(pick frames last) || return 1
  say 200 range c timeline "{\"action\":\"set_range\",\"first\":0,\"last\":$last}" && say 200 keys c keys "{\"action\":\"set\",\"frames\":$f}" && say 200 curves c keys "{\"action\":\"interpolation\",\"start\":0,\"end\":$last,\"kind\":\"bezier_clamped\"}" && say 500 pose cpy solve.py "{$a,\"step\":\"pose\"}" --timeout 280 || return 1
  say 500 fingers cpy solve.py "{$a,\"step\":\"fingers\"}" --timeout 280 || casc_runs || return 1; say 700 compare cpy solve.py "{$a,\"step\":\"compare\"}"; keep "$1"; }
physics() { free || return 1; local at j i; at=$(c mark); say 300 physics c physics '{"action":"enable","enabled":true}' || return 1; for i in $(seq 1 45); do c physics-done "$at" >/dev/null && break; sleep 2; done; c physics-done "$at" || return 1
  say 300 snap c physics '{"action":"snap"}' || return 1; j=$(pick snap job_id) || return 1; for i in 1 2 3 4; do say 300 job c jobs "{\"action\":\"get\",\"job_id\":$j,\"wait_s\":60}" --timeout 90; grep -qE '"(running|queued|pending)"' "$LOC/job.out" || break; done; }
export_move() { free || return 1; rm -f "$LOC/$1.scene.glb"; say 300 export c import_export "{\"action\":\"export\",\"path\":\"$LOC/$1.scene.glb\",\"objects\":\"all\",\"frames\":\"all\",\"timeout\":200}" --timeout 220 && [ -s "$LOC/$1.scene.glb" ]; }
# finish <clip> <move> <from> <to> [--loop] [--free|--upper]
finish() { local n=$1 m=$2 a=$3 b=$4 loop= kind=; shift 4; for i in "$@"; do [ "$i" = --loop ] && loop=$i || kind=$i; done; echo "== $n"
  python "$MOVES/cut_glb.py" "$LOC/$m.scene.glb" "$LOC/$n.glb" --from $a --to $b --lower ${LIFT:-160} $loop && python prototypes/player-rig/glb2clip.py "$LOC/$n.glb" "$LOC/$n.clip" $loop && "$BPY" "$MOVES/balance.py" "$LOC/suit.glb" "$LOC/$n.clip" $kind; }
judge() { local n; for n in "$@"; do echo "== $n"; "$BPY" prototypes/player-rig/clip_check.py "$LOC/suit.glb" "$LOC/$n.clip" "$LOC/$n.glb"; done; }
plan() { "$BPY" "$MOVES/plan.py" "$LOC/suit.glb" "$@" | tr -d '\r'; }      # what moves.py says of a move
# clips <move>: cuts its clips out of the export and checks them, also how each one of start, hold and stop meets the next
clips() { local x n last=; while read -r x; do finish $(echo $x | awk -v m=$1 '{ $1 = $1 " " m; print }'); done <<< "$(plan clips $1)"
  for n in $(names $1); do [ -n "$last" ] && "$BPY" "$MOVES/balance.py" "$LOC/suit.glb" "$LOC/$last.clip" --next "$LOC/$n.clip" | grep "next clip"; last=$n; done; }
# the old export goes first: when a step fails, `clips` must not find it
move() { rm -f "$LOC/$1.scene.glb"; fresh && lay "$1" "${2:-1}" && { [ "$3" = plain ] || physics; } && keep "$1" && export_move "$1"; }
deciding() { open_suit && build_rig && lay tiny && export_move tiny && finish tiny tiny 0 30 && judge tiny && film "$LOC/tiny.clip" "$LOC/tiny.png" --frames 0,8,15,30 --samples 4 && ls -la "$LOC/tiny.png"; }
# how much memory a program of ours took at most, in GB
most() { powershell -NoProfile -c "Get-Process $1 -ErrorAction SilentlyContinue | ForEach-Object { '$1: at most {0:N1} GB' -f (\$_.PeakWorkingSet64/1GB) }"; }
# closes Cascadeur the polite way. Only for one that `open_suit` started: it refuses to start beside another
close_suit() { casc_runs || { echo "[$(date +%H:%M:%S)] Cascadeur is gone already"; return 0; }; tidy; most cascadeur; powershell -NoProfile -c "\$p = Get-Process cascadeur -ErrorAction SilentlyContinue; if (\$p) { [void]\$p.CloseMainWindow(); if (-not \$p.WaitForExit(20000)) { 'Cascadeur is STILL OPEN: look for a question on its screen' } }"; casc_runs || echo "[$(date +%H:%M:%S)] Cascadeur closed"; }
names() { plan clips $1 | cut -d' ' -f1; }
# what a move is made from: its own poses and clips, and the scripts on the way. When one of them changes, it has to go through Cascadeur again; other moves in moves.py don't matter
stamp() { { plan stamp $1; cat "$MOVES"/{suitpose,solve,cut_glb}.py prototypes/player-rig/glb2clip.py; } | sha1sum | cut -c1-40; }
made() { local n; [ "$(cat "$LOC/$1.made" 2>/dev/null)" = "$(stamp $1)" ] || return 1; for n in $(names $1); do [ -s "$LOC/$n.clip" ] || return 1; done; }
# through drift thrust patout: opens Cascadeur, takes these moves through it, closes it. Each move is finished down to its clips before the next begins, and a move that is made already is left out:
# after a stop, the same line goes on where it was. Look at the clips before copying them to clips/
through() { local m n todo= r=0; for m in "$@"; do if made $m; then echo "$m is made already"; else todo="$todo $m"; fi; done; [ -n "$todo" ] || return 0
  if casc_runs; then echo "Cascadeur is open already: look whose it is"; return 1; fi; open_suit || { casc_runs && close_suit; return 1; }
  for m in $todo; do rm -f "$LOC/$m.made"; for n in $(names $m); do rm -f "$LOC/$n.clip"; done; n=$(plan repeat $m)
    if move $m $n plain > "$LOC/m-$m.txt" 2>&1; then clips $m > "$LOC/c-$m.txt" 2>&1; stamp $m > "$LOC/$m.made"; grep -E "^==|LOOK|WRONG|fastest|hardest|wanders|next clip" "$LOC/c-$m.txt"; fi
    if made $m; then echo "[$(date +%H:%M:%S)] $m is made and saved"; else rm -f "$LOC/$m.made"; echo "$m FAILED"; grep -hE -A3 "FAILED|STOPPED|NOT NOW|TIME IS UP|Error" "$LOC/m-$m.txt" "$LOC/c-$m.txt" 2>/dev/null; r=1; break; fi; done; close_suit; return $r; }
# the videos of these moves, one after another, into local/cascadeur/show
show() { local m s file title what more; mkdir -p "$LOC/show"; for m in "$@"; do made $m || { echo "$m: no new clip, so no video"; continue; }; s=$(for n in $(names $m); do cat "$LOC/$n.clip"; done | cat - "$MOVES/film.py" | sha1sum); [ "$(cat "$LOC/$m.shown" 2>/dev/null)" = "$s" ] && { echo "$m has its video already"; continue; }
  free || return 1; { read -r file; read -r title; read -r what; read -r more; } <<< "$(plan show $m)"; what="${what//@/$LOC}"
  case "$what" in *,*) film x "$LOC/show/$file.mp4" --join "$what" $more --title "$title";; *) film "$what" "$LOC/show/$file.mp4" $more --title "$title";; esac && echo "$s" > "$LOC/$m.shown"; date +%H:%M:%S; done; }
# rehearse <moves>: the clips as our own scripts make them, without Cascadeur, checked the same way. They land in local/cascadeur/rehearsal. Light: no window, a second or two for each move
rehearse() { ( REAL="$LOC"; LOC="$REAL/rehearsal"; mkdir -p "$LOC"; cp -u "$REAL/suit.glb" "$LOC/"; for m in "$@"; do "$BPY" "$MOVES/stand_in.py" "$LOC/suit.glb" $m "$LOC/$m.scene.glb" --lift ${LIFT:-160} --repeat $(plan repeat $m) > "$LOC/m-$m.txt" 2>&1 || { cat "$LOC/m-$m.txt"; continue; }; { clips $m; judge $(names $m); } 2>&1 | grep -E "^==|LOOK|WRONG|Error|fastest|hardest|wanders|next clip|stretches|hips and legs"; done ); }
