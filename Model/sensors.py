"""Six fixed low-profile optical windows. Each grey mounting land follows an
evaluated skin face. Coordinates are exported with the same pivot as the hull."""
from mathutils.bvhtree import BVHTree
def fit_apertures():
    C.view_layer.update()
    mounts={}
    for key in ('Longeron','Aft sill','Aft fuselage','Camera plinth'):
        for o in tuple(ITEMS):
            if not o.name.startswith(key):continue
            M=o.matrix_world
            v=[M@p.co for p in o.data.vertices]
            F=[list(p.vertices) for p in o.data.polygons]
            mounts.setdefault(key,[]).append((o.name,o.parent.name,BVHTree.FromPolygons(v,F)))
    axes=[]
    def bore(name,key,approx,normal,r=.028):
        normal=V(normal).normalized()
        target=V(approx)
        hits=[]
        for surface,zone,tree in mounts[key]:
            v,n,face,d=tree.ray_cast(target+normal*.061,-normal,.085)
            if v is not None:hits.append((d,v,n,zone,surface,tree))
        if not hits:raise ValueError('No skin under '+name)
        d,p,n,zone,surface,tree=min(hits,key=lambda h:h[0])
        if n.dot(normal)<0:n=-n
        part(zone)
        prefix='IR '+name+' • '
        yaw=V((0,0,1)).rotation_difference(n)
        across=yaw@V((1,0,0));up=yaw@V((0,1,0))
        def circle_at(angle,radius,height=0):
            return p+radius*(across*cos(angle)+up*sin(angle))+height*n
        # Skirt follows the triangulated paint surface. The rolled rim is
        # the highest point, just 4.8 mm above the skin, protecting the glass.
        base=[];gap=[]
        for a in span(0,2*pi,32)[:-1]:
            z=circle_at(a,r,.022)
            s1,_,_,_=tree.ray_cast(z,-n,.046)
            if s1 is None:
                for _,partname,other in mounts[key]:
                    if partname!=zone:continue
                    s1,_,_,_=other.ray_cast(z,-n,.046)
                    if s1 is not None:break
            if s1 is None:s1=circle_at(a,r,-.001)
            gap.append((s1-p).dot(n))
            base.append(s1)
        def ring(rad,h):return [circle_at(a,rad,h) for a in span(0,2*pi,32)[:-1]]
        rings(prefix+'seat',[[v-n*.0013 for v in base],[v+n*.00065 for v in base],ring(r*.925,.0025),ring(r*.648,.0038),ring(r*.607,.0032)],'Parker',False)
        rings(prefix+'black annulus',[ring(r*.61,.0033),ring(r*.55,.0031),ring(r*.46,.0028)],'Rubber',False)
        dimring(prefix+'retainer',p+n*.00365,n,r*.611,.00107,'Gunmetal',32)
        glass=oval(prefix+'coated optic',p+n*.00255,(r*.482,r*.482,.00141),'Optics',28,8,yaw)
        glass['fixed_aperture']=name
        for j in range(3):
            q=circle_at((j+.17)*2*pi/3,r*.782,.00317)
            rod(prefix+'keeper',q-n*.001,q+n*.00038,.0015,'Titanium',7)
            rod(prefix+'recess',q+n*.00024,q+n*.00044,.00081,'Blackout',6)
        pivot=p+n*.0048
        vec=lambda v:(-v.x,v.z,-v.y)
        axes.append((name,zone,*vec(pivot-V((0,0,1.23))),*vec(n)))
        print('FIXED_OPTIC',name,surface,zone,tuple(round(v,5) for v in pivot),'mm rise %.3f..%.3f'%(min(gap)*1e3,max(gap)*1e3),flush=True)
    # The forward sensor occupies a slit in the fixed collar under the chin.
    # Follow the facets of the collar so the glass is almost flush.
    part('Nose')
    _,_,collar=mounts['Camera plinth'][0]
    def slot(x,z,raiseBy):
        q,_,_,dist=collar.ray_cast(V((x,-2.12,z)),V((0,1,0)),.2)
        if not q:raise ValueError('Forward aperture clear of neck')
        return q+V((0,-raiseBy,0))
    def oblong(w,h,r,lift):
        loop=[]
        for j,(sx,sz) in enumerate([(1,1),(-1,1),(-1,-1),(1,-1)]):
            loop.extend(slot(sx*(w-r)+r*cos(a),.647+sz*(h-r)+r*sin(a),lift)
                        for a in span(j*pi*.5,(j+1)*pi*.5,5))
            if j%2==0:
                loop.extend(slot(x,.647+sz*h,lift) for x in span(sx*(w-r),-sx*(w-r),10)[1:-1])
        return loop
    rings('IR Fore • rebate',[oblong(.021,.008,.003,-.0006),oblong(.0206,.0076,.0027,.0011),
          oblong(.017,.005,.002,.0013),oblong(.0167,.0047,.002,.0006)],'Rubber',False)
    # Fill the flat centre of the trim ring with coated, non-emissive glass.
    patch('IR Fore • receiving window',lambda x,z:slot(x,.647+z,.00081),
          span(-.01692,.01692,8),span(-.00486,.00486,3),'Blackout',False)
    q=slot(0,.647,.00131)
    axes.append(('Fore','Nose',0,q.z-1.23,-q.y,0,-.053,.998595))
    print('FIXED_OPTIC Fore Nose',tuple(q),flush=True)
    for s,hand in ((1,'L'),(-1,'R')):
        bore(hand+'1','Longeron',hull(-1.209,128.7,s),(s*.75,-.46,-.52))
        bore(hand+'2','Aft fuselage',hull(1.551,109,s),(s*.715,.654,-.41))
    bore('Below','Aft sill',hull(-.155,180),(0,0,-1),.029)
    assert len(axes)==6
    if '--export' in args:
        (WR/'Baked').mkdir(exist_ok=True)
        (WR/'Baked'/'Sensors.tsv').write_text('\n'.join('\t'.join([k,z]+['%.7f'%u for u in nums]) for k,z,*nums in axes))
fit_apertures()
