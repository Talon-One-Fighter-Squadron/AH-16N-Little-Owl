"""Write neutral-pose, indexed meshes with pivots in the game's coordinates.
The editor side uses one Renderer per moving/damage part, with separate glass and instruments.
"""
def export_game():
    import struct
    out=WR/'Baked';out.mkdir(exist_ok=True)
    C.view_layer.update()
    dg=C.evaluated_depsgraph_get()
    allmeshes={}; pivots={}; profiles=[]
    def basispos(p):return (-p[0],p[2]-1.23,-p[1])
    def basisdir(p):return (-p[0],p[2],-p[1])
    def makegroup(key,piv):
        if key not in allmeshes:
            allmeshes[key]=[{},[],defaultdict(list),defaultdict(list)]
            pivots[key]=piv
        return allmeshes[key]
    def vadd(group,v):
        indices,vv,ms,low=group
        k=tuple(round(a,6) for a in v)
        if k not in indices:
            indices[k]=len(vv); vv.append(k)
        return indices[k]
    def addtri(group,m,a,b,c,keep):
        if a==b or a==c or b==c:return
        group[2][m].extend([a,b,c])
        if keep:group[3][m].extend([a,b,c])
    for o in ITEMS:
        g=o.parent.name; base=V(PARTS[g]['pivot']);key=g
        if g.startswith("Blade") and g!="Blade01":continue
        p=V(base); m=o.data.materials[0].name
        bladePart=g.startswith('Blade')
        if bladePart:
            section=o['segment'];key='Segment'+str(section+1)
            a=rad(11);axis=V((cos(a),sin(a),0)); lateral=V((-sin(a),cos(a),0))
            base+=axis*section*3.794/5
            conv=lambda d:(-lateral.dot(d),d.z,axis.dot(d))
        elif g=='TailRotor':
            # Unity spins this on a canted shaft. Bake in disk space only.
            flat=tailTilt.transposed()
            def conv(d):
                local=flat@d
                return (-local.y,local.z,local.x)
        else:conv=basisdir
        if m in ('Acrylic','Dusk'):key='Canopy'+g[-1]
        if m in ('Tactical','PFD','PowerPage','RadioLED','HoverPage'):key=m
        if o.name.startswith("Lens ") and o.name[5:] in ("WARN","CAUT","LOW RPM","FIRE","CHIP","FUEL LOW"):key="Annunciator_"+o.name[5:].replace(" ","_")
        group=makegroup(key,basispos(base))
        obj=o.evaluated_get(dg);me=obj.to_mesh();me.calc_loop_triangles()
        uv=me.uv_layers.active
        normals=me.corner_normals
        M=obj.matrix_world;N=M.to_3x3().inverted().transposed()
        v=[conv(M@pt.co-base) for pt in me.vertices]
        loops=[]
        for i,loop in enumerate(me.loops):
            n=conv((N@normals[i].vector).normalized())
            coord=tuple(uv.data[i].uv) if uv else (0.,0.)
            loops.append(vadd(group,tuple(v[loop.vertex_index])+tuple(n)+coord))
        keep=(max(o.dimensions)>.143 and not o.name.startswith(('Skin joint','Louvre','Lashing','Station cable','Tailcone station','Aerial lead','Draw bead','Recessed','Gasket','Headset','Fastener','Panel line','Lead','Door hinge','Cockpit')) and m not in ('Ink','DeckInk')) or bladePart or g=='TailRotor' or m in ('Acrylic','Ink') and max(o.dimensions)>.32
        if o.name.split('.')[0] in ('Bottle heel','Bottle stand','Bottle saddle','Bottle band','Lever bearing','Rear rack seat'):
            keep=True
        # A small part may bridge two large silhouettes. A diameter cutoff on
        # the fixed radar support left the cap hanging in midair at distance.
        if key in ('TailDrive','Fin','Heel','Tailplane1','Tailplane-1') and o.name.split('.')[0] in (
                'Fin saddle','Tail gearbox','Tail cone cap','Drive flange','Drive housing',
                'Bellcrank','Fork plate','Output rim','Crown saddle','Stern fitting','Stern reflector',
                'Lens bracket','Lens socket','Aft lens','Skid foot','Wear shoe'):
            keep=True
        if key=='Radome' and o.name.split('.')[0] in ('Fixed spindle','Spindle seat','Spindle seal','Array carrier'):
            keep=True
        # Keep the chain of contact from the frame to the rope at both
        # detail levels. The small pins and spliced eye bridge the clevis.
        if key in ('AnchorL','AnchorR') and o.name.split('.')[0] in (
                'Release pin','Line eye','Eye whipping','Beam socket','Swaged socket','Stay foot'):
            keep=True
        if key=='TubeKit':
            keep=o.name.split('.')[0] in ('Fibre case','Tail stripe','Overmould','Cover','Cheek pad','Grip moulding','Optical group','Receiver','Sight shoe','Receiver lens')
        if key.startswith(('Gau19','GauSpin')):
            # Parts smaller than the normal cutoff still bridge the shoe,
            # the bearing and the open bell at exterior-camera distances.
            keep=o.name.split('.')[0] in ('GA shoe','GA hanger','GA saddle','GA drive','GA bearing',
                   'GA flange','GA fairing','GA brace','GA motor','GA end bell','GA socket','GA link case',
                   'GA spindle','GA trunnion','GA shoulder','GA barrel','GA oxide','GA triangular carrier',
                   'GA vented bell','GA crown','GA bore')
        start=len(group[2][m])//3
        for tri in me.loop_triangles:
            i,j,k=tri.loops
            addtri(group,m,loops[i],loops[k],loops[j],keep)
        if key in trim_groups:
            profiles.append((key,m,o.name.split('.')[0],start,len(group[2][m])//3))
        obj.to_mesh_clear()
    for key,me in HULLS.items():
        group=makegroup(key,(0,0,0))
        inds=[vadd(group,basispos(v.co)+basisdir(v.normal)+(v.co.y,v.co.z)) for v in me.vertices]
        for p in me.polygons:
            a,b,c=p.vertices
            addtri(group,'Carbon',inds[a],inds[c],inds[b],False)
    # Motion blur sweeps. Continuous arc profiles with a soft leading/trailing edge and an opaque spar.
    for seg in range(5):
        group=makegroup('Sweep'+str(seg+1),(0,0,0))
        y0=.356+seg*3.794/5; y1=y0+3.794/5
        for l in range(16):
            p=[]
            for j,i in [(l,y0),(l+1,y0),(l+1,y1),(l,y1)]:
                a=rad(-22+43*j/16)
                p.append(vadd(group,(i*sin(a),0,i*cos(a)-y0,0,1,0,j/16,i/4.15)))
            addtri(group,'Sweep',p[0],p[2],p[1],True);addtri(group,'Sweep',p[0],p[3],p[2],True)
    (out/('profiles.json' if trim_pass else 'full-profiles.json')).write_text(json.dumps(profiles))
    group=makegroup('TailSweep',(0,0,0))
    for k in range(4):
        for l in range(20):
            p=[]
            for j,i in [(l,.035),(l+1,.035),(l+1,tailRadius),(l,tailRadius)]:
                a=rad(tailAngles[k]-90-42+84*j/20)
                p.append(vadd(group,(i*sin(a),i*cos(a),0,0,0,1,j/20,i/tailRadius)))
            addtri(group,'Sweep',p[0],p[2],p[1],True);addtri(group,'Sweep',p[0],p[3],p[2],True)
    def write(n):f.write(struct.pack('<i',n))
    def put(x):b=x.encode('utf8');write(len(b));f.write(b)
    def vec(data):f.write(struct.pack('<%df'%len(data),*data))
    with (out/'Aircraft.bin').open('wb') as f:
        write(6031);write(len(MA))
        for key,a in MA.items():
            put(key)
            vec([*[i/255 for i in a['base']],a['metal'],a['rough'],a['glow'],a['glass']])
            write(3 if key=='AircraftSkin' else 1 if key in coated and key not in ('Nylon','Duck') else 2 if key in ('Duck','Nylon') else 0)
        write(len(allmeshes))
        for key,(idx,vv,ms,low) in allmeshes.items():
            put(key);vec(pivots[key]);write(len(vv));vec([a for b in vv for a in b])
            for mats in (ms,low):
                write(len(mats))
                for mat,tri in mats.items():
                    put(mat);write(len(tri))
                    f.write(struct.pack('<%di'%len(tri),*tri))
            print("BAKED",key,len(vv),sum(map(len,ms.values()))//3,sum(map(len,low.values()))//3,len(ms),flush=True)
    print("TRIANGLES",sum(sum(map(len,e[2].values())) for e in allmeshes.values())//3,flush=True)
    (out/'pivots.json').write_text(json.dumps(pivots,indent=1))
if '--export' in args:export_game()
for k,v in COL.items():
    if k=='GauFlash':v.hide_viewport=True
    if k.startswith(('Gau19','GauSpin','Scout','Cluster')):v.hide_viewport=v.hide_render
    if k.startswith("Cargo"):v.hide_viewport='--pods' not in args
    if k.startswith(("Hanger","Supply")):v.hide_viewport=True
    if k.startswith("Tip"):v.hide_viewport='--tips' not in args
