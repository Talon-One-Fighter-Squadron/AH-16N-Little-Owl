"""Build the rescue basket and starboard davit in Blender. Units are metres.
blender -b --factory-startup --python Model/rescue_art.py
Optional -- --studio folderpath to also save an editable .blend and views.
+X starboard, +Y forward, +Z up. The engine receives +Y up and +Z forward.
"""
import bpy, bmesh, struct, sys
from pathlib import Path
from math import sin, cos, pi, sqrt
from mathutils import Vector as V, Quaternion as Q
from mathutils.bvhtree import BVHTree
ROOT=Path(__file__).resolve().parent.parent
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.unit_settings.system='METRIC'
NAMES=('Sea basket','Rescue davit')
collections=[]
parts=[[],[]]
reduced=[[],[]]
for name in NAMES:
    layer=bpy.data.collections.new(name)
    scene.collection.children.link(layer)
    collections.append(layer)
# Paint, exposed hardware, restraint materials, enclosed-cell flotation.
swatches={
    'stainless':('626465',.58,.52),'anodised':('2c2d2d',.31,.54),
    'wire':('444548',.45,.59),'bronze':('695840',.55,.52),
    'rubber':('222122',.03,.74),'strap':('302f2c',.01,.81),
    'seat':('333433',.115,.69),'housing':('272726',.202,.493),
    'graphite':('232322',.2,.515),'void':('131314',.08,.77),
    'marine':('ae5027',.01,.77),'piping':('7d351f',.045,.72),
    'tape':('a6a397',.14,.51),'latch':('8e382a',.19,.55),
    'caution':('b3843b',.09,.57),'plate':('434443',.17,.56)}
mats={}
def linear(c):
    return c/12.92 if c<.04045 else ((c+.055)/1.055)**2.4
for name,(rgb,metal,rough) in swatches.items():
    m=bpy.data.materials.new(name)
    m.use_nodes=True
    n=m.node_tree.nodes.get("Principled BSDF")
    n.inputs['Base Color'].default_value=tuple(linear(c/255) for c in bytes.fromhex(rgb))+(1,)
    n.inputs['Metallic'].default_value=metal
    n.inputs['Roughness'].default_value=rough
    m.diffuse_color=n.inputs['Base Color'].default_value
    mats[name]=m
group=0
X,Y,Z=V((1,0,0)),V((0,1,0)),V((0,0,1))
def shape(n,v,f,mat,smooth=0,bevel=0,far=True):
    if bevel<.0025 and n!='Bent gusset flange':bevel=0
    me=bpy.data.meshes.new(n)
    me.from_pydata(v,[],f)
    me.update()
    bm=bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bm.to_mesh(me)
    bm.free()
    if smooth:
        for face in me.polygons:face.use_smooth=len(face.vertices)==4
    if bevel:
        for face in me.polygons:face.use_smooth=True
    ob=bpy.data.objects.new(n,me)
    collections[group].objects.link(ob)
    me.materials.append(mats[mat])
    parts[group].append((ob,mat,False))
    if bevel:
        b=ob.modifiers.new('Break edges','BEVEL')
        b.width=bevel;b.segments=3 if bevel>.018 else 2 if bevel>.009 else 1
        b.limit_method='ANGLE';b.harden_normals=True
        t=ob.modifiers.new('Tangent faces','WEIGHTED_NORMAL')
        t.keep_sharp=True
    return ob
def loft(n,rings,mat,loop=False,smooth=1,b=0,far=True):
    m=len(rings[0])
    v=[p for ring in rings for p in ring]
    f=[]
    for k in range(len(rings) if loop else len(rings)-1):
        j=(k+1)%len(rings)
        for a in range(m):
            i=(a+1)%m
            f.append((m*k+a,m*k+i,m*j+i,m*j+a))
    if not loop:
        f.extend((tuple(reversed(range(m))),tuple(range(len(v)-m,len(v)))))
    shape(n,v,f,mat,smooth,b,far)
    # Preserve the silhouette while dropping hidden end detail and bevels
    # beyond the near LOD. Distant rendering gets a compact vertex buffer.
    if far and n not in {'Knee brace','Eye bearing','Rolled gusset','Handle','Impact sleeve','Scuff bar','Grip','Lashing recess','Latch bezel','Nyloc','Entry grip','Entry tab','Cover seam','Guide','Guide roller','Bearing cover','Compression fitting','Wear band','Reserve bag'}:
        reduced[group].append((n,rings,mat,loop,smooth))
def box(n,o,d,mat,b=0,rot=None,far=True):
    rot=rot or Q()
    loft(n,[[V(o)+rot@V((x*d[0]/2,y*d[1]/2,z*d[2]/2)) for x,y in ((1,1),(-1,1),(-1,-1),(1,-1))] for z in (-1,1)],mat,smooth=False,b=b,far=far)
def beam(n,a,b,w,h,mat,r=0,far=True):
    path=V(b)-V(a)
    box(n,(V(a)+V(b))*.5,(w,path.length,h),mat,r,Y.rotation_difference(path.normalized()),far)
def ring(p,axis,r,k):
    u=Z.rotation_difference(V(axis).normalized())
    return [V(p)+u@V((r*cos(i*2*pi/k),r*sin(i*2*pi/k),0)) for i in range(k)]
def rod(n,a,b,r,mat='stainless',k=10,far=True):
    # Match cross-section density to the fitting size.
    k=min(k,6 if r<.012 else 8 if r<.025 else 10 if r<.04 else 14)
    d=V(b)-V(a)
    loft(n,[ring(p,d,r,k) for p in (a,b)],mat,far=far)
def lathe(n,start,d,steps,mat,k=16,far=True):
    k=min(k,16 if max(r for _,r in steps)>.045 else 10)
    direction=V(d).normalized()
    loft(n,[ring(V(start)+direction*length,direction,r,k) for length,r in steps],mat,far=far)
def path(n,pts,r,mat,k=8,loop=False,far=True):
    rows=[];pts=list(map(V,pts))
    k=min(k,4 if r<.004 else 6 if r<.012 else 8)
    # Simplify the rail along its length. Retain the bends and lowered entries.
    def simplify(a,b):
        if b-a==1:return pts[a:b]
        d=pts[b]-pts[a]
        error,i=max(((pts[i]-pts[a]).cross(d).length/d.length,i) for i in range(a+1,b))
        if error<.0015:return pts[a:a+1]
        return simplify(a,i)+simplify(i,b)
    if n in {'Rolled lip','Lattice upper rail','Tubular keel','Seam wire'}:
        end=len(pts)
        pts.append(pts[0])
        pts=simplify(0,end//2)+simplify(end//2,end)
    elif n=='Diamond lay':
        pts=simplify(0,len(pts)-1)+pts[-1:]
    for i,p in enumerate(pts):
        t=(pts[(i+1)%len(pts)]-pts[i-1] if loop else pts[min(i+1,len(pts)-1)]-pts[max(0,i-1)]).normalized()
        if i==0: u=t.orthogonal().normalized()
        v=t.cross(u).normalized()
        u=v.cross(t).normalized()
        rows.append([p+r*(u*cos(j*2*pi/k)+v*sin(j*2*pi/k)) for j in range(k)])
    loft(n,rows,mat,loop,True,far=far)
def smoothpath(n,pts,r,mat,k=8,far=True):
    pts=list(map(V,pts));points=pts[:1]
    for a,p,b in zip(pts[:-2],pts[1:-1],pts[2:]):
        d=min((a-p).length*.47,(b-p).length*.47,r*4.5)
        u=p+(a-p).normalized()*d;v=p+(b-p).normalized()*d
        points+=[u.lerp(p,t).lerp(p.lerp(v,t),t) for t in (0,.333,.667,1)]
    path(n,points+pts[-1:],r,mat,k,False,far)
def bolt(p,axis,r=.008):
    p=V(p);d=V(axis)
    rod('Cup washer',p-d*.002,p+d*.002,r*1.31,'anodised',10,False)
    rod('Nyloc',p,p+d*(r*.69),r,'stainless',6,False)
    if r>.005:
        rod('Tool socket',p+d*(r*.676),p+d*(r*.713),r*.495,'void',6,False)
def perimeter(u,t):
    # Rounded, outward-splayed frame. Top rails dip to make the side transfer easier.
    u=u%1*4;i=int(u);j=u-i
    a=.231+.079*t;b=.612+.092*t;r=.09+.026*t
    c,d=[(a-r,b-r),(-a+r,b-r),(-a+r,-b+r),(a-r,-b+r)][i]
    if i%2==0:f=.33
    else:f=.134
    # Constant arc length per segment is supplied by resampled indices below.
    if j<=f:
        angle=(i+j/f)*pi/2
        x,y=c+r*cos(angle),d+r*sin(angle)
    else:
        v=(j-f)/(1-f)
        if i%2==0:x,y=c*(1-2*v),d+(r if i==0 else -r)
        else:x,y=c+(-r if i==1 else r),d*(1-2*v)
    U=min(1,max(0,(abs(y)-.13)/.103))
    return V((x,y,.041+(.313-.084*(1-U*U*(3-2*U)))*t))
def sample_rail(t,guard=True):
    pts=[perimeter(i/512,t) for i in range(513)]
    if guard:
        for p in pts:
            p.z=.041+t*(.188+.019*min(1,abs(p.y)/.22))
    c=[0.]
    for a,b in zip(pts,pts[1:]):c.append(c[-1]+(b-a).length)
    def sample(u):
        from bisect import bisect_right
        s=(u%1)*c[-1];i=bisect_right(c,s)-1
        return pts[i].lerp(pts[i+1],(s-c[i])/(c[i+1]-c[i]))
    return sample

def cushion(p,w,h,length,name,mat,direction=0,far=True,sleeve=False):
    # A band follows the actual canister cross section; no square edges or
    # intersections at the turn. The end caps use a compressed loft.
    p=V(p)
    rings=[]
    contour=[(-.5,.94),(-.4,1),(.4,1),(.5,.94)] if sleeve else [(-.5,.7),(-.488,.85),(-.466,.962),(-.412,1),(.412,1),(.466,.962),(.488,.85),(.5,.7)]
    for t,r in contour:
        perimeter=[]
        for i in range(16):
            a=i*2*pi/16
            u=(abs(cos(a))**.655)*(1 if cos(a)>0 else -1)
            v=(abs(sin(a))**.655)*(1 if sin(a)>0 else -1)
            d=V((r*w*u*.5,t*length,r*h*v*.5))
            if direction:d=V((d.y,-d.x,d.z))
            perimeter.append(p+d)
        rings.append(perimeter)
    loft(name,rings,mat,far=far)
def float_pack(p,orientation,length):
    p=V(p)
    def shift(z):return p+(Y if not orientation else X)*z
    w,h=.115,.147
    cushion(p,w,h,length,'Foam cell','marine',orientation)
    for s in (-1,1):
        y0=s*length*.385
        cushion(shift(y0),w+.003,h+.003,.006,'Piping seam','piping',orientation,False,True)
    for k in (-1,1):
        f=shift(k*(.109 if not orientation else .161))
        sleeve=shift(k*(.064 if not orientation else .111))
        cushion(f,w+.007,h+.007,.029,'Flotation cinch','strap',orientation,True,True)
        cushion(sleeve,w+.003,h+.003,.037,'Reflective strip','tape',orientation,True,True)
        if orientation:continue
        axis=1 if p.x>0 else -1
        h0=f+V((axis*.063,0,.009))
        box('Steel slide',h0,(.007,.036,.039),'anodised',.002,far=False)
        box('Folded tab',h0+X*(.005*axis),(.004,.024,.023),'strap',.001,far=False)
        box('Slide keeper',h0+X*(.008*axis),(.004,.03,.006),'stainless',.001,far=False)
    # Narrow canvas overlap along the lower seam.
    for k in (-1,1):
        if orientation:
            box('Pack lap',p+V((0,k*.054,-.029)),(length*.82,.005,.005),'piping',0,far=False)
        else:
            box('Pack lap',p+V((k*.054,0,-.029)),(.005,length*.82,.005),'piping',0,far=False)

def stencil(p,axis):
    # Small factory stamp cut into the rectangular flanks. Physical strokes.
    font={'R':('110','101','110','101','101'),'S':('111','100','111','001','111'),
          'C':('111','100','100','100','111'),'U':('101','101','101','101','111'),
          'E':('111','100','110','100','111'),'A':('010','101','111','101','101')}
    dx=.0054
    for letter,off in zip('SAR',(-4,0,4)):
        for j,row in enumerate(font[letter]):
            i=0
            while i<len(row):
                if row[i]=='0':i+=1;continue
                start=i
                while i<len(row) and row[i]=='1':i+=1
                box('SAR stencil',V(p)+V((((start+i-1)*.5+off-1)*-axis*dx,0,dx*(2-j))),((i-start)*dx,.0007,dx*1.012),'graphite',far=False)

def basket():
    samples=[sample_rail(i/6) for i in range(7)]
    # The lip is sleeved inside the floats. The mesh and all its stays
    # terminate on a second, continuous rail below the lowest cinch.
    top=sample_rail(1,False)
    path('Rolled lip',[top(j/156) for j in range(156)],.015,'stainless',10,True)
    for i,r in ((0,.015),(6,.0085)):
        path('Lattice upper rail' if i else 'Tubular keel',[samples[i](j/116) for j in range(116)],r,'stainless',10,True)
    # Welded expanded wire cage. Each intersection bridges opposite diagonals.
    for i in range(45):
        for s in (-1,1):
            path('Diamond lay',[f((i+j*s*.5)/45) for j,f in enumerate(samples)],.00245,'wire',5,far=False)
    for i in (2,4):
        path('Seam wire',[samples[i](j/78) for j in range(78)],.0034,'anodised',6,True)
    for j in range(14):
        u=(j+.38)/14
        path('Stiffener',[f(u) for f in samples[::2]],.0062,'anodised',7)
    for y in [-.51,-.255,0,.255,.51]:
        rod('Crossmember',(-.23,y,.031),(.23,y,.031),.0105,'anodised',8)
    for s in (-1,1):
        rod('Runner',(s*.171,-.558,.012),(s*.171,.558,.012),.012,'rubber',10)
        smoothpath('Entry grip',[(s*.31,-.154,.269),(s*.33,-.104,.255),(s*.33,.104,.255),(s*.31,.154,.269)],.015,'rubber',9)
        for j in (-1,1):
            x=s*.32
            # Upper side flotation canisters protected by a piped edge and two cinches.
            float_pack((x,.394*j,.346),0,.302)
            for y0,sign in ((.243,-1),(.545,1)):
                center=V((s*.310,j*y0,.354))
                rod('Foam aperture',center,center+sign*j*Y*.009,.023,'rubber',14,False)
                rod('Edge ferrule',center+sign*j*Y*.008,center+sign*j*Y*.012,.0195,'anodised',12,False)
            center=V((j*.219,s*.701,.354))
            rod('Foam aperture',center,center+j*X*.009,.023,'rubber',14,False)
            rod('Edge ferrule',center+j*X*.008,center+j*X*.012,.0195,'anodised',12,False)
            rod('Grab brace',(.31*s,.136*j,.237),(.31*s,.136*j,.270),.0065,'anodised',9,False)
            # Hinged lifting bow, lock pin and lock witness.
            q=V((.296*s,.596*j,.352))
            rod('Eye bearing',q-s*X*.043,q+s*X*.042,.034,'graphite',16)
            rod('Saddle lug',q-s*X*.033,q+s*X*.033,.038,'anodised',16)
            rod('Pinned clevis',q+s*X*.04,q+s*X*.055,.026,'stainless',16)
            bolt(q+s*X*.055,s*X,.016)
            rod('Hinge land',q+.008*Z,q+.069*Z,.026,'graphite',14)
            rod('Retaining ring',q+.066*Z,q+.074*Z,.027,'anodised',14,False)
            rod('Hinge lock',q+.046*Z+X*s*.022,q+.046*Z+X*s*.031,.007,'bronze',10,False)
            # Low sliding pivot is below the rescuer's shoulders. End bow stays outside headroom.
            pts=[q,(.296*s,.596*j,.478),(.243*s,.486*j,.922),(.152*s,.402*j,1.058),(.062*s,.382*j,1.097),(0,.382*j,1.097)]
            smoothpath('Swinging lift arm',pts,.0185,'stainless',12)
            a,b=V(pts[1]),V(pts[2])
            rod('Grip',a.lerp(b,.08),a.lerp(b,.61),.023,'strap',10)
            for f in (.076,.576,.893):rod('High contrast keeper',a.lerp(b,f),a.lerp(b,f+.033),.0234,'tape' if f>.7 else 'rubber',10,False)
            rod('Knee brace',a.lerp(b,.695),a.lerp(b,.792),.0236,'anodised',12,False)
        float_pack((0,.698*s,.352),1,.438)
        box('Printed placard',(0,.756*s,.353),(.096,.004,.041),'marine',.0008,far=False)
        stencil((0,.7581*s,.353),s)
        smoothpath('End grab',[(-.135,.704*s,.248),(-.129,.749*s,.188),(.129,.749*s,.188),(.135,.704*s,.248)],.012,'stainless',9)
        rod('Sleeve',(-.088,.749*s,.188),(.088,.749*s,.188),.016,'rubber',9,False)
        smoothpath('Corner spreader',[(-.268,s*.56,.199),(-.199,s*.647,.194),(.199,s*.647,.194),(.268,s*.56,.199)],.009,'anodised',8)
        for sign in (-1,1):
            rod('Pivot stay',(.228*sign,.526*s,.04),(.299*sign,.591*s,.351),.009,'anodised',9)
        for x in (-.147,.147):
            rod('Drain stay',(x,.599*s,.035),(x,.704*s,.248),.005,'stainless',7,False)
        for y in (-.33,.33):rod('Ear brace',(.228*s,y,.034),(.31*s,y*1.24,.248),.009,'stainless',8)
    # Draining basket floor and an open-ended backrest.
    for i in range(-3,4):
        length=1.183-.065*(abs(i)==3)
        box('Drain slat',(i*.061,0,.049),(.054,length,.022),'seat' if i%2==0 else 'strap',.004)
        for s in (-1,1):
            bolt((i*.061,s*.515,.060),Z,.006)
    for i in range(4):
        box('Back pad',(0,-.329-i*.077,.081),(.391,.071,.04),'rubber',.012,far=False)
    # Slung haul straps and drop-floor backstay.
    for k in (-1,1):
        rod('Nylon corner reinforcement',(.161*k,-.555,.037),(.200*k,-.703,.248),.007,'strap',8,False)
        for y in (.091,.203,.315):
            box('Grip slat',(k*.11,y,.064),(.147,.011,.012),'rubber',.002,far=False)
    # Upper spar and rated swivel hook.
    rod('Load spar',(0,-.389,1.097),(0,.389,1.097),.024,'anodised',14)
    for s in (-1,1):
        rod('Brace socket',(0,.322*s,1.097),(0,.414*s,1.097),.031,'graphite',14)
        bolt((.029,.383*s,1.097),X,.009)
        rod('Impact sleeve',(0,.074*s,1.097),(0,.304*s,1.097),.035,'rubber',12)
        for y in (.08,.286):rod('Tab',(0,y*s,1.097),(0,(y+.012)*s,1.097),.036,'caution',12,False)
    box('Lift saddle',(0,0,1.102),(.068,.128,.064),'anodised',.009)
    for j in (-1,1):
        bolt((.034,.038*j,1.103),X,.011)
        bolt((-.034,.038*j,1.103),-X,.011)
    path('Forged eye',[(0,.049*cos(i*pi/12),1.14+.048*sin(i*pi/12)) for i in range(24)],.010,'stainless',9,True)
    curve=[(.034*cos(i*pi/14),0,1.192+.038*sin(i*pi/14)) for i in range(1,-16,-1)]
    path('Load hook',[(0,0,1.239),(.016,0,1.225),(.028,0,1.215)]+curve,.011,'stainless',12)
    rod('Gate',(-.029,0,1.203),(.008,0,1.226),.006,'latch',8,False)
    lathe('Hook body',(0,0,1.222),Z,[(0,.013),(.017,.026),(.035,.026),(.041,.019),(.066,.015),(.088,.009)],'anodised')
    rod('Thrust bearing',(0,0,1.253),(0,0,1.263),.028,'caution',14)
basket()
group=1
def hoist():
    # Cable lead sits directly over the basket shackle. A triangulated
    # cantilever ties into the rear cabin rail and forward door post.
    # Curved load spreader. Stations are sampled from the canopy rail of
    # the Little Owl in Aircraft.bin. Use the local davit datum for export.
    # y along the rail, x offsets at 835, 850, 865 and 880 mm above origin.
    stations=[
        (-265,490,462,429,390),(-240,499,473,443,405),
        (-190,516,492,465,433),(-140,530,508,484,455),
        (-90,542,522,499,473),(-40,553,534,513,490),
        (10,564,545,527,504),(60,573,556,538,518),
        (110,581,566,549,530),(160,603,574,558,540),
        (210,609,581,566,549),(260,600,586,572,555),
        (310,603,590,575,559),(335,603,590,576,560)]
    def frame(x,y,z):return V((x*.001-1.79,y*.001-.015,z*.001-.765))
    base=[];lip=[];pad=[]
    for i,(y,a,b,c,d) in enumerate(stations):
        # The inner gasket overlaps the actual skin while the top cap is
        # one constant datum for the two pin boxes and spar webs.
        edge=i==0 or i==len(stations)-1
        ledge=638 if edge else 655
        base.append([frame(x,y,z) for x,z in [
            (d-8,876),(c-10,862),(b-10,846),(a-8,831),
            (ledge-8,826),(ledge,836),(ledge,879),(ledge-12,890),(d+4,890)]])
        pad.append([frame(x,y,z) for x,z in [
            (d-11,879),(c-12,865),(b-12,850),(a-9,831),(a+8,827),
            (a+15,831),(b+12,853),(c+14,867),(d+13,885),(d-5,885)]])
        lip.append([frame(x,y,z) for x,z in [
            (d-6,889),(ledge-6,889),(ledge-10,896),(d-3,896)]])
        if i%2 and i<len(stations)-1:
            bolt(frame(d+29,y,896),Z,.0058)
            bolt(frame(655,y,840),X,.006)
    loft('Canopy gasket',pad,'rubber',smooth=False)
    loft('Contoured load spreader',base,'graphite',smooth=False,b=.0021)
    loft('Doubler skin',lip,'housing',smooth=False,b=.0025)
    # Tapered box section beam with spar caps and a brace on each side.
    def beam_sections(name,samples,mat,fillet,far=True):
        rings=[]
        for x,y,z,w,h in samples:
            rings.append([V((x,y+s*w,z+t*h)) for s,t in ((-1,-1),(1,-1),(1,1),(-1,1))])
        loft(name,rings,mat,smooth=False,b=fillet,far=far)
    beam_sections('Davit main beam',[(-1.16,0,.100,.068,.049),(-.939,0,.100,.057,.046),(-.66,0,.099,.048,.041),(-.399,0,.096,.044,.035)],'graphite',.004)
    beam_sections('Davit upper flange',[(-1.16,0,.149,.078,.005),(-.945,0,.146,.063,.005),(-.66,0,.140,.055,.005),(-.396,0,.131,.049,.005)],'housing',.002)
    beam_sections('Davit lower flange',[(-1.16,0,.051,.078,.005),(-.945,0,.054,.063,.005),(-.66,0,.058,.055,.005),(-.396,0,.061,.049,.005)],'housing',.002)
    for side in (-1,1):
        # Deburred strut faces with folded top and bottom flanges. Widen
        # both ends into the clevis. No exposed tube ends or spacer blocks.
        y0=.218*side
        brace=[(-1.15,y0,.092,.045,.031),(-1.034,.178*side,.093,.029,.029),(-.705,.069*side,.096,.023,.024),(-.620,.040*side,.097,.034,.026)]
        beam_sections('Side shear web',brace,'graphite',.003)
        for n in (-1,1):
            beam_sections('Bent gusset flange',[(x,y,z+n*h,w+.006,.004) for x,y,z,w,h in brace],'housing',.0018,False)
        # Tapered hinge clevis with a stub pin visible from above.
        for n in (-1,1):
            beam_sections('Fork plate',[(-1.192,.216*side,.092+.035*n,.052,.005),(-1.106,.207*side,.092+.035*n,.053,.005),(-1.078,.197*side,.092+.035*n,.035,.005)],'anodised',.002)
        bolt((-1.113,.209*side,.132),Z,.010)
        bolt((-1.113,.209*side,.052),-Z,.008)
        for x in (-1.057,-1.104):
            bolt((x,.064*side,.101),Y*side,.009)
        for x,y,z in [(-1.009,.172,.127),(-.893,.133,.126),(-.777,.094,.126),(-.707,.069,.125)]:
            bolt((x,side*y,z),Z,.0048)
        # Continuous triangular root cheeks and the top joining plate.
        beam_sections('Root rib',[(-1.158,.104*side,.095,.040,.044),(-1.058,.079*side,.101,.024,.042),(-.944,.056*side,.100,.011,.030)],'graphite',.003)
        beam_sections('Outer cheek',[(-.739,.073*side,.095,.028,.029),(-.628,.056*side,.097,.041,.037),(-.565,.044*side,.097,.025,.035)],'graphite',.002)
        for x,y,z in [(-.665,.072,.135),(-.603,.059,.134)]:
            bolt((x,y*side,z),Z,.0075)
    beam_sections('Root cap support',[(-1.181,0,.140,.136,.011),(-1.085,0,.143,.099,.008),(-.995,0,.144,.066,.004)],'graphite',.002)
    beam_sections('Base gusset',[(-1.18,0,.154,.136,.005),(-1.084,0,.154,.10,.005),(-.985,0,.150,.066,.005)],'housing',.002)
    for s in (-1,1):
        for x,t in ((-1.135,.103),(-1.041,.064)):
            bolt((x,s*t,.159),Z,.008)
    # Braided service loom clipped to the aft beam face.
    smoothpath('Harness',[(-1.183,-.111,.101),(-1.038,-.103,.096),(-.827,-.078,.095),(-.632,-.107,.096),(-.535,-.081,.096),(-.433,-.100,.125),(-.32,-.095,.15)],.008,'rubber',9)
    for x,y in [(-1.027,-.084),(-.858,-.072),(-.649,-.096),(-.539,-.067)]:
        box('Harness clip',(x,y,.095),(.013,.049,.031),'anodised',.002,far=False)
        bolt((x,y-.024,.095),-Y,.004)
    # Covered drum, reduction gear and fairlead. The lay of the visible wire
    # leads from the drum to the slotted roller carriage.
    box('Base extrusion',(-.268,0,.086),(.393,.215,.116),'graphite',.010)
    box('Upper drum shroud',(-.265,0,.171),(.390,.235,.155),'housing',.023)
    box('Cover seam',(-.261,0,.149),(.402,.242,.006),'void',.002,far=False)
    box('Cooling boss',(-.346,-.008,.252),(.123,.170,.016),'anodised',.005)
    for i in range(6):
        box('Cooling slot',(-.346,-.071+i*.025,.261),(.091,.013,.003),'void',.001,far=False)
    # Service cover with captive screws and rubberized inspection port.
    for s in (-1,1):
        a=V((-.171,.092*s,.147))
        lathe('Bearing seat',a,Y*s,[(0,.084),(.028,.091),(.046,.091),(.055,.084)],'graphite',24)
        lathe('Bearing cover',a,Y*s,[(.054,.078),(.064,.078),(.07,.057),(.07,.049),(.075,.045)],'anodised',24)
        rod('Inspection port',a+Y*s*.074,a+Y*s*.078,.03,'rubber',18)
        rod('Key lock',a+Y*s*.078,a+Y*s*.083,.013,'bronze',6,False)
        for i in range(6):
            rad=i*pi/3
            bolt(a+Y*s*.064+V((.069*cos(rad),0,.069*sin(rad))),Y*s,.0055)
        box('Cabinet gasket',(-.338,.126*s,.174),(.116,.011,.098),'graphite',.004)
        box('Data plate',(-.338,.132*s,.174),(.102,.006,.087),'plate',.001)
        for i in (-1,1):
            for t in (-1,1):
                bolt((-.338+i*.047,.135*s,.174+t*.039),s*Y,.0028)
    # Tapered fairlead head follows the drum, with an open roller saddle.
    # Canted cheek plates retain the bearing shafts. The rotary release
    # lever is recessed on the rear flank of the gear case.
    for s in (-1,1):
        profile=[(-.138,.067),(-.065,.029),(-.047,.002),(.043,.002),(.069,.047),(.055,.121),(.008,.184),(-.056,.200),(-.133,.133)]
        loft('Fairlead cheek',[[V((x,t*s,z)) for x,z in profile] for t in (.057,.071)],'graphite',smooth=False,b=.0035)
        for x,z,r in ((.032,.029,.009),(-.032,.029,.009),(.021,.083,.008),(-.048,.14,.007)):
            rod('Fairlead bearing',(x,.07*s,z),(x,.078*s,z),r*1.6,'anodised',12)
            bolt((x,.078*s,z),s*Y,r)
        for i in range(3):
            beam('Casting rib',(-.107+.015*i,.072*s,.106+.014*i),(-.045+.012*i,.072*s,.067+.014*i),.005,.006,'housing',.001,False)
        # Two inward-tapered guide rollers with black oxide bushings.
        x=.032*s
        rod('Guide shaft',(x,-.065,.029),(x,.065,.029),.011,'anodised',12)
        lathe('Fairlead drum',(x,0,.029),Y,[(-.049,.021),(-.041,.024),(-.014,.022),(-.005,.019),(.005,.019),(.014,.022),(.041,.024),(.049,.021)],'anodised',16)
        for j in (-1,1):
            rod('Guide stop',(x,.048*j,.029),(x,.057*j,.029),.021,'rubber',12,False)
        rod('Side guide',(0,.022*s,.049),(0,.022*s,.108),.016,'bronze',12)
    # Rounded motor assembly on top, with a smaller axial brake cover,
    # concentric access cap, gusset fins and flush captive fasteners.
    p=V((-.094,0,.150))
    lathe('Brake body',p,X,[(0,.078),(.075,.083),(.118,.077),(.149,.066),(.153,.062)],'graphite',24)
    lathe('Seal recess',p,X,[(.151,.059),(.156,.061),(.159,.054)],'void',24)
    lathe('Motor plate',p,X,[(.158,.054),(.165,.054),(.172,.046),(.172,.027),(.176,.025)],'housing',24)
    rod('Brake seal',p+X*.175,p+X*.177,.018,'rubber',16,False)
    bolt(p+X*.177,X,.009)
    for i in range(8):
        a=(i+.5)*pi/4
        u=V((0,cos(a),sin(a)))
        bolt(p+X*.171+u*.04,X,.0043)
        if abs(u.z)<.26 or u.z>.3:
            beam('Brake fin',p+.054*X+.083*u,p+.137*X+.070*u,.008,.008,'housing',.002,False)
    # Manual emergency release, marked with a witness and lockwire.
    p=V((-.166,-.172,.146))
    rod('Release shaft',p,p-.010*Y,.014,'anodised',14)
    beam('Release lever',p-.012*Y,p+V((.031,-.012,-.027)),.014,.012,'latch',.0026,False)
    bolt(p-.018*Y,-Y,.005)
    smoothpath('Lock wire',[p+V((.029,-.012,-.028)),p+V((.040,-.013,-.037)),p+V((.055,.002,-.040)),p+V((.064,.018,-.027))],.0014,'wire',6,False)
    # Parked hook sits 48 mm below the cable datum. The vibration snubber
    # and bell mouth form a continuous mechanical path in the locked position.
    lathe('Docking socket',(0,0,-.054),Z,[(0,.020),(.009,.021),(.011,.018),(.034,.017),(.041,.025),(.069,.024)],'graphite',18)
    rod('Snubber ring',(0,0,-.048),(0,0,-.039),.0215,'stainless',18)
    rod('End safety ring',(0,0,-.022),(0,0,-.011),.019,'caution',16)
    smoothpath('Service bail',[(-.259,-.04,.253),(-.259,-.04,.289),(-.121,-.04,.289),(-.121,-.04,.253)],.008,'graphite',8,False)
hoist()
def recovery_step():
    # Local conversion is explicit. Coordinates below use the aircraft datum
    # in Unity, not the cable outlet. Keep this entire assembly on the davit.
    def at(x,y,z):return V((x-1.79,z-.015,y-.765))
    def plate(label,x,y,z,w,thick,length,mat='housing',edge=.003,far=True):
        box(label,at(x,y,z),(w,length,thick),mat,edge,far=far)
    # Two braces tie into the lower longitudinal rail of the cabin. The
    # overhead door path remains completely clear forward of the handle.
    for z in (-.196,.110):
        plate('Landing cleat',.691,-.460,z,.082,.088,.078,'graphite',.006)
        plate('Backing shoe',.662,-.470,z,.024,.060,.088,'anodised',.0035)
        stations=[(.682,.031,-.402,-.486),(.746,.028,-.404,-.476),(.873,.024,-.404,-.444),(1.222,.020,-.402,-.426)]
        loft('Threshold web',[[at(x,h,z+y) for y,h in ((-w,b),(w,b),(w,t),(-w,t))] for x,w,t,b in stations],'graphite',smooth=False,b=.002)
        for y in (-.418,-.466):
            bolt(at(.732,y,z),X,.0072)
        for s in (-1,1):
            bolt(at(.709,-.465,z+s*.039),s*Y,.007)
        beam('Rolled strake',at(.728,-.478,z),at(.873,-.444,z),.060,.006,'housing',.0018,False)
        beam('Rolled strake',at(.872,-.444,z),at(1.221,-.428,z),.051,.006,'housing',.0018,False)
    # Pressed traction deck with actual through holes, curved returns and
    # a recessed underside. Weld adjacent cell edges so there are no doubled
    # triangles in the grating. Only the distance LOD uses a solid tread.
    cols,rows=7,8
    xb,xe=.716,1.226
    zb,ze=-.223,.137
    dx=(xe-xb)/cols;dz=(ze-zb)/rows
    pts=[];idx={};faces=[]
    def point(x,y,z):
        key=(round(x,7),round(y,7),round(z,7))
        if key not in idx:
            idx[key]=len(pts)
            pts.append(at(x,y,z))
        return idx[key]
    # The upper perforation rim is flush with the pilot's sole.
    for i in range(cols):
        for j in range(rows):
            x=xb+(i+.5)*dx;z=zb+(j+.5)*dz
            def oblong(radius,y):
                return [point(x+s*.0125+radius*cos(t),y,z+radius*sin(t)) for s in (1,-1)
                        for t in ([k*pi/3-pi*.5 for k in range(4)] if s>0 else [k*pi/3+pi*.5 for k in range(4)])]
            def bounds(y):
                coords=[(.59,-1),(1,-1),(1,1),(.59,1),(-.59,1),(-1,1),(-1,-1),(-.59,-1)]
                return [point(x+u*dx*.5,y,z+v*dz*.5) for u,v in coords]
            rings=[bounds(-.393),oblong(.011,-.393),oblong(.0095,-.392),oblong(.008,-.3935),oblong(.008,-.404),bounds(-.404)]
            for a,b in zip(rings,rings[1:]):
                for k in range(8):
                    m=(k+1)%8
                    faces.append((a[k],b[k],b[m],a[m]))
            for k in range(8):
                if (i==cols-1 and k==1) or (i==0 and k==5) or (j==0 and k in (0,6,7)) or (j==rows-1 and k in (2,3,4)):
                    m=(k+1)%8
                    faces.append((rings[0][k],rings[0][m],rings[-1][m],rings[-1][k]))
    shape('Perforated footplate',pts,faces,'seat',far=False)
    reduced[group].append(('Distant tread',[[at(x,y,z) for x,z in ((xb,zb),(xe,zb),(xe,ze),(xb,ze))] for y in (-.404,-.393)],'graphite',False,False))
    plate('Threshold nosing',1.235,-.408,-.043,.020,.032,.390,'anodised',.004)
    plate('Threshold nosing',.709,-.408,-.043,.018,.032,.390,'graphite',.003)
    for z in (-.231,.145):
        plate('Threshold side cap',.9725,-.405,z,.531,.026,.018,'housing',.002)
        for x in (.734,.853,1.092,1.207):
            bolt(at(x,-.396,z),Z,.0045)
    # Aft-only safety hoop. Horizontal grip centreline is x .715 to 1.150,
    # y .235, z -.307. The two curved ends land on compact rear outriggers.
    rail=[at(.675,-.404,-.307)]
    for i in range(8):
        a=pi-.5*pi*i/7
        rail.append(at(.715+.040*cos(a),.195+.04*sin(a),-.307))
    for i in range(8):
        a=.5*pi*(1-i/7)
        rail.append(at(1.15+.040*cos(a),.195+.04*sin(a),-.307))
    rail.append(at(1.19,-.404,-.307))
    path('Rescue grab',rail,.013,'graphite',12)
    rod('Tactile grip',at(.729,.235,-.307),at(1.136,.235,-.307),.0168,'rubber',14)
    for x,s in ((.729,1),(1.136,-1)):
        rod('Hand stop',at(x,.235,-.307),at(x+s*.011,.235,-.307),.018,'anodised',14,False)
        rod('Dimple',at(x+.012*s,.235,-.307),at(x+.017*s,.235,-.307),.0174,'strap',14,False)
    for x in (.675,1.19):
        plate('Rail foot',x,-.421,-.265,.047,.036,.139,'graphite',.005)
        rod('Grab socket',at(x,-.411,-.307),at(x,-.362,-.307),.020,'anodised',12)
        rod('Collar seal',at(x,-.366,-.307),at(x,-.359,-.307),.0207,'rubber',12,False)
        bolt(at(x,-.385,-.326),-Y,.0053)
        bolt(at(x,-.403,-.258),Z,.0053)
        # Shallow strengthening flutes on the lower half of the uprights.
        rod('Guard sleeve',at(x,-.357,-.307),at(x,-.291,-.307),.0155,'graphite',10,False)
        for y in (-.346,-.309):
            rod('Grip stop',at(x,y,-.307),at(x,y+.006,-.307),.016,'anodised',10,False)
recovery_step()
def check_clearance():
    bpy.context.view_layer.update()
    graph=bpy.context.evaluated_depsgraph_get()
    flotation={'Foam cell','Piping seam','Flotation cinch','Reflective strip'}
    fasteners={'Swinging lift arm','Hinge land','Retaining ring','Hinge lock','Eye bearing','Saddle lug','Pinned clevis','Pivot stay','Lattice upper rail','End grab','Nylon corner reinforcement','Diamond lay','Ear brace','Stiffener','Drain stay','End grab','Nyloc','Cup washer','Tool socket'}
    pads=[];pivots=[]
    for ob,mat,_ in parts[0]:
        name=ob.name.split('.')[0]
        if name in flotation|fasteners:
            group=pads if name in flotation else pivots
            group.append((ob.name,BVHTree.FromObject(ob,graph)))
    overlaps=[(t,b) for t,a in pads for b,c in pivots if a.overlap(c)]
    assert not overlaps,overlaps
    print('Verified clearances:',len(pads),'float surfaces against',len(pivots),'hinge and bow surfaces',flush=True)
check_clearance()
surface_script=ROOT/'Model'/'rescue_surfaces.py'
exec(compile(surface_script.read_text(encoding='utf8'),str(surface_script),'exec'),globals())
def evaluated(index):
    bpy.context.view_layer.update()
    dg=bpy.context.evaluated_depsgraph_get()
    faces=[];unique={};verts=[];tris=[];coarse=[]
    for ob,mat,_ in parts[index]:
        obj=ob.evaluated_get(dg)
        me=obj.to_mesh()
        me.calc_loop_triangles()
        normals=me.corner_normals
        project=projector(ob.name.split('.')[0],mat,[v.co for v in me.vertices])
        plane=[p.normal for p in me.polygons for loop in p.loop_indices]
        ii=[]
        for j,l in enumerate(me.loops):
            co=me.vertices[l.vertex_index].co
            normal=normals[j].vector.normalized()
            uv=project(co,plane[j])
            key=tuple(round(x,6) for x in (*co,*normal,*uv))
            if key not in unique:
                unique[key]=len(verts)
                verts.append((co.copy(),normal.copy(),uv))
            ii.append(unique[key])
        for t in me.loop_triangles:
            a,b,c=[ii[k] for k in t.loops]
            if a==b or b==c or c==a or t.area<1e-11:continue
            tris.extend((a,c,b))
            faces.append((a,b,c))
        obj.to_mesh_clear()
    for name,sections,mat,loop,smoothed in reduced[index]:
        count=4 if len(sections[0])==4 else 6 if len(sections[0])<16 else 8
        if name in ('Flotation cinch','Reflective strip','Foam cell'):
            count=8
        sec=sections
        if loop and len(sec)>44:sec=sec[::2]
        elif name in ('Flotation cinch','Reflective strip','Foam cell'):sec=[sec[0],sec[-1]]
        elif len(sec)>10:sec=sec[::3]+([sec[-1]] if (len(sec)-1)%3 else [])
        low=[[a[round(i*len(a)/count)%len(a)] for i in range(count)] for a in sec]
        project=projector(name,mat,[p for sec in low for p in sec])
        def append(j,k,l):
            if (j-k).cross(j-l).length<1e-8:return
            normal=(k-j).cross(l-j).normalized()
            inds=[]
            for p in (j,k,l):
                key=(name,*p,*normal,mat)
                if key not in unique:
                    unique[key]=len(verts)
                    verts.append((p.copy(),normal.copy(),project(p,normal)))
                inds.append(unique[key])
            coarse.extend((inds[0],inds[2],inds[1]))
        # Segments run around the profile in consistent order. Match outward
        # normals even when the section path changes direction.
        for i,row in enumerate(low):
            if not loop and i+1==len(low):break
            nxt=low[(i+1)%len(low)]
            center=(sum(row,V())+sum(nxt,V()))/(2*len(row))
            for k,a in enumerate(row):
                k1=(k+1)%count;b=row[k1];c=nxt[k1];d=nxt[k]
                if (b-a).cross(d-a).dot(a-center)<0:append(a,d,c);append(a,c,b)
                else:append(a,b,c);append(a,c,d)
        if not loop:
            for row,other in ((low[0],low[1]),(low[-1],low[-2])):
                direction=sum(row,V())-sum(other,V())
                for k in range(1,count-1):
                    a,b,c=row[0],row[k],row[k+1]
                    if (b-a).cross(c-a).dot(direction)<0:append(a,c,b)
                    else:append(a,b,c)
    # Local ambient occlusion is baked to atlas coordinates. Shared stainless
    # and cloth paint retain their individual roughness with one material.
    tree=BVHTree.FromPolygons([v[0] for v in verts],faces,all_triangles=True)
    rays=[]
    for k in range(28):
        z=sqrt((k+.5)/28)
        r=sqrt(1-z*z)
        rays.append(V((r*cos(k*2.39996323),r*sin(k*2.39996323),z)))
    result=[]
    for p,n,uv in verts:
        assert .998<n.length<1.002,(p,n)
        basis=Z.rotation_difference(n)
        occ=0
        for d in rays:
            _,_,_,dist=tree.ray_cast(p+n*.00033,basis@d,.136)
            if dist is not None:occ+=(1-dist/.136)**1.6
        value=max(.39,1-.96*occ/len(rays))
        result.append((p.x,p.z,p.y,n.x,n.z,n.y,*uv,value))
    print('ART',NAMES[index],'vertices',len(result),'triangles',len(tris)//3,len(coarse)//3,'bounds',[(min(x[j] for x in result),max(x[j] for x in result)) for j in range(3)],flush=True)
    assert len(result)<65536
    return result,tris,coarse
def export():
    out=ROOT/'Baked'/'Rescue'/'OwlRescue.bytes'
    out.parent.mkdir(exist_ok=True,parents=True)
    pending=out.with_suffix('.part')
    with pending.open('wb') as f:
        def write(fmt,*values):f.write(struct.pack('<'+fmt,*values))
        write('4sBB',b'OWR2',len(swatches),len(parts))
        geometry=[evaluated(i) for i in range(len(parts))]
        textures=[png_bytes(a) for a in texture_set(geometry)]
        for blob in textures:
            write('I',len(blob))
            f.write(blob)
        for verts,full,far in geometry:
            write('I',len(verts))
            for x,y,z,nx,ny,nz,u,v,_ in verts:
                write('6h2H',*(round(a*20000) for a in (x,y,z)),
                      *(round(a*32767) for a in (nx,ny,nz)),round(u*65535),round(v*65535))
            for indices in (full,far):
                write('I',len(indices))
                write(str(len(indices))+'H',*indices)
    pending.replace(out)
    print('Exported',out,out.stat().st_size,flush=True)
    return textures
textures=export()
if '--studio' in sys.argv:
    output=Path(sys.argv[sys.argv.index('--studio')+1]).resolve()
    output.mkdir(exist_ok=True,parents=True)
    script=ROOT/'Model'/'rescue_preview.py'
    exec(compile(script.read_text(encoding='utf8'),str(script),'exec'),globals())
