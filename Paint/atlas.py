"""Post-process the original Owl Blender export. Split each paint UV seam and
remove the old registration overlay. Keep the two LOD index sets in lockstep."""
from pathlib import Path
import struct,json,numpy as np
root=Path(__file__).resolve().parents[1]
base=root
regions=json.loads((base/'Model/Maps/Legend.json').read_text())
def n():return struct.unpack('<i',src.read(4))[0]
def put(i):dst.write(struct.pack('<i',int(i)))
def key():return src.read(n()).decode()
def write(k):
    raw=k.encode();put(len(raw));dst.write(raw)
def fix(name,v,piv,sets):
    extra=[];mapped={}
    def remap(mat,ids):
        # vertices are indexed by material, side and source, preserving normals
        v3=v[ids,:3]+piv
        if mat=='AircraftSkin':
            if name=='Nose':left=np.ones(len(ids),bool)
            elif name in ('Fin','Heel'):left=v3[:,:,0].mean(1)<.164
            else:left=v3[:,:,0].mean(1)<0
        else:left=np.full(len(ids),name=='Tailplane1')
        res=np.empty_like(ids)
        for side in [True,False]:
            mask=left==side
            if not mask.any():continue
            idx,back=np.unique(ids[mask].ravel(),return_inverse=True)
            add=[];used=[]
            for i in idx:
                k=(mat,side,i)
                if k not in mapped:
                    mapped[k]=len(v)+sum(len(a) for a in extra)+len(add)
                    add.append(i)
                used.append(mapped[k])
            if len(add):
                q=v[add].copy();x,h,z=(q[:,:3]+piv).T
                if mat=='Panel':
                    q[:,6]=(160+np.abs(x-.164)*512)/4096
                    q[:,7]=1-(1717+(-z-4.945)*512)/2048
                if mat=='Gunmetal':
                    q[:,6]=(2150+(-z-5.036)*512)/4096
                    q[:,7]=1-(1570+(3.18-(h+1.23))*512)/2048
                if side:q[:,7]=.5+q[:,7]*.5
                else:
                    q[:,6]=1-q[:,6];q[:,7]*=.5
                extra.append(q)
            res[mask]=np.array(used)[back].reshape(-1,3)
        return res
    for ms in sets:
        if 'Ink' in ms and name in ('Boom','Nose','Fin'):
            i=ms['Ink']
            p=v[i,6:].mean(1)*[2048,-2048]+[0,2048]
            keep=np.ones(len(i),bool)
            for k in ('army','fin'):
                x,y,w,h=regions[k];keep&=~((p[:,0]>=x)&(p[:,0]<=x+w)&(p[:,1]>=y)&(p[:,1]<=y+h))
            if keep.any():ms['Ink']=i[keep]
            else:del ms['Ink']
        if 'AircraftSkin' in ms:ms['AircraftSkin']=remap('AircraftSkin',ms['AircraftSkin'])
        if name.startswith('Tailplane'):
            panels=[remap(m,ms.pop(m)) for m in ('Panel','Gunmetal') if m in ms]
            if panels:ms['AircraftSkin']=np.concatenate(panels)
    if extra:
        v=np.concatenate([v]+extra)
        take=np.unique(np.concatenate([ar.ravel() for ms in sets for ar in ms.values()]))
        index=np.zeros(len(v),np.int32);index[take]=np.arange(len(take))
        v=v[take]
        for ms in sets:
            for k in ms:ms[k]=index[ms[k]]
    return v
output=root/'Baked/Aircraft.bin'
with (base/'Baked/Aircraft.bin').open('rb') as src,output.with_suffix('.tmp').open('wb') as dst:
    assert n()==6031;put(6031);count=n();put(count)
    for i in range(count):write(key());dst.write(src.read(32))
    count=n();put(count)
    for i in range(count):
        name=key();write(name)
        p=src.read(12);dst.write(p);piv=np.frombuffer(p,'<f4')
        v=np.frombuffer(src.read(n()*32),'<f4').reshape(-1,8)
        sets=[]
        for b in range(2):
            mats={}
            for j in range(n()):
                k=key();mats[k]=np.frombuffer(src.read(n()*4),'<i4').reshape(-1,3)
            sets.append(mats)
        v=fix(name,v,piv,sets)
        put(len(v));dst.write(v.tobytes())
        for ms in sets:
            put(len(ms))
            for mat,ar in ms.items():
                write(mat);put(ar.size);dst.write(ar.astype('<i4',copy=False).tobytes())
                if mat=='AircraftSkin':
                    xy=v[ar,6:]*[4096,-4096]+[0,4096]
                    if ms is sets[0]:print(name,len(ar),xy.min((0,1)).round(),xy.max((0,1)).round())
                    assert xy.min()>=0 and xy.max()<=4096
    assert not src.read(1)
output.with_suffix('.tmp').replace(output)
