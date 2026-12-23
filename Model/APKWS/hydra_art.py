"""Authored exterior display meshes for the AH-16N. Run with Blender 5.3 --background."""
import bpy, math, struct, sys, random, os
from pathlib import Path
from math import cos,sin,pi,tau,sqrt,atan2
from mathutils import Vector as V,Matrix,geometry
out=Path(__file__).resolve().parent
os.chdir(out)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
mat=bpy.data.materials.new("Olive drab  •  launch pod and stores")
mat.use_nodes=True
nt=mat.node_tree;shader=nt.nodes.get("Principled BSDF")
def img(name,co,raw=False):
    node=nt.nodes.new("ShaderNodeTexImage")
    node.image=bpy.data.images.load(str(out/(name+".png")))
    if raw: node.image.colorspace_settings.name='Non-Color'
    node.image.pack()
    node.location=co
    return node
albedo=img("OwlM261",(-820,220))
pack=img("OwlM261_material",(-820,-100),True)
pack.image.alpha_mode='CHANNEL_PACKED'
sep=nt.nodes.new("ShaderNodeSeparateColor");sep.location=(-530,-130)
inv=nt.nodes.new("ShaderNodeMath"); inv.operation='SUBTRACT';inv.inputs[0].default_value=1.;inv.location=(-530,-320)
def link(a,b):nt.links.new(a,b)
link(pack.outputs['Color'],sep.inputs[0]);link(sep.outputs[0],shader.inputs['Metallic'])
link(pack.outputs['Alpha'],inv.inputs[1]);link(inv.outputs[0],shader.inputs['Roughness'])
link(albedo.outputs["Color"],shader.inputs["Base Color"])
def collection(title):
    c=bpy.data.collections.new(title)
    scene.collection.children.link(c)
    return c
pod=collection("M261 • near")
lod=collection("M261 • flight LOD")
ammo=collection("Loaded • 10 individual noses")
shot=collection("Hydra • full exterior")
wings=collection("Hydra • fin poses")
sel=collection("Reference camera and light")
def uv(i,u,v):
    if i==-1:return (8+1008*u)/1024,1-(8+648*v)/1024
    if i==-2 or i==-3:return (164+154*u)/1024,1-(838-154*v)/1024
    if i==-4:return (330+299*u)/1024,1-(684+310*v)/1024
    return (705+90*(i%4)+66*(u-.5))/1024,1-(725+114*(i//4)+68*(v-.5))/1024
class Geometry:
    def __init__(self):
        self.vertices=[]; self.faces=[];self.normals=[];self.tex=[];self.index={}
    def triangle(self,*items):
        if (V(items[1][0])-V(items[0][0])).cross(V(items[2][0])-V(items[0][0])).length<1.e-10:return
        f=[]
        for p,n,t in items:
            key=tuple(round(a,7) for a in (*p,*n,*t))
            if key not in self.index:
                self.index[key]=len(self.vertices)
                self.vertices.append(tuple(p));self.normals.append(tuple(n));self.tex.append(t)
            f.append(self.index[key])
        if len(set(f))==3: self.faces.append(f)
    def quad(self,*items):
        self.triangle(items[0],items[1],items[2])
        self.triangle(items[0],items[2],items[3])
    def flat(self,ps,color):
        ps=[V(p) for p in ps];n=(ps[1]-ps[0]).cross(ps[2]-ps[0]).normalized()
        self.quad(*[(p,n,uv(color,u,v)) for p,(u,v) in zip(ps,[(0,1),(1,1),(1,0),(0,0)])])
    def box(self,b,s,col,bevel=.002):
        x,y,z=b;a,w,h=[j*.5 for j in s]
        k=min(a*.99,h*.99,bevel)
        loop=[(-a+k,h),(a-k,h),(a,h-k),(a,-h+k),(a-k,-h),(-a+k,-h),(-a,-h+k),(-a,h-k)]
        for i in range(8):
            pp=[(x+loop[j%8][0],y+dy,z+loop[j%8][1]) for j,dy in ((i,-w),(i+1,-w),(i+1,w),(i,w))]
            self.flat(pp,col)
        for sign in [-1,1]:
            for i in range(1,7):
                order=[0,i,i+1] if sign==1 else [0,i+1,i]
                self.triangle(*[((x+loop[j][0],y+w*sign,z+loop[j][1]),(0,sign,0),uv(col,loop[j][0]/(2*a)+.5,loop[j][1]/(2*h)+.5)) for j in order])
    def lathe(self,profile,surf,steps=36,offset=(0,0),axis=None,smooth=False):
        """Revolve a visual profile about Blender Y."""
        colors=surf if isinstance(surf,list) else [surf]*(len(profile)-1)
        slopes=[V((b[0]-a[0],a[1]-b[1])).normalized() for a,b in zip(profile,profile[1:])]
        def vert(j,i,k):
            v=profile[j];y,r=v[:2]
            t=i*tau/steps-pi
            n=slopes[k]
            if smooth and 0<j<len(slopes) and slopes[j-1].dot(slopes[j])>.70:
                n=(slopes[j-1]+slopes[j]).normalized()
            aa,bb=sin(t),cos(t)
            normal=V((aa*n.x,n.y,bb*n.x))
            p=V((r*aa+offset[0],y,r*bb+offset[1]))
            col=colors[k]
            if col==-1:tc=uv(col,(y+.84075)/1.6815,i/steps)
            elif col==-2 or col==-3:tc=uv(col,p.x/.20195,p.z/.20195)
            elif col==-4:tc=uv(col,(y+.377)/.338,i/steps)
            else:tc=uv(col,i/steps,v[2] if len(v)>2 else j/(len(profile)-1))
            if axis is not None:
                normal=axis.to_3x3()@normal;p=axis@p
            return p,normal,tc
        for k in range(len(slopes)):
            for i in range(steps):self.quad(vert(k,i,k),vert(k,i+1,k),vert(k+1,i+1,k),vert(k+1,i,k))
    def object(self,name,where):
        me=bpy.data.meshes.new(name)
        me.from_pydata(self.vertices,[],self.faces);me.update()
        tex=me.uv_layers.new(name="Patina UV")
        for loop in me.loops:tex.data[loop.index].uv=self.tex[loop.vertex_index]
        for f in me.polygons:f.use_smooth=True
        me.normals_split_custom_set_from_vertices(self.normals)
        me.materials.append(mat)
        ob=bpy.data.objects.new(name,me);where.objects.link(ob)
        return ob
# Local points in model space are shared with the live visual mask.
rows=[((j-(n-1)/2)*.090,(1-row)*.090) for row,n in enumerate((3,4,3)) for j in range(n)]
points=[rows[i] for i in (3,6,2,7,0,9,1,8,4,5)]
assert len(set(points))==10
assert all(a+b==0 and c+d==0 for (a,c),(b,d) in zip(points[::2],points[1::2]))
def face(m,sg,dist,lips,segments,shell,matIndex):
    # Renderable surface only. Hole edges are shared with the mouth bevels.
    coords=[];edges=[]
    for x,z,r,k in [(0,0,.2000,shell)]+[(x,z,lips,segments)for x,z in points]:
        base=len(coords)
        for i in range(k):
            t=i*tau/k-pi
            coords.append(V((x+sin(t)*r,z+cos(t)*r)))
            edges.append((base+i,base+(i+1)%k))
    verts,ed,faces,*_=geometry.delaunay_2d_cdt(coords,edges,[],0,1e-7)
    area=0
    for f in faces:
        vs=[verts[j] for j in f]
        cent=sum(vs,V((0,0)))/3
        if any((cent.x-a)**2+(cent.y-b)**2 < (lips*cos(pi/segments))**2 for a,b in points):continue
        a,b,c=vs
        if (b-a).cross(c-a)*sg>0:vs.reverse()
        area+=abs((b-a).cross(c-a))*.5
        m.triangle(*[((v.x,sg*dist,v.y),(0,sg,0),uv(matIndex,v.x/.20195,v.y/.20195)) for v in vs])
    expect=shell*.5*.200**2*sin(tau/shell)-len(points)*segments*.5*lips*lips*sin(tau/segments)
    assert abs(area-expect)<.000001,(area,expect)
def build_pod(far):
    m=Geometry()
    shell=24 if far else 64;ns=12 if far else 32
    if far:
        m.lathe([(-.839,.2),(-.835,.20195),(.835,.20195),(.839,.2)],[3,-1,3],shell)
    else:
        m.lathe([(-.839,.200),(-.84075,.2011),(-.8386,.20195),(-.834,.20195),(-.833,.2013),(-.831,.20195),(.830,.20195),(.833,.2013),(.834,.20195),(.8388,.20195),(.84075,.2011),(.839,.200)],[3,3,1,2,0,-1,0,2,3,2,3],shell)
    for sg in [1,-1]:
        face(m,sg,.839,.0368 if far else .041,ns,shell,-2 if sg==1 else -3)
        if not far:
            # Small flush face screws, alternating oxidised and worn seats.
            for k in range(12):
                t=(k+.5)*tau/12
                x,z=.182*cos(t),.182*sin(t)
                p=[(.8387,.0047),(.8397,.0042),(.8401,.0024),(.8396,.002),(.8396,0)]
                if sg<0:p=[(-a,r) for a,r in p[::-1]]
                m.lathe(p,[1,3,1,8] if sg>0 else [8,1,3,1],8,(x,z))
    for x,z in points:
        if far:m.lathe([(.839,.0368,0),(-.839,.0368,1)],8,ns,(x,z))
        else:
            # A narrow rolled lip sits in a dark recess in the face plate.
            rim=[(.839,.041,0),(.8384,.0404,0),(.8384,.0396,0),(.8398,.0390,0),
                 (.8398,.0369,0),(.8371,.03565,0),(.819,.03565,.39),(.761,.03565,1)]
            finish=[3,1,3,2,3,8,8]
            m.lathe(rim+[(-y,r,t) for y,r,t in reversed(rim)],finish+[8]+finish[::-1],ns,(x,z))
    if not far:
        for y in [-.22,.225]:
            m.lathe([(y-.009,.2017),(y-.007,.2033),(y+.007,.2033),(y+.009,.2017)],[1,0,1],shell)
        m.box((0,0,.195),(.111,.48,.018),0,.005)
        for y in [-.173,.173]:
            m.box((0,y,.214),(.092,.090,.033),1,.003)
            m.box((0,y,.23),(.070,.080,.015),3)
            for x in [-.047,.047]:
                ax=Matrix.Translation(V((x,y,.216)))@Matrix.Rotation(-math.copysign(pi*.5,x),4,'Z')
                m.lathe([(-.002,.012),(.003,.012),(.004,.009),(.008,.009),(.008,0)],[0,2,3,1],6,axis=ax)
        m.box((0,0,.223),(.066,.301,.025),0,.005)
    else:m.box((0,0,.215),(.084,.433,.04),0)
    m.box((0,0,.239),(.092,.438,.012),0,.003)
    return m.object("M261  /  "+("Flight silhouette" if far else "Coated housing"),lod if far else pod)
bodies=[build_pod(k) for k in [False,True]]
# The same nose profile is used on the static load and the animated game store.
nose=[(.733,.0265),(.787,.023),(.827,.0184),(.831,.0184),(.833,.0188),(.846,.0188),(.847,.0178),(.85,.0178),(.852,.0188),(.878,.0188),(.896,.006),(.90,.005),(.90,0)]
noseM=[4,4,4,1,3,2,1,2,2,2,0,1]
def tip(far):
    m=Geometry()
    if far:
        m.lathe([(-.012,.025),(.047,.0185),(.09,.0185),(.110,0)],[4,2,2],8)
        m.lathe([(-1.625,0),(-1.625,.034)],1,10)
    else:
        p=[(.687,.031)]+nose
        m.lathe([(y-.790,r) for y,r in p],[4]+noseM,16,smooth=True)
        m.lathe([(-1.622,0),(-1.622,.021),(-1.632,.023),(-1.632,.027),(-1.628,.030),(-1.614,.034)],[8,1,3,1,8],12)
    return m.object("Display round "+("LOD" if far else "tip"),lod if far else ammo)
tips=[tip(k) for k in [False,True]]
for ob in tips:
    for i,(x,z) in enumerate(points):
        part=ob if i==0 else ob.copy()
        if i>0: ob.users_collection[0].objects.link(part)
        part.location=(x,.84075,z);part.name=('Loaded  ' if ob==tips[0] else 'Far tip  ')+str(i+1).zfill(2)
def build_shot():
    m=Geometry()
    p=[(-.892,0),(-.892,.021),(-.900,.022),(-.900,.024),(-.895,.026),(-.891,.0285),(-.882,.030),(-.855,.030),(-.851,.030),(-.840,.030),(-.836,.030),(-.77,.030),(-.767,.035),(-.755,.035),(-.753,.0336),(-.749,.035),(-.730,.035),(-.726,.034),(-.377,.034),(-.039,.034),(.31,.034),(.313,.0345),(.382,.0345),(.386,.034),(.416,.034),(.419,.0345),(.450,.0345),(.451,.035),(.605,.035),(.643,.034),(.70,.0295)]+nose
    mats=[8,1,3,2,1,11,3,3,7,3,1,2,11,1,3,7,3,6,-4,6,11,5,11,6,2,4,1,4,4,4,4]+noseM
    m.lathe(p,mats,22,smooth=True)
    return m.object("Hydra 70  /  Paint and airframe",shot)
def vane(t):
    m=Geometry()
    for i in range(3):
        angle=tau*i/3
        def v(x,y,z):
            ang=(1-t)*pi*.5
            curve=1.745*(1-t)+.816*t
            theta=ang+curve*z
            length=.054/curve
            r=.031+length*(sin(theta)-sin(ang))-x*sin(theta)
            b=length*(cos(ang)-cos(theta))+x*cos(theta)
            return (r*sin(angle)+b*cos(angle),y,r*cos(angle)-b*sin(angle))
        # Follow an arc around the body when stowed. Ease into a shallower
        # curve around each vane's longitudinal edge for the fly-by silhouette.
        cols=[]
        for j in range(6):
            s=j/5
            h=s
            b=0.
            a=-.879-.010*s
            f=-.771-.019*s**2-.005*s
            cols.append([v(b-.001,a,h),v(b+.001,a,h),v(b+.001,f,h),v(b-.001,f,h)])
        # Slim dark crease to ground the edge in the shadow of the wrapped panel.
        for d in (.23,.79):
            axis=Matrix.Rotation(angle,4,'Y')@Matrix.Translation(V((0,-.879+.108*d,.0293)))
            m.lathe([(-.011,.003),(-.010,.004),(.010,.004),(.011,.003)],[3,2,3],6,axis=axis)
        for a,b in zip(cols,cols[1:]):
            for k in range(4):
                m.flat([a[k],a[(k+1)%4],b[(k+1)%4],b[k]],11 if k%2 else 3)
        m.flat(cols[0][::-1],11);m.flat(cols[-1],2)
    return m.object("Hydra  /  vane position %02d"%round(8*t),wings)
body=build_shot();vanes=[vane(i/8) for i in range(9)]
def export(geo):
    me=geo.data
    me.calc_loop_triangles()
    packed=[]

    ii=[];used={}
    for loop in me.loops:
        co=me.vertices[loop.vertex_index].co; n=me.corner_normals[loop.index].vector.normalized();tc=me.uv_layers.active.data[loop.index].uv
        assert n.length>.98,(geo.name,co,n,loop.index)
        key=struct.pack("<6h2H",*(round(p*20000) for p in (co.x,co.z,co.y)),*(round(p*32767) for p in (n.x,n.z,n.y)),*(round(a*65535) for a in tc))
        if key not in used:
            used[key]=len(packed);packed.append(key)
        ii.append(used[key])
    tris=[]
    for t in me.loop_triangles:
        if t.area<1e-10:continue
        a,b,c=[ii[k]for k in t.loops]
        tris+= [a,c,b]
    assert len(packed)<65536
    print('MESH',geo.name,len(packed),'verts',len(tris)//3,'triangles')
    return struct.pack('<II',len(packed),len(tris))+b''.join(packed)+struct.pack('<%dH'%len(tris),*tris)
with open('OwlHydra.pending','wb') as f:
    f.write(b'OM10')
    for image in ["OwlM261","OwlM261_material"]:
        png=(out/(image+".png")).read_bytes();f.write(struct.pack('<I',len(png)));f.write(png)
    for x,z in points:f.write(struct.pack('<fff',x,z,.84075))
    for ob in bodies+tips+[body]+vanes:f.write(export(ob))
os.replace('OwlHydra.pending','OwlHydra.bytes')



# Illuminated turntable using exactly the mesh, maps and LOD data from the game.
scene.render.engine='CYCLES'
scene.cycles.samples=14
scene.cycles.use_denoising=True
scene.world=bpy.data.worlds.new("Overcast")
scene.world.use_nodes=True
wnd=scene.world.node_tree;wnd.nodes["Background"].inputs[0].default_value=(.38,.46,.55,1)
wnd.nodes["Background"].inputs[1].default_value=.65
lp=wnd.nodes.new('ShaderNodeLightPath');cam=wnd.nodes.new('ShaderNodeBackground')
cam.inputs[0].default_value=(.049,.066,.083,1)
mixer=wnd.nodes.new('ShaderNodeMixShader'); link(lp.outputs['Is Camera Ray'],mixer.inputs[0])
link(wnd.nodes["Background"].outputs[0],mixer.inputs[1]);link(cam.outputs[0],mixer.inputs[2]);link(mixer.outputs[0],wnd.nodes["World Output"].inputs[0])
scene.view_settings.view_transform='AgX'
scene.view_settings.look='AgX - Medium High Contrast'
def look(ob,co,target=(0,0,0)):
    ob.location=co;ob.rotation_euler=(V(target)-V(co)).to_track_quat('-Z','Y').to_euler()
def light(pos,width,power,color):
    d=bpy.data.lights.new('Softbox','AREA');d.color=color;d.energy=power;d.shape='DISK';d.size=width
    ob=bpy.data.objects.new(d.name,d);sel.objects.link(ob);look(ob,pos)
light((1.2,1.5,2.4),2.7,150,(1,.925,.84))
light((-1.25,-.2,1.64),1.8,177,(.77,.87,1))
light((.3,-1.8,-1.6),2.1,39,(.87,.83,.78))
light((1.4,3,-.3),2.1,60,(1,1,.99))
camera=bpy.data.cameras.new('Inspection')
ob=bpy.data.objects.new('Inspection',camera);sel.objects.link(ob);scene.camera=ob
camera.clip_start=.003
scene.render.image_settings.file_format='PNG';scene.render.resolution_percentage=100
def show(group,on):
    group.hide_render=group.hide_viewport=not on
lod.hide_render=lod.hide_viewport=True
shot.hide_render=shot.hide_viewport=True
for o in vanes[:-1]:o.hide_render=o.hide_viewport=True
show(wings,False)
def frame(name,eye,aim,lens,w,h):
    look(ob,eye,aim);camera.lens=lens
    scene.render.resolution_x=w;scene.render.resolution_y=h
    scene.render.filepath=str(out/(name+'.png'))
    if name=='Model':
        bpy.context.preferences.filepaths.save_version=0
        bpy.context.preferences.filepaths.file_preview_type='NONE'
        bpy.ops.wm.save_as_mainfile(filepath=str(out/'M261.blend'),compress=True)
    if '--draft' not in sys.argv:
        bpy.ops.render.render(write_still=True)
frame('Model',(2.6,2.95,.88),(0,.21,0),74,1480,780)
frame('Loaded',(.68,2.17,-.21),(0,.745,0),79,960,768)
for i,part in enumerate(ammo.objects):part.hide_render=i<5
frame('Partial',(1.1,1.79,-.2),(0,.824,0),76,960,720)
for part in ammo.objects:part.hide_render=False
frame('Aft',(.22,-2.14,.07),(0,-.793,0),76,960,760)
show(ammo,False)
frame('Unloaded',(.012,2.4,-.024),(0,.828,0),102,900,800)
show(pod,False);show(shot,True);show(wings,True)
if '--pod' in sys.argv:sys.exit(0)
frame('Rocket',(2.45,-1.65,.35),(0,-.14,0),61,1500,480)
frame('RocketTail',(.46,-1.45,.14),(0,-.79,0),82,768,560)
vanes[-1].hide_render=True;vanes[0].hide_render=False
frame('Wrapped',(.46,-1.45,.14),(0,-.79,0),82,768,560)
