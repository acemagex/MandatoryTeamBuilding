# Spike, not shipped. python prototypes/player-rig/addresses.py, from the root of the repo.
# Every address written in the prototypes has to be a key in the game's catalogue. Folder constants are joined with what follows them.
import json,base64,struct,re
j=json.load(open(r"C:\Program Files (x86)\Steam\steamapps\common\Hardspace Shipbreaker\Shipbreaker_Data\StreamingAssets\aa\catalog.json",encoding='utf-8')); k=base64.b64decode(j['m_KeyDataString']); n=struct.unpack_from('<i',k,0)[0]
keys=set(m.group().decode() for m in re.finditer(rb'[ -~]{6,}',k)); b=base64.b64decode(j['m_BucketDataString']); o=4; exact=set()
for i in range(struct.unpack_from('<i',b,0)[0]):
    at,c=struct.unpack_from('<ii',b,o); o+=8+4*c
    if k[at]==0: l=struct.unpack_from('<i',k,at+1)[0]; exact.add(k[at+5:at+5+l].decode())
for f in('Body','Gallery'):
    s=open('prototypes/player-rig/%s.cs'%f,encoding='utf-8').read(); con=dict(re.findall(r'\b(\w+) = "((?:Assets|Prefabs)/[^"]*/)"',s))
    for name,rest in re.findall(r'\b(\w+) \+ "([^"]+)"',s):
        if name in con and rest.endswith(('.prefab','.fbx','.mat')): print('ok  ' if con[name]+rest in exact else 'MISSING',con[name]+rest)
    for a in re.findall(r'"((?:Assets|Prefabs)/[^"]+\.\w+)"',s): print('ok  ' if a in exact else 'MISSING',a)
    if 'Clips' in con:
        for c in re.search(r'var want = new\[\] \{([^}]*)\}',s).group(1).replace('"','').split(','): a=con['Clips']+'anim_player_'+c.strip()+'.fbx'; print('ok  ' if a in exact else 'MISSING',a[-40:])
