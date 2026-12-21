"""Convex, low detail structural skins in the deformer's neutral pose.
Shared hull stations keep collision and artwork in the same coordinate system.
"""
HULLS={}
def build_hulls():
    group=bpy.data.collections.new('Contact meshes • game')
    S.collection.children.link(group)
    group.hide_render=True
    def hullmesh(owner,points,index=0):
        name='Hull_'+owner+'_'+str(index)
        assert name not in HULLS
        bm=bmesh.new()
        for p in points: bm.verts.new(p)
        bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.0005)
        bmesh.ops.convex_hull(bm,input=list(bm.verts),use_existing_faces=False)
        isolated=[v for v in bm.verts if not v.link_faces]
        if isolated:bmesh.ops.delete(bm,geom=isolated,context='VERTS')
        bmesh.ops.triangulate(bm,faces=list(bm.faces))
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        bm.normal_update()
        assert 0<len(bm.faces)<246 and bm.calc_volume()>.00001 and all(e.is_manifold for e in bm.edges),(name,len(bm.faces),bm.calc_volume())
        me=bpy.data.meshes.new(name);bm.to_mesh(me);bm.free();me.update()
        o=bpy.data.objects.new(name,me)
        group.objects.link(o);o.display_type='WIRE';o.hide_render=True
        o.parent=PARTS[owner];o.location=-V(o.parent['pivot'])
        HULLS[name]=me
    def skin(y,a,s,slack=.014):
        t=hull(y,a,s,-slack)
        if .474<y<=1.819:t.z=min(t.z,splitHeight(y)-slack)
        return t
    def tubepts(a,b,r,r2=None,count=10):
        a,b=V(a),V(b);M=V((0,0,1)).rotation_difference((b-a).normalized())
        return circle(a,M,r,count)+circle(b,M,r if r2 is None else r2,count)
    def arc(x,y,z,w,h):
        return [(x+w*cos(a),y,z+h*sin(a)) for a in span(0,2*pi,12)[:-1]]
    sides=(-1,1)
    # The aft equipment and short crown beam leave the front door openings clear.
    hullmesh('Cabin',[skin(y,a,s,.081) for s in sides for a in range(0,171,17) for y in (-.18,.318,.506,.645)])
    hullmesh('Cabin',[skin(crow(a)*(1-u)+edge(a)*u,a,s) for s in sides for a in (0,11,24,33,40) for u in (0,.62,1)]+[skin(-.126,a,s,.08) for s in sides for a in (0,18,33,40)],1)
    hullmesh('Cabin',[(s*x,y,z) for s in sides for x,y,z in [(.392,-1.237,.803),(.382,-1.199,.88),(.537,-.185,.674),(.555,-.18,.884),(.553,-.446,1.758),(.489,-.618,1.631),(.572,-.903,.92)]],2)
    hullmesh('Keel',[skin(y,a,s) for s in sides for a in (124,136,149,165,180) for y in (edge(a),-1.091,-.733,-.27,.187,.452)])
    # Main panel, narrow central plate and forward optical assembly are distinct.
    hullmesh('Nose',[(s*x,y,z) for s in sides for x,y,z in [(.108,-2.009,1.282),(.093,-1.983,.997),(.117,-1.934,1.582),(.103,-1.831,.714),(.117,-1.752,.707),(.09,-1.804,1.548)]])
    hullmesh('Nose',[(s*x,y,z) for s in sides for x,y,z in [(.46,-1.385,1.467),(.459,-1.39,1.153),(.477,-1.152,1.518),(.438,-1.082,1.122),(.223,-.664,.88),(.195,-1.34,.81)]],1)
    hullmesh('Gimbal',tubepts((0,-1.84,.337),(0,-1.84,.56),.088,.13)+tubepts((0,-1.84,.561),(0,-1.84,.678),.098,.11))
    for s,side in [(1,'L'),(-1,'R')]:
        # Upper and lower curved glazing separately. A single convex enclosure would
        # put a false hit surface across the open doorway and the pilot's knees.
        hullmesh('Bow'+side,[skin(-1.973+(edge(a)+1.973)*u,a,s,.008) for u in (0,.13,.34,.57,.82,1) for a in (0,18,30,42,55,71,83)])
        hullmesh('Bow'+side,[chinGlass(u,t,s,-.008) for u in (.134,.25,.4,.55,.71,.87,1) for t in (0,.25,.49,.72,1)],1)
        hullmesh('Post'+side,[skin(f(a),a,s,d) for a in span(42,122,10) for f in (crow,bridge) for d in (.006,.058)])
        hullmesh('Cover'+side,[skin(aft(a)+u*(1.789-aft(a)),a,s) for a in (37,56,79,103,129,151,176) for u in (0,.16,.36,.568,.774,.9,1)])
        hullmesh('Pylon'+side,[(s*x,-.062+w*k,.879+h*j) for x,w,h in [(.61,.192,.049),(.934,.169,.043),(1.549,.142,.033)] for k in sides for j in sides])
        hullmesh('Bench'+side,[(s*x,-.031+w*k,.886+h*j) for x,w,h in ((.61,.449,.039),(.906,.822,.037),(1.245,.835,.026)) for k in sides for j in sides])
        def shoe(x,offset=0):
            return [(s*(x+dx*.046-offset),-.052+dy*.139,SHOE_Z+.015+dz*.015) for dx in sides for dy in sides for dz in sides]
        hullmesh('Pylon'+side,shoe(SOCKET_IN),1)
        hullmesh('Tip'+side,shoe(SOCKET_END,.013))
        # These impact volumes stay above the contact shoes under normal compression.
        hullmesh('Skid'+side,tubepts((s*.924,-1.672,.13),(s*.924,.635,.13),.039)+tubepts((s*.924,-1.999,.177),(s*.924,-1.818,.138),.032))
        for i,(a,b) in enumerate([((.408,-.756,.704),(.913,-1.023,.132)),((.387,.68,.704),(.913,.51,.132))]):
            hullmesh('Skid'+side,tubepts((s*a[0],a[1],a[2]),(s*b[0],b[1],b[2]),.067,.053),i+1)
        t='Tailplane'+str(s)
        hullmesh(t,[(s*x,y,2.886+z*.023) for x,y in ((.047,4.99),(.047,5.433),(.922,5.466),(.922,5.114)) for z in sides])
        hullmesh(t,[(s*.924+u*.013,y,z) for u in sides for y,z in ((5.025,2.9),(5.172,3.109),(5.35,3.113),(5.234,2.659),(5.082,2.651))],1)
    hullmesh('Engine',sum([arc(0,*t) for t in [(.68,1.267,.364,.439),(.9,1.31,.391,.437),(1.245,1.283,.341,.345),(1.506,1.238,.241,.277),(1.939,jetZ,.167,.167)]],[]))
    hullmesh('Cowl',[skirt(y,a,1,-.015) for y in (.188,.44,.91,1.36,1.412) for a in span(0,2*pi,14)[:-1]])
    for s in sides:
        hullmesh('Cowl',[(s*x,y,z) for x,y,z in [(.347,-.232,2.242),(.351,-.17,2.37),(.322,.176,2.57),(.089,.18,2.522),(.156,-.14,2.439),(.17,-.18,2.24),(.34,.24,2.218),(.122,.231,2.223)]],2 if s>0 else 1)
    hullmesh('Radome',[(r*cos(a),r*sin(a),z) for r,z in ((.069,2.896),(.208,2.959),(.222,2.997),(.11,3.042),(.024,3.049)) for a in span(0,2*pi,14)[:-1]])
    hullmesh('Mast',tubepts((0,0,2.219),(0,0,2.863),.146,.119)+tubepts((0,0,2.541),(0,0,2.637),.175))
    hullmesh('Saddle',[(s*max(.002,abs(pt.x)-.011),y,pt.z) for s in sides for y in (.458,.686,1.015,1.355,1.723,1.844,2.112,2.534) for u in (0,.21,.36,.54,.75,.87,.966) for pt in (fairing(y,u,matched=False),)])
    hullmesh('Boom',sum([arc(0,y,z,w-.003,h-.003) for y in (2.57,3.517,4.11,5.072) for w,z,h in [interp(y,boomT)]],[]))
    hullmesh('Fin',[(s*.044,y,z) for s in sides for y,z in ((4.38,1.687),(5.068,2.876),(5.402,2.883),(4.957,1.652))])
    hullmesh('Heel',[(s*.038,y,z) for s in sides for y,z in ((4.448,1.609),(4.769,1.53),(5.022,.783),(4.83,.788))])
    hullmesh('Heel',tubepts((0,4.937,.807),(0,5.077,.534),.013)+tubepts((0,5.094,.523),(0,5.2,.536),.013),1)
    hullmesh('TailDrive',tubepts((.226,5.077,1.65),(-.114,5.077,1.65),.102,.071))
    group.hide_viewport=True
    print('COLLISION_HULLS',len(HULLS),sum(len(me.polygons) for me in HULLS.values()),max(len(m.polygons) for m in HULLS.values()),flush=True)
build_hulls()
