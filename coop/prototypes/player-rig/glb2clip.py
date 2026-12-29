# Spike, not shipped: turns an animated .glb (Cascadeur, Blender) into our clip format. Plain Python, nothing to install.
# glb2clip.py in.glb out.clip [--fps 30] [--loop] [--animation name]
# The .glb's skeleton must have our bone names and be bound in the T-pose. Bones we don't know are ignored, but their turns count.
# Cascadeur writes centimetres, Blender metres: the pelvis's height in the T-pose tells which. A clip can only turn bones (and move the pelvis), so bones that got longer are reported.
import json,math,struct,sys
PELVIS=.922     # metres above the ground, in the T-pose

def mul(a,b): ax,ay,az,aw=a; bx,by,bz,bw=b; return (aw*bx+ax*bw+ay*bz-az*by,aw*by-ax*bz+ay*bw+az*bx,aw*bz+ax*by-ay*bx+az*bw,aw*bw-ax*bx-ay*by-az*bz)
def inv(a): return (-a[0],-a[1],-a[2],a[3])
def turn(q,v): r=mul(mul(q,(v[0],v[1],v[2],0)),inv(q)); return r[:3]
def unit(q): l=math.sqrt(sum(c*c for c in q)); return tuple(c/l for c in q)
def quat(m):    # a 4x4 matrix by columns, maybe scaled, to a turn
    c=[[m[i*4+j] for j in range(3)] for i in range(3)]; c=[[v/math.sqrt(sum(w*w for w in k)) for v in k] for k in c]; m00,m10,m20=c[0]; m01,m11,m21=c[1]; m02,m12,m22=c[2]
    t=m00+m11+m22
    if t>0: s=2*math.sqrt(t+1); return ((m21-m12)/s,(m02-m20)/s,(m10-m01)/s,s/4)
    if m00>m11 and m00>m22: s=2*math.sqrt(1+m00-m11-m22); return (s/4,(m01+m10)/s,(m02+m20)/s,(m21-m12)/s)
    if m11>m22: s=2*math.sqrt(1+m11-m00-m22); return ((m01+m10)/s,s/4,(m12+m21)/s,(m02-m20)/s)
    s=2*math.sqrt(1+m22-m00-m11); return ((m02+m20)/s,(m12+m21)/s,s/4,(m10-m01)/s)

def main(a):
    fps=int(a[a.index('--fps')+1]) if '--fps' in a else 30; loop='--loop' in a; want=a[a.index('--animation')+1] if '--animation' in a else None
    d=open(a[0],'rb').read(); assert d[:4]==b'glTF','not a .glb'; n,=struct.unpack_from('<I',d,12); g=json.loads(d[20:20+n]); data=d[28+n:]
    def read(i):
        x=g['accessors'][i]; v=g['bufferViews'][x['bufferView']]; o=v.get('byteOffset',0)+x.get('byteOffset',0); k={'SCALAR':1,'VEC3':3,'VEC4':4,'MAT4':16}[x['type']]; assert x['componentType']==5126,'only plain numbers'; s=v.get('byteStride',k*4)
        return [struct.unpack_from('<%df'%k,data,o+j*s) for j in range(x['count'])]
    nodes=g['nodes']; up=[-1]*len(nodes)
    for i,q in enumerate(nodes):
        for c in q.get('children',[]): up[c]=i
    if not g.get('skins'): sys.exit('The .glb has no skinned mesh, so its T-pose is unknown: export with the reference body.')
    rest={}; where={}
    for s in g['skins']:
        for j,m in zip(s['joints'],read(s['inverseBindMatrices'])):
            q=quat(m); rest[j]=inv(q); t=turn(rest[j],m[12:15]); where[j]=tuple(-c for c in t)
    anim=next((x for x in g['animations'] if want in(None,x.get('name'))),None) or sys.exit('no such animation'); tracks={}; end=0
    for c in anim['channels']:
        s=anim['samplers'][c['sampler']]; t=[x[0] for x in read(s['input'])]; end=max(end,t[-1]); v=read(s['output'])
        if s.get('interpolation')=='CUBICSPLINE': v=v[1::3]
        tracks[c['target']['node'],c['target']['path']]=(t,v,s.get('interpolation')=='STEP')
    def at(i,path,time,default):
        k=tracks.get((i,path))
        if not k: return default
        t,v,step=k; j=0
        while j+1<len(t) and t[j+1]<=time+1e-6: j+=1
        if step or j+1==len(t) or time<=t[j]: return v[j]
        f=(time-t[j])/(t[j+1]-t[j]); x,y=v[j],v[j+1]
        if path=='rotation': y=y if sum(p*q for p,q in zip(x,y))>=0 else tuple(-c for c in y); return unit(tuple(p*(1-f)+q*f for p,q in zip(x,y)))
        return tuple(p*(1-f)+q*f for p,q in zip(x,y))
    def world(i,time,memo):
        if i in memo: return memo[i]
        q=nodes[i]; r=unit(at(i,'rotation',time,tuple(q.get('rotation',(0,0,0,1))))); p=at(i,'translation',time,tuple(q.get('translation',(0,0,0)))); s=q.get('scale',(1,1,1))[0]
        if up[i]>=0: R,P,S=world(up[i],time,memo); p=tuple(b+c for b,c in zip(turn(R,tuple(c*S for c in p)),P)); r=mul(R,r); s*=S
        memo[i]=(r,p,s); return memo[i]
    bones=[j for j in sorted(rest,key=lambda j:len(path(up,j))) if nodes[j]['name'].startswith('rig_')]; parent=[]
    for j in bones:
        k=up[j]
        while k>=0 and k not in bones: k=up[k]
        parent.append(bones.index(k) if k>=0 else -1)
    root=next(i for i,j in enumerate(bones) if nodes[j]['name']=='rig_pelvis'); high=where[bones[root]][1]; per=next((u for u in(1,100) if abs(high/u-PELVIS)<.02),None)
    if per is None: sys.exit('The pelvis rests at a height of %.3f, not at %.3f m (or 100 times that): wrong scale, or not bound in the T-pose.'%(high,PELVIS))
    frames=int(round(end*fps))+(0 if loop else 1)
    flip=lambda q:(q[0],-q[1],-q[2],q[3])      # glTF looks at the same body from the other side: x is mirrored
    out=bytearray(b'SCAN'+struct.pack('<BBBHB',1,fps,loop,frames,len(bones)))
    for j in bones: s=nodes[j]['name'].encode(); out+=bytes([len(s)])+s
    longest=(0,'',0)
    for f in range(frames):
        memo={}; D=[mul(world(j,f/fps,memo)[0],inv(rest[j])) for j in bones]; p=world(bones[root],f/fps,memo)[1]; o=where[bones[root]]
        for i,j in enumerate(bones):
            if parent[i]<0: continue
            k=bones[parent[i]]; longest=max(longest,(abs(math.dist(world(j,f/fps,memo)[1],world(k,f/fps,memo)[1])-math.dist(where[j],where[k]))/per*1000,nodes[j]['name'],f))
        out+=struct.pack('<3h',*(max(-32767,min(32767,round(c/per/0.0002))) for c in(o[0]-p[0],p[1]-o[1],p[2]-o[2])))
        for i in range(len(bones)):
            q=unit(flip(mul(inv(D[parent[i]]),D[i]) if parent[i]>=0 else D[i])); big=max(range(4),key=lambda c:abs(q[c])); q=q if q[big]>0 else tuple(-c for c in q)
            a3=[round((c/0.70710678+1)/2*32767) for k,c in enumerate(q) if k!=big]; out+=struct.pack('<3H',a3[0]|(big>>1)<<15,a3[1]|(big&1)<<15,a3[2])
    open(a[1],'wb').write(out); print('%s: %d bones, %d frames at %d a second, %d bytes; the file counts in %s'%(a[1],len(bones),frames,fps,len(out),'centimetres' if per==100 else 'metres'))
    if longest[0]>3: print('WARNING: %s is %.0f mm further from its parent than at rest, in frame %d. The clip leaves that out, so hands and feet end up elsewhere.'%(longest[1],longest[0],longest[2]))
def path(up,j):
    r=[]
    while j>=0: r.append(j); j=up[j]
    return r
if __name__=='__main__': main(sys.argv[1:])
