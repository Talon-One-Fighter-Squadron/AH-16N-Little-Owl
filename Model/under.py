import numpy as np
from auxiliary import reduce, component_labels
INTERIOR = frozenset(("Firewall rim",))
def interior(m,key,mat,v,t,tr,mask,ix,profiles,eps=.0069,wn=.015,wu=.015):
    if key!='Cabin' or mat!='Titanium':return tr
    target=np.zeros(len(t),bool)
    for group,slot,name,a,b in profiles:
        if group==key and slot==mat and name in INTERIOR:
            target[a:b]=True
    if not np.any(target):return tr
    labels=component_labels(ix,t)
    src=labels[t[:,0]]
    dst=labels[tr[:,0]]
    select=np.zeros(len(v),bool)
    select[src[target]]=True
    select[src[~target]]=False
    u=t[select[src]]
    if len(u)==0:return tr
    refined=reduce(m,v,u,mask,eps,wn,wu,39)
    alt=labels[refined[:,0]]
    n=np.bincount(dst,minlength=len(v))
    c=np.bincount(alt,minlength=len(v))
    update=select & (c>=12)&(c<n)
    update[labels[np.setdiff1d(u[mask[u]>0],refined)]]=False
    return np.vstack((tr[~update[dst]],refined[update[alt]])) if update.any() else tr
