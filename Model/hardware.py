# Landing gear and mast
for s in (-1,1):
    side='L' if s>0 else 'R'
    part('Skid'+side,(s*.624,0,.77),'Cabin')
    # Long parallel runners. Only the short forward end has a curved tangent.
    track=.924
    x=s*track
    stations=[(-2.012,.151),(-1.982,.134),(-1.943,.111),(-1.9,.09),(-1.854,.072),(-1.804,.059),(-1.749,.051),(-1.692,.048),(-1.623,.048),(-1.536,.048),(-1.034,.048),(.51,.048),(.665,.048)]
    tube('Skid tube',[(x,y,z) for y,z in stations],.0405,'Gunmetal',22)
    for j,y in enumerate([-1.023,.51]):
        # Each leg leans FORWARD at the shoe, swept aft to a reinforced belly socket.
        a=V((s*(.408 if not j else .387),-.756 if not j else .68,.704))
        e=V((x,y,.087))
        def section(k,w,h):
            t=a.lerp(e,k)
            chord=V((0,1,0))
            minor=chord.cross(e-a).normalized()
            return [t+minor*w*cos(q)+chord*h*sin(q) for q in span(0,2*pi,18)[:-1]]
        part('Struts'+side,(s*.624,0,.77),'Skid'+side)
        rings('Gear leg',[section(.026,.055,.088),section(.48,.049,.083),section(.902,.047,.077),section(1.034,.047,.075)],'Gunmetal')
        rings('Strut boot',[section(-.067,.083,.131),section(.215,.069,.112),section(.282,.055,.088)],'Parker',True,.003)
        for k in (.292,.671,.946):
            r=.056-.006*k;h=.09-.009*k
            rings('Leg band',[section(k-.013,r,h),section(k+.009,r,h)],'Parker')
        part('Skid'+side)
        rod('Doubler',(x,y-.124,.055),(x,y+.118,.055),.049,'Parker',20,b=.002)
        box('Saddle',(x-s*.01,y,.084),(.079,.157,.045),'Gunmetal',.010)
    part('Pylon'+side,(s*.626,-.042,.874),'Cabin')
    rings('Outer plank',[[ (s*x,-.062+y*w,.879+z*h) for y,z in ((-1,-.64),(-.88,-1),(.76,-1),(.977,-.55),(1,.67),(.88,1),(-.85,1),(-1,.68))] for x,w,h in ((.509,.215,.061),(.76,.207,.057),(.935,.179,.044),(1.366,.15,.034),(1.549,.147,.035))],'Gunmetal',True,.005,False)
    rod('Brace',(s*.392,.343,.706),(s*1.108,.079,.875),.032,'Parker')
    # Hangers are selected by the equipment fitted to these two hardpoints.
    for adapter in ('HangerRocket','HangerIR'):
        aid=adapter+side
        part(aid,(s*1.432,-.052,.813),'Pylon'+side)
        ux=s*1.432
        if adapter=='HangerRocket':
            for d in [-1,1]:
                box('Lug socket',(ux,-.029+d*.193,.797),(.095,.109,.04),'Parker',.005)
                rod('Clevis pin',(ux-.051,-.029+d*.18,.801),(ux+.051,-.029+d*.18,.801),.007,'Titanium',12)
        else:
            for d in [-1,1]:
                box('Twin rail coupling',(ux,-.052+d*.126,.804),(.296,.044,.023),'Gunmetal',.003)
                for j in [-1,1]:
                    box('Saddle',(ux+j*.125,-.052+d*.126,.785),(.058,.065,.038),'Parker',.004)
                    box('Lug socket',(ux+j*.049,-.052+d*.134,.781),(.037,.05,.052),'Parker',.004)
                    rivet((ux+j*.117,-.052+d*.126,.815),(0,0,1),.006,'Steel')
        COL[aid].hide_render=True
        COL[aid].hide_viewport='--export' not in args
part('Mast',(0,0,2.398),'Cabin')
hub=V((0,0,2.796))
for z,t,r,m in [(2.465,.014,.085,'Parker'),(2.49,.176,.068,'Steel'),(2.567,.022,.184,'Parker'),(2.588,.014,.164,'Titanium'),(2.602,.026,.152,'Gunmetal'),(2.618,.163,.061,'Steel')]:
    rod('Mast',(0,0,z),(0,0,z+t),r,'Gunmetal' if m=='Steel' else m,30,b=.004)
part('Head',hub,'Mast')
rod('Rotating swashplate',(0,0,2.622),(0,0,2.633),.182,'Parker',36,.184,.002)
# The crown turns around the fixed mast and spindle. Leave a through-bore
# instead of burying the bearing and the support in a solid cone.
crown_profile=[(.134,2.714),(.139,2.715),(.141,2.718),(.141,2.723),
               (.113,2.832),(.111,2.836),(.106,2.839),(.049,2.839),
               (.047,2.837),(.047,2.788),(.049,2.786),(.065,2.786),
               (.066,2.784),(.066,2.717),(.068,2.714)]
def hub_crown(profile):
    n=40
    points=[(r*cos(a),r*sin(a),z) for r,z in profile for a in span(0,2*pi,n)[:-1]]
    faces=[]
    for row in range(len(profile)):
        for k in range(n):
            a=row*n+k;b=row*n+(k+1)%n
            faces.append((a,b,(b+n)%len(points),(a+n)%len(points)))
    mesh('Crown',points,faces,'Gunmetal',True,closed=True)
hub_crown(crown_profile)
rings('Head nut',[[(r*cos(a),r*sin(a),z) for a in span(0,2*pi,12)[:-1]] for r,z in
    ((.092,2.838),(.092,2.845),(.078,2.85),(.078,2.883),(.07,2.891),(.047,2.891),(.047,2.838),(.092,2.838))],'Gunmetal',False,.001,False)
for k in range(6):
    part('Head')
    a=rad(11+60*k);u=V((cos(a),sin(a),0));w=V((-sin(a),cos(a),0))
    point=lambda r,c,z:hub+u*r+w*c+V((0,0,z))
    rod('Blade retention',point(.071,0,0),point(.424,0,0),.045,'Titanium',12,.035)
    for z in (-.033,.033):
        beam('Grip',point(.139,0,z),point(.353,0,z),.121,.018,'Gunmetal',.006)
    for r in (.18,.303):
        rod('Hinge',point(r,0,-.051),point(r,0,.051),.027,'Steel',10)
    rod('Pitch link',point(.157,-.085,-.170),point(.291,-.089,-.018),.009,'Steel',8)
    rod('Pitch bearing',point(.159,0,0),point(.289,0,0),.063,'Gunmetal',16,.059,.002)
    rod('Pitch sleeve',point(.211,0,0),point(.292,0,0),.061,'Titanium',16,.064,.002)
    rod('Locking band',point(.283,0,0),point(.298,0,0),.064,'Parker',16,b=.002)
    rod('Pitch arm',point(.292,0,0),point(.292,-.098,-.019),.012,'Titanium',9)
    part('Blade%02d'%(k+1),point(.356,0,0),'Head')
    sections=[(.327,.045,0),(.425,.061,0),(.62,.083,.002),(1.42,.083,.002),(2.47,.083,-.003),(3.24,.081,-.011),(4.03,.080,-.029),(4.15,.08,-.032)]
    def blade(r,c,z):
        return [point(r,v*c,z+h*c) for v,h in [(-1,0),(-.68,-.12),(.736,-.093),(.98,-.03),(1,.01),(.91,.084),(.424,.155),(-.51,.084),(-1,.025)]]
    for section in range(5):
        lo=.356+section*3.794/5;hi=lo+3.794/5
        if section==0:lo=.327
        pts=[(lo,*interp(lo,sections))]+[q for q in sections[1:-1] if lo<q[0]<hi]+[(hi,*interp(hi,sections))]
        sets=[(pts,'Gunmetal')]
        if section==4:
            sets=[(pts[:-1],'Gunmetal'),(pts[-2:],'Panel')]
        for ps,key in sets:
            ob=rings('Composite blade',[blade(*q) for q in ps],key)
            ob['segment']=section
part('TailDrive',(.205,5.077,1.65),'Fin')
rod('Tail gearbox',(.228,5.077,1.65),(-.122,5.077,1.65),.109,'Gunmetal',18,.076,.004)
tr=V((.245,5.077,1.65))
part('TailRotor',tr,'TailDrive')
rod('Tail axle',tr+V((-.077,0,0)),tr+V((.046,0,0)),.057,'Steel',18)
tailRadius=.852
tailAngles=(54,95,234,275)
for k in range(4):
    a=rad(tailAngles[k]);u=V((0,cos(a),sin(a)));w=V((0,-sin(a),cos(a)))
    b=tr+V((((k%2)-.5)*.054,0,0))
    beam('Tail blade root',b,b+u*.17,.036,.033,'Steel')
    for lo,hi,mat in [(.09,tailRadius-.024,'Parker'),(tailRadius-.024,tailRadius,'Gunmetal')]:
        R0=[(lo,.055 if lo>=.211 else .024)]
        if lo<.211:R0.append((.211,.056))
        R0.append((hi,.055))
        rings('Tail rotor blade',[[b+u*r+w*t+V((x,0,0)) for t,x in [(-c,-.009),(c,.004),(c,.011),(-c,-.004)]] for r,c in R0],mat,True,.0005,False)
    beam('Pitch clevis',b+.117*u+.02*w,b+.124*u+.066*w,.015,.013,'Titanium',.001)
    rod('Tail link',b+.124*u+.064*w,b+V((.072,0,0))+.067*u+.018*w,.005,'Titanium',6)
    rod('Tail bolt',b+u*.105+V((-.035,0,0)),b+u*.105+V((.035,0,0)),.017,'Titanium',8)
part('Nose')
# Damped optical head with a fixed neck and an independently driven two-axis cradle.
ct=-1.84;ch=.431
material('LensBlue',(86,74,98),.58,.066)
def turret(n,sec,m):
    return rings(n,[[(r*cos(a),ct+r*sin(a),z) for a in span(0,2*pi,36)[:-1]] for z,r in sec],m)
turret('Camera plinth',[(.825,.14),(.771,.149),(.719,.174),(.697,.188),(.68,.169),(.673,.122),(.598,.118)],'Parker')
turret('Azimuth flange',[(.621,.122),(.603,.123),(.593,.12)],'Gunmetal')
part('Gimbal',(0,ct,.591),'Nose')
turret('Sensor azimuth',[(.593,.108),(.581,.118),(.566,.128),(.56,.124),(.555,.119)],'Panel')
turret('Actuator',[(.571,.127),(.566,.13),(.562,.13),(.558,.125)],'Titanium')
turret('Light trap',[(.558,.112),(.551,.108)],'Parker')
for s in (-1,1):
    poly('Gimbal fork',[(ct-.045,.568),(ct+.045,.568),(ct+.051,.435),(ct+.031,.403),(ct-.03,.403),(ct-.05,.43)],0,s*.12,.022,'Gunmetal',.008)
    rod('Camera cheek',(s*.107,ct,ch),(s*.136,ct,ch),.042,'Parker',24,.038,.002)
    rod('Gimbal bearing',(s*.136,ct,ch),(s*.14,ct,ch),.026,'Titanium',18,.024,.001)
part('OpticalBall',(0,ct,ch),'Gimbal')
for s in (-1,1):
    rod('Trunnion',(s*.099,ct,ch),(s*.10698,ct,ch),.016,'Titanium',16)
def band(n,dims,m):
    return rings(n,[[(r*cos(a),ct+y,ch+r*sin(a)) for a in span(0,2*pi,36)[:-1]] for y,r in dims],m)
band('Sensor sphere',[(.104*cos(t),.104*sin(t)) for t in span(.018,2.32,22)],'Panel')
band('Optical table',[(-.066,.079),(-.077,.075),(-.081,.069)],'Gunmetal')
lenses=[(-.027,.011,.037),(.035,.018,.0235),(.022,-.032,.015)]
for x,h,r in lenses:
    z=h+ch
    rod('Lens barrel',(x,ct-.079,z),(x,ct-.092,z),r,'Parker',24,r*.96,.002)
    rod('Light trap',(x,ct-.093,z),(x,ct-.094,z),r*.85,'Dark',22)
    oval('Objective',(x,ct-.094,z),(r*.75,r*.16,r*.75),'LensBlue',24,9)
    dimring('Lens lock ring',(x,ct-.094,z),(0,1,0),r*.89,.0018,'Titanium',22)
    dimring('Optic baffle',(x,ct-.097,z),(0,1,0),r*.68,.001,'Optics',18)
part('Cabin')
