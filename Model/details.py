# Access panels are lofted to the local skin, not flat patches.
def skin(y,z,s,ofs=0):
    w,a,b,q=interp(y,profile)
    return hull(y,math.degrees(acos(max(-.99999,min(.99999,spow((2*z-b-a)/(b-a),1/q))))),s,ofs)
def tail(y,z,s,ofs=0):
    w,c,h=interp(y,boomT)
    return V((s*(w*max(0,1-abs((z-c)/h)**(2/.87))**(.87/2)+ofs),y,z))
def hatch(n,fn,s,y,z,w,h,r,m='Panel',bolts=True):
    inset=n in ('Drive fastener','Drive sight housing','Powerplant latch') or fn is saddle_at
    r=min(r,w*.45,h*.45)
    T=[(y+sy*(w*.5-r)+r*cos(t),z+sz*(h*.5-r)+r*sin(t)) for j,(sy,sz) in enumerate([(1,1),(-1,1),(-1,-1),(1,-1)]) for t in span(j*pi*.5,(j+1)*pi*.5,4)]
    # A uniform conformal grid preserves surface normals at glancing angles.
    U=span(y-w/2+r,y+w/2-r,10)
    U=[y-w/2+r-r*cos(t) for t in span(0,pi/2,4)[:-1]]+U+[y+w/2-r+r*sin(t) for t in span(0,pi/2,4)[1:]]
    def platePoint(u,v):
        f=max(abs(u-y)-w/2+r,0)
        return fn(u,z+(h*.5-r+sqrt(max(0,r*r-f*f)))*v,s,.00128 if inset else .0036)
    P=[platePoint(u,1) for u in U]+[platePoint(U[-1],k) for k in span(1,-1,8)[1:-1]]+[platePoint(u,-1) for u in reversed(U)]+[platePoint(U[0],k) for k in span(-1,1,8)[1:-1]]
    tube(n+' gasket',P,.0021,'Rubber',5,True)
    patch(n,platePoint,U,span(-1,1,8),m,s<0,.002 if n=='Drive sight housing' or fn is saddle_at else 0)
    if bolts:
        for a in (-1,1):
            for b in (-1,1):
                p=fn(y+a*(w*.5-r*.69),z+b*(h*.5-r*.69),s,.00148 if inset else .005)
                rivet(p,(s,0,0),.0044,'Gunmetal')
def shellstrip(s,y0,z0,y1,z1,n):
    YZ=[(y0+(y1-y0)*k,z0+(z1-z0)*k) for k in span(0,1,n)]
    tube('Skin joint',[skin(y,z,s,.0013) for y,z in YZ],.0022,'Seal',8)
    for y,z in YZ[1:-1]:rivet(skin(y+.011,z-.002,s,.003),(s,0,0),.0043)
part('Head')
# Open centre for the fixed radar spindle.
for k in range(6):
    a=rad(11+60*k);u=V((cos(a),sin(a),0));w=V((-sin(a),cos(a),0))
    p=lambda r,c,z:hub+u*r+w*c+V((0,0,z))
    for r in (.176,.301):
        rod('Retainer bolt',p(r,0,.048),p(r,0,.063),.018,'Steel',6)
        rod('Grip pin',p(r,0,.064),p(r,0,.069),.009,'Parker',8)
    for r in (.342,.394):
        rod('Hydraulic cuff',p(r,0,0),p(r+.041,0,0),.046,'Gunmetal',12,.043,.002)
    for r,t,z in [(.157,-.085,-.170),(.291,-.089,-.018)]:
        oval('Pitch rod eye',p(r,t,z),(.018,.018,.018),'Gunmetal',9,6)
    rod('Damper body',p(.212,.079,-.025),p(.314,.069,-.026),.018,'Parker',10)
    rod('Damper',p(.126,.023,-.018),p(.245,.077,-.024),.011,'Steel',8)
    rod('Damper eye',p(.31,.07,-.026),p(.3,.013,-.012),.011,'Steel',8)
part('Mast')
for k in range(3):
    u=V((cos(k*2*pi/3),sin(k*2*pi/3),0))
    rod('Servo rod',.17*u+Z*2.409,.146*u+Z*2.617,.014,'Steel',9)
    rod('Servo actuator',.17*u+Z*2.36,.159*u+Z*2.551,.029,'Gunmetal',9)
part('Engine')
# Recessed inspection panels and cowl divisions
for s in (-1,1):
    side='L' if s>0 else 'R'
    part('Cover'+side)
    hatch('Inspection door',skin,s,.673,1.703,.191,.152,.028,'Carbon')
    hatch('Service door',skin,s,.974,1.679,.218,.184,.033,'Carbon')
    hatch('Powerplant latch',skin,s,.676,1.551,.091,.05,.011,'Gunmetal',False)
    shellstrip(s,.549,.829,.546,2.019,24)
    shellstrip(s,.55,1.389,1.754,1.326,31)
    shellstrip(s,.891,.564,.852,1.887,27)
    shellstrip(s,1.237,1.353,1.218,1.679,8)
    shellstrip(s,1.534,1.338,1.54,1.484,4)
    # Lower cowling seam rolls below the fuselage and meets its mirror part.
    tube('Lower closure',[hull(.891,a,s,.0013) for a in span(151.5,180,14)],.002,'Seal',8)
    for a in span(154,178,6):rivet(hull(.901,a,s,.002),(s*sin(rad(a)),0,cos(rad(a))),.0035,'Parker')
    for y in span(.921,1.728,19):
        rivet(skin(y,1.381-.058*(y-.88),s,.003),(s,0,.08),.0038,'Parker')
    for z in (1.087,1.384):
        a=skin(.879,z,s,.008)
        rod('Hinge',a-V((0,.041,0)),a+V((0,.035,0)),.0096,'Gunmetal',9)
        rod('Hinge pin',a-V((0,.012,0)),a+V((0,.012,0)),.011,'Titanium',9)
    hatch('Inspection latch',skin,s,.649,1.025,.103,.102,.009,'Gunmetal',False)
    for y,z in ((.649,1.023),(.968,1.48)):
        a=skin(y,z,s,.004)
        u=V((s,-.043,.011))
        rod('Cap',a-.009*u,a+.005*u,.041,'Parker',22)
        dimring('Cap bead',a+.006*u,u,.036,.0026,'Gunmetal',18)
        box('Cap key',a+.0068*u,(.005,.024,.004),'Titanium',.001,(13,0,0))
        if y<.8:
            p=a+.004*u
            rod('Latch dog',p,p+V((s*.016,-.016,-.021)),.007,'Titanium',6)
            dimring('Retaining bail',p+V((s*.021,-.016,-.042)),u,.021,.0021,'Titanium',16)
    label('jet',skin(1.103,1.249,s,.006),(0,s,0),Z,.0145,bend=lambda a:skin(a.y,a.z,s,.006),nx=7,ny=2)
    for j in range(4):
        y=.622+.031*j
        tube('Engine slot',[skin(y-.013,1.668,s,.0072),skin(y+.003,1.719,s,.0072)],.005,'Gunmetal',6)
    part('Cowl')
    if s>0:
        for y in (.294,1.166):
            tube('Cowl seam',cowlLoop(y,0,-.0008),.0015,'Seal',6,True)
    for y in (.303,1.156):
        for z in span(2.201,interp(y,cowl)[2]-.054,5):
            rivet(cow(y,z,s,.00025),(s,0,0),.0032,'Gunmetal',6)
    hatch('Drive sight housing',cowlHatch,s,1.122,2.353,.119,.079,.009,'Panel',False)
    part('Boom')
    # linear seams, inspection holes, station rings and lettering
    for y in (2.544,2.82,3.415,4.312,4.773):
        part('Saddle' if y<2.567 else 'Boom')
        w,c,h=interp(y,boomT)
        arr=[(s*(w+.0015)*spow(sin(a),.87),y,c+(h+.0015)*spow(cos(a),.87)) for a in span(0,pi,24)]
        tube('Tailcone station',arr,.0017,'Seal',8)
        for a in span(.18,2.94,9):
            if y>4.75:
                # Sink the short shank into the actual elliptical wall at its
                # own station. The skin slopes downward between panel rows.
                w2,c2,h2=interp(y+.008,boomT)
                p=V((s*w2*spow(sin(a),.87),y+.008,c2+h2*spow(cos(a),.87)))
                normal=V((s*sin(a),0,cos(a)))
                rod('Collar stud',p-.0018*normal,p+.00095*normal,.0031,'Parker',7,.0026)
            else:rivet((s*(w+.001)*spow(sin(a),.87),y+.008,c+(h+.001)*spow(cos(a),.87)),(s*sin(a),0,cos(a)),.0032,'Parker')
    def axisZ(y):return interp(y,boomT)[1]
    tube('Lower tail joint',[tail(y,axisZ(y)-.086,s,.002) for y in span(2.575,4.792,37)],.0019,'Seal',8)
    label('army',(0,3.203,axisZ(3.203)+.008),(0,s,0),Z,.134,w=1.016,bend=lambda v:tail(v.y,v.z+axisZ(v.y)-axisZ(3.203),s,.003),nx=43,ny=9)
    part('Saddle')
    filletSkin=saddle_at
    hatch('Rotor drive hatch',filletSkin,s,1.71,1.965,.174,.116,.017,'Carbon')
    hatch('Detail panel',filletSkin,s,2.147,1.806,.242,.088,.026,'Carbon',False)
    hatch('Circular panel',filletSkin,s,1.028,2.048,.119,.119,.058,'Panel',False)
    hatch('Tail sight',filletSkin,s,2.404,1.831,.083,.083,.04,'Carbon',False)
    part('Boom')
    if s>0:hatch('Drive fastener',tail,s,4.57,axisZ(4.57),.165,.057,.006,'Carbon')
    part('Post'+side)
    # Airframe rails, grips, canopy and reinforcing strips
    for a in span(46,116,13):rivet(hull(crow(a)+.048,a,s,.005),(s,0,0),.0048)
    part('Bow'+side)
    for a in span(43,116,14):rivet(pillar(a,.736,s,.001),(s*sin(rad(a)),-.35,cos(rad(a))),.0048,'Gunmetal',6)
    part('Keel')
    for y in span(-1.231,-.525,11):rivet(hull(y,123,s,.008),(s,0,-.33),.0056)
    part('Post'+side)
    for a in (59,111):
        p=hull(crow(a)+.016,a,s,.012)
        beam('Door hinge leaf',p,p+V((-.027*s,.052,0)),.019,.043,'Parker',.002)
        rod('Door hinge',p-.044*Z,p+.044*Z,.013,'Titanium',10)
        rod('Door pin',p-.051*Z,p+.053*Z,.006,'Steel',9)
    part('Cabin')
    rootGrip=roofbow(0,39*s,-.022)+V((-.040*s,.205,.018))
    beam('Hand rail mount',rootGrip,(s*.435,-.654,2.013),.022,.022,'Parker',.003)
    tube('Grab handle',[(s*.435,-.654,2.013),(s*.435,-.393,2.013),(s*.435,-.339,2.052),(s*.453,-.298,2.123)],.015,'Gunmetal',12)
    beam('Handle bracket',(s*.435,-.635,2.020),pillar(32,.775,s,-.024),.022,.023,'Gunmetal',.003)
    part('Bow'+side)
    for a in span(4,127,33):rivet(pillar(a,.19,s,.001),(s*sin(rad(a)),-.3,cos(rad(a))),.0042,'Titanium',6)
    for a in (62,103):
        p=pillar(a,.67,s,.002)
        n=V((s*sin(rad(a)),-.46,cos(rad(a)))).normalized()
        f=V((1,0,0)).rotation_difference(n)
        box('Door striker',p+n*.004,(.018,.071,.061),'Gunmetal',.004,f)
        box('Striker insert',p+n*.012,(.01,.037,.032),'Titanium',.002,f)
    p=pillar(114,.57,s,.001)
    pa=V((s*.04,.001,-.053))
    tube('Release loop',[p,p+pa*.57,p+pa+V((0,-.011,0)),p+pa*1.1+V((0,.007,-.008)),p+pa+V((0,.021,0)),p+V((0,.015,0))],.003,'Titanium',7)
    for y in span(-1.932,-1.511,11):
        w,lo,hi,q=interp(y,profile)
        aa=math.degrees(acos(spow((3.164-lo-hi)/(hi-lo),1/q)))
        rivet(hull(y,aa,s,.009),(s,-.3,.17),.0048,'Titanium',6)
    # plank end doubler and station cabling
    part('Pylon'+side)
    box('Plank doubler',(s*1.498,-.062,.917),(.08,.326,.019),'Titanium',.005)
    for j in range(9):
        y=-.194+j*.032
        rivet((s*1.543,y,.927),Z,.006)
    for u in (-1,1):
        beam('Pylon rib',(s*.754,u*.135-.073,.914),(s*1.469,u*.135-.073,.914),.028,.037,'Parker')
    tube('Station cable',[(s*.678,.124,.944),(s*.841,.123,.907),(s*1.268,.119,.919),(s*1.319,.129,.843),(s*1.404,.147,.835)],.01,'Rubber',9)


    part('Skid'+side)
    x=s*track
    for y in (-1.252,-.284,.061,.176):
        tube('Tie-down ring',[(x,y-.027,.084),(x,y-.023,.098),(x,y-.016,.105),(x,y+.016,.105),(x,y+.023,.098),(x,y+.027,.084)],.004,'Parker',7)
    for y in (-1.023,.51):
        for off in (-.087,.087):
            rod('Band',(x,y+off-.008,.055),(x,y+off+.008,.055),.052,'Gunmetal',16)
            rivet((x+s*.051,y+off,.058),(s,0,0),.008)
        box('Skid shoe',(x,y,.011),(.066,.277,.022),'Parker',.006)
        box('Wear strip',(x,y,.0025),(.044,.272,.005),'Titanium',.002)
    rod('End plug',(x,.664,.048),(x,.671,.048),.041,'Parker',16)
    rod('Toe cap',(x,-2.017,.154),(x,-1.997,.143),.042,'Parker',18,b=.002)
    rod('Toe disk',(x,-2.017,.154),(x,-2.019,.155),.035,'Gunmetal',18)
part('Saddle')
for y,h in [(1.535,.118),(2.751,.061)]:
    part('Saddle' if y<2.567 else 'Boom')
    w,c,z=interp(y,boomT)
    poly('Antenna blade',[(y-.085,c+z-.012),(y-.006,c+z+h),(y+.026,c+z+h),(y+.047,c+z-.02)],0,.001,.015,'Parker',.004)
part('Saddle')
rod('Aerial foot',(0,2.089,2.035),(0,2.089,2.119),.034,'Parker',12,.024)
rod('VHF aerial',(0,2.089,2.108),(0,2.124,2.345),.012,'Gunmetal',10,.008)
for s in (-1,1):
    beam('Aerial vane',(-.169,2.124+s*.175,2.345),(.169,2.124-s*.175,2.345),.021,.007,'Gunmetal',.001)
rod('Aerial junction',(0,2.124,2.337),(0,2.124,2.355),.021,'Parker',10)
part('Engine')
for y,r,t,m in [(1.797,.195,.008,'Gunmetal'),(1.828,.184,.006,'Parker'),(1.936,.171,.003,'Burnt')]:
    dimring('Heat shield ring',(0,y,jetZ),(0,1,0),r,t,m,30)
for j in range(20):
    a=j*pi*.1
    rivet((.182*sin(a),1.825,jetZ+.182*cos(a)),(sin(a),0,cos(a)),.0065)
part('Keel')
for y,w in [(-.358,.092),(.276,.132)]:
    box('Belly access',(0,y,.544),(.39,w*1.86,.043),'Gunmetal',.013)


# short antenna clear of skid and cargo envelope
poly('Ventral aerial',[(.56,.572),(.599,.305),(.647,.283),(.717,.602)],0,.071,.022,'Gunmetal',.006)
part('Nose')
label('fin',(0,mask(0,1.219).y-.002,1.219),(1,0,0),Z,.024)
for y in span(-1.873,-.406,23):
    p=hull(y,0,1,.008)
    rivet(p,(0,-.18,1),.0041,'Titanium',6)
part('Gimbal')
dimring('Sensor lock',(0,ct,.58),Z,.116,.003,'Parker',28)
for j in range(10):
    a=j*pi/5
    rivet((.119*sin(a),ct+.119*cos(a),.564),(sin(a),cos(a),0),.0037,'Titanium',6)
part('OpticalBall')
for j in range(8):
    a=j*pi/4
    rivet((.064*sin(a),ct-.081,ch+.064*cos(a)),(0,-1,0),.0023,'Titanium',6)
part('Cabin')
