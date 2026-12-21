# Neutral three-point look development. Render production meshes.
part('Photostage')
st=[(.001,-.012),(3.,-.012),(15.2,-.012)]+[(15.2+6*sin(t),5.988-6*cos(t)) for t in span(.003,pi/2,36)]+[(21.2,15),(21.2,45)]
rings('Cyclorama',[[(r*sin(a),r*cos(a),z) for a in span(0,2*pi,149)[:-1]] for r,z in st],'Studio',False)
S.world=bpy.data.worlds.new('Sky');S.world.use_nodes=True
bg=S.world.node_tree.nodes['Background'];bg.inputs[0].default_value=(.65,.76,.91,1);bg.inputs[1].default_value=.89
def aim(o,target):o.rotation_euler=(V(target)-o.location).to_track_quat('-Z','Y').to_euler()
def light(n,p,sz,power,tint):
    data=bpy.data.lights.new(n,'AREA');data.shape='DISK';data.size=sz;data.energy=power;data.color=tint
    o=bpy.data.objects.new(n,data);COL['Photostage'].objects.link(o);o.location=p;aim(o,(0,0,1.24))
light('Main',(-4,-4,7),4.6,1270,(1,.924,.828))
light('Edge',(1,4,6),3.7,1310,(.78,.88,1.0))
light('Fill',(5,-4,4.4),3.5,886,(.88,.94,1.0))
light('Roof',(0,0,8),7.5,930,(.89,.98,1.0))
light('Kicker',(-5,3,3),2.6,624,(.76,.87,1.0))
light('Silk',(2.6,-2.8,2.48),1.35,185,(1.0,.835,.683))
if '--inspection-lights' in args:
    light('Underside bounce',(-.77,.5,-.29),1.16,72,(.83,.92,1))
    light('Rim bounce',(1.27,2.683,.69),1.713,102,(1,.895,.771))
if '--day' in args:load('apron')
data=bpy.data.cameras.new('Inspection');cam=bpy.data.objects.new('Inspection',data);COL['Photostage'].objects.link(cam);S.camera=cam
cam.data.clip_start=.014
S.render.engine='CYCLES'
try:
    pref=C.preferences.addons['cycles'].preferences
    pref.compute_device_type='OPTIX'
    pref.get_devices()
    for d in pref.devices:d.use=d.type=='OPTIX'
    if any(d.use for d in pref.devices):S.cycles.device='GPU'
except Exception as e:print(e)
S.cycles.samples=int(arg('--samples',12));S.cycles.use_denoising=True
S.cycles.max_bounces=8;S.cycles.transmission_bounces=6;S.cycles.transparent_max_bounces=8
S.render.resolution_percentage=100;S.render.resolution_x=int(arg('--size',1280));S.render.resolution_y=round(S.render.resolution_x*.592)
S.render.image_settings.file_format='PNG'
S.view_settings.view_transform='AgX'
try:S.view_settings.look='AgX - Medium High Contrast'
except:pass
S.render.use_persistent_data=True
S.render.film_transparent=False
views={'hero':((7.56,-8.15,2.34),(.02,.924,1.51),47),'port':((-14,1.74,1.62),(0,1.74,1.495),54),'front':((.03,-10,2.21),(0,.04,1.44),55),'back':((6.5,8.59,3.45),(0,1.55,1.42),40),'close':((-4.5,-3.612,2.147),(0,-.251,1.354),49),'top':((0,1.8,13),(0,.608,1.391),42),'eye':((.314,-.560,1.838),(.314,-2,1.838),18),'look':((.314,-.560,1.838),(.144,-1.75,1.539),19),'instruments':((.125,-.647,1.608),(.055,-1.25,1.393),28),'deck':((.314,-.560,1.838),(.011,-1.535,1.377),18),'entry':((1.647,.016,1.768),(.043,-.641,1.32),27)}
def view(n):
    pos,goal,lens=views[n];cam.location=pos;aim(cam,goal);data.lens=lens
views.update({'field':((-7.184,-9.781,2.045),(.03,.813,1.38),51),'low':((8.55,-6.281,1.44),(0,1.167,1.427),43),'over':((-5.712,-4.535,3.507),(0,.085,1.436),51),'skin':((3.147,2.713,2.376),(.193,.869,1.613),45),'cabin':((1.731,-1.238,1.648),(.162,-.264,1.443),28),'line':((-8.71,-13.2,4.102),(0,.276,1.49),34)})
views.update({'match':((7.43,-8.488,2.182),(.018,1.091,1.431),50),'nose':((1.611,-3.904,1.048),(0,-1.461,1.211),36),'door':((3.127,-.335,1.62),(.349,-.413,1.439),30),'foot':((.314,-.560,1.838),(.792,-1.271,.688),16),'rim':((-.941,-2.852,2.695),(-.091,-.329,2.031),46),'stern':((1.771,3.738,2.612),(.204,1.227,1.665),36)})
# Measured viewing angle for the bubble and cabin inspection plates.
views['arch']=((3.262,-5.022,3.32),(0,-.97,1.493),74)
views['interior']=((1.322,-.021,1.311),(.053,-1.191,1.273),44)
views['detail']=((.931,-.481,1.436),(.095,-1.263,1.285),31)
views['jamb']=((1.238,-1.988,2.576),(0,-.627,2.043),45)
views.update({'heading':((-.671,-4.493,4.091),(0,-1.066,1.617),52),'quarter':((-5.899,-10.312,2.211),(0,.06,1.661),43),'left':((13.81,1.585,1.831),(0,1.585,1.47),53),'tailcase':((-5.62,2.782,1.692),(0,.904,1.326),47),'onaxis':((.0,-5.812,2.639),(0,-.924,1.562),69)})
views.update({'keel':((6.09,1.414,1.622),(0,1.414,1.547),68),'keelA':((-4.31,3.157,2.612),(0,1.421,1.632),54),'strap':((2.65,3.44,1.149),(0,1.676,1.401),54),'portal':((5.72,-.324,1.458),(0,-.379,1.405),58),'frontcut':((0,-6.124,1.364),(0,-1.278,1.36),45),'throat':((.041,4.945,1.636),(0,1.43,1.349),62)})
views['turbine']=((3.025,1.969,1.71),(.02,1.09,1.44),52)
views['carry']=((3.279,2.93,2.84),(.015,1.107,1.619),49)
views['tailbreak']=((1.48,1.58,2.19),(.03,2.721,1.789),65)
views['strut']=((2.51,-2.18,.064),(0,-.418,.767),42)
views['elevation']=((3.7,-.352,.658),(.932,-.352,.658),82)
views['rotary']=((1.811,-1.546,.741),(.934,-.325,.676),58)
views['gau19']=((1.791,-2.489,.871),(.787,-.554,.63),58)
views['gau19side']=((3.79,-.51,.609),(.785,-.506,.646),68)
views['gau19nose']=((1.102,-2.075,.664),(.784,-1.082,.626),93)
views['gau19fit']=((3.16,-4.82,1.61),(0,-.362,1.102),54)
views['gau19drive']=((1.786,-.622,.525),(.785,-.157,.633),57)
views['bellyEye']=((.058,-.143,-.24),(0,-.155,.477),59)
views['cassette']=((1.385,1.901,-.023),(.479,1.223,.775),77)
views['podBay']=((2.77,3.166,-.03),(.351,1.241,.963),62)
views['belowAft']=((-.144,3.438,-1.128),(0,1.034,.872),45)
views['underChin']=((.40,-3.254,.35),(0,-1.951,.84),63)
views['foreEye']=((.221,-2.804,.594),(0,-2.004,.768),58)
views['radome']=((.974,-1.368,3.232),(0,0,2.928),52)
views['sixpack']=((.015,15.49,.081),(0,-.015,1.14),124)
views['team']=((4.891,-3.644,2.038),(.635,-.126,1.189),47)
views['perch']=((-3.551,-.429,1.513),(-1.015,-.191,1.296),29)
views['mastFront']=((0,-1.714,2.895),(0,0,2.849),51)
views['frontPair']=((1.166,-1.807,.438),(.589,-1.209,.859),55)
views['backPair']=((.961,2.104,.85),(.378,1.551,.986),54)
views['bottom']=((.065,-.236,-6.228),(0,-.192,.759),45)
views['bracket']=((1.089,-1.961,.532),(.93,-.121,.693),65)
views['extended']=((2.784,-2.66,2.18),(.23,-.033,.839),37)
views['endcap']=((2.854,-1.338,1.695),(1.332,-.052,.88),67)
views['planks']=((.007,-8.403,1.707),(0,.249,1.254),54)
views['carrier']=((2.417,-1.683,.408),(1.368,-.058,.539),71)
views['twin']=((.01,-5.935,.751),(0,.118,1.094),55)
if '--slate' in args:
    # A dim grey stage, to separate the dark cabin trim and the outer bow.
    COL['Photostage'].objects.get('Cyclorama').hide_render=True
    bg.inputs[0].default_value=(.038,.038,.036,1)
    lightpath=S.world.node_tree.nodes.new('ShaderNodeLightPath')
    mm=S.world.node_tree.nodes.new('ShaderNodeMixRGB');mm.inputs[1].default_value=(.079,.081,.085,1);mm.inputs[2].default_value=(.013,.017,.022,1)
    S.world.node_tree.links.new(lightpath.outputs['Is Camera Ray'],mm.inputs[0])
    S.world.node_tree.links.new(mm.outputs[0],bg.inputs[0])
    bg.inputs[1].default_value=2.65
    for ob in COL['Photostage'].objects:
        if ob.type=='LIGHT':
            ob.data.energy*=.48 if ob.name in ('Fill','Roof','Kicker') else .205
            if ob.name=='Silk':ob.hide_render=True
            ob.data.size*=1.57
            if ob.name in ('Kicker','Roof','Edge','Main','Fill'):ob.visible_glossy=False
    S.view_settings.exposure=.41
    light('Daylight',(2.6,-6,3.97),.56,1143,(1.,.941,.89))
auditViews={}
views.update({'copilot':((-.314,-.560,1.838),(-.095,-1.562,1.516),18),'pilot':((.314,-.560,1.838),(.095,-1.562,1.516),18),'full':((8.52,-10.038,3.68),(.01,.401,1.385),50),'aftFull':((-9.1,10.76,4.389),(0,.343,1.46),48)})
views['kit']=((2.71,-1.072,3.13),(0,0,2.397),69)
views['kitFace']=((1.61,-1.736,2.86),(.02,-.221,2.419),103)
views['kitSide']=((3.46,.334,2.889),(0,0,2.389),89)
view('full')
if '--spin' in args:
    S.render.use_motion_blur=True;S.render.motion_blur_shutter=.695
if '--save' in args:
    # Save an uncluttered first view with small controls still available in the outliner.
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type=='VIEW_3D':
                space=area.spaces.active;space.overlay.show_overlays=False
                space.region_3d.view_distance=9.12;space.region_3d.view_location=(0,.624,1.513)
                space.region_3d.view_rotation=(V((0,.624,1.513))-V((7.76,-9.714,3.49))).to_track_quat('-Z','Y')
                space.region_3d.view_perspective='PERSP'
                space.shading.color_type='MATERIAL';space.shading.show_cavity=True;space.shading.cavity_type='BOTH'
                space.clip_start=.015
S.render.filepath='//LittleOwl.png'
C.preferences.filepaths.save_version=0
if '--save' in args:bpy.ops.wm.save_as_mainfile(filepath=str(WR/'LittleOwl.blend'),compress=True)
for n in arg('--views','hero').split(','):
    hidden={'turbine':('CoverL',),'carry':('Cowl','CoverL','Saddle','Boom','Fin','TailDrive','TailRotor','Tailplane1','Tailplane-1','Heel'),'tailbreak':('Saddle','Cowl','CoverL'),'strut':('Keel','BowL','PostL','ScoutL','ClusterL','PylonL','SkidL')}.get(n,())
    for k in ('Keel','BowL','PostL','ScoutL','ClusterL','PylonL','SkidL','Cowl','CoverL','Saddle','Boom','Fin','TailDrive','TailRotor','Tailplane1','Tailplane-1','Heel'):
        COL[k].hide_render=k in hidden or (k in ('ScoutL','ClusterL') and ('--clean' in args or '--gau19' in args))
    if '--squad' in args:
        for k in ('ScoutL','ClusterL','PylonL'):COL[k].hide_render=True
    if n=='none':break
    if n.startswith('kit'):
        for k,v in COL.items():v.hide_render=k not in ('TubeKit','Photostage')
    view(n)
    data.clip_start=.755 if n=='throat' else .014
    data.shift_x=data.shift_y=0
    S.render.resolution_y=round(S.render.resolution_x*.592)
    if n=='heading':S.render.resolution_y=round(S.render.resolution_x*1.24)
    if n in ('arch','detail','interior'):
        h,p,scale,ox,oy,roll,d=(.665,.341,169,235,152,.112,.085)
        if n=='arch':
            origin=V((0,-1.04,1.465))
            cam.location=origin+V((sin(h)*cos(p),-cos(h)*cos(p),sin(p)))/d
            cam.rotation_euler=((origin-cam.location).to_track_quat('-Z','Y')@Quaternion((0,0,1),roll)).to_euler()
            data.lens=36*scale/d/462;data.shift_x=(231-ox)/462;data.shift_y=(oy-164.5)/462
            S.render.resolution_y=round(S.render.resolution_x*329/462)
        else:S.render.resolution_y=round(S.render.resolution_x*.82)
    if n in auditViews:
        view(n);data.shift_x=data.shift_y=0
        dims=auditViews[n];S.render.resolution_y=round(S.render.resolution_x*dims['height']/dims['width'])
    S.render.filepath=str(WR/'renders'/(arg('--tag','v1')+'-'+n+'.png'))
    bpy.ops.render.render(write_still=True)
print('MODEL_OK',len(ITEMS),'parts',len(PARTS),flush=True)
