"""Original parametric AH-16N Little Owl. Blender coordinates are metres, +X port, +Y aft, +Z up."""
import bpy,sys,os,math,json,bmesh,random,struct
from pathlib import Path
from math import pi,sin,cos,tan,atan2,acos,exp,sqrt,radians as rad
from mathutils import Vector as V, Matrix,Quaternion,Euler
from collections import defaultdict
D=Path(__file__).resolve().parent
WR=D.parent
args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
arg=lambda n,d: args[args.index(n)+1] if n in args else d
bpy.ops.wm.read_factory_settings(use_empty=True)
C=bpy.context
S=C.scene
S.unit_settings.system='METRIC'
S.unit_settings.length_unit='METERS'
RNG=random.Random(62026)
MA={}; PARTS={}; COL={}; ITEMS=[]
def material(n,rgb,m=0,r=.45,glow=0,glass=0):
    a=bpy.data.materials.new(n);a.use_nodes=True
    c=tuple((x/255.)**2.2 for x in rgb)+(1.,)
    a.diffuse_color=c
    p=a.node_tree.nodes.get('Principled BSDF')
    p.inputs['Base Color'].default_value=c
    p.inputs['Metallic'].default_value=m
    p.inputs['Roughness'].default_value=r
    if glow:
        p.inputs['Emission Color'].default_value=c
        p.inputs['Emission Strength'].default_value=glow
    if glass:
        p.inputs['Transmission Weight'].default_value=0
        p.inputs['Metallic'].default_value=.76
        nodes=a.node_tree.nodes;links=a.node_tree.links
        f=nodes.new('ShaderNodeFresnel');f.inputs[0].default_value=1.33
        tr=nodes.new('ShaderNodeBsdfTransparent');tr.inputs[0].default_value=(.987,.987,.987,1.)
        mix=nodes.new('ShaderNodeMixShader')
        geom=nodes.new('ShaderNodeNewGeometry')
        front=nodes.new('ShaderNodeMath');front.operation='SUBTRACT';front.inputs[0].default_value=1
        links.new(geom.outputs['Backfacing'],front.inputs[1])
        tint=nodes.new('ShaderNodeMixRGB')
        tint.inputs[1].default_value=(.993,.994,.992,1.)
        axes=nodes.new('ShaderNodeSeparateXYZ')
        space=nodes.new('ShaderNodeVectorTransform')
        space.vector_type='POINT';space.convert_from='WORLD';space.convert_to='OBJECT'
        links.new(geom.outputs['Position'],space.inputs[0]);links.new(space.outputs[0],axes.inputs[0])
        H=nodes.new('ShaderNodeMapRange');H.interpolation_type='SMOOTHSTEP';H.clamp=True
        H.inputs[1].default_value=.995;H.inputs[2].default_value=1.646
        links.new(axes.outputs['Z'],H.inputs[0])
        grad=nodes.new('ShaderNodeMixRGB')
        grad.inputs[1].default_value=(.602,.628,.641,1.)
        grad.inputs[2].default_value=(.864,.876,.886,1.)
        links.new(H.outputs[0],grad.inputs[0]);links.new(grad.outputs[0],tint.inputs[2])
        links.new(front.outputs[0],tint.inputs[0]);links.new(tint.outputs[0],tr.inputs[0])
        weight=nodes.new('ShaderNodeMath');weight.operation='MULTIPLY'
        links.new(front.outputs[0],weight.inputs[0]);links.new(f.outputs[0],weight.inputs[1])
        links.new(weight.outputs[0],mix.inputs[0]);links.new(tr.outputs[0],mix.inputs[1])
        links.new(p.outputs[0],mix.inputs[2]);links.new(mix.outputs[0],nodes['Material Output'].inputs[0])
        a.diffuse_color=c[:3]+(.25,)
    a['base']=rgb;a['metal']=m;a['rough']=r;a['glass']=glass;a['glow']=glow
    MA[n]=a;return a
material('Carbon',(51,51,49),.18,.478)
material('Panel',(60,60,56),.24,.505)
material('Gunmetal',(44,45,43),.28,.50)
material('Rubber',(25,28,30),.08,.67)
material('Dark',(19,22,25),.1,.74)
material('Steel',(116,122,124),.69,.38)
material('Titanium',(83,88,93),.59,.415)
material('Fastener',(64,67,69),.31,.60)
material('Seal',(30,32,32),.12,.69)
material('Parker',(36,37,37),.33,.52)
material('Burnt',(73,63,54),.67,.59)
material('Nylon',(36,37,37),.05,.662)
material('Duck',(40,40,38),.03,.619)
material('Stencil',(157,161,155),.15,.5)
material('DialHand',(233,238,225),.06,.56)
material('Yellow',(221,168,63),.14,.39)
material('Red',(176,45,35),.32,.43)
material('Acrylic',(207,225,230),.01,.055,0,1.)
material('Optics',(48,76,99),.65,.092)
material('Port',(255,23,10),.1,.19,3)
material('Starboard',(12,255,99),.1,.19,3)
material('Lamp',(253,243,215),.15,.17,2)
material('Blackout',(13,23,25),.32,.18)
material('Screen',(115,238,159),.15,.28,1.3)
material('Studio',(157,167,179),.01,.81)
def part(n,p=(0,0,0),parent=None):
    global G
    if n not in PARTS:
        co=bpy.data.collections.new(n);S.collection.children.link(co);COL[n]=co
        ob=bpy.data.objects.new(n,None);co.objects.link(ob);ob.empty_display_size=.055
        if parent:ob.parent=PARTS[parent];ob.location=V(p)-V(ob.parent['pivot'])
        else:ob.location=p
        ob['pivot']=tuple(p);PARTS[n]=ob
    G=n
    return PARTS[n]
def addmesh(n,me,m):
    o=bpy.data.objects.new(n,me);COL[G].objects.link(o)
    o.parent=PARTS[G];o.location=-V(o.parent['pivot']);o.data.materials.append(MA[m])
    ITEMS.append(o)
    return o
# Optimize only the static hardware. Glass, painted skin, rotating parts,
# rigged meshes, sockets, instruments and collision objects retain their shape.
trim_groups=set("Keel BowL BowR Cabin PostL PostR CoverL CoverR Nose Cowl Mast Engine Boom Saddle Fin TailDrive Gimbal OpticalBall MissionRack Radome".split())
hardware_materials=set("Gunmetal Parker Rubber Titanium Fastener Seal Carbon Steel Duck Nylon Dark Panel Blackout Burnt".split())
trim_pass='--light-hardware' in args
def hardware(m):
    return trim_pass and G in trim_groups and m in hardware_materials
def facets(m,r,N):
    if not hardware(m) or r<=0:return N
    sides=math.ceil(pi/math.acos(1-min(.00145/r,.25)))
    if sides%2:sides+=1
    return min(N,max(6,sides))
def finish(o,b=0,segments=2):
    if b>0:
        if hardware(o.data.materials[0].name) and segments==2:
            if b<=.0038 and not o.data.polygons[0].use_smooth:return o
            segments=1
        md=o.modifiers.new('Edge radii','BEVEL');md.width=b;md.segments=segments;md.limit_method='ANGLE';md.harden_normals=True
        md=o.modifiers.new('Face normals','WEIGHTED_NORMAL');md.keep_sharp=True
    return o
def mesh(n,v,f,m='Carbon',smooth=True,b=0,th=0,closed=False):
    me=bpy.data.meshes.new(n);me.from_pydata(v,[],f);me.update()
    if closed:
        bm=bmesh.new();bm.from_mesh(me);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(me);bm.free()
    if smooth:me.polygons.foreach_set('use_smooth',[True]*len(me.polygons))
    o=addmesh(n,me,m)
    if th:
        a=o.modifiers.new('Skin','SOLIDIFY');a.thickness=th;a.offset=-1
    return finish(o,b)
def basis(a):
    if isinstance(a,(Matrix,Quaternion)):return a
    return Euler(tuple(rad(v) for v in a),'XYZ').to_matrix()
def box(n,p,d,m='Carbon',b=.008,a=(0,0,0)):
    M=basis(a)
    v=[V(p)+M@V((d[0]*x/2,d[1]*y/2,d[2]*z/2)) for z in (-1,1) for y in (-1,1) for x in (-1,1)]
    return mesh(n,v,[(0,2,3,1),(4,5,7,6),(0,1,5,4),(1,3,7,5),(3,2,6,7),(2,0,4,6)],m,False,b)
def rings(n,R,m='Carbon',end=True,b=0,smooth=True):
    N=len(R[0]);v=[p for l in R for p in l]
    f=[(k+i,k+(i+1)%N,k+N+(i+1)%N,k+N+i) for k in range(0,len(v)-N,N) for i in range(N)]
    if end:f+=[tuple(reversed(range(N))),tuple(range(len(v)-N,len(v)))]
    ob=mesh(n,v,f,m,smooth,b,closed=end)
    if end:
        ob.data.polygons[-2].use_smooth=False;ob.data.polygons[-1].use_smooth=False
    return ob
def circle(p,M,r,N):
    return [V(p)+M@V((r*cos(i*2*pi/N),r*sin(i*2*pi/N),0)) for i in range(N)]
def rod(n,p,q,r,m='Carbon',N=12,r2=None,b=0):
    if trim_pass and n in ('Gauge case','Gauge recess'):
        N=36;b=0
    else:N=facets(m,max(r,r2 or r),N)
    p,q=V(p),V(q);M=V((0,0,1)).rotation_difference((q-p).normalized())
    return rings(n,[circle(p,M,r,N),circle(q,M,r if r2==None else r2,N)],m,True,b)
def tube(n,points,r,m='Carbon',N=10,loop=False):
    if trim_pass and n in ('Retaining bezel','Glass edge','Intake bead'):
        N=4
    else:N=facets(m,r,N)
    loc=list(map(V,points));R=[];Y=None
    for i,p in enumerate(loc):
        d=(loc[(i+1)%len(loc)]-loc[i-1]) if loop else (loc[min(i+1,len(loc)-1)]-loc[max(i-1,0)])
        t=d.normalized()
        if Y is None:Y=t.orthogonal().normalized()
        X=Y.cross(t).normalized();Y=t.cross(X)
        R.append([p+r*(X*cos(j*2*pi/N)+Y*sin(j*2*pi/N)) for j in range(N)])
    if loop:R.append(R[0])
    return rings(n,R,m,not loop)
def oval(n,p,d,m='Carbon',N=24,K=12,a=(0,0,0)):
    if hardware(m):
        N=facets(m,max(d),N);K=min(K,max(5,N//2+1))
    M=basis(a)
    return rings(n,[[V(p)+M@V((d[0]*cos(2*pi*i/N)*cos(h),d[1]*sin(2*pi*i/N)*cos(h),d[2]*sin(h))) for i in range(N)] for h in [pi*(.998*k/K-.499) for k in range(K+1)]],m)
def span(a,b,k):return [a+(b-a)*i/k for i in range(k+1)]
def patch(n,fn,U,W,m,flip=False,th=0,b=0):
    N=len(W);v=[fn(u,w) for u in U for w in W]
    f=[(i,i+N,i+N+1,i+1) for i in range(len(v)-N) if (i+1)%N]
    if flip:f=[z[::-1] for z in f]
    return mesh(n,v,f,m,True,b,th=th)
def beam(n,p,q,w,h,m='Carbon',b=.005):
    a=V((0,1,0)).rotation_difference((V(q)-V(p)).normalized())
    return box(n,(V(p)+V(q))*.5,(w,(V(q)-V(p)).length,h),m,b,a)
def poly(n,outline,axis,mid,width,m='Carbon',b=.002):
    R=[]
    for u in [mid-width*.5,mid+width*.5]:
        face=[]
        for v in outline:
            f=list(v);f.insert(axis,u);face.append(f)
        R.append(face)
    return rings(n,R,m,True,b,False)
def load(s):
    f=D/(s+'.py')
    if f.exists():exec(compile(f.read_text(encoding='utf8'),str(f),'exec'),globals())
part('Cabin')
for module in ('textures','body','hardware','tips','carrier','flightdeck','details','cargo','scout','gau19','livery','frames','sensors','dispensers','radome','benches','gaiter','shoulder','coating','inspection','trooper','hulls','export','rig','passengers','studio'):load(module)
