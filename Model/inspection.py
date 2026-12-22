"""Evaluate actual post-modifier triangles, operating envelopes and rig hard points.
A seat boot, clevis, bearing and inserted actuator intentionally penetrate their mounts.
"""
def inspect_mechanisms():
    from mathutils.bvhtree import BVHTree
    import itertools,collections,time
    start=time.time()
    C.view_layer.update();graph=C.evaluated_depsgraph_get()
    shapes={};surfaces=collections.defaultdict(list);stationary=[];normals={}
    for item in ITEMS:
        group=item.parent.name
        if group in ('BowL','BowR'): group='Nose'
        if group in ('Keel','PostL','PostR','Cowl'): group='Cabin'
        if group in ('CoverL','CoverR'): group='Engine'
        if group.startswith('Struts'):group='Skid'+group[-1]
        if group=='Saddle': group='Boom'
        if group in ('Heel','TailDrive'): group='Fin'
        obj=item.evaluated_get(graph);me=obj.to_mesh()
        me.calc_loop_triangles();M=obj.matrix_world
        v=[M@p.co for p in me.vertices]
        faces=[tuple(f.vertices) for f in me.loop_triangles]
        if item.name.startswith(('Chin glazing','Windscreen.','Vent well','Nose avionics cover')):
            normals[item.name]=[round(sum(p.normal[k]*p.area for p in me.polygons)/sum(p.area for p in me.polygons),4) for k in range(3)]
        shapes[item.name]=(v,faces);surfaces[group].append(item.name)
        if group in ('Nose','Cabin','Fin','Tailplane1','Tailplane-1','Boom','Engine','Radome','Mast','PylonL','PylonR','SkidL','SkidR','CargoL','CargoR') and not item.name.startswith(('Mark â€¢','Flush fastener')):
            stationary.append(item.name)
        obj.to_mesh_clear()
    def names(gs,exclude=()):
        return tuple(n for g in gs.split() for n in surfaces[g] if not n.startswith(exclude))
    def merge(keys):
        verts=[];fs=[];nm=[]
        for name in keys:
            v,f=shapes[name];size=len(verts)
            verts+=v;fs.extend((i+size,j+size,k+size) for i,j,k in f);nm.extend([name]*len(f))
        return verts,fs,nm
    cache={}
    def accel(keys):
        if keys not in cache:
            v,f,n=merge(keys);cache[keys]=(BVHTree.FromPolygons(v,f,all_triangles=True),n)
        return cache[keys]
    # Test hidden stiffeners against the actual exterior triangles separately
    # from moving-part checks. Mounts must end inside the metal.
    skinNames=('Aft fuselage','Dorsal saddle','Rear gusset','Tailcone','Belly fairing','Longeron','Aft sill','Front roof','Cabin crown','Upper sill','B post','Aft drive cowl','Gearbox cheek','Windscreen.','Chin glazing')
    shell=tuple(n for n in shapes if n.startswith(skinNames))
    tree,surface=accel(shell)
    cameras=tuple(n for n in shapes if n.startswith("IR "))
    if cameras:
        lensmesh,lensnames=accel(cameras)
        outside,others=accel(tuple(n for n in stationary if not n.startswith(("IR ","Longeron","Aft fuselage","Aft sill","Camera plinth"))))
        print("SENSOR_CONTACTS",sorted(set((lensnames[i],others[j]) for i,j in lensmesh.overlap(outside))),flush=True)
        trims,trimnames=accel(tuple(n for n in shapes if n.startswith(("Pedal floor","Sill trim","Deck rib","Cabin extinguisher","Bottle ","Wall anchor"))))
        print("FOOTWELL_CONTACTS",sorted(set((trimnames[i],surface[j]) for i,j in trims.overlap(tree))),flush=True)
    collisions={}
    for nm in sorted(frameItems):
        part,tags=accel((nm,))
        for i,j in part.overlap(tree):
            if surface[j].startswith('Tailcone station'):continue
            k=(nm.split('.')[0],surface[j].split('.')[0]);collisions[k]=collisions.get(k,0)+1
    print("FRAME_CONTACTS",collisions,flush=True)
    def rotation(pivot,angs):
        p=V(PARTS[pivot]['pivot']);return Matrix.Translation(p)@basis(angs).to_4x4()@Matrix.Translation(-p)
    def pose(name,groups,rs,skipFixed=(),skipMoving=(),vs=None):
        selected=names(groups,skipMoving)
        others=stationary if vs is None else vs
        others=tuple(n for n in others if not n.startswith(skipFixed) and n not in selected)
        assert len(selected)>0 and len(others)>0,name
        tree,index=accel(others)
        v,f,nm=merge(selected)
        contacts=collections.defaultdict(list);count=0
        for angle,m in rs:
            moved=BVHTree.FromPolygons([m@p for p in v],f,all_triangles=True)
            collisions=moved.overlap(tree)
            if not collisions:continue
            pairs=set((nm[a],index[b]) for a,b in collisions)
            for first,last in pairs:
                contacts[first+" vs "+last].append(angle)
            count+=1
        result={p:{'n':len(h),'example':h[0]} for p,h in contacts.items()}
        print('TEST',name,len(rs),'poses',count,'hit',len(contacts),'pairs',list(contacts)[:4],flush=True)
        report['motion'][name]={'poses':len(rs),'collisions':count,'pairs':result}
    report={'motion':{},'normal_checks':normals,'distance_unit':'m','coordinate_basis':'X port, Y aft, Z up. Static deck z=0.'}
    # Project the actual glass corners in a level, 16:9 view. Also ray
    # test across each active region to catch shrouds crossing the sightline.
    eye=V((.314,-.560,1.838))
    deck=tuple(n for n in shapes if n.startswith(('Display case','Display carrier','Cooling rib','Instrument pedestal','Display fairing','Hood return','Equipment flange','Shield ledge','Soft edge')))
    decktree,decknames=accel(deck)
    hits=sorted(set((decknames[i],surface[j]) for i,j in decktree.overlap(tree)))
    print('DECK_CONTACTS',hits,flush=True)
    assert not hits, 'Panel intersects airframe'
    report['cockpit']={}
    for screen in ('PFD','Tactical'):
        verts=shapes['Glass - '+screen][0]
        centre=sum(verts,V())/len(verts)
        h=math.tan(rad(49.875/2))
        bounds=[];obstructions=set()
        for v in verts:
            ray=v-eye
            bounds.append((.5-ray.x/(-ray.y*2*h*16/9),.5+ray.z/(-ray.y*2*h)))
            for t in (.0,.25,.5,.75,1.):
                d=centre.lerp(v,t)-eye
                result=decktree.ray_cast(eye,d.normalized(),d.length-.001)
                if result[2] is not None:obstructions.add(decknames[result[2]])
        limits=[min(z) for z in zip(*bounds)]+[max(z) for z in zip(*bounds)]
        print('EYE_LIMITS',screen,limits,obstructions,flush=True)
        report['cockpit'][screen]=limits
        assert not obstructions and min(limits)>.01 and max(limits)<.99, 'Screen obscured at nominal field of view'
    main=[((k,a),rotation('Head',(0,0,a))@rotation('Blade01',(k*sin(rad(11)),-k*cos(rad(11)),0))) for k in (-5,0,5) for a in range(0,360,3)]
    # Blade01 spun through all azimuths at both flap limits. All blades share its profile.
    pose('main rotor','Blade01',main,vs=stationary+list(names('TailRotor')))
    pose('head','Head',[(j,rotation('Head',(0,0,j))) for j in range(0,60,2)],skipFixed=('Mast','Shaft','Control strut','Return link'))
    # The radar shaft now passes through a bore in the rotating crown.
    # Include every azimuth and test the complete fixed assembly.
    pose('bearing clearance','Head',[(j,rotation('Head',(0,0,j))) for j in range(360)],vs=names('Radome'))
    assert report['motion']['bearing clearance']['collisions']==0, 'Spindle touches rotor head'
    # Check the entire swept assembly against the fixed gearbox. Only the
    # coaxial journal makes intentional contact with its mating cap.
    center=Matrix.Translation(tr)
    sweep=[(j,center@Matrix.Rotation(rad(j),4,tailTilt@V((1,0,0)))@center.inverted()) for j in range(360)]
    pose('tail rotor','TailRotor',sweep,skipMoving=('Tail axle',))
    assert not report['motion']['tail rotor']['collisions'], 'Tail drive clearance'
    pose('sensor elevation','OpticalBall',[(i,rotation('OpticalBall',(i,0,0))) for i in range(-19,93)],vs=names('Gimbal'))
    pose('sensor heading','OpticalBall Gimbal',[(i,rotation('Gimbal',(0,0,i))) for i in range(-142,143,2)],skipFixed=('Azimuth flange','Camera plinth'))
    for s in ('L','R'):
        g='Shutter'+s
        p,a=flare_pivots[g]
        pose(g,g,[(angle,Matrix.Translation(p)@Matrix.Rotation(rad(angle),4,a)@Matrix.Translation(-p)) for angle in range(0,59)])
        g='Cyclic'+s
        pose(g,g,[((x,y),rotation(g,(x,y,0))) for x in range(-10,11,2) for y in range(-10,11,2)],('Stick boot','Gaiter ring','Cabin deck','Pedal floor'),vs=stationary+list(names('Collective'+s)))
        g='Collective'+s
        pose(g,g,[(i,rotation(g,(i,0,0))) for i in range(-14,1)])
        for u in ('A','B'):
            g='Pedal'+s+u
            pose(g,g,[(i,rotation(g,(i,0,0))) for i in range(-12,13)],('Rockshaft','Pedal bracket','Heel channel','Heel pad','Pedal floor'))
        g='Skid'+s
        rail=names(g)[0];railpath=shapes[rail][0]
        centres=[sum(railpath[i:i+22],V())/22 for i in range(0,len(railpath),22)]
        h=max(abs(pt.z-.048) for pt in centres if pt.y>=-1.693)
        shoe=sorted([(round(sum(p.y for p in shapes[k][0])/len(shapes[k][0]),5),round(min(p.z for p in shapes[k][0]),6)) for k in names(g) if k.startswith('Wear strip')])
        report[g]={'contact_positions_y_z':shoe,'max_flat_section_error':h,'track_deviation':max(abs(abs(pt.x)-.924) for pt in centres),'forward_toe_rise':centres[0].z-.048}
        pose('inboard mount '+s,'Scout'+s+' Cluster'+s,[(0,Matrix.Identity(4))],('Outer plank',),vs=names('Skid'+s+' Pylon'+s+' Cabin Nose Engine'))
        heavy='Gau19'+s+' GauSpin'+s
        pose('GA mount '+s,heavy,[(r,Matrix.Translation((0,r,0))) for r in (0,.006)],('Outer plank',),vs=names('Skid'+s+' Pylon'+s+' Cabin Nose Engine Cargo'+s+' Shoe'+s))
        pose('GA rotation '+s,'GauSpin'+s,[(j,rotation('GauSpin'+s,(0,j,0))) for j in range(0,121,2)],
             ('GA bearing',),vs=names('Gau19'+s+' Skid'+s+' Pylon'+s+' Cabin Nose Engine Cargo'+s+' Shoe'+s))
        pose('cargo shell '+s,'Cargo'+s,[(0,Matrix.Identity(4))],vs=names('Skid'+s+' Pylon'+s+' Cabin Nose Engine'))
        sign=1 if s=='L' else -1
        for kit in ('Cargo','HangerRocket','HangerIR'):
            if kit!='Cargo':
                dx={'HangerRocket':SOCKET_IN,'HangerIR':1.264}[kit]-1.432
                pose('fitted '+kit+' '+s,kit+s,[(0,Matrix.Translation((sign*dx,0,0)))],vs=names(heavy+' Scout'+s+' Cluster'+s+' Skid'+s+' Cabin Nose Engine Pylon'+s))
            pose('gun to '+kit+' '+s,'Scout'+s+' Cluster'+s,[(0,Matrix.Identity(4))],vs=names(kit+s+' Skid'+s+' Cabin Nose Engine'))
        for key in ('HangerTwin','HangerTriple','HangerQuad','HangerIR','HangerRocket'):
            kit=key+s
            pivot=V((sign*1.432,-.052,.879))
            flip=Matrix.Translation(pivot)@Matrix.Rotation(pi,4,'Y')@Matrix.Translation(-pivot)
            pose('short rail '+kit,kit,[(0,Matrix.Identity(4)),(180,flip)],vs=names(heavy+' Scout'+s+' Cluster'+s+' Skid'+s+' Cabin Nose Engine Pylon'+s))
            pose('upper carrier '+kit,kit,[(180,flip)],vs=names('Cargo'+s+' CargoDoor'+s))
        for key in ('HangerTwin','HangerTriple','HangerQuad'):
            off=Matrix.Translation((sign*(1.195-1.432),0,0))
            pose('strike '+key+s,key+s,[(0,off)],vs=names(heavy+' Scout'+s+' Cluster'+s+' Skid'+s+' Cabin Nose Engine Pylon'+s))
        for key in ('HangerTwin','HangerIR','HangerRocket'):
            tip=Matrix.Translation((sign*TIP_FACE,-.052,PLANK_AXIS))@Matrix.Rotation(-sign*pi/2,4,'Y')@Matrix.Translation((-sign*1.432,.052,-SHOE_Z))
            pose('vertical '+key+s,key+s,[(90,tip)],vs=names(heavy+' Scout'+s+' Cluster'+s+' Skid'+s+' Cabin Nose Engine Pylon'+s))
        pose('cluster spin '+s,'Cluster'+s,[(j,rotation('Cluster'+s,(0,j,0))) for j in range(0,61,2)],('Bearing shell','Gear case'),vs=names('Scout'+s+' Skid'+s+' Cabin Nose Engine Cargo'+s))
        door='CargoDoor'+s
        pose('door '+s,door,[(j,rotation(door,(0,-sign*j,0))) for j in range(0,109,2)],('Door hinge plate',),('Door barrel','Door knuckle'),vs=names('Cargo'+s+' Pylon'+s+' Skid'+s))
        extension=Matrix.Translation((0,0,SHOE_Z-.738))
        nearby=names(heavy+' Pylon'+s+' Scout'+s+' Cluster'+s+' Skid'+s+' Cabin Nose Engine')
        pose('lower bin '+s,'Cargo'+s,[(0,extension)],vs=nearby)
        pose('carrier hatch '+s,door,[(j,extension@rotation(door,(0,-sign*j,0))) for j in range(0,109,2)],vs=nearby)
        for tag in ('SupplyAmmo','SupplyFuel'):
            pose(tag+' carrier '+s,tag,[(j,extension@Matrix.Translation((sign*(1.432+j*.03),-.052,.295+.169))) for j in range(22)],vs=nearby)
            pose(tag+' '+s,tag,[(j,Matrix.Translation((sign*(1.432+j*.03),-.052,.295+.169))) for j in range(22)],('Pod roller',),vs=names('Cargo'+s+' Pylon'+s+' Skid'+s))
    report['elapsed']=round(time.time()-start,1)
    out=WR/'renders'/(arg('--tag','check')+'-inspection.json')
    out.write_text(json.dumps(report,indent=2))
    print('INSPECT',report['elapsed'],'sec',flush=True)
if '--inspect' in args:inspect_mechanisms()
