"""Original optional GAU-19 installation. Port and starboard share the
Little Owl's short inboard shoe. Only the cluster and its bell rotate.
Coordinates follow the aircraft scene, with the nose along -Y.
"""
def gau19(s):
    side='L' if s>0 else 'R'
    x=s*.785
    z=.626
    root='Gau19'+side
    hub='GauSpin'+side
    part(root,(x,-.072,.836),'Pylon'+side)

    def P(u,y,h):return V((x+s*u,y,z+h))
    def axial(n,u,h,a,b,r,m='Gunmetal',w=None,N=20,edge=.001):
        return rod(n,P(u,a,h),P(u,b,h),r,m,N,w,edge)
    def shell(n,profile,m='Parker',N=32):
        return rings(n,[[V((x+r*cos(t*2*pi/N),y,z+r*sin(t*2*pi/N))) for t in range(N)] for y,r in profile],m)
    def cheek(n,path,u,d,m='Parker',e=.002):
        poly(n,[(y,h+z) for y,h in path],0,x+s*u,d,m,e)
    def stud(u,y,h,r=.006,m='Steel'):
        rivet(P(u,y,h),(s*(1 if u>0 else -1),0,0),r,m)

    # A low cradle between the pylon and the drive. Two separate, visible
    # shoulders and a crosspin carry the receiver. Leave air under the hood.
    box('GA shoe',P(0,-.074,.191),(.151,.308,.031),'Parker',.0045)
    for a in (-1,1):
        cheek('GA hanger',[(-.205,.190),(.043,.190),(.047,.160),(-.009,.107),
              (-.057,.085),(-.125,.084),(-.158,.117),(-.205,.138)],a*.062,.019,'Gunmetal',.004)
        cheek('GA inset',[(-.178,.166),(.013,.166),(-.037,.122),(-.119,.122)],
              a*.072,.0028,'Parker',.002)
        for t in (-.184,.023):stud(.073*a,t,.179,.007)
        rod('GA pivot washer',P(a*.067,-.093,.113),P(a*.079,-.093,.113),.023,'Titanium',22,b=.002)
        stud(a*.08,-.093,.113,.012,'Parker')
    rounded('GA saddle',P(0,-.092,.094),(.151,.135,.064),.019,'Parker',b=.005)
    # Chamfered drum behind the annular front plate and its retainer.
    shell('GA drive',[(-.286,.082),(-.282,.096),(-.274,.098),(-.215,.098),(-.209,.091),
          (-.081,.091),(-.068,.089),(.043,.089),(.059,.080),(.094,.077),(.100,.072)],'Gunmetal',36)
    shell('GA bearing',[(-.307,.083),(-.305,.088),(-.30,.090),(-.29,.09),(-.285,.082),(-.278,.082)],'Parker')
    for a,b,r,m in [(-.292,-.282,.098,'Titanium'),(-.270,-.249,.101,'Parker'),
                (-.211,-.200,.095,'Parker'),(-.094,-.085,.094,'Parker'),
                (.033,.047,.096,'Parker'),(.091,.113,.078,'Parker'),
                (.111,.135,.058,'Gunmetal'),(.132,.145,.048,'Parker')]:
        axial('GA flange',0,0,a,b,r,m,N=32,edge=.0017)
    for j in range(12):
        t=j*pi/6+pi/12
        u,h=.092*cos(t),.092*sin(t)
        rivet(P(u,-.293,h),(0,-1,0),.0055)
        if j in (0,1,4,5,6,7,10,11):
            axial('GA rib',u,h,-.246,-.090,.0062,'Parker',N=8)
        if j%2==0:rivet(P(.071*cos(t),.113,.071*sin(t)),(0,1,0),.0044,'Titanium')
    # Sloping shield. A folded lip lights the leading edge even at flight zoom.
    def shield(name,path,thickness,material):
        loops=[]
        for y,width,high in path:
            a=[(-.91*width,high-.052),(-.90*width,high-.038),(-.68*width,high-.012),
               (-.44*width,high-.002),(-.26*width,high),(.49*width,high),
               (.77*width,high-.006),(.988*width,high-.028),(width,high-.048)]
            a+=[(u,h-thickness) for u,h in reversed(a)]
            loops.append([P(u*.92,y,h) for u,h in a])
        rings(name,loops,material,True,.0017,False)
    shield('GA fairing',[(-.369,.102,.116),(-.35,.116,.128),
           (-.306,.126,.143),(-.238,.133,.153),(-.172,.13,.148),(-.157,.126,.14)],.005,'Titanium')
    shield('GA folded edge',[(-.371,.104,.117),(-.361,.110,.123)],.008,'Gunmetal')
    for a in (-1,1):
        cheek('GA brace',[(-.287,.109),(-.266,.136),(-.18,.135),(-.145,.078),(-.244,.044)],
              a*.071,.016,'Parker')
        for y in (-.252,-.192):rivet(P(a*.045,y,.152),(0,0,1),.0053)
    for y,span,h in [(-.281,.127,.112),(-.214,.133,.118)]:
        for sideSign in (-1,1):
            stud(sideSign*(span if sideSign>0 else span*.904)*.92,y,h,.0047,'Parker')
    # Fixed cylindrical motor on the outboard cheek, junction and harness.
    u=.086;h=-.072
    axial('GA motor',u,h,-.229,.04,.045,'Gunmetal',N=28,edge=.003)
    axial('GA end bell',u,h,-.250,-.226,.031,'Parker',.044,24,.002)
    axial('GA end plug',u,h,-.257,-.249,.016,'Titanium',N=20)
    axial('GA cable gland',u,h,.04,.065,.025,'Parker',.019)
    for j,t in enumerate((-.223,-.175,-.063,-.043,.024)):
        axial('GA motor band',u,h,t,t+.009,.0468,'Titanium' if j==0 else 'Parker',N=24)
    rounded('GA coupling',P(.066,-.202,-.053),(.126,.057,.113),.027,'Parker',b=.003)
    cheek('GA retainer',[(-.233,-.024),(-.203,.004),(-.172,-.004),
          (-.139,-.043),(-.168,-.073),(-.217,-.068)],.122,.016,'Gunmetal',.004)
    for y,h in ((-.212,-.028),(-.184,-.019)):
        stud(.131,y,h,.0068)
    for j in range(3):
        a=j*pi*2/3
        rivet(P(.086+.025*cos(a),-.250,-.072+.025*sin(a)),(0,-1,0),.0042)
    dimring('GA plug recess',P(.086,-.257,-.072),(0,-1,0),.010,.0026,'Parker',16)
    rounded('GA socket',P(.100,.011,.005),(.058,.103,.083),.012,'Gunmetal',b=.003)
    for t in (-.023,.044):
        for k in (-.022,.031):stud(.13,t,k,.0042)
    box('GA data plate',P(.130,.010,.005),(.002,.054,.022),'Titanium',.0008)
    for j in range(3):box('GA data line',P(.1314,.007,.010-.005*j),(.001,.043-.007*j,.002),'Parker',0)
    tube('GA motor lead',[P(u,y,h) for u,y,h in ((.086,.058,-.072),(.088,.084,-.070),(.093,.102,-.058),
          (.097,.110,-.039),(.098,.104,-.016),(.098,.088,-.005),(.098,.06,-.002))],.006,'Rubber',10)
    tube('GA power return',[P(u,y,h) for u,y,h in ((.109,-.04,.027),(.111,-.079,.028),
         (.11,-.098,.034),(.105,-.111,.048),(.084,-.113,.069),(.071,-.115,.104))],.0058,'Rubber',10)
    axial('GA plug',.109,.027,-.061,-.037,.010,'Titanium',N=14)
    axial('GA plug lip',.109,.027,-.057,-.049,.012,'Parker',N=14)
    # Lower scalloped link housing and a dark hollow exit. These stay fixed.
    port=[(-.189,-.05),(-.039,-.05),(-.063,-.118),(-.106,-.153),(-.199,-.130)]
    cheek('GA link case',port,-.038,.094,'Parker',.005)
    cheek('GA access plate',[(-.177,-.076),(-.064,-.078),(-.092,-.124),(-.17,-.128)],
          .010,.004,'Gunmetal')
    box('GA chute rim',P(-.038,-.151,-.142),(.100,.105,.010),'Titanium',.002,(-14,0,0))
    box('GA chute dark',P(-.038,-.152,-.148),(.081,.085,.003),'Parker',.001,(-14,0,0))
    # Return over the aft body, with separate overlapping black links,
    # guide strips and a termination at the inboard face of the bench.
    def path(t):
        a=t*pi*.89-.18
        return P(.099*cos(a)+.007,.043+.038*sin(a),.027+.121*sin(a))
    def orient(t):
        a=t*pi*.89-.18
        return (0,-s*math.degrees(a),0)
    for j in range(20):
        t=j/19
        box('GA belt link',path(t),(.021,.085,.0168),'Parker' if j%4 else 'Gunmetal',.0016,orient(t))
        box('GA belt face',path(t)+basis(orient(t))@V((s*.0104,0,0)),(.002,.053,.006),'Titanium',.0007,orient(t))
    for k in (-1,1):
        tube('GA feed lip',[path(j/24)+V((0,k*.039,0)) for j in range(25)],.005,'Gunmetal',8)
    rounded('GA feed elbow',P(-.081,.039,.095),(.044,.082,.066),.009,'Parker')
    for k in (-1,1):stud(-.103,.039+k*.028,.094,.004)
    beam('GA feed return',P(-.081,.039,.1),P(-.075,.016,.185),.035,.064,'Gunmetal',.005)

    # All axial parts below share one true centre. The mounting fairing,
    # feed, motor and bearing above never follow the spinning cluster.
    part(hub,(x,-.307,z),root)
    shell('GA spindle',[(-.354,.072),(-.348,.075),(-.323,.075),(-.319,.078),(-.298,.078)],'Gunmetal',36)
    axial('GA centre',0,0,-.38,-.345,.018,'Parker',.021,16)
    # Rounded triangle loft with three open side windows, continuous inner
    # wall, rolled mouth and dark recessed face. Each side spans the two
    # neighbouring corners, with a small circular arc at the corner itself.
    def cross(t,y,d,r):
        j=math.floor(t)
        w=t-j
        a=pi/2+j*2*pi/3
        f=a+pi/3
        if w<.24:
            b=f-2*pi/3*(1-w/.24)
            return V((x+d*cos(a)+r*cos(b),y,z+d*sin(a)+r*sin(b)))
        u=(w-.24)/.76
        return V((x+d*((1-u)*cos(a)+u*cos(a+2*pi/3))+r*cos(f),y,
                  z+d*((1-u)*sin(a)+u*sin(a+2*pi/3))+r*sin(f)))
    knots=(0,.03,.06,.09,.12,.15,.18,.21,.24,.31,.48,.55,.69,.76,.93)
    def tri(y,d,r):return [cross(t+k,y,d,r) for k in range(3) for t in knots]
    rings('GA triangular carrier',[tri(y,.053,r) for y,r in [(-1.086,.027),(-1.084,.0295),(-1.058,.0295),(-1.053,.027)]],'Gunmetal')
    for j in range(3):
        a=pi/2+j*2*pi/3
        u,h=s*.053*cos(a),.053*sin(a)
        for n,t0,t1,r0,r1,m in [('GA trunnion',-.432,-.348,.024,.025,'Parker'),
            ('GA shoulder',-.447,-.425,.019,.024,'Titanium'),
            ('GA barrel',-1.036,-.443,.0174,.0194,'Gunmetal'),
            ('GA oxide',-1.054,-1.011,.018,.0179,'Burnt'),
            ('GA sleeve',-1.061,-1.035,.021,.020,'Titanium'),
            ('GA crown',-1.107,-1.082,.019,.020,'Burnt')]:
            axial(n,u,h,t0,t1,r0,m,r1,18,.0008)
        axial('GA bore',u,h,-1.1076,-1.105,.0125,'Blackout',N=18,edge=0)
        dimring('GA bore lip',P(u,-1.107,h),(0,-1,0),.014,.0014,'Gunmetal',18)
        rivet(P(-.032*s*cos(a),-1.086,-.032*sin(a)),(0,-1,0),.004,'Steel')
    # Knit the two skins along the four exposed edges of each vent.
    profile=[(-1.071,.053,.030),(-1.079,.053,.031),(-1.089,.054,.031),(-1.173,.063,.029),
             (-1.181,.064,.029),(-1.198,.067,.029),(-1.202,.067,.028),(-1.204,.067,.026)]
    nv=len(knots)*3
    length=len(profile)
    v=[];faces=[]
    for dr in (0,-.004):
        for y,d,r in profile:v.extend(tri(y,d,r+dr))
    def vid(i,j,k):return (i*length+j)*nv+k%nv
    for j in range(length):
        for k in range(nv):
            i=k%len(knots)
            lo,hi=knots.index(.55),knots.index(.69)
            for l in range(2):
                if j==length-1 or (j==2 and lo<=i<hi):continue
                a=(vid(l,j,k),vid(l,j,k+1),vid(l,j+1,k+1),vid(l,j+1,k))
                faces.append(a if l==0 else a[::-1])
            if j in (0,length-1) or j in (2,3) and lo<=i<hi:
                faces.append((vid(0,j,k),vid(1,j,k),vid(1,j,k+1),vid(0,j,k+1)))
            if j==2 and i in (lo,hi):
                faces.append((vid(0,j,k),vid(1,j,k),vid(1,j+1,k),vid(0,j+1,k)))
    mesh('GA vented bell',v,faces,'Gunmetal',True,.0008,closed=True)
    rings('GA muzzle rim',[tri(y,d,r) for y,d,r in [(-1.193,.066,.0296),(-1.199,.067,.0298),
          (-1.203,.067,.0288),(-1.205,.067,.0265),(-1.205,.067,.023),(-1.203,.067,.022)]],
          'Titanium',end=False)
    for key in (root,hub):
        COL[key].hide_render='--gau19' not in args or '--clean' in args

for s in (-1,1):gau19(s)
# Volume bounds for the emissive pass, with the origin on the mouth.
# This is a shader volume only. Do not render the proxy in the scene.
part('GauFlash',(0,0,1.23))
box('Pulse bounds',(0,-.32,1.23),(.32,.64,.32),'Parker',0)
COL['GauFlash'].hide_render=True
part('Cabin')
