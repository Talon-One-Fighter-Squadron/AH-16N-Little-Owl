"""Offline mesh simplification for the Little Owl Blender-to-Unity intermediate.

Requires NumPy and meshoptimizer (included with Blender 5.3 on Windows).
Keep the Blender export as an independent source and specify a fresh destination.
No dependency is shipped with the mod or loaded at runtime.
"""
from pathlib import Path
import io,struct,ctypes as ct
import numpy as np
DLL=Path(r'C:\Program Files\Blender Foundation\Blender 5.3\blender.shared\meshoptimizer.dll')
def readfile(path):
    data=path.read_bytes()
    src=io.BytesIO(data)
    def word():return struct.unpack('<I',src.read(4))[0]
    def string():return src.read(word()).decode()
    assert word()==6031
    for n in range(word()):string();src.read(32)
    count=word()
    prelude=data[:src.tell()]
    parts={}
    for n in range(count):
        key=string()
        pivot=src.read(12)
        xyz=np.frombuffer(src.read(word()*32),dtype='<f4').reshape(-1,8)
        levels=[]
        for level in range(2):
            slots=[]
            for _ in range(word()):
                mat=string()
                tri=np.frombuffer(src.read(word()*4),dtype='<u4').reshape(-1,3)
                assert np.max(tri)<len(xyz)
                slots.append((mat,tri))
            levels.append(slots)
        assert key not in parts
        parts[key]=(pivot,xyz,levels)
    assert src.tell()==len(data)
    return prelude,parts
def writedata(prelude,parts):
    dst=io.BytesIO()
    dst.write(prelude)
    def word(x):dst.write(struct.pack('<I',x))
    def string(s):b=s.encode();word(len(b));dst.write(b)
    for key,(pivot,xyz,levels) in parts.items():
        string(key);dst.write(pivot);word(len(xyz));dst.write(xyz.astype('<f4',copy=False).tobytes())
        for level in levels:
            word(len(level))
            for mat,tri in level:
                string(mat);word(tri.size);dst.write(tri.astype('<u4',copy=False).tobytes())
    return dst.getvalue()
def wrapper(dll=DLL):
    m=ct.CDLL(str(dll.resolve()))
    P,Z,F,U=ct.c_void_p,ct.c_size_t,ct.c_float,ct.c_uint
    m.meshopt_simplifyWithAttributes.argtypes=[P,P,Z,P,Z,Z,P,Z,P,Z,P,Z,F,U,P]
    m.meshopt_simplifyWithAttributes.restype=Z
    m.meshopt_optimizeVertexCache.argtypes=[P,P,Z,Z]
    m.meshopt_optimizeVertexCache.restype=None
    return m
def reduce(m,v,t,error=0.0001,weights=(0.005,0.20),ratio=0.25,locks=None,cache=False):
    assert v.dtype==np.float32 and v.flags.c_contiguous and t.dtype==np.uint32 and t.flags.c_contiguous
    if locks is not None: assert locks.shape==(len(v),) and locks.dtype==np.uint8 and locks.flags.c_contiguous
    w=np.asarray([weights[0]]*3+[weights[1]]*2,dtype=np.float32)
    out=np.empty_like(t)
    err=ct.c_float()
    # Keep material boundaries, use sparse subset remap and work in absolute units.
    n=m.meshopt_simplifyWithAttributes(out.ctypes.data,t.ctypes.data,t.size,v.ctypes.data,len(v),v.strides[0],v.ctypes.data+12,v.strides[0],w.ctypes.data,5,None if locks is None else locks.ctypes.data,int(len(t)*ratio)*3,error,1|2|4,ct.byref(err))
    assert n%3==0 and 0<=n<=t.size
    out=out[:n//3]
    if cache and len(out):
        saved=out
        out=np.empty_like(saved)
        m.meshopt_optimizeVertexCache(out.ctypes.data,saved.ctypes.data,n,len(v))
    return out,err.value

# Deliberately exclude skinning, glass, badges, displays, weapons, rotors and
# collision hulls. Those have extra constraints or rely on their vertex order.
FRAME=set('Keel BowL BowR Cabin PostL PostR CoverL CoverR Nose Cowl Mast Engine Boom Saddle Fin TailDrive Gimbal OpticalBall MissionRack Radome'.split())
SKIP=set('Fastener Ink DeckInk DialPrint DialHand Optics LensBlue Acrylic'.split())
def simplify_part(m,key,pv,near=.00025,far=.0018,strict=False,order=False,normalize=True):
    pivot,v,levels=pv
    if key not in FRAME:return pv
    # Lock edges where separate material passes meet, split UV and hard normal
    # seams, and extrema so all draws use the original AABBs.
    def locks_for(slots,i):
        mask=np.zeros(len(v),'u1')
        seen=np.zeros(len(v),'u1')
        used=[]
        for mat,t in slots:
            mask[t] |= seen[t]
            seen[t]=1
            used.append(t.ravel())
        active=np.unique(np.concatenate(used))
        pos=v[active,:3]
        if i==0 or strict:
            p=np.ascontiguousarray(pos).view('V12').ravel()
            _,ids,cnt=np.unique(p,return_inverse=True,return_counts=True)
            mask[active[cnt[ids]>1]]=1
        mask[active[pos.argmax(axis=0)]]=1
        mask[active[pos.argmin(axis=0)]]=1
        if key=='Boom':
            # The 160-triangle faction badge decal sits only 1.7 mm proud.
            h=-(v[:,2]+np.frombuffer(pivot,'<f4')[2])
            mask[(h>2.84)&(h<3.42)]=1
        return mask
    out=[]
    for i,slots in enumerate(levels):
        edited=[]
        if slots:
            mask=locks_for(slots,i)
            for mat,t in slots:
                tri=t
                if len(t)>=192 and mat not in SKIP:
                    wt=((.35,.9) if mat=='AircraftSkin' else (.11,.2)) if not i else ((.065,.45) if mat=='AircraftSkin' else (.025,.09))
                    tr,err=reduce(m,v,t,far if i else near,wt,.10 if i else .32,mask,order)
                    if len(tr)<len(t) or order:
                        assert len(tr)>0 and np.isin(tr,t).all(),(key,i,mat)
                        # Some sources include existing degenerate faces. If a protected
                        # vertex exists only on one such face and is lost, retain this slot.
                        if not np.isin(t[mask[t]>0],tr).all(): tr=t
                        tri=tr
                edited.append((mat,tri))
        out.append(edited)
    if not normalize:return pivot,v,out
    # Both LODs share a source vertex array. Keep the original relative order
    # and remap only unused entries. The Unity importer compacts LOD1 again.
    keep=np.zeros(len(v),bool)
    for slots in out:
        for mat,tri in slots:keep[tri]=True
    remap=(np.cumsum(keep,dtype=np.uint32)-1)
    return pivot,v[keep], [[(mat,remap[tri]) for mat,tri in slots] for slots in out]
def count(pv):
    pivot,v,levels=pv
    n,f=[sum(len(t) for _,t in l) for l in levels]
    if f==0 or f>.84*n:f=n
    return np.array([n,f,len(v)])

def bake(source,output,dll=DLL,near=.00025,far=.0018,strict=False,order=False):
    if not 0<=near<=far<=.01:raise ValueError('Expected 0 <= near <= far <= .01 metres')
    if source.resolve()==output.resolve():raise ValueError('Use a separate output file')
    m=wrapper(dll)
    header,parts=readfile(source)
    if writedata(header,parts)!=source.read_bytes():raise ValueError('Unsupported binary format')
    if not FRAME.issubset(parts):raise ValueError('Aircraft is missing expected frame parts')
    total=np.zeros(3,np.int64)
    result={}
    for key,pv in parts.items():
        new=simplify_part(m,key,pv,near,far,strict,order)
        result[key]=new
        if key in FRAME:
            delta=count(pv)-count(new)
            total+=delta
            a,b=count(pv),count(new)
            print(f'{key:14}  near {a[0]:6} -> {b[0]:6}   far {a[1]:6} -> {b[1]:6}   vertices {a[2]:6} -> {b[2]:6}')
    print('Reduction for frame meshes in both LODs and shared vertex count:',*total)
    data=writedata(header,result)
    with output.open('xb') as f:f.write(data)
    if writedata(*readfile(output))!=data:raise ValueError('Output roundtrip failed')
    print(f'Bytes {source.stat().st_size} -> {len(data)}')
if __name__=='__main__':
    import argparse
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument('source',type=Path)
    ap.add_argument('output',type=Path)
    ap.add_argument('--dll',type=Path,default=DLL,help='Path to meshoptimizer.dll')
    ap.add_argument('--near',type=float,default=.00025,help='Near weighted error in metres')
    ap.add_argument('--far',type=float,default=.0018,help='Far weighted error in metres')
    ap.add_argument('--strict',action='store_true',help='Also pin all exact positional splits for distant LODs')
    ap.add_argument('--order',action='store_true',help='Additionally reorder triangle indices for cache locality')
    bake(**vars(ap.parse_args()))
