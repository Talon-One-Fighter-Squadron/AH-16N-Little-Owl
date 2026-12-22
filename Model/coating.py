# Surface texture projection stays fixed to parts after detachment.
coated={'Moss','Lichen','Bumper','Carbon','Panel','Gunmetal','Rubber','Dark','Steel','Titanium','Parker','Burnt','Nylon','Duck','Yellow','Stencil','Red'}
for key in coated:
    a=MA[key];p=a.node_tree.nodes.get('Principled BSDF')
    link=a.node_tree.links.new
    name='Webbing' if key in ('Nylon','Duck') else 'Coating'
    f=tex(a,name);r=tex(a,'Microfinish',False)
    k=a.node_tree.nodes.new('ShaderNodeMixRGB');k.blend_type='MULTIPLY';k.inputs[0].default_value=1.
    k.inputs[1].default_value=tuple(min((x/255)**2.2*1.52,1) for x in a['base'])+(1.,)
    link(f.outputs[0],k.inputs[2]);link(k.outputs[0],p.inputs['Base Color'])
    mul=a.node_tree.nodes.new('ShaderNodeMath');mul.operation='MULTIPLY_ADD'
    mul.inputs[1].default_value=-.87;mul.inputs[2].default_value=a['rough']+.741
    link(r.outputs[1],mul.inputs[0]);link(mul.outputs[0],p.inputs['Roughness'])
    bump=a.node_tree.nodes.new('ShaderNodeBump');bump.inputs['Strength'].default_value=.22 if name=='Webbing' else .14
    bump.inputs['Distance'].default_value=.0014
    link(f.outputs[0],bump.inputs['Height']);link(bump.outputs[0],p.inputs['Normal'])
# One shared exterior atlas. Face-aligned islands on the nose fairing and
# upper surfaces of the plank avoid stretching at grazing angles.
painted=('Aft fuselage','Longeron','Front roof','Upper sill','B post','Cabin crown','Aft sill',
    'Belly fairing','Windshield flange','Windshield return','Nose avionics cover','Lower bow',
    'Dorsal saddle','Rear gusset','Saddle flange','Upper fin','Ventral fin','Tailcone','Gearbox cheek',
    'Aft drive cowl','Flow guide','Outer plank','Inspection door','Service door','Tail sight','Drive sight housing',
    'Service port','Rotor drive hatch','Detail panel','Circular panel','Drive fastener','Inspection latch')
a=material('AircraftSkin',(49,49,48),.2,.51)
nodes=a.node_tree.nodes
link=a.node_tree.links.new;p=nodes.get('Principled BSDF')
f=tex(a,'Skin');r=tex(a,'Wear',False);r.image.alpha_mode='CHANNEL_PACKED';b=tex(a,'Etch',False)
for t in (f,r,b):t.extension='EXTEND'
link(f.outputs[0],p.inputs['Base Color'])
channel=nodes.new('ShaderNodeSeparateColor');link(r.outputs[0],channel.inputs[0]);link(channel.outputs[0],p.inputs['Metallic'])
inv=nodes.new('ShaderNodeMath');inv.operation='SUBTRACT';inv.inputs[0].default_value=1
link(r.outputs[1],inv.inputs[1]);link(inv.outputs[0],p.inputs['Roughness'])
bump=nodes.new('ShaderNodeNormalMap');bump.inputs[0].default_value=.84
link(b.outputs[0],bump.inputs[1]);link(bump.outputs[0],p.inputs['Normal'])
for o in ITEMS:
    me=o.data
    name=o.name.split('.')[0]
    if name in painted and not me.uv_layers:
        me.materials[0]=a;L=me.uv_layers.new(name='UVMap')
        for face in me.polygons:
            for j in face.loop_indices:
                x,y,z=me.vertices[me.loops[j].vertex_index].co
                if o.parent.name=='Cowl':
                    # Unmarked lacquer above the original hatch layout. The
                    # raked end, roof and sides each need two independent axes.
                    nrm=face.normal
                    if abs(nrm.y)>max(abs(nrm.x),abs(nrm.z)):u=-1.16+x;v=z+.742
                    elif abs(nrm.z)>abs(nrm.x):u=y-.325;v=3.106+x
                    else:u=y-.325;v=z+.698
                elif name=='Dorsal saddle' and abs(face.normal.z)>.84:
                    # Unroll the nearly horizontal crown and underside.
                    # Side projection at the keel otherwise collapses to a line.
                    u=y-.53;v=3.104+x
                elif name=='Nose avionics cover':u=3.36+1.64*x;v=1.012+1.625*z
                elif name=='Outer plank':u=2.65+1.52*(abs(x)-.45);v=.414+1.52*(y+.062)+.41*(z-.879)
                elif name in ('Front roof','Upper sill','Cabin crown','Belly fairing'):
                    u=y;v=z+.104*(.6-abs(x))*(1 if z>1 else -1)
                else:u=y;v=z
                L.data[j].uv=((u+2.25)/8.,(v+.25)/4.)
        continue
    if me.uv_layers or me.materials[0].name not in coated:continue
    L=me.uv_layers.new(name='UVMap')
    scale=5.6 if me.materials[0].name in ('Nylon','Duck') else .81
    for f in me.polygons:
        n=f.normal;ax=max(range(3),key=lambda j:abs(n[j]))
        i=(ax+1)%3;j=(ax+2)%3
        for l in f.loop_indices:
            co=me.vertices[me.loops[l].vertex_index].co
            L.data[l].uv=(co[i]*scale+.037,co[j]*scale+.211)
