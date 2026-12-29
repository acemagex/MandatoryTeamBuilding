# Does the four-legged AutoPosing (Pro only) work on our blocky bodies? From the root of the worktree, in Git Bash, inside a place on the PC:   source prototypes/cascadeur-trials/quad.sh; quad_open; quad_rig beast
# Everything it reads and writes is in local/cascadeur/trials/quad. It opens no scene of ours, only copies.
T="$(cygpath -m "$PWD")/prototypes/cascadeur-trials"; Q="$(cygpath -m "$PWD")/local/cascadeur/trials/quad"
source prototypes/suit-moves/make.sh 2>/dev/null; LOC="$Q"
quad_place() { local l; l=$(ls -tr "$(dirname "$Q")"/place*.log 2>/dev/null | tail -1 | tr "\n" "\0" | xargs -0 cat | grep -E "PLACE (HELD|LET GO)" | tail -1); case "$l" in *HELD*) echo "$l";; *) echo "NO PLACE HELD: $l"; return 1;; esac; }
free() { quad_place >/dev/null || { echo "OUR PLACE IS OVER"; return 1; }; }
q() { local name=$1 body=$2 a=$3; free || return 1; say 6000 "$name" c py "$T/quad.py" "{\"folder\":\"$Q\",\"body\":\"$body\",$a}" --timeout 280; }
quad_open() { quad_place && open_suit; }
# quad_rig <body> [name of the scene] ["mend":true]
quad_rig() { local b=$1 n=${2:-$1}; say 200 new c scene '{"action":"new"}' && say 500 import c import_export "{\"action\":\"import_model\",\"path\":\"$Q/$b.glb\",\"enter_rig_mode\":true,\"timeout\":200}" --timeout 220 && q rig "$b" "\"step\":\"rig\"${3:+,$3}" && keep "$n"; }
quad_keys() { say 200 range c timeline "{\"action\":\"set_range\",\"first\":0,\"last\":$1}" && say 200 keys c keys "{\"action\":\"set\",\"frames\":$2}" && say 200 curves c keys "{\"action\":\"interpolation\",\"start\":0,\"end\":$1,\"kind\":\"bezier_clamped\"}"; }
# quad_sheet <picture> <frames> [view]
quad_sheet() { rm -f "$Q/$1.png"; say 300 sheet c render "{\"action\":\"contact_sheet\",\"path\":\"$Q/$1.png\",\"frames\":$2,\"columns\":4,\"cell_width\":480,\"camera_preset\":\"${3:-left}\"}" --timeout 200; }
# quad_sprint <name> <slots> [more]: a clean leshy4, the present sprint's seven poses from these slots only, the comparison and a picture
quad_sprint() { local K="[0,4,8,12,16,20,24]"; tidy; sleep 2; say 200 open c scene "{\"action\":\"open\",\"path\":\"$Q/leshy4.casc\"}" --timeout 200 >/dev/null; quad_keys 24 "$K" >/dev/null; q hold leshy4 "\"step\":\"hold\",\"keys\":$K,\"back\":1115,\"slots\":[$2]${3:+,$3}" >/dev/null || { tail -c 500 "$Q/hold.out"; return 1; }
  grep -o "'missed by cm'.*'went" "$Q/hold.out" | grep -oE "[0-9]+\.[0-9]" | sort -n | tail -1 | sed 's/^/held points missed by at most cm: /'; q compare leshy4 "\"step\":\"compare\",\"keys\":$K,\"back\":1115" >/dev/null; python "$T/quad_table.py" "$Q/compare.out"; quad_sheet "$1" "$K" left | grep -E "ok$|FAIL"; }
filters() { say 500 filters c py "$T/filters.py" "$1"; }
# quad_physics <name>: the corrector alone on the sprint that is open, then the comparison, a picture and the export
quad_physics() { filters '{"on":["Physics corrector"]}' >/dev/null && physics > "$Q/physics.txt" && q compare leshy4 '"step":"compare","keys":[0,4,8,12,16,20,24],"back":1115' >/dev/null && python "$T/quad_table.py" "$Q/compare.out" | tail -1 && quad_sheet "$1" "[0,4,8,12,16,20,24]" left | grep -E "ok$|FAIL" && export_move "$1" | grep -E "ok$|FAIL"; }
