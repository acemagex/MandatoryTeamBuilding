# <suit>-hands.json (the game side's places of each finger's last joint and tip) as rig2.py's "tips": {the makers' slot: the way from that joint to the tip, cm}
import json, sys
SLOT = {'index3': 'index_finger_%s_3', 'middle3': 'middle_finger_%s_3', 'ring3': 'ring_finger_%s_3', 'pinky3': 'pinky_%s_3', 'thumb2': 'thumb_%s_3'}; out = {}
for hand, ends in json.load(open(sys.argv[1], encoding='utf-8')).items():
    if isinstance(ends, dict):
        for joint, e in ends.items(): out[SLOT[joint.rsplit('_', 1)[1]] % ('l' if 'left' in hand else 'r')] = [round(t - j, 3) for t, j in zip(e['tip'], e['joint'])]
print(json.dumps(out, separators=(',', ':')))
