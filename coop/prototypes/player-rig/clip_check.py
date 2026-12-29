# Spike, not shipped: is a clip right, and how does it look on the suit? Without the game and without Cascadeur. Needs numpy: run it with Blender's own Python.
# clip_check.py suit.glb out.clip exported.glb [--sheet out.png] [--frames 0,15,30] [--from front|side|back]
# 1. Plays our clip on the suit's joints and compares every joint with where the exported file has it. 2. Says where skin stretches. 3. Draws the suit.
import json,math,struct,sys,zlib
import numpy as np
def load(p): d=open(p,'rb').read(); n,=struct.unpack_from('<I',d,12); return json.loads(d[20:20+n]),d[28+n:]
def read(f,i):
    g,d=f; x=g['accessors'][i]; v=g['bufferViews'][x['bufferView']]; k={'SCALAR':1,'VEC3':3,'VEC4':4,'MAT4':16}[x['type']]; t={5126:'<f4',5123:'<u2',5121:'u1',5125:'<u4'}[x['componentType']]; o=v.get('byteOffset',0)+x.get('byteOffset',0); size=np.dtype(t).itemsize*k; s=v.get('byteStride',size)
    return np.frombuffer(b''.join(d[o+j*s:o+j*s+size] for j in range(x['count'])) if s!=size else d[o:o+size*x['count']],t).reshape(x['count'],k)
def mat(q):
    x,y,z,w=np.asarray(q,float)/np.linalg.norm(q); return np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
def rest(f):    # where every joint is bound
    g=f[0]; s=g['skins'][0]; r={}
    for j,m in zip(s['joints'],read(f,s['inverseBindMatrices'])): m=m.reshape(4,4).T; r[g['nodes'][j]['name']]=np.linalg.inv(m)[:3,3]
    return r
def exported(f):    # a function: seconds -> where every node is
    g=f[0]; nodes=g['nodes']; up=[-1]*len(nodes); tracks={}; end=0
    for i,q in enumerate(nodes):
        for c in q.get('children',[]): up[c]=i
    a=g['animations'][0]
    for c in a['channels']:
        s=a['samplers'][c['sampler']]; t=read(f,s['input'])[:,0]; v=read(f,s['output']); v=v[1::3] if s.get('interpolation')=='CUBICSPLINE' else v; tracks[c['target']['node'],c['target']['path']]=(t,v); end=max(end,t[-1])
    def value(i,path,s,default):
        if (i,path) not in tracks: return np.array(default,float)
        t,v=tracks[i,path]; k=int(np.clip(np.searchsorted(t,s)-1,0,max(0,len(t)-2))); 
        if len(t)==1: return v[0].astype(float)
        u=np.clip((s-t[k])/(t[k+1]-t[k]),0,1); x,y=v[k].astype(float),v[k+1].astype(float); y=-y if path=='rotation' and x@y<0 else y; return x*(1-u)+y*u
    def at(s):
        done={}
        def go(i):
            if i in done: return done[i]
            q=nodes[i]; R=mat(value(i,'rotation',s,q.get('rotation',(0,0,0,1)))); p=value(i,'translation',s,q.get('translation',(0,0,0))); k=q.get('scale',(1,1,1))[0]
            if up[i]>=0: A,b,m=go(up[i]); R,p,k=A@R,A@(p*m)+b,k*m
            done[i]=(R,p,k); return done[i]
        return {q.get('name'):go(i)[1] for i,q in enumerate(nodes)}
    return at,end
def clip(p):    # our own format, read by hand, so a mistake in Clip.cs or glb2clip.py can't hide itself
    d=open(p,'rb').read(); assert d[:4]==b'SCAN'; _,fps,loop,frames,n=struct.unpack_from('<BBBHB',d,4); o=10; names=[]
    for _ in range(n): l=d[o]; names.append(d[o+1:o+1+l].decode()); o+=1+l
    turns=np.zeros((frames,n,4)); moves=np.zeros((frames,3))
    for f in range(frames):
        moves[f]=np.array(struct.unpack_from('<3h',d,o))*.0002; o+=6
        for i in range(n):
            a,b,c=struct.unpack_from('<3H',d,o); o+=6; big=(a>>15)<<1|b>>15; v=[(x&32767)/32767*2-1 for x in(a,b,c)]; v=[x*.70710678 for x in v]; q=np.insert(np.array(v),big,math.sqrt(max(0,1-sum(x*x for x in v)))); turns[f,i]=q
    return names,turns,moves,fps,loop
def pose(names,turns,move,where,up):    # world turn and place of every bone, as the game counts (right is +x). A bone that the clip doesn't name (an older clip on a suit with more bones) turns with the one it hangs on, as in the game
    R={};P={};own=dict(zip(names,turns))
    def put(n):
        if n in R: return
        k=up.get(n); k=k if k in where else None; q=mat(own[n]) if n in own else np.eye(3)
        if k is None: R[n],P[n]=q,where[n]+move
        else: put(k); R[n],P[n]=R[k]@q,P[k]+R[k]@(where[n]-where[k])
    for n in where: put(n)
    return R,P
def draw(v,m,color,tri,eye,at,H=420,W=300,high=2.3):
    f=np.array(at,float)-eye; f/=np.linalg.norm(f); r=np.cross((0,1,0),f); r/=np.linalg.norm(r); u=np.cross(f,r); a=(v-eye)@np.stack([r,u,f],1); k=H/high; x=(W/2+(a[:,0])*k)[tri]; y=(H/2-(a[:,1])*k)[tri]; z=a[:,2][tri]
    A=(x[:,1]-x[:,0])*(y[:,2]-y[:,0])-(x[:,2]-x[:,0])*(y[:,1]-y[:,0]); fn=np.cross(v[tri[:,1]]-v[tri[:,0]],v[tri[:,2]]-v[tri[:,0]]); ok=np.nonzero((fn@f<0)&(np.abs(A)>1e-6)&(x.max(1)>0)&(x.min(1)<W)&(y.max(1)>0)&(y.min(1)<H))[0]; img=np.full((H,W,3),.05); zb=np.full((H,W),99.); sun=-f*.7+u*.6-r*.4; sun/=np.linalg.norm(sun)
    for i in ok:
        x0,x1=max(0,int(x[i].min())),min(W-1,int(x[i].max())+1); y0,y1=max(0,int(y[i].min())),min(H-1,int(y[i].max())+1); gx,gy=np.meshgrid(np.arange(x0,x1+1)+.5,np.arange(y0,y1+1)+.5); a0=((x[i,1]-gx)*(y[i,2]-gy)-(x[i,2]-gx)*(y[i,1]-gy))/A[i]; a1=((x[i,2]-gx)*(y[i,0]-gy)-(x[i,0]-gx)*(y[i,2]-gy))/A[i]; a2=1-a0-a1; zz=a0*z[i,0]+a1*z[i,1]+a2*z[i,2]; inn=(a0>=-1e-4)&(a1>=-1e-4)&(a2>=-1e-4)&(zz<zb[y0:y1+1,x0:x1+1])
        if inn.any(): n=m[tri[i]].mean(0); img[y0:y1+1,x0:x1+1][inn]=color[tri[i,0]]*(.18+.9*max(0,n@sun/max(np.linalg.norm(n),1e-6))); zb[y0:y1+1,x0:x1+1][inn]=zz[inn]
    return img
def png(fn,a):
    a=(np.clip(a,0,1)**.6*255).astype(np.uint8); h,w=a.shape[:2]; c=lambda t,d:struct.pack('>I',len(d))+t+d+struct.pack('>I',zlib.crc32(t+d)); open(fn,'wb').write(b'\x89PNG\r\n\x1a\n'+c(b'IHDR',struct.pack('>2I5B',w,h,8,2,0,0,0))+c(b'IDAT',zlib.compress(b''.join(b'\0'+a[i].tobytes() for i in range(h))))+c(b'IEND',b''))
def main(a):
    get=lambda k,d:a[a.index(k)+1] if k in a else d; suit,theirs=load(a[0]),load(a[2]); names,turns,moves,fps,loop=clip(a[1]); mirror=np.array([-1.,1,1]); place={n:p*mirror/100 for n,p in rest(suit).items()}; g=suit[0]; up={g['nodes'][j]['name']:None for j in g['skins'][0]['joints']}
    for q in g['nodes']:
        for c in q.get('children',[]): up[g['nodes'][c]['name']]=q['name']
    other=rest(theirs); per=100 if other['rig_pelvis'][1]>10 else 1; bad=0
    lost=[n for n in place if n not in names]; print('bones in the suit but not in the clip: '+(', '.join(lost)+' (each turns with the one it hangs on)' if lost else 'none')); far=max((np.linalg.norm(other[n]*mirror/per-place[n]),n) for n in names if n in place and n in other); print('rest pose: joints off by at most %.1f mm (%s) %s'%(far[0]*1000,far[1],'ok' if far[0]<.003 else 'WRONG: not our skeleton, or not bound in the T-pose')); bad+=far[0]>=.003
    at,end=exported(theirs); worst=(0,'',0); posed=[]
    for f in range(len(turns)):
        R,P=pose(names,turns[f],moves[f],place,up); posed.append((R,P)); w=at(f/fps)
        for n in names: worst=max(worst,(np.linalg.norm(w[n]*mirror/per-P[n]),n,f))
    print('%d frames at %d a second%s; joints off by at most %.1f mm (%s, frame %d) %s'%(len(turns),fps,', a loop' if loop else '',worst[0]*1000,worst[1],worst[2],'ok' if worst[0]<.005 else 'WRONG')); bad+=worst[0]>=.005
    if loop: seam=max((2*math.degrees(math.acos(min(1,abs(turns[0][i]@turns[-1][i])))),n) for i,n in enumerate(names)); print('from the last frame to the first: %s turns by %.1f degrees'%(seam[1],seam[0]))
    V=[];N=[];B=[];S=[];C=[];T=[];o=0; joint=[g['nodes'][j]['name'] for j in g['skins'][0]['joints']]
    for m in g['meshes']:
        q=m['primitives'][0]; t=q['attributes']; v=read(suit,t['POSITION'])*mirror/100; V.append(v); N.append(read(suit,t['NORMAL'])*mirror); B.append(read(suit,t['JOINTS_0']).astype(int)); S.append(read(suit,t['WEIGHTS_0'])); C.append(np.tile(g['materials'][q['material']]['pbrMetallicRoughness']['baseColorFactor'][:3],(len(v),1))); T.append(read(suit,q['indices']).reshape(-1,3)[:,[0,2,1]].astype(int)+o); o+=len(v)
    V,N,B,S,C,T=[np.concatenate(x) for x in(V,N,B,S,C,T)]; E=np.unique(np.sort(np.concatenate([T[:,[0,1]],T[:,[1,2]],T[:,[2,0]]]),1),axis=0); L=np.linalg.norm(V[E[:,0]]-V[E[:,1]],axis=1)
    def skin(f):
        R,P=posed[f]; r=np.array([R.get(n,np.eye(3)) for n in joint]); p=np.array([P[n]-R[n]@place[n] if n in P else np.zeros(3) for n in joint]); return np.einsum('vk,vkij,vj->vi',S,r[B],V)+np.einsum('vk,vki->vi',S,p[B]),np.einsum('vk,vkij,vj->vi',S,r[B],N)
    most=(0,0,0)
    for f in range(0,len(turns),5):
        v,_=skin(f); long=np.linalg.norm(v[E[:,0]]-v[E[:,1]],axis=1)-L; i=int(long.argmax()); most=max(most,(long[i],f,i))
    near=joint[B[E[most[2],0]][S[E[most[2],0]].argmax()]]; print('skin stretches by at most %.0f mm, near %s in frame %d: %s'%(most[0]*1000,near,most[1],'look there' if most[0]>.08 else 'fine'))
    out=get('--sheet',None)
    if out:
        pick=[int(x) for x in get('--frames',','.join(str(round(i*(len(turns)-1)/7)) for i in range(8))).split(',')]; way={'front':(-1.2,.5,5),'side':(5,.3,.6),'back':(1.2,.6,-5)}; rows=[]
        for view in ([get('--from','')] if '--from' in a else ['front','side']):
            line=[]
            for f in pick: v,m=skin(f); c=posed[f][1]['rig_spine1']; line.append(draw(v,m,C,T,c+np.array(way[view]),c))
            rows.append(np.concatenate(line,1))
        png(out,np.concatenate(rows,0)); print('drawn: '+out+', frames '+', '.join(map(str,pick)))
    return 1 if bad else 0
if __name__=='__main__': sys.exit(main(sys.argv[1:]))
