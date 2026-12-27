"""Selective detail budgets for Owl static fittings. No changes to collider geometry,
rotor blades, moving sweeps, emissive needles, fast-rope anchors, or runtime scripts.
Offline build only. Requires NumPy and SciPy.
Use optimize(parts, meshopt_dll) with the source parts dict and .44 meshpass.wrapper.
"""
import ctypes as ct
import numpy as np
from scipy.sparse import csgraph,coo_matrix

GROUPS = frozenset("""
    Head Heel TailRotor Tailplane1 Tailplane-1 CanopyR CanopyL
    CyclicL CyclicR CollectiveL CollectiveR SkidL SkidR StrutsL StrutsR
    ShutterL ShutterR ShoeL ShoeR PylonL PylonR PedalLA PedalLB PedalRA PedalRB
""".split())

def allow(key):
    return key in GROUPS

def reduce(m,v,t,locks,eps,wn,wu,mode):
    w=np.asarray([wn,wn,wn,wu,wu],dtype='f4')
    out=np.empty_like(t)
    err=ct.c_float()
    assert v.dtype==np.float32 and v.flags.c_contiguous and t.dtype==np.uint32 and t.flags.c_contiguous
    n=m.meshopt_simplifyWithAttributes(out.ctypes.data,t.ctypes.data,t.size,v.ctypes.data,len(v),v.strides[0],v.ctypes.data+12,v.strides[0],w.ctypes.data,5,locks.ctypes.data,0,eps,mode,ct.byref(err))
    assert n%3==0 and n<=t.size
    return out[:n//3]

def component_labels(ix,t):
    """Join by position for component checks only. Never weld the actual mesh."""
    size=int(ix.max())+1
    f=ix[t]
    g=coo_matrix((np.ones(f.size,'u1'),(f.ravel(),np.roll(f,1,axis=1).ravel())),shape=(size,size))
    return csgraph.connected_components(g,directed=False)[1][ix]

def limit(key,mat,detail,glass,mult):
    # Mode 7 locks boundaries in sparse, absolute-error mode. Mode 39 allows
    # collapses across attribute splits on small fittings, never glass or paint.
    if mat=='Acrylic':return glass,.36,.4,7
    if mat=='AircraftSkin':return .0007,.18,.9,7
    if mat=='Fastener':return .001,.03,.01,39
    if key.startswith(('Skid','Struts')):return .00135*mult,.03,.01,39
    if key in ('Head','TailRotor'):return .0016*mult,.026,.008,39
    if key.startswith(('Collective','Cyclic','Pedal')):return .00085*mult,.03,.01,39
    return .0014*mult,.03,.01,39

def process(key,pv,m,glass=.00155,mult=1.65):
    if not allow(key):return pv
    pivot,v,levels=pv
    _,ix=np.unique(v[:,:3],axis=0,return_inverse=True)
    edited=[]
    for detail,slots in enumerate(levels):
        pin=np.zeros(len(v),'u1')
        seen=np.zeros(len(v),'u1')
        for mat,t in slots:
            if np.any(seen[t]):
                pin[t]|=seen[t]
            seen[t]=1
        ids=np.flatnonzero(seen)
        if not len(ids):
            edited.append(slots);continue
        pin[ids[v[ids,:3].argmax(axis=0)]]=1
        pin[ids[v[ids,:3].argmin(axis=0)]]=1
        out=[]
        for mat,t in slots:
            if len(t)<22 or (mat in ('Red','Steel') and key.startswith(('Cyclic','Collective'))) or mat in {'Ink','DeckInk','DialHand'}:
                out.append((mat,t));continue
            grp=component_labels(ix,t)
            labels=grp[t[:,0]]
            settings=limit(key,mat,detail,glass,mult)
            tr=reduce(m,v,t,pin,*settings)
            cnt=np.bincount(labels,minlength=len(v))
            kept=np.bincount(grp[tr[:,0]],minlength=len(v))
            # Restore a complete island if an edge collapse erases a small
            # fastener, a shared boundary vertex or a designated rotor vane.
            repair=kept<np.minimum(cnt,8)
            if key=='TailRotor':
                # All vane geometry, including roots and strike breakpoints.
                repair[grp[np.linalg.norm(v[:,:2],axis=-1)>.115]]=True
            protected=np.setdiff1d(t[pin[t]>0],tr)
            repair[grp[protected]]=True
            tr=np.vstack([tr[~repair[grp[tr[:,0]]]],t[repair[labels]]])
            assert len(tr)>0 and np.isin(tr,t).all() and np.isin(t[pin[t]>0],tr).all()
            out.append((mat,tr))
        edited.append(out)
    # Near and far levels share one vertex buffer. Keep its original order.
    keep=np.zeros(len(v),bool)
    for slots in edited:
        for mat,t in slots:keep[t]=True
    remap=np.cumsum(keep,dtype=np.uint32)-1
    return pivot,v[keep],[[(mat,remap[t]) for mat,t in slots] for slots in edited]

def optimize(parts,m,**kwargs):
    return {key:process(key,pv,m,**kwargs) for key,pv in parts.items()}
