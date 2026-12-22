"""Optional inspection renders using the original airframe in Baked/Aircraft.bin."""
import math,sys,json
def surface_view():
    # The packed atlas matches the in-game material, including non-colour
    # data for the red metallic, green occlusion and alpha smoothness masks.
    m=bpy.data.materials.new('Oxide, canvas and marine tape')
    m.use_nodes=True
    nodes=m.node_tree.nodes;link=m.node_tree.links.new
    shader=nodes['Principled BSDF']
    maps=[]
    for i,(title,blob) in enumerate(zip(('Deck paint','Finish and occlusion','Surface normals'),textures)):
        path=output/(title+'.png')
        path.write_bytes(blob)
        t=nodes.new('ShaderNodeTexImage')
        t.image=bpy.data.images.load(str(path))
        if i:t.image.colorspace_settings.name='Non-Color'
        if i==1:t.image.alpha_mode='CHANNEL_PACKED'
        t.image.pack()
        t.location=(-840,240-280*i)
        maps.append(t)
    link(maps[0].outputs[0],shader.inputs['Base Color'])
    channels=nodes.new('ShaderNodeSeparateColor')
    channels.location=(-480,-90)
    link(maps[1].outputs[0],channels.inputs[0])
    link(channels.outputs[0],shader.inputs['Metallic'])
    invert=nodes.new('ShaderNodeMath');invert.operation='SUBTRACT'
    invert.location=(-480,-280)
    invert.inputs[0].default_value=1
    link(maps[1].outputs[1],invert.inputs[1]);link(invert.outputs[0],shader.inputs['Roughness'])
    n=nodes.new('ShaderNodeNormalMap');n.inputs['Strength'].default_value=.78
    n.location=(-390,-510)
    link(maps[2].outputs[0],n.inputs['Color'])
    link(n.outputs['Normal'],shader.inputs['Normal'])
    for group in parts:
        for ob,material,_ in group:
            me=ob.data
            xy=projector(ob.name.split('.')[0],material,[v.co for v in me.vertices])
            uv=me.uv_layers.new(name='Paint')
            for poly in me.polygons:
                for j in poly.loop_indices:
                    uv.data[j].uv=xy(me.vertices[me.loops[j].vertex_index].co,poly.normal)
            me.materials[0]=m
surface_view()

def colour(name,rgba,metal=0.0,rough=.6):
    m=bpy.data.materials.new(name);m.use_nodes=True
    shader=m.node_tree.nodes.get('Principled BSDF')
    shader.inputs['Base Color'].default_value=(*rgba[:3],1)
    shader.inputs['Roughness'].default_value=rough
    shader.inputs['Metallic'].default_value=metal
    return m
scene.render.engine='CYCLES'
scene.cycles.samples=15
scene.cycles.use_denoising=True
scene.cycles.max_bounces=4
scene.render.resolution_x=1240;scene.render.resolution_y=1010
scene.render.resolution_percentage=100
scene.view_settings.view_transform='AgX'
scene.view_settings.look='AgX - Medium High Contrast'
scene.world=bpy.data.worlds.new('Hangar bounce')
scene.world.use_nodes=True
bg=scene.world.node_tree.nodes['Background']
bg.inputs['Color'].default_value=(.49,.62,.84,1)
bg.inputs['Strength'].default_value=.52
def point(ob,o,goal):
    ob.location=o
    ob.rotation_euler=(V(goal)-V(o)).to_track_quat('-Z','Y').to_euler()
for n,loc,energy,size,tint in [('Fill',(2,1,4),185,2.25,(1.,.85,.74)),('Key',(-3,-2,4),400,2.2,(.86,.92,1)),('Kicker',(2,3.5,2),150,1.3,(1.,1.,1.))]:
    l=bpy.data.lights.new(n,'AREA')
    l.energy=energy;l.shape='DISK';l.size=size;l.color=tint
    ob=bpy.data.objects.new(n,l);scene.collection.objects.link(ob)
    point(ob,loc,(0,0,.37))
bpy.ops.mesh.primitive_plane_add(size=100,location=(0,0,-.0002))
floor=bpy.context.object;floor.name='Deck';floor.data.materials.append(colour('Slate',(.109,.146,.176)))
cam=bpy.data.cameras.new('Inspection');camera=bpy.data.objects.new(cam.name,cam);scene.collection.objects.link(camera)
scene.camera=camera;cam.lens=62
def shoot(name,o,target,lens=62):
    print('View',name,flush=True)
    cam.lens=lens
    point(camera,o,target)
    scene.render.filepath=str(output/(name+'.png'))
    bpy.ops.render.render(write_still=True)
collections[1].hide_render=True
collections[1].hide_viewport=True
point(camera,(2.66,1.65,1.67),(0,0,.56))
bpy.ops.wm.save_as_mainfile(filepath=str(output/'Davit-and-basket.blend'))
shoot('basket',(2.8,1.73,1.71),(0,0,.62))
shoot('Hinge',(.9,-1.315,.66),(.209,-.527,.352),66)
shoot('detail',(1.42,-1.68,1.32),(0,-.12,.37),56)
collections[0].hide_render=True
collections[1].hide_render=False
collections[1].hide_viewport=False
floor.location.z=-1.34
shoot('davit',(.99,3.42,1.48),(-.55,.0,-.47),65)
collections[0].hide_render=False
floor.location.z=-1.23
for i,pos in enumerate(((1.79,.015,-.593),(1.79,.015,.765))):
    for ob,_,_ in parts[i]:
        ob.location=pos
import numpy as np,struct
from pathlib import Path
def readfile():
    with (ROOT/'Baked'/'Aircraft.bin').open('rb') as f:
        i=lambda:struct.unpack('<i',f.read(4))[0]
        s=lambda:f.read(i()).decode()
        assert i()==6031
        palette={};coatings={}
        for j in range(i()):
            key=s()
            palette[key]=np.frombuffer(f.read(28),'<f4').copy()
            coatings[key]=i()
        meshes={}
        for j in range(i()):
            key=s()
            p=np.frombuffer(f.read(12),'<f4')
            data=np.frombuffer(f.read(i()*32),'<f4').copy().reshape(-1,8)
            data[:,:3]+=p
            mats={}
            for j in range(2):
                for k in range(i()):
                    m=s();tris=np.frombuffer(f.read(i()*4),'<i4').reshape(-1,3)
                    if j==0:mats[m]=tris
            meshes[key]=(data,mats)
    return palette,meshes,coatings

palette,surfs,coatings=readfile()
for k,t in palette.items():
    mats[k]=colour(k,tuple(linear(float(u)) for u in t[:3]),float(t[3]),float(t[4]))
    if coatings.get(k):
        m=mats[k];graph=m.node_tree
        p=graph.nodes['Principled BSDF']
        im=graph.nodes.new('ShaderNodeTexImage')
        im.image=bpy.data.images.load(str(ROOT/'Model'/'Maps'/({3:'Skin',2:'Webbing',1:'Coating'}[coatings[k]]+'.png')),check_existing=True)
        if coatings[k]==3:graph.links.new(im.outputs[0],p.inputs['Base Color'])
        else:
            n=graph.nodes.new('ShaderNodeMixRGB');n.blend_type='MULTIPLY'
            n.inputs[0].default_value=1;n.inputs[1].default_value=tuple(p.inputs['Base Color'].default_value)
            graph.links.new(im.outputs[0],n.inputs[2]);graph.links.new(n.outputs[0],p.inputs['Base Color'])
    if k in ('Acrylic','Dusk'):
        m=mats[k];g=m.node_tree
        n=g.nodes.new('ShaderNodeBsdfTransparent')
        n.inputs[0].default_value=(.79,.868,.88,1)
        fresnel=g.nodes.new('ShaderNodeFresnel');fresnel.inputs[0].default_value=1.365
        p=g.nodes['Principled BSDF']
        p.inputs['Base Color'].default_value=(.33,.465,.49,1)
        p.inputs['Roughness'].default_value=.072;p.inputs['Metallic'].default_value=.92
        mix=g.nodes.new('ShaderNodeMixShader')
        g.links.new(fresnel.outputs[0],mix.inputs[0]);g.links.new(n.outputs[0],mix.inputs[1]);g.links.new(p.outputs[0],mix.inputs[2])
        g.links.new(mix.outputs[0],g.nodes['Material Output'].inputs['Surface'])
    if k in ('Ink','DeckInk','DialPrint','DialHand'):
        m=mats[k];g=m.node_tree
        im=g.nodes.new('ShaderNodeTexImage')
        img='Legend.png' if k.endswith('Ink') else 'Dials.png'
        im.image=bpy.data.images.load(str(ROOT/'Model'/'Maps'/img),check_existing=True)
        p=g.nodes['Principled BSDF']
        g.links.new(im.outputs['Color'],p.inputs['Base Color'])
        g.links.new(im.outputs['Alpha'],p.inputs['Alpha'])
pivots=json.loads((ROOT/'Baked'/'pivots.json').read_text())
for key,(data,sets) in surfs.items():
    if key.startswith(('Hull','Man','Annunciator','Tube','Neck','Jump','Shoe','Anchor','Scout','Cluster','Gau','Cargo','Supply','Tip','Hanger','Bench','Sweep','TailSweep','Pylon','MissionRack')):continue
    v=data[:,[0,2,1]].copy()
    normals=data[:,[3,5,4]].copy()
    if key.startswith('Segment') or key=='TailRotor':
        pitch=pi/2+(11*pi/180 if key.startswith('Segment') else 0)
        R=np.array(((cos(pitch),-sin(pitch),0),(sin(pitch),cos(pitch),0),(0,0,1)))
        o=np.array(pivots[key])[[0,2,1]]
        v=(v-o)@R.T+o
        normals=normals@R.T
    faces=[];mat=[]
    for i,(m,tris) in enumerate(sets.items()):
        faces.extend(tris[:,[0,2,1]].tolist())
        mat+=[i]*len(tris)
    if not faces:continue
    me=bpy.data.meshes.new(key)
    me.from_pydata(v.tolist(),[],faces);me.update()
    ob=bpy.data.objects.new(key,me);scene.collection.objects.link(ob)
    for m in sets:me.materials.append(mats[m])
    me.polygons.foreach_set("material_index",mat)
    uv=me.uv_layers.new(name='Surface')
    coords=data[np.array(faces).reshape(-1),6:8].copy(order='C')
    uv.data.foreach_set("uv",coords.reshape(-1))
    me.polygons.foreach_set("use_smooth",[True]*len(mat))
    me.normals_split_custom_set_from_vertices(normals.tolist())
    if key.startswith('Segment'):
        for j in range(1,6):
            replica=ob.copy();replica.rotation_euler.z=j*pi/3;scene.collection.objects.link(replica)
def softbox(name,loc,size,power,colour,goal=(.75,0,.1)):
    l=bpy.data.lights.new(name,'AREA')
    l.energy=power;l.shape='RECTANGLE';l.size=size[0];l.size_y=size[1];l.color=colour
    lamp=bpy.data.objects.new(name,l);scene.collection.objects.link(lamp)
    point(lamp,loc,goal)
softbox('Overhead',(1.7,-3.3,4.8),(4.6,.69),350,(.69,.8,1.))
softbox('Canopy whites',(1.4,4.5,3.4),(2.7,1.38),315,(1.,.9,.83))
softbox('Rim',(-1.45,-2.52,1.8),(2,.63),120,(.66,.77,1.))
softbox('Doorway',(4.2,-1.87,.48),(1.7,1.9),110,(1.,.88,.75))
scene.render.resolution_x=1824;scene.render.resolution_y=1232
scene.cycles.samples=20
floor.data.materials[0].node_tree.nodes.get("Principled BSDF").inputs['Base Color'].default_value=(.051,.073,.087,1)
collections[0].hide_render=True
shoot('Transfer',(2.51,1.21,.677),(.930,-.071,-.137),50)
collections[0].hide_render=False
shoot('Saddle',(2.15,-1.42,1.29),(.83,-.062,.839),73)
shoot('Front',(2.759,-.585,1.08),(1.62,0,.856),65)
shoot('Rescue-starboard',(5.93,-3.03,1.28),(.98,.135,.068),62)
shoot('Rescue-launch',(5.16,3.23,1.228),(1.123,.257,.092),58)
scene.render.resolution_x=1240;scene.render.resolution_y=1010
scene.cycles.samples=10
shoot('Step-clearance',(3.068,2.721,.798),(1.11,.074,-.05),61)
shoot('fit',(5.19,5.38,2.4),(.64,.15,.07),64)
shoot('endfit',(1.14,6.25,.6),(.94,.1,.03),72)
shoot('mount',(2.22,1.66,1.60),(.828,.025,.824),75)
