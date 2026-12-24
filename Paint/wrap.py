"""Finish the two-sided atlas after atlas.py. Both detail levels share the result.
Only paint coordinates change on Saddle. On Cowl, clip the original triangles
that crossed the centre line to avoid putting half a roof on the opposite skin.
All work is offline. Coordinates and station tables are in Blender metres.
"""
import ast, math, struct, io, hashlib
from functools import lru_cache
from pathlib import Path
import numpy as np
D=Path(__file__).resolve().parents[1]
def table(file,name):
    for node in ast.parse((D/'Model'/file).read_text(encoding='utf8')).body:
        if isinstance(node,ast.Assign) and getattr(node.targets[0],'id','')==name:
            return ast.literal_eval(node.value)
    raise KeyError(name)
rails=table('boom_root.py','root_rails')
tube=table('body.py','boomT')
cowl=table('transmission.py','cowl')
def section(y,t):
    if y<=t[0][0]:return t[0][1:]
    if y>=t[-1][0]:return t[-1][1:]
    j=next(j for j,s in enumerate(t) if s[0]>=y)
    a,b,c,d=t[max(0,j-2)],t[j-1],t[j],t[min(j+1,len(t)-1)]
    w=c[0]-b[0];f=(y-b[0])/w
    return tuple((1-f)**2*((1+2*f)*q+f*w*(r-p)/(c[0]-a[0]))+
                 f*f*((3-2*f)*r+(f-1)*w*(s-q)/(d[0]-b[0]))
                 for p,q,r,s in zip(a[1:],b[1:],c[1:],d[1:]))
def clamp(f):return max(0.,min(1.,f))
@lru_cache(None)
def saddle_at(y):
    sole,mid,r,_=section(y,rails)
    _,axis,h=section(y,tube)
    f=clamp((y-1.893)/(2.478-1.893))
    return sole,mid,r,max(.001,axis+h-mid),1-f**3*(10+f*(6*f-15))
def saddle(x,y,z):
    sole,mid,r,thickness,k=saddle_at(y)
    # Roll across the crown and return instead of choosing a new UV island
    # as each polygon's slope passes a threshold. Feather into the tail tube.
    t=clamp((z-mid)/thickness)
    upper=.285*t*t*max(0.,r-abs(x))
    lower=.25*clamp((mid-z)/.06)*max(0.,sole-abs(x))
    return y,z+k*(upper-lower)
@lru_cache(None)
def wall(y,z):
    # Invert the rake to recover the cross section at the actual vertex.
    lo,hi=-.263,1.205
    for i in range(20):
        a=(lo+hi)*.5
        f=clamp((a-.695)/.51)
        if a+.535*(z-2.15)*f*f*(3-2*f)<y:lo=a
        else:hi=a
    w,b,t,_,r=section((lo+hi)*.5,cowl)
    width=w*(1-.105*(t-z)/(t-b))
    return width,2*clamp((z-b)/(t-b))-1
def cover(x,y,z,cap):
    if cap:
        # The aft closure and three planar cheek closures are separate faces.
        if cap==1:return -1.16+x,z+.742
        return {2:-2.18,3:-1.91,4:-1.635}[cap]+abs(x),z+.742
    w,t=wall(y,z)
    return y-.325,z+.698+.86*t*max(0.,w-abs(x))
def uv(u,h,port):
    a=(u+2.25)/8.
    return (a if port else 1-a),(h+.25)/8.+(.5 if port else 0.)
def rewrap(name,v,pivot,sets):
    if name not in ('Saddle','Cowl'):return v
    ids=np.unique(np.concatenate([s['AircraftSkin'].ravel() for s in sets]))
    assert all(not np.intersect1d(ids,t).size for s in sets for m,t in s.items() if m!='AircraftSkin')
    xyz=(v[:,:3].astype(float)+pivot)[:,[0,2,1]]*[-1,-1,1]+[0,0,1.23]
    if name=='Saddle':
        for j in ids:
            x,y,z=xyz[j]
            port=v[j,7]>.5
            u=(v[j,6] if port else 1.-float(v[j,6]))*8.-2.25
            h=(float(v[j,7])-.5*port)*8.-.25
            if abs(u-y+.53)<.00002 or (abs(u-y)<.00002 and abs(h-z)<.00002):
                v[j,6:]=uv(*saddle(x,y,z),port)
        return v
    # Keep both skins independent on the large, previously shared roof quads.
    # Interpolate all physical attributes exactly on each original edge.
    rows=list(v);index={}
    def vertex(a,b,cap,side):
        if a>b:a,b=b,a
        key=(a,b,cap,side)
        if key in index:return index[key]
        if a!=b:
            f=xyz[a,0]/(xyz[a,0]-xyz[b,0])
            row=v[a].astype(float)*(1-f)+v[b].astype(float)*f
            row[0]=-pivot[0];row[3:6]/=np.linalg.norm(row[3:6])
            x,y,z=0.,*list(xyz[a,1:]*(1-f)+xyz[b,1:]*f)
        else:
            row=v[a].copy();x,y,z=xyz[a]
        row[6:]=uv(*cover(x,y,z,cap),side>0)
        index[key]=len(rows);rows.append(row)
        return index[key]
    for ms in sets:
        faces=[]
        for tri in ms['AircraftSkin']:
            x,y,z=xyz[tri].T
            cap=0
            if max(abs(y-1.205-.535*(z-2.15)))<.000005:cap=1
            elif max(abs(y+.263))<.000005:cap=2
            elif max(abs(y-.285))<.000005:cap=3
            elif max(abs(y-.277))<.000005:cap=4
            for side in (1,-1):
                if max(x*side)<=0:continue
                poly=[]
                for a,b in zip(tri,(tri[1],tri[2],tri[0])):
                    if xyz[a,0]*side>=0:poly.append(vertex(a,a,cap,side))
                    if xyz[a,0]*xyz[b,0]<0:poly.append(vertex(a,b,cap,side))
                for j in range(2,len(poly)):faces.append([poly[0],poly[j-1],poly[j]])
        ms['AircraftSkin']=np.asarray(faces,dtype='<i4')
    used=np.unique(np.concatenate([t.ravel() for s in sets for t in s.values()]))
    remap=np.full(len(rows),-1,np.int32);remap[used]=np.arange(len(used))
    for s in sets:
        for m in s:s[m]=remap[s[m]]
    return np.asarray(rows,dtype='<f4')[used]
def bake(path,dest):
    f=io.BytesIO(path.read_bytes());g=io.BytesIO()
    def n():return struct.unpack('<i',f.read(4))[0]
    def put(k):g.write(struct.pack('<i',int(k)))
    def key():return f.read(n()).decode()
    def text(t):b=t.encode();put(len(b));g.write(b)
    assert n()==6031;put(6031)
    count=n();put(count)
    for i in range(count):text(key());g.write(f.read(32))
    count=n();put(count)
    for i in range(count):
        name=key();text(name)
        p=f.read(12);g.write(p)
        v=np.frombuffer(f.read(n()*32),'<f4').reshape(-1,8).copy()
        sets=[]
        for lod in (0,1):
            s={}
            for _ in range(n()):
                m=key();s[m]=np.frombuffer(f.read(n()*4),'<i4').reshape(-1,3)
            sets.append(s)
        q=rewrap(name,v,np.frombuffer(p,'<f4').astype(float),sets)
        put(len(q));g.write(q.tobytes())
        for s in sets:
            put(len(s))
            for m,t in s.items():
                text(m);put(t.size);g.write(t.tobytes())
        if name in ('Saddle','Cowl'):print(name,len(v),len(q),[len(ms['AircraftSkin']) for ms in sets])
    assert not f.read(1)
    dest.write_bytes(g.getvalue())
    print(hashlib.sha256(g.getvalue()).hexdigest())
if __name__=='__main__':
    src=D/'Baked/Aircraft.bin'
    bake(src,src)
