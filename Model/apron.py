# Airfield inspection rig, excluded from all simulator exports.
for ob in list(COL['Photostage'].objects):
    ob.hide_render=True
    ob.hide_viewport=True
sky=S.world.node_tree.nodes.new('ShaderNodeTexSky')
for k in ('MULTIPLE_SCATTERING','NISHITA','HOSEK_WILKIE'):
    try:sky.sky_type=k;break
    except: pass
for attr,v in [('sun_elevation',rad(33)),('sun_rotation',rad(118)),('sun_intensity',.9),('sun_size',rad(2.2)),('air_density',1.19),('dust_density',2.2),('altitude',68.)]:
    if hasattr(sky,attr):setattr(sky,attr,v)
S.world.node_tree.links.new(sky.outputs[0],bg.inputs[0])
bg.inputs[1].default_value=.205
S.view_settings.exposure=-.6
def slab(name,baseA,baseB,speed=.9):
    mat=material(name,baseA,.04,.81)
    nodes=mat.node_tree.nodes;link=mat.node_tree.links.new
    p=nodes.get('Principled BSDF')
    src=nodes.new('ShaderNodeTexCoord')
    noise=nodes.new('ShaderNodeTexNoise')
    noise.inputs['Scale'].default_value=1.2*speed;noise.inputs['Detail'].default_value=9.5;noise.inputs['Roughness'].default_value=.715
    link(src.outputs['Object'],noise.inputs['Vector'])
    vary=nodes.new('ShaderNodeValToRGB')
    for el,pos,rgb in zip(vary.color_ramp.elements,[.254,.722],[baseA,baseB]):
        el.position=pos;el.color=tuple((a/255)**2.2 for a in rgb)+(1.,)
    link(noise.outputs['Fac'],vary.inputs['Fac']);link(vary.outputs[0],p.inputs['Base Color'])
    grain=nodes.new('ShaderNodeTexNoise');grain.inputs['Scale'].default_value=188.
    link(src.outputs['Object'],grain.inputs['Vector']);b=nodes.new('ShaderNodeBump')
    b.inputs['Distance'].default_value=.0017;b.inputs['Strength'].default_value=.46
    link(grain.outputs['Fac'],b.inputs['Height']);link(b.outputs[0],p.inputs['Normal'])
slab('Concrete',(71,66,59),(159,152,139))
slab('Cold tar',(21,21,21),(51,50,45))
slab('Pavement paint',(106,82,33),(221,181,96),11)
slab('Meadow',(41,46,27),(84,91,51),.37)
box('Ground',(0,0,-.16),(1500,1500,.26),'Meadow',0)
box('Base course',(0,0,-.035),(79.8,65.4,.032),'Cold tar',0)
for col in range(-7,8):
    for row in range(-6,7):
        dz=RNG.uniform(-.002,.0001)
        box('Apron panel',(col*5.28+.86,row*4.98+1.7,-.082+dz),(5.268,4.967,.171),'Concrete',.003)
for x in (-4.735,4.735):
    box('Hover lane',(x,0,.005),(.135,62,.001),'Pavement paint',0)
for y in (-7.8,7.8):box('Hover stop',(0,y,.005),(9.41,.147,.001),'Pavement paint',0)
# Distant topography, no photo backplate.
for i in range(3):
    ma='Ridge %d'%i;material(ma,(61+24*i,73+23*i,63+29*i),0,1)
    rr=180+122*i
    def ridge(u,v):
        q=2*pi*u
        z=rr*(.03+.031*i+.025*sin(q*7.1+i)+.015*cos(q*14-i*6)+.003*sin(q*29)+.006*sin(q*41))*(1-v)-1
        return ((rr-58*v)*sin(q),(rr-58*v)*cos(q),z)
    patch('Hills',ridge,span(0,1,278),[0,1],ma)
