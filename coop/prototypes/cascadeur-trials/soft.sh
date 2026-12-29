# Tries on the pat-out scene of wrist.sh, one after another:   source prototypes/cascadeur-trials/soft.sh; soft_open; one hands100 '{"on":["Physics corrector","Secondary motion"]}' '{"like":"hand","set":{"local_blending":100}}'; soft_table hands100
T="$(cygpath -m "$PWD")/prototypes/cascadeur-trials"; W="$(cygpath -m "$PWD")/local/cascadeur/trials/wrist/local/cascadeur"; SUIT=${SUIT:-suit53c}; RIG=${RIG:-rig53c}; source prototypes/cascadeur-trials/quad.sh; LOC="$W"
soft_open() { quad_place && open_suit; }
soft() { say 3000 soft c py "$T/soft.py" "$1"; }
# one <name> <filters> [soft.py's words] ...
one() { local name=$1 on=$2 i; shift 2; free || return 1; rm -f "$W/w-$name.glb"; tidy; sleep 2; casc_runs || { echo '  (Cascadeur had gone: started again)'; soft_open >/dev/null || return 1; }; say 200 open c scene "{\"action\":\"open\",\"path\":\"$W/patout.casc\"}" --timeout 200 >/dev/null && sleep 2 && for i in "$@"; do soft "$i" > "$W/s-$name.txt" || { tail -c 400 "$W/soft.out"; return 1; }; done; filters "$on" >/dev/null && physics >/dev/null && export_move "w-$name" >/dev/null && mv "$W/w-$name.scene.glb" "$W/w-$name.glb" && echo "$name made" || { echo "$name FAILED"; return 1; }; }
soft_table() { "$BPY" -B "$T/turns.py" "$W/w-plain.glb" $(for f in "$@"; do [ -s "$W/w-$f.glb" ] && echo "$f=$W/w-$f.glb"; done); }
# few <new name> <few.py's words>: the pat-out scene held by few points, saved under the new name, exported plain and with secondary motion, and measured
KEYS='[0,6,15,20,22,28,34,36,48,53,55,60,62,67,69,76,82,90,102,114,128]'; SEC='{"on":["Physics corrector","Secondary motion"]}'
few() { local name=$1 a=$2; free || return 1; [ -e "$W/$name-sec.glb" ] && { echo "$name is there already"; return 1; }; tidy; sleep 2; casc_runs || { echo "  (Cascadeur had gone: started again)"; soft_open >/dev/null; }
  c scene "{\"action\":\"open\",\"path\":\"$W/patout.casc\"}" --timeout 200 >/dev/null; sleep 2; say 0 few c py "$T/few.py" "{\"keys\":$KEYS,$a}" --timeout 280 | grep FAIL; tail -c 900 "$W/few.out" | grep -oE "'held along.*|rror.*"; keep "$name" | grep FAIL
  export_move "$name-plain" >/dev/null && mv "$W/$name-plain.scene.glb" "$W/$name-plain.glb"; filters "$SEC" >/dev/null && physics >/dev/null && export_move "$name-sec" >/dev/null && mv "$W/$name-sec.scene.glb" "$W/$name-sec.glb"
  "$BPY" -B "$T/wrists.py" "$W/$SUIT.glb" "$W/$name-plain.glb" "$W/$name-sec.glb"; "$BPY" -B "$T/turns.py" "$W/$name-plain.glb" sec="$W/$name-sec.glb"; }
# raw: the pat-out's key poses without our own weightless step, held by five points, then only Cascadeur's corrector at gravity 0
OLDPY="$(dirname "$(dirname "$W")")/prototypes/suit-moves/solve.py"
raw() { free || return 1; tidy; sleep 2; casc_runs || soft_open >/dev/null; c scene "{\"action\":\"open\",\"path\":\"$W/suit.casc\"}" --timeout 200 >/dev/null; sleep 2; quad_keys 128 "$KEYS" | grep FAIL
  local i; for i in pose fingers; do say 300 $i c py "$OLDPY" "{\"move\":\"patout\",\"raw\":true,\"step\":\"$i\"}" --timeout 280 | grep -A4 FAIL && return 1; done
  say 0 few c py "$T/few.py" "{\"keys\":$KEYS,\"hold\":[\"pelvis\",\"left_hand\",\"right_hand\",\"left_foot\",\"right_foot\"],\"face\":[\"pelvis\",\"chest\",\"head\"]}" --timeout 280 | grep FAIL; keep raw5 | grep FAIL; export_move raw5-plain >/dev/null && mv "$W/raw5-plain.scene.glb" "$W/raw5-plain.glb"
  filters '{"gravity":0,"on":["Physics corrector"]}' | grep value; physics | grep -E FAIL; export_move raw5-cor >/dev/null && mv "$W/raw5-cor.scene.glb" "$W/raw5-cor.glb"; }
# from <scene> : opens one of our trial scenes afresh.   out <name>: exports it as <name>.glb
# from <scene>: opens it in a Cascadeur that was just started. Closing a scene mostly crashes it (since 2026-12-24, presenter_lib.dll, cause unknown), so save and export first
from() { local i; free || return 1; if casc_runs; then close_suit >/dev/null 2>&1; for i in 1 2 3 4 5 6 7 8 9 10; do casc_runs || break; sleep 2; done; casc_runs && { echo "Cascadeur doesn't close"; return 1; }; fi; soft_open >/dev/null || return 1; c scene "{\"action\":\"open\",\"path\":\"$W/$1.casc\"}" --timeout 200 >/dev/null; sleep 2; }
out() { [ -e "$W/$1.glb" ] && { echo "$1 is there already"; return 1; }; export_move "$1" >/dev/null && mv "$W/$1.scene.glb" "$W/$1.glb"; }
job() { local j i; j=$(grep -oE '"job_id": "[^"]*"' "$W/$1.out" | head -1 | cut -d'"' -f4); [ -n "$j" ] || { tail -c 400 "$W/$1.out"; return 1; }; for i in 1 2 3 4; do c jobs "{\"action\":\"get\",\"job_id\":\"$j\",\"wait_s\":60}" --timeout 90 > "$W/job.out"; grep -qE '"(running|queued|pending)"' "$W/job.out" || break; done; grep -oE '"(status|error|message)": [^,]*' "$W/job.out" | head -4 | tr '\n' ' '; echo; }
sheet() { say 0 sheet c render "{\"action\":\"contact_sheet\",\"path\":\"$W/$1.png\",\"frames\":$2,\"columns\":${4:-6},\"cell_width\":320,\"camera_preset\":\"${3:-three_quarter}\",\"overwrite\":true}" --timeout 200 | grep FAIL; }
float() { "$BPY" -B "$T/float.py" "$W/$SUIT.glb" "$(dirname "$OLDPY")" "$@"; }
# The suit with real hands and mended shoulders since 2026-12-25 is suit53c (53 joints; the game side's commit 7fa1017), its rig rig53c. suit53b is the same without the mended shoulders, suit53 has the first weights of the gloves; the suit without thumb roots: SUIT=suit RIG=suit2 before sourcing this.
# rig3: $RIG.casc out of $SUIT.glb, with every finger's three joints and the glove's own fingertips ($SUIT-hands.json, from the game side) as finger ends
rig3() { free || return 1; [ -e "$W/$RIG.casc" ] && { echo "$RIG is there already"; return 1; }; local tips; tips=$(python "$T/finger_ends.py" "$W/$SUIT-hands.json") || return 1; casc_runs || soft_open >/dev/null; c scene '{"action":"new"}' >/dev/null; say 0 import c import_export "{\"action\":\"import_model\",\"path\":\"$W/$SUIT.glb\",\"enter_rig_mode\":true,\"timeout\":300}" --timeout 320 | grep FAIL
  say 0 rig3 c py "$T/rig2.py" "{\"qrig\":\"$T/suit-hands.qrigcasc\",\"points\":\"$W/$RIG-points.json\",\"tips\":$tips}" --timeout 300 | grep FAIL; tail -c 1500 "$W/rig3.out"; grep -q '"ok": true' "$W/rig3.out" && keep $RIG | grep -E "ok$|FAIL"; }
rig2() { free || return 1; tidy; sleep 2; casc_runs || soft_open >/dev/null; c scene '{"action":"new"}' >/dev/null; say 0 import c import_export "{\"action\":\"import_model\",\"path\":\"$W/$SUIT.glb\",\"enter_rig_mode\":true,\"timeout\":300}" --timeout 320 | grep FAIL
  say 0 rig2 c py "$T/rig2.py" "{\"qrig\":\"$(cygpath -m "$PWD")/prototypes/player-rig/suit.qrigcasc\",\"points\":\"$W/rig2-points.json\"}" --timeout 300 | grep FAIL; tail -c 1500 "$W/rig2.out"; grep -q '"ok": true' "$W/rig2.out" && keep suit2 | grep -E "ok$|FAIL"; }
# pose2: the pat-out's raw key poses on the new rig, five points held, saved as s2
pose2() { local i; from $RIG; quad_keys 128 "$KEYS" | grep FAIL; for i in pose fingers; do say 300 $i c py "$OLDPY" "{\"move\":\"patout\",\"raw\":true,\"step\":\"$i\"}" --timeout 280 | grep -A4 FAIL && return 1; done
  say 0 few c py "$T/few.py" "{\"keys\":$KEYS,\"hold\":[\"pelvis\",\"left_hand\",\"right_hand\",\"left_foot\",\"right_foot\"],\"face\":[\"pelvis\",\"chest\",\"head\"]}" --timeout 280 | grep FAIL && return 1; filters '{"gravity":0,"on":["Physics corrector"]}' >/dev/null; keep s2 | grep -E "ok$|FAIL"; out s2-plain; }
# fall <name> <ragdoll.py words> <height> : the standing suit, let go from a height, 48 frames
fall() { from $RIG; quad_keys 72 "[0,72]" | grep FAIL; say 0 carry c py "$T/carry.py" "{\"frames\":{\"0\":[0,$3,0]}}" | grep FAIL; say 0 rag c py "$T/ragdoll.py" "$2" | grep FAIL; grep -oE "'said.*'points'" "$W/rag.out"; physics | grep FAIL; out $1; sheet $1 '[0,6,12,18,24,32,40,56,72]' three_quarter 9; }
# give_back: closes Cascadeur, and only when it is really gone lets the place go. On 2026-12-24 the place went back while Cascadeur sat on a "Warning!" question, and a minute of somebody's quiet turn had it running beside it.
give_back() { close_suit; if casc_runs; then echo "NOT GIVEN BACK: Cascadeur is still open. If this session started it and nothing in it is needed, stop it by its process id"; return 1; fi
  local s; s=$(ls -tr "$PWD"/local/cascadeur/trials/place*.log | tail -1 | tr "\n" "\0" | xargs -0 grep -hoE 'create C:[^)]*\.stop' | tail -1 | sed 's/^create //'); [ -n "$s" ] && touch "$(cygpath "$s")" && echo "place given back"; }
P() { cygpath -m "$PWD/prototypes/cascadeur-trials/$1"; }
# lay_plan <plan> <name>: a plan of few points on a clean rig, saved as <name>, with a sheet of its keys
lay_plan() { local f last; from $RIG; say 0 frames c py "$T/points.py" "{\"plan\":\"$(P $1)\",\"step\":\"frames\"}" | grep -A3 FAIL; f=$(grep -oE "'keys': \[[^]]*\]" "$W/frames.out" | grep -oE '\[.*'); last=$(grep -oE "'last': [0-9]+" "$W/frames.out" | grep -oE '[0-9]+'); grep -oE "'out of reach.*" "$W/frames.out" | cut -c1-600
  quad_keys "$last" "$f" | grep FAIL; for i in pose fingers; do say 0 $i c py "$T/points.py" "{\"plan\":\"$(P $1)\",\"suit\":\"$W/$SUIT.glb\",\"step\":\"$i\"}" --timeout 280 | grep FAIL && { grep -oE 'File .*' "$W/$i.out" | tail -c 700; return 1; }; done
  grep -oE "'held'.*" "$W/pose.out"; keep "$2" | grep FAIL; sheet "$2" "$f" "${3:-front}" 8; }
# film_new <name> <last>: <name>.glb as a clip and two videos: alone (front and side), and beside the old burning, same camera, normal speed. Blender only, so Cascadeur must be closed
TOOLS="$PWD/local/cascadeur/trials/tools/prototypes"; BLENDER="$PROGRAMFILES/Blender Foundation/Blender 5.1/blender.exe"
clip_of() { python "$TOOLS/suit-moves/cut_glb.py" "$W/$1.glb" "$W/$1-cut.glb" --from 0 --to $2 --lower 160 && python "$TOOLS/player-rig/glb2clip.py" "$W/$1-cut.glb" "$W/$1.clip"; }
draw() { "$BLENDER" -b --factory-startup -P "$TOOLS/suit-moves/film.py" -- "$W/$SUIT.glb" "$@" 2>&1 | grep -E "drawn|Error|error" ; }
film_new() { free || return 1; casc_runs && { echo "Cascadeur is open"; return 1; }; local O="$PWD/local/cascadeur" n=$(($2 + 1)); O=$(cygpath -m "$O"); clip_of $1 $2 || return 1
  draw "$W/$1.clip" "$W/$1-alone.mp4" --views front,side --size 560x720 --title "Burning, the new way"
  draw "$W/$1.clip" "$W/$1-half.mp4" --views front --size 640x720 --title "New way"
  [ -s "$W/first-half.mp4" ] || draw "$O/burn_start.clip" "$W/first-half.mp4" --join "$O/burn_start.clip,$O/burn_hold.clip,$O/burn_stop.clip" --views front --size 640x720 --title "Old way, first version"
  local R="$O/rehearsal"; [ -s "$W/last-half.mp4" ] || draw "$R/burn_start.clip" "$W/last-half.mp4" --join "$R/burn_start.clip,$R/burn_hold.clip,$R/burn_stop.clip" --views front --size 640x720 --title "Old way, last version"
  "$BLENDER" -b --factory-startup -P "$T/side_by_side.py" -- "$W/$1-beside.mp4" $n "$W/first-half.mp4" "$W/last-half.mp4" "$W/$1-half.mp4" 2>&1 | grep -E "joined|Error"; ls -la "$W/$1"-*.mp4; }
look() { say 0 sheet c render "{\"action\":\"contact_sheet\",\"path\":\"$W/$1.png\",\"frames\":$2,\"columns\":${4:-7},\"cell_width\":360,\"camera_preset\":\"${3:-back}\",\"overwrite\":true}" --timeout 200 | grep FAIL; }
FKARMS='"rig_left_elbow_MainPoint","rig_right_elbow_MainPoint","rig_left_hand_MainPoint","rig_right_hand_MainPoint"'
# finish_plan <scene> <name> <strength of secondary motion, 0 for none> [fk]: gravity 0, corrector (and secondary motion), Snap, export
finish_plan() { local on='"Physics corrector"'; from $1; [ "$4" = fk ] && say 0 fk c keys "{\"action\":\"ik_fk\",\"mode\":\"fk\",\"start\":0,\"end\":${LASTF:-150},\"controllers\":[$FKARMS]}" | grep FAIL; [ "$3" -gt 0 ] && on="$on,\"Secondary motion\""; filters "{\"gravity\":0,\"on\":[$on],\"strength\":{\"Secondary motion\":$3}}" | grep -E "FAIL"; physics | grep FAIL; keep $2 | grep FAIL; out $2; }
judge_all() { local first=$1 n a=; shift; for n in "$@"; do a="$a $n=$W/$n.glb"; done; "$BPY" -B "$T/turns.py" "$W/$first.glb" $a; for n in $first "$@"; do float "$W/$n.glb"; "$BPY" -B "$T/wrists.py" "$W/$SUIT.glb" "$W/$n.glb"; done; }
# finish_prio <scene> <name> <secondary> "[frames]": as finish_plan with FK arms, and the body's facing and place on those keys stay as they were posed
finish_prio() { from $1; say 0 fk c keys "{\"action\":\"ik_fk\",\"mode\":\"fk\",\"start\":0,\"end\":${LASTF:-150},\"controllers\":[$FKARMS]}" | grep FAIL; filters "{\"gravity\":0,\"on\":[\"Physics corrector\",\"Secondary motion\"],\"strength\":{\"Secondary motion\":$3}}" | grep FAIL; say 0 prio c py "$T/prio.py" "{\"frames\":$4}" | grep FAIL; physics | grep FAIL; keep $2 | grep FAIL; out $2; }
# save_scene <scene of the modpack>: copies it to local, opens the copy, writes .glb and .fbx beside it. The modpack's folder is only read
save_scene() { local X="$PWD/local/cascadeur/trials/export/modpack" M="$APPDATA/PrismLauncher/instances/Faetouched/art/blockbench/mobs" e x; mkdir -p "$X"; X=$(cygpath -m "$X"); [ -s "$X/$1.casc" ] || cp "$M/$1.casc" "$X/$1.casc" || return 1
  [ -s "$X/$1.glb" ] && [ -s "$X/$1.fbx" ] && { echo "$1 is there already"; return 0; }; local OLDW="$W"; W="$X"; from "$1"; W="$OLDW"
  for e in glb fbx; do [ -s "$X/$1.$e" ] || say 200 "export-$e" c import_export "{\"action\":\"export\",\"path\":\"$X/$1.$e\",\"objects\":\"all\",\"frames\":\"all\",\"timeout\":200}" --timeout 220 | grep FAIL; done; ls -la "$X/$1".* | awk '{printf "%s %s  ", $5, $NF}' | sed "s#$X/##g"; echo; }
FKALL="$FKARMS"',"rig_left_knee_MainPoint","rig_right_knee_MainPoint","rig_left_foot_MainPoint","rig_right_foot_MainPoint"'
# slow <plan without .py> <name> <last> <secondary> "[priority frames]": a plan the whole way, arms and legs on FK, and every check
slow() { lay_plan $1.py $2 back; grep -oE "'neck too far.*" "$W/frames.out"; out $2-plain; LASTF=$3 FKARMS="$FKALL" finish_prio $2 $2-end $4 "$5"; }
judge_slow() { local n; "$BPY" -B "$T/tempo.py" "$W/$1-plain.glb" "$W/$1-end.glb"; float "$W/$1-end.glb"; "$BPY" -B "$T/wrists.py" "$W/$SUIT.glb" "$W/$1-end.glb"; clip_of $1-end $2 >/dev/null; "$BPY" -B "$TOOLS/player-rig/clip_check.py" "$W/$SUIT.glb" "$W/$1-end.clip" "$W/$1-end-cut.glb" | tail -2; "$BPY" -B "$TOOLS/suit-moves/touch.py" "$W/$SUIT.glb" "$W/$1-end.clip" --frames $3 | grep -E " -[0-9.]+ cm" | cut -c1-150; }
# stills <video name> <count> <columns> [width]: frames of a video of ours on one sheet, q-<name>.png
stills() { local a="${W:?}/${1:?}.mp4" b="${W:?}/q-${1:?}"; powershell -NoProfile -ExecutionPolicy Bypass -File "${TOOLS:?}/suit-moves/peek.ps1" "$a" "$b" -Count "$2" -Width "${4:-640}" | tail -1; powershell -NoProfile -ExecutionPolicy Bypass -File prototypes/cascadeur-trials/tile.ps1 "$b" "$b.png" -Columns "$3"; }
# point <plan.py> <step> [more]: one step of points.py on the scene that is open.   contact <plan.py> <names>: do the palms stay on the suit
point() { say 0 "$2" c py "$T/points.py" "{\"plan\":\"$(P $1)\",\"suit\":\"$W/$SUIT.glb\",\"step\":\"$2\"${3:+,$3}}" --timeout 280 | grep FAIL && grep -oE '(File|[A-Za-z]*Error).*' "$W/$2.out" | tail -c 700; tail -c 900 "$W/$2.out"; }
contact() { local p=$1 n a=; shift; for n in "$@"; do case $n in -*) a="$a $n";; *) a="$a $W/$n.glb";; esac; done; "$BPY" -B "$T/contact.py" "$W/$SUIT.glb" "$T/$p" $a; }
# close <name> <out.png or .mp4> [closeup.py's words]: a hand from close by, out of <name>.glb. Cascadeur must be closed
close() { casc_runs && { echo "Cascadeur is open"; return 1; }; free || return 1; local a=$1 b=$2; shift 2; "$BLENDER" -b --factory-startup -P "$T/closeup.py" -- "$W/$a.glb" "$W/$b" "$@" 2>&1 | grep -E "^drawn|Error|error|line [0-9]+"; }
# keys_of <plan.py>: lays the plan's keys on the open scene.   fingertips <plan.py>: after pose, Cascadeur bends all fingers to where the plan's hands want their tips
keys_of() { local F; F=$(python -c "
import importlib.util,sys
sp=importlib.util.spec_from_file_location('p',sys.argv[1]); m=importlib.util.module_from_spec(sp); sp.loader.exec_module(m); print(sorted(set(m.KEYS)|{f for t in getattr(m,'TOUCH',[]) for f in t['keys']}), m.LAST, sep='|')" "$(P $1)"); LASTKEY=${F#*|}; quad_keys "${F#*|}" "${F%|*}" | grep FAIL; say 0 grow c py "$T/grow.py" "{\"last\":${F#*|}}" | grep FAIL && return 1; grep -oE "'was.*[0-9]\}" "$W/grow.out"; }
# breathe [seconds]: after a large edit Cascadeur works through the frames in the background, from front to back, and only while no script runs. What it hasn't reached yet can't be posed: poses, fingertips and constraints late in a long move stayed as they were, with an "ok" (2026-12-24). So a pause between two steps, outside the script
breathe() { sleep ${1:-8}; }
# posed <plan.py>: the poses; prints the keys that miss by more than 3 cm
posed() { breathe; point $1 carry >/dev/null; breathe; point $1 lock >/dev/null; breathe; point $1 solve >/dev/null; grep -q '"ok": true' "$W/solve.out" || { tail -c 500 "$W/solve.out"; return 1; }; breathe; grep -oE "'keys that miss[^]]*\]|'raised, cm': \{[^}]*\}" "$W/solve.out"; }
fingertips() { rm -f "${W:?}/tips.json"; point $1 tips "\"tips\":\"$W/tips.json\"" | grep FAIL; say 0 laid c py "$T/tips.py" "{\"step\":\"put\",\"at\":\"$W/tips.json\"}" --timeout 280 | grep FAIL; python -c "
import re,sys
s=open(sys.argv[1],encoding='utf-8').read(); m=re.search(r\"'missed, cm': (\{.*?\}\}), 'turned\",s)
if not m: print(s[-900:]); sys.exit()
d=eval(m.group(1)); w=sorted(((v,f,n) for f,x in d.items() for n,v in x.items()),reverse=True); print('fingertips:',sum(len(x) for x in d.values()),'missed at most',w[:4], re.search(r'pressed.: (\w+)',s).group(1))" "$W/laid.out"; }
# held <plan without .py> <name> <last> <secondary> "[priority frames]": a plan with hands on the suit, the whole way: pose, fingertips, hands held to the body, physics, export, then contact, speed and whether a glove goes through anything. First, without Cascadeur: rehearse.py --through. <name>.casc is before physics, <name>-end after
held() { from $RIG; keys_of $1.py; posed $1.py > "$W/$2-pose.txt" || { tail -c 600 "$W/$2-pose.txt"; return 1; }; cat "$W/$2-pose.txt"; fingertips $1.py; breathe; point $1.py hold | grep -E "rror|moved" | tail -c 200; keep $2 | grep FAIL; out $2-plain; LASTF=$3 FKARMS="$FKALL" finish_prio $2 $2-end $4 "$5"; contact $1.py $2-plain $2-end; "$BPY" -B "$T/fast.py" "$W/$2-end.glb"; "$BPY" -B "$T/spin.py" "$W/$2-end.glb"; "$BPY" -B "$T/through.py" "$W/$SUIT.glb" "$W/$2-end.glb"; }
# parts <export> <name> <loop> <stop> <last>: start, loop and end as clips of their own, <name>-start, -loop and -end.clip
parts() { local p a b x l; for p in "start 0 $3 --meet $3,$4" "loop $3 $4 --loop" "end $4 $5 --meet $3,$4"; do set -- "$1" "$2" "$3" "$4" "$5"; read -r x a b l <<< "$p"; [ -e "$W/$2-$x.clip" ] && { echo "$2-$x is there already"; return 1; }; python "$TOOLS/suit-moves/cut_glb.py" "$W/$1.glb" "$W/$2-$x-cut.glb" --from $a --to $b --lower 160 $l && python "$TOOLS/player-rig/glb2clip.py" "$W/$2-$x-cut.glb" "$W/$2-$x.clip" $([ $x = loop ] && echo --loop) || return 1; done; }
