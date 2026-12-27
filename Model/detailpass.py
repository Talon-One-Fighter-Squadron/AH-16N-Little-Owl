"""Bake geometric detail once. No simplification runs on a player's machine."""
from pathlib import Path
import numpy as np
import json
import auxiliary
from under import interior
from meshpass import FRAME,SKIP,readfile,writedata,wrapper,DLL,count
from collections import Counter

HARD=set("Gunmetal Parker Rubber Titanium Fastener Seal Carbon Steel Duck Nylon Dark Panel Blackout Burnt".split())
def fine(key,mat):
    return (key in ('OpticalBall','Gimbal') or
            key=='Nose' and mat in ('Blackout','Rubber') or
            key.startswith('Bow') and mat in ('Rubber','Gunmetal') or
            key=='MissionRack' and mat in ('Nylon','Duck','Panel') or
            key.startswith('Post') and mat=='Titanium')
FRAMES={'Instrument tray','Screen recess','Crew warning group','Instrument backing',
        'Integrated avionics','Anti-glare lip','Shield ledge','Soft edge',
        'Rotary trim','Dial face'}
def recover(key,mat,name):
    if key=='Nose':return name in FRAMES or name.startswith('Annunciator ')
    if key=='Cabin':return name in ('Rotary trim','Dial face')
    return False

def recover_profiles(key,mat,profiles,full,orig,local,mask,offset,m,v):
    # Replace individual fitting ranges in the lightweight slots using their
    # Blender object names. Keep the pinned display and gauge rims intact.
    selected=[(name,i,j) for k,s,name,i,j in profiles if k==key and s==mat and recover(k,s,name)]
    if not selected:return
    detailed=[(name,i,j) for k,s,name,i,j in full if k==key and s==mat and recover(k,s,name)]
    assert [n for n,_,_ in selected]==[n for n,_,_ in detailed]
    if key=='Cabin':
        # The nine controls on the roof are the last bank in both exports.
        assert len(selected)==16
        selected,detailed=selected[-9:],detailed[-9:]
    use_original=fine(key,mat)
    drop=np.zeros(len(orig[mat] if use_original else local[mat]),bool)
    for _,i,j in detailed if use_original else selected:drop[i:j]=True
    high=[]
    for name,i,j in detailed:
        source=orig[mat][i:j]
        # Only reduce tiny bevels behind the gauges and on the dial stems.
        if name=='Rotary trim':
            reduced=auxiliary.reduce(m,v,source,mask,.00022,.01,.01,39)
            if len(reduced)>=68:source=reduced
        if name=='Instrument backing':
            reduced=auxiliary.reduce(m,v,source,mask,.00016,.01,.01,39)
            if len(reduced)>=150:source=reduced
        high.append(source)
    high=np.vstack(high)
    mask[high]=1
    t=orig[mat] if use_original else local[mat]+np.uint32(offset)
    return np.vstack((t[~drop],high))

def simplify(m,key,source,lite,settings,stats,profiles,full):
    pivot,orig,origlevels=source
    piv2,new,newlevels=lite
    assert pivot==piv2
    v=np.vstack((orig,new))
    # Only substitute fittings with their low-facet Blender versions. Always
    # take UV-mapped skin from the full-detail export and respect artist LODs.
    levels=[]
    for d,slots in enumerate(origlevels):
        local=dict(newlevels[d])
        groups=[(mat,local[mat]+np.uint32(len(orig)) if mat in HARD and mat in local and (d or not fine(key,mat)) else t) for mat,t in slots]
        mask=np.zeros(len(v),'u1')
        if not d:
            for group,mat,name,lo,hi in profiles:
                if key==group=='Cabin' and name in ('Toggle','Switch nut','Overhead','Guard','Cage'):
                    idx=local[mat][lo:hi]+np.uint32(len(orig))
                    if v[idx,1].mean()>1.9:mask[idx]=1
                if group!=key or name not in ('Gauge case','Gauge recess','Retaining bezel','Glass edge','Intake bead','Intake return','Tailpipe socket','Scorched rim','Jet pipe inside'):continue
                assert mat in HARD and not fine(key,mat) and hi<=len(local[mat])
                mask[local[mat][lo:hi]+np.uint32(len(orig))]=1
            if key in ('Nose','Cabin'):
                for index,(mat,t) in enumerate(groups):
                    full_detail=recover_profiles(key,mat,profiles,full,dict(slots),local,mask,len(orig),m,v)
                    if full_detail is not None:groups[index]=(mat,full_detail)
        active=np.zeros(len(v),bool)
        for mat,t in groups:
            if active[t].any():mask[t]|=active[t].astype('u1')
            active[t]=True
        ids=np.flatnonzero(active)
        if not len(ids):levels.append([]);continue
        pin=v[ids,:3]
        mask[ids[pin.argmax(axis=0)]]=1
        mask[ids[pin.argmin(axis=0)]]=1
        if key=='Boom':
            z=-(v[:,2]+np.frombuffer(pivot,'<f4')[2])
            mask[(z>2.84)&(z<3.42)]=1
        ix=np.zeros(len(v),np.int32)
        ix[ids]=np.unique(pin,axis=0,return_inverse=True)[1]
        out=[]
        for mat,t in groups:
            opts=settings(key,mat,d)
            tr=t
            if opts and len(t)>36:
                candidate=auxiliary.reduce(m,v,t,mask,*opts)
                # Reject a collapse that loses a component, its protected
                # vertex, or leaves a closed fitting as a single triangle.
                g=auxiliary.component_labels(ix,t)
                before=g[t[:,0]]
                after=g[candidate[:,0]]
                n=np.bincount(before,minlength=len(v))
                k=np.bincount(after,minlength=len(v))
                reject=k<np.minimum(n,6)
                reject[g[np.setdiff1d(t[mask[t]>0],candidate)]]=True
                recovered=[candidate[~reject[after]]]
                for factor in (.55,.28,.12):
                    if not reject.any():break
                    retry=auxiliary.reduce(m,v,t[reject[before]],mask,opts[0]*factor,*opts[1:])
                    selected=g[retry[:,0]]
                    k=np.bincount(selected,minlength=len(v))
                    ok=reject & (k>=np.minimum(n,6))
                    ok[g[np.setdiff1d(t[mask[t]>0],retry)]]=False
                    recovered.append(retry[ok[selected]])
                    reject[ok]=False
                tr=np.vstack(recovered+[t[reject[before]]])
                stats['repaired',d]+=len(tr)-len(candidate)
                assert len(tr) and np.isin(tr,t).all() and np.isin(t[mask[t]>0],tr).all()
            if d==0:tr=interior(m,key,mat,v,t,tr,mask,ix,profiles)
            out.append((mat,tr))
            stats[mat,d]+=len(tr)
        levels.append(out)
    keep=np.zeros(len(v),bool)
    for slots in levels:
        for mat,t in slots:keep[t]=True
    remap=np.cumsum(keep,dtype=np.uint32)-1
    return pivot,v[keep],[[(mat,remap[t]) for mat,t in slots] for slots in levels]

def tuning(key,mat,far):
    if key in ('Saddle','Boom','Cowl','CoverL','CoverR'):
        if mat in ('Seal','Rubber'):
            return (.0015,.028,.01,39) if far else (.001,.03,.01,39)
        if far and mat=='AircraftSkin':return .0035,.17,.55,7
        if not far and mat=='AircraftSkin' and key=='Cowl':return .00232,.245,.88,7
    if key=='Engine' and mat in ('Gunmetal','Dark','Burnt') and far:return .0032,.032,.03,39
    if key=='Keel' and mat=='AircraftSkin' and not far:return .0027,.23,.85,7
    if not far and mat in HARD and mat not in SKIP:
        if key=='Engine' and mat in ('Parker','Titanium','Steel'):return .007,.015,.015,39
        if key in ('CoverL','CoverR','Saddle','Boom'):return .0057,.017,.015,39
        if key=='Cabin' and mat in ('Titanium','Steel'):return .00425,.02,.02,39
        if key.startswith('Bow') and mat in ('Gunmetal','Rubber'):return .0026,.036,.04,39
    if not far and fine(key,mat):
        if key in ('OpticalBall','Gimbal'):return .0011,.049,.08,39
        if key=='Nose':return .00185,.042,.055,39
        return .002,.042,.05,39
    if not far:
        if key=='Nose' and mat in ('Parker','Gunmetal','Titanium'):return .0025,.036,.04,39
        if key.startswith('Bow') and mat=='Titanium':return .0016,.045,.04,39
        if key in ('Engine','Mast','TailDrive') and mat in HARD-{'Fastener'}:return .005,.02,.02,39
    if mat=='Red' and key=='Cabin':return .002,.039,.04,39
    if mat in ('Optics','LensBlue','Red'):return .0009,.15,.16,7
    if mat in SKIP|{'Stencil'}:return
    if mat=='AircraftSkin':
        return (.0045,.13,.5,7) if far else (.00245,.245,.88,7)
    if far:return .006,.015,.015,39
    return .004,.025,.023,39

def bake(source,hardware,dest,settings=tuning,dll=DLL):
    assert dest.resolve() not in {source.resolve(),hardware.resolve()}
    m=wrapper(dll)
    header,base=readfile(source)
    _,trim=readfile(hardware)
    profiles=json.loads(hardware.with_name("profiles.json").read_text())
    full=json.loads(hardware.with_name("full-profiles.json").read_text())
    assert sum(1 for _,_,name,_,_ in profiles if name=='Retaining bezel')==6
    assert base.keys()==trim.keys() and FRAME.issubset(base)
    result=auxiliary.optimize(base,m)
    stats=Counter()
    for key in sorted(FRAME):
        result[key]=simplify(m,key,base[key],trim[key],settings,stats,profiles,full)
    dest.write_bytes(writedata(header,result))
    h,p=readfile(dest)
    assert h==header and list(p)==list(base)
    for key,pv in base.items():
        assert p[key][0]==pv[0]
        assert [[s for s,t in a] for a in p[key][2]]==[[s for s,t in a] for a in pv[2]]
    totals=sum(count(result[k]) for k in FRAME)
    print(dest.name,'static frame only [close, distant, vertices]',totals,'skin',stats['AircraftSkin',0],'repair',stats['repaired',0])
    return result
if __name__=='__main__':
    import argparse
    parser=argparse.ArgumentParser()
    for name in ('source','hardware','dest'):parser.add_argument(name,type=Path)
    parser.add_argument('--dll',type=Path,default=DLL)
    a=parser.parse_args()
    bake(a.source,a.hardware,a.dest,dll=a.dll)
