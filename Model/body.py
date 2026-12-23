# Lofted clamshell. Position is measured aft of the rotor mast.
def hermite(x,T):
    if x<=T[0][0]:return T[0][1:]
    if x>=T[-1][0]:return T[-1][1:]
    j=1
    while T[j][0]<x:j+=1
    A,B,J,K=T[max(0,j-2)],T[j-1],T[j],T[min(len(T)-1,j+1)]
    dx=J[0]-B[0];t=(x-B[0])/dx
    return tuple((1-t)**2*((1+2*t)*a+t*dx*(c-f)/(J[0]-A[0]))+t*t*((3-2*t)*c+(t-1)*dx*(g-a)/(K[0]-B[0])) for f,a,c,g in zip(A[1:],B[1:],J[1:],K[1:]))
def interp(x,T):
    q=hermite(x,T)
    if T is profile and x>.515:
        w,lo,hi,exp=q
        xt=hermite(x,splitWidth)[0]
        scale=min(1,max(0,(x-.515)/.212))
        scale=scale**2*(3-2*scale)
        L=max(0,1-abs(xt/w)**(2/exp))**(exp/2)
        cap=lo+2*(splitHeight(x)-lo)/(1+L)
        hi=hi*(1-scale)+cap*scale
        return w,lo,hi,exp
    return q
def spow(x,p):return math.copysign(abs(x)**p,x)
profile=[
    (-2.032,.002,1.22,1.224,.994),(-2.026,.096,1.098,1.343,.989),(-2.006,.177,.978,1.457,.968),
    (-1.968,.259,.873,1.567,.966),(-1.907,.346,.797,1.678,.937),(-1.814,.437,.732,1.796,.91),
    (-1.666,.539,.689,1.925,.872),(-1.488,.614,.634,2.04,.823),(-1.29,.677,.593,2.134,.805),
    (-1.065,.709,.56,2.202,.779),(-.832,.731,.53,2.234,.742),(-.53,.751,.497,2.251,.687),
    (-.288,.752,.483,2.245,.651),(.042,.748,.475,2.194,.649),(.324,.741,.48,2.138,.662),
    (.608,.692,.496,2.078,.716),(.839,.626,.531,2.03,.739),(1.118,.547,.591,1.952,.821),
    (1.381,.463,.67,1.864,.854),(1.544,.393,.736,1.739,.864),(1.67,.318,.817,1.622,.909),
    (1.75,.275,.87,1.498,.896),(1.794,.241,.909,1.373,.963),(1.819,.197,.9,1.296,1.)]
radome=profile[0][0]
def crownDrop(y,a):
    # One longitudinal curve across the entire windshield, roof and mast
    # seat. Use absolute ordinates so the centre strap has the same tangent.
    if y<=-1.907 or y>=.324 or abs(a)>=78:return 0
    top=hermite(y,[(-1.968,1.567),(-1.907,1.678),(-1.814,1.798),
               (-1.666,1.938),(-1.488,2.061),(-1.29,2.156),
               (-1.065,2.218),(-.832,2.246),(-.63,2.25),
               (-.46,2.241),(-.288,2.225),(.042,2.194),
               (.324,2.138),(.608,2.078)])[0]
    f=max(0,1-(abs(a)/78)**2)
    shoulder=sin(rad(a))**2 * f**2
    weight=max(0,min(1,(y+1.83)/.76,(.15-y)/.67))
    # Full forecrown with a single tangent into the mast fairing. Keep
    # the horizontal windshield frame and the lower chin glazing fixed.
    return (hermite(y,profile)[2]-top)*f*f + .051*shoulder*weight*weight*(3-2*weight)
def hull(y,a,s=1,off=0):
    w,lo,hi,q=interp(y,profile)
    return V((s*(w+off)*spow(sin(rad(a)),q),y,(hi+lo)*.5+((hi-lo)*.5+off)*spow(cos(rad(a)),q)-crownDrop(y,a)))
def edge(a):
    return interp(a,[(0,-.318),(12,-.338),(23,-.421),(32,-.642),(38,-.824),(41,-.912),(45,-1.024),(49,-1.124),(54,-1.213),(58,-1.277),(69,-1.419),(81,-1.504),(99,-1.53),(111,-1.543),(117,-1.514),(121,-1.491),(123,-1.45),(126,-1.416),(135,-1.391),(145,-1.33),(159,-1.263),(180,-1.218)])[0]
def pillar(a,u,s,raiseBy=0):
    w=interp(a,[(0,.018,.023),(19,.021,.027),(32,.026,.042),(42,.049,.063),(48,.063,.075),(62,.059,.07),(78,.051,.076),(98,.049,.074),(113,.055,.077),(121,.051,.084),(137,.035,.054),(144,.025,.031)])
    drift=(-w[0]*(1-u)+w[1]*u) * (1 if a>10 else .68+.032*a)
    return hull(edge(a)+drift,a,s,.003+.0022*sin(pi*u)+raiseBy)
def chinAngle(u):
    return interp(u,[(0,179.82),(.285,179.76),(.448,174),(.582,164),(.696,154),(.81,143.5),(.906,135),(1,122)])[0]
def chinGlass(u,t,s,d=0):
    a=83+(chinAngle(u)-83)*t
    return hull(radome+(edge(a)-radome)*u,a,s,d)
def chinBase(u,t,s,d=0):
    a=chinAngle(u)+(180-chinAngle(u))*t
    return hull(radome+(edge(a)-radome)*u,a,s,d)
# Solve side-view coordinates against the tilted and tapered skin. The two door
# edges are straight in elevation, even where the shell changes section rapidly.
from functools import lru_cache
@lru_cache(None)
def crow(a):
    if a<63:return interp(a,[(0,-.169),(22,-.284),(33,-.468),(39,-.614),(41,-.661),(43,-.670),(44,-.60),(45.5,-.550),(48,-.507),(51,-.488),(54,-.484),(58,-.499),(63,crow(63)),(64,crow(64))])[0]
    y=-.498
    for i in range(7):
        z=hull(y,a).z
        y=-.498+.468*(z-1.939)-.208*min(1,max(0,(1.105-z)/.219))**2.36
    return y
@lru_cache(None)
def bridge(a):
    if a<41:return interp(a,[(0,.004),(27,-.083),(37,-.185),(41,bridge(41)),(42,bridge(42))])[0]
    y=-.197
    for i in range(7):
        z=hull(y,a).z
        y=-.198+.434*(z-2.089)
    return y
def aft(a):
    return interp(a,[(0,.261),(33,.348),(47,.398),(58,.469),(71,.508),(85,.536),(99,.531),(118,.502),(124,.49),(144,.48),(180,.446)])[0]
# A stiffened shelf separates the removable turbine lower cowling from the tail saddle.
breakLine=[(.23,2.177),(.384,2.084),(.583,2.014),(.856,1.893),(1.119,1.743),(1.477,1.529),(1.695,1.393),(1.819,1.298),(1.859,1.274)]
splitWidth=[(.37,.376),(.511,.421),(.607,.439),(.713,.402),(.847,.367),(1.005,.33),(1.197,.279),(1.344,.236),(1.516,.163),(1.668,.101),(1.778,.05),(1.819,.028),(1.859,.0027)]
def splitHeight(y):return interp(y,breakLine)[0]
# Round the return into the slim aft jamb. The upper glass follows the
# opening instead of leaving a wedge of sheet metal over the front seat.
def browAngle(t):
    # Follow the front bow into the short, nearly level crown, then
    # continue into the aft radius formed in the post itself.
    return 43+6.5*(1-t)**2.15
def brow(t,v,s,off=0):
    a=41+v*(browAngle(t)-41) if v>0 else 41*(1+v)
    u=t*t*(2-t)
    f=edge(a)+.047*max(0,v)**2
    return hull(f+(crow(a)-f)*u,a,s,off)
def outer(n,first,last,a0,a1,m,steps=(12,14),shell=.017,off=0):
    def surf(u,a):
        av=first(a) if callable(first) else first;bv=last(a) if callable(last) else last
        v=hull(av+(bv-av)*u,a,s,off)
        if n=='Aft fuselage':v.z=min(v.z,splitHeight(v.y)+.002)
        return v
    return patch(n,surf,span(0,1,steps[0]),span(a0,a1,steps[1]),m,s>0,shell)
for s in (-1,1):
    side='L' if s>0 else 'R'
    part('Nose', (0,-1.08,1.25),'Cabin')
    # Keep the canopy graphic origin fixed for the angular projection of the crack mask.
    part('Bow'+side,(0,-1.08,1.25),'Nose')
    # Front navigation glazing, lower chin windows and the central mask
    outer('Windscreen.'+side,radome,edge,0,83,'Acrylic',(48,31),0)
    Uchin=span(0,1,48)
    patch('Chin glazing.'+side,lambda u,v:chinGlass(u,v,s),Uchin,span(0,1,34),'Acrylic',s>0)
    part('Keel',(0,-.46,.62),'Cabin')
    patch('Belly fairing',lambda u,v:chinBase(u,v,s),Uchin,span(0,1,15),'Carbon',s>0,.016)
    tube('Laminated seal',[chinBase(u,0,s,.004) for u in span(.448,1,37)],.010,'Parker',9)
    part('Bow'+side)
    # A stamped windshield pillar with a wide formed flange, two rebates and an interior return.
    A=span(0,129.5,65)
    patch('Windshield flange',lambda u,a:pillar(a,u,s),[0,.048,.26,.5,.78,.952,1],A,'Parker',s>0,.021,.0015)
    patch('Windshield return',lambda u,a:pillar(a,u,s,-.021),[.14,.2,.55,.91,.97],A,'Parker',s<0,.018,.0013)
    patch('Polished windscreen reveal',lambda u,a:pillar(a,u,s,.0018),[.074,.116,.204],A,'Titanium',s>0,.002)
    tube('Glazing fillet',[pillar(a,.006,s,-.0008) for a in A],.003,'Parker',8)
    tube('Inner channel',[pillar(a,.667,s,-.039) for a in span(30,122,28)],.009,'Rubber',7)
    tube('Windshield weatherstrip',[pillar(a,.006,s,-.007) for a in A],.008,'Rubber',8)
    tube('Door return',[pillar(a,.91,s,-.011) for a in A],.011,'Parker',9)
    # The edge of the chin window curls forward into the nose shell.
    patch('Lower bow',lambda u,v:chinBase(u,v,s,.004),span(.456,1,36),[0,.025,.055,.085],'Gunmetal',s>0,.008,.001)
    part('Cabin')
    patch('Front roof',lambda t,v:brow(t,v,s),span(0,1,28),span(-1,0,41)+span(0,1,22)[1:],'Carbon',s>0,.017)
    outer('Upper sill',crow,bridge,0,41,'Carbon',(11,41))
    part('Post'+side,(s*.701,-.672,1.367),'Cabin')
    outer('B post',crow,bridge,41,123,'Carbon',(12,70),.037)
    part('Keel')
    outer('Longeron',edge,bridge,123,180,'Carbon',(31,28),.032)
    part('Cabin')
    outer('Cabin crown',bridge,aft,0,44.5,'Carbon',(12,10))
    part('Keel')
    outer('Aft sill',bridge,aft,123.5,180,'Panel',(12,14),.038)
    for tag,f1,f2,a1,a2,r in [('Front',lambda a:edge(a)+.047,crow,browAngle(0),123,.012),('Rear',bridge,aft,44.5,123.5,.011)]:
        # A seal terminates at its supporting rail, even when a panel comes off.
        A=[hull(f1(a),a,s) for a in span(a1,a2,42)]
        B=[hull(y,a2,s) for y in span(f1(a2),f2(a2),10)]
        E=[hull(f2(a),a,s) for a in span(a2,browAngle(1) if tag=='Front' else a1,64)]
        H=[brow(t,1,s) for t in span(1,0,28)] if tag=='Front' else [hull(y,a1,s) for y in span(f2(a1),f1(a1),8)]
        for section,line in [('Bow'+side if tag=='Front' else 'Post'+side,A),('Keel',B),('Post'+side if tag=='Front' else 'Cover'+side,E),('Cabin',H)]:
            if section.startswith('Cover') and section not in PARTS:
                part('Engine',(0,1.13,1.48),'Cabin')
                part(section,(s*.477,.963,1.27),'Engine')
            part(section)
            tube(tag+' entry lip',line,r,'Gunmetal',10)
            tube(tag+' seal',[p+V((-s*.024,0,0)) for p in line],.009,'Rubber',7)
    part('Cover'+side)
    outer('Aft fuselage',aft,1.819,0,180,'Carbon',(82,72),.019)
    tube('Fire shutter',[hull(aft(a)+.065,a,s,.001) for a in span(16,159,30)],.007,'Gunmetal',7)
part('Nose')
def front(x,z):
    lo=radome;hi=-.92
    for _ in range(22):
        mid=(hi+lo)*.5
        w,b,t,q=interp(mid,profile)
        if abs(x/w)**(2/q)+abs((z-(b+t)/2)*2/(t-b))**(2/q)>1:lo=mid
        else:hi=mid
    return (hi+lo)/2
def mask(u,z):
    w=interp(z,[(.682,.14),(.728,.151),(.875,.153),(1.082,.15),(1.344,.151),(1.535,.149),(1.583,.151),(1.608,.149)])[0]
    x=w*u;return V((x,front(x,z)-.024-.008*(1-abs(u)**3),z))
# The fresh air intake is an aperture in the alloy skin with a rolled inward edge.
portZ=1.423;portR=.071
# Continuous stamped panel. A concentric loop transitions from the square grid
# to the round inlet without face splits or coplanar cover plates.
nPlate=24
zPlate=span(.683,portZ-.101,25)[:-1]+span(portZ-.101,portZ+.101,16)[:-1]+span(portZ+.101,1.602,7)
vv=[];ff=[];idx={}
def shellVertex(i,j):
    if (i,j) not in idx:
        idx[i,j]=len(vv)
        vv.append(mask(i/12-1,zPlate[j]))
    return idx[i,j]
for i in range(nPlate):
    for j in range(len(zPlate)-1):
        if i in range(4,20) and j in range(25,41):continue
        ff.append([shellVertex(i,j),shellVertex(i+1,j),shellVertex(i+1,j+1),shellVertex(i,j+1)])
ring=[idx[i,25] for i in range(4,20)]+[idx[20,j] for j in range(25,41)]+[idx[i,41] for i in range(20,4,-1)]+[idx[4,j] for j in range(41,25,-1)]
for f,r in [(.29,portR+.009),(.65,portR+.005),(1,portR)]:
    iring=[]
    for i,j in enumerate(ring):
        d=vv[j];a=-pi*.75+i*pi/32
        z=portZ+r*sin(a)
        x=(1-f)*d.x+f*r*cos(a);z=(1-f)*d.z+f*z
        iring.append(len(vv))
        vv.append(mask(x/mask(1,z).x,z))
    ff.extend([(ring[i-1],ring[i],iring[i],iring[i-1]) for i in range(64)])
    ring=iring
mesh('Nose avionics cover',vv,ff,'Gunmetal',True,0,.009)
def annulus(a,t):
    c=cos(a);s=sin(a)
    b=min(.094/max(abs(s),.00001),.151/max(abs(c),.00001))
    z=portZ+s*(b*(1-t)+portR*t)
    w=abs(mask(1,z).x)
    x=(w*b/.151*(1-t)+portR*t)*c
    return mask(x/w,z)
def windlip(a,t):
    r=portR-.009*sin(min(t*3,1)*pi/2)
    return annulus(a,1)+V(((r-portR)*cos(a),t*.034,(r-portR)*sin(a)))
patch('Intake return',windlip,span(0,pi*2,40),[0,.034,.083,.18,.35,.7,1],'Titanium',False,.003)
tube('Intake bead',[annulus(a,1) for a in span(0,2*pi,40)[:-1]],.0033,'Gunmetal',7,True)
def ventBack(r,a):
    z=portZ+r*sin(a)
    return mask((r*cos(a))/mask(1,z).x,z)+V((0,.0205,0))
portMat=material('Vent recess',(11,12,11),.015,.82)
portMat.node_tree.nodes.get('Principled BSDF').inputs['Specular IOR Level'].default_value=.042
rings('Vent well',[[ventBack(r,a) for a in span(0,pi*2,48)[:-1]] for r in [.068,.049,.031,.016,.0001]],'Vent recess',False)
for v in [i*.009 for i in range(-6,7)]:
    half=sqrt(.063**2-v**2)
    tube('Vent mesh',[ventBack(math.hypot(x,v),atan2(v,x))-V((0,.001,0)) for x in span(-half,half,6)],.00065,'Dark',5)

# Interior skin behind the center fairing and a continuous inside lower rail.
def backing(u,z):
    v=mask(u,z)
    return v+V((u*.012,.061,z*.0001))
patch('Nose liner',backing,span(-1,1,19),span(.713,1.589,28),'Parker',True,.024,.003)
tube('Nose header',[backing(u,1.576) for u in span(-1,1,21)],.015,'Rubber',10)
for s in (-1,1):
    part('Bow'+('L' if s>0 else 'R'))
    def transom(y,z):
        w,lo,hi,q=interp(y,profile)
        return hull(y,math.degrees(acos(spow((z-(lo+hi)/2)*2/(hi-lo),1/q))),s,.007)
    def crossbar(u,z):
        y0=front(.137,z)
        a=83
        for j in range(4):
            w,b,h,q=interp(edge(a),profile)
            a=math.degrees(acos(spow((2*z-h-b)/(h-b),1/q)))
        return transom(y0+(edge(a)-y0)*u,z)
    patch('Canopy crossbar',crossbar,span(0,1,36),span(1.562,1.601,4),'Titanium',s<0,.009,.0017)
    tube('Header caulk',[crossbar(u,1.601) for u in span(0,1,39)],.004,'Rubber',7)
    inner=[crossbar(u,1.582) + V((-s*(.004+.012*u),.024*(1-u),0)) for u in span(0,1,50)]
    p=inner[-1]
    rod('Rail receiver',p-V((0,.046,0)),p+V((0,.018,0)),.0189,'Parker',14,.0214,.002)
    rod('Rail end socket',p+V((0,.016,0)),p+V((s*.014,.023,0)),.018,'Gunmetal',12,.013,.002)
    dimring('Rail clip',p-V((0,.038,0)),(0,1,0),.019,.002,'Titanium',14)
    tube('Glare rail',inner,.0138,'Parker',12)
    tube('Glare rail packing',[p+V((0,.003,.012)) for p in inner],.0035,'Rubber',6)
    for u in span(.08,.96,14):
        p=inner[int(50*u)];n=V((-s*u,1-u,0)).normalized()
        rod('Flush fastener',p+n*.011,p+n*.0145,.0039,'Gunmetal',7)
    part('Nose')
    tube('Blister strip',[mask(s,z) for z in span(.704,1.594,29)],.004,'Parker',7)
    for z in span(.727,1.558,12):
        x,y,z=mask(.939*s,z);rod('Fastener',(x,y+.004,z),(x,y-.002,z),.005,'Titanium',7)
# A narrow central extrusion composed of a curved outer strap and an inner backing channel.
def spine(u,y):
    w,b,h,p=interp(y,profile)
    x=.021*u
    return V((x,y,(b+h)/2+((h-b)*.5+.007)*(1-abs(x/w)**(2/p))**(p/2)-crownDrop(y,0)))
patch('Spine strap',spine,span(-1,1,6),span(-1.967,-.285,65),'Titanium',False,.014,.0014)
tube('Inside bow',[hull(y,0,1,-.006)+V((0,.014,0)) for y in span(-1.966,-.316,46)],.013,'Rubber',10)
for s in (-1,1):
    tube('Bow bead',[hull(y,0,1,-.003)+V((s*.015,0,0)) for y in span(-1.963,-.327,37)],.0034,'Gunmetal',7)
# The head bow ties the windscreen to both door jambs beneath a narrow outer strap.
# Run the outer and inner profiles through a shared station to avoid ridges along the roof.
def roofbow(u,a,delta=0):
    y=-1.009+.112*(abs(a)/43)**2+.016*u
    return hull(y,abs(a),1 if a>=0 else -1,delta)
patch('Canopy head bow',lambda u,a:roofbow(u,a,.0025),[-1,-.92,0,.92,1],span(-41.65,41.65,66),'Titanium',True,.010,.0012)
patch('Canopy head bow return',lambda u,a:roofbow(u,a,-.007),[-1.19,-1,0,1,1.19],span(-41.65,41.65,59),'Parker',False,.018,.0015)
for q in (-1,1):
    tube('Arch seal',[roofbow(q*1.06,a,-.003) for a in span(-41,41,53)],.0044,'Parker',7)
    for a in span(4,38,7):rivet(roofbow(0,q*a,.006),(q*sin(rad(a)),0,cos(rad(a))),.0038,'Gunmetal',6)
    p=roofbow(0,39*q,-.022)
    t=pillar(41,.67,q,-.025)
    beam('Gusset',p,t,.033,.020,'Gunmetal',.003)
    rod('Bow anchor',p-V((.017*q,0,.026)),p+V((.004*q,0,.005)),.014,'Parker',10)
    # flexible support and anti-glare insert below the upper glazing
    tube('Top brace',[p+V((0,0,.005)),p+V((-.009*q,-.003,-.031)),p+V((-.016*q,.033,-.024)),p+V((-.040*q,.205,.018)),pillar(32,.775,q,-.024)],.009,'Parker',9)
    rod('Pivot',p-V((.014*q,0,.031)),p+V((.014*q,0,-.031)),.013,'Gunmetal',9)
cross=roofbow(0,0,-.017)
box('Bow bridge',cross,(.057,.067,.031),'Parker',.005,(8,0,0))
for s in (-1,1):rivet(cross+V((s*.018,0,-.015)),(0,0,-1),.005,'Steel')
dimring('Inside collar',(0,-1.932,1.42),(0,1,-.22),.049,.007,'Gunmetal',24)
rod('Cabin air nozzle',(0,-1.981,1.421),(0,-1.924,1.419),.047,'Parker',24,.042,.003)
rod('Nozzle throat',(0,-1.926,1.419),(0,-1.918,1.419),.034,'Dark',24)
tube('Nose joint',[mask(u,1.062) for u in span(-1,1,22)],.0024,'Gunmetal',7)
rounded('Forward backplate',(0,-2.005,.93),(.19,.051,.241),.015,'Gunmetal',(13,0,0),.005)
for s in (-1,1):
    for z in (.842,1.023):
        rivet((s*.079,-2.033-.26*(z-.93),z),(0,-1,-.24),.0048,'Parker')
rod('Forward sensor fairing',(0,-2.012,.917),(0,-2.065,.905),.085,'Parker',36,.083,.003)
rod('Recessed lamp seat',(0,-2.051,.909),(0,-2.064,.906),.076,'Parker',36,.075,.002)
# Unlit smoked cover on the landing light socket. No lens mounted on its face.
oval('Smoked cover',(0,-2.063,.905),(.075,.016,.075),'Blackout',40,13,(13,0,0))
for j in range(2):
    dimring('Forward seal',(0,-2.056-j*.01,.907-j*.002),(0,-1,-.24),.086-.006*j,.0045,'Parker',36)
for s in (-1,1):
    rod('Probe arm',(s*.098,-1.85,.706),(s*.307,-1.85,.706),.013,'Titanium',12,.012)
    tube('Probe',[(s*.281,-1.85,.706),(s*.323,-1.851,.709),(s*.335,-1.864,.71),(s*.335,-2.038,.719),(s*.335,-2.112,.726)],.008,'Gunmetal',9)
    rod('Probe tip',(s*.335,-2.084,.723),(s*.335,-2.148,.73),.0066,'Titanium',10,.0045)
    tube('Mask bead',[mask(s,k)+V((0,-.002,0)) for k in span(.698,1.576,27)],.003,'Gunmetal',6)
part('Cabin')
rings('Cabin deck',[[(sx*w,y,.818+.036*sz) for sx,sz in [(-1,-1),(1,-1),(1,1),(-1,1)]] for y,w in [(-1.19,.394),(-.98,.441),(-.68,.491),(-.372,.551),(.19,.622),(.636,.482)]],'Gunmetal',True,.013,False)
rings('Firewall',[[hull(y,a,1,-.052) for a in span(0,360,52)[:-1]] for y in (.639,.703)],'Gunmetal',True,.006)
rounded('Overhead',(0,.135,2.164),(.454,.741,.102),.049,'Parker',b=.019)
part('Engine')
def tail_socket(table):
    # A continuous hollow ferrule sits 48 mm inside the fixed saddle. Its
    # return is part of the tube, so the opening is visible after separation.
    # The three short rows at the shoulder keep the painted tube's normals
    # independent of the cut edge. The final rim is flat, not a rounded cap.
    stations=[(2.522,-.0135),(2.523,-.0126),(2.546,-.0126),
              (2.566,-.0126),(2.5695,-.0124),(2.5714,-.0116),
              (2.5718,-.0035),(2.5723,-.0015),(2.5732,-.00048),
              (2.5745,0),(2.579,0),(2.601,0)]
    stations.extend((y,0) for y in span(2.620,5.120,40) if y<4.806)
    stations.append((4.825,0))
    N=64
    def section(y,d):
        w,c,h=interp(y,table)
        return [((w+d)*spow(sin(2*pi*i/N),.87),y,c+(h+d)*spow(cos(2*pi*i/N),.87)) for i in range(N)]
    outer=[section(y,d) for y,d in stations]
    inner=[section(y,d-.005 if y<2.572 else d-.007) for y,d in reversed(stations)]
    rows=outer+inner
    length=len(rows)*N
    faces=[]
    for t in range(0,length,N):
        for i in range(N):
            a=t+i;b=t+(i+1)%N
            faces.append((a,b,(b+N)%length,(a+N)%length))
    o=mesh('Tailcone',[p for row in rows for p in row],faces,'Carbon',True)
    for i in range(N):
        o.data.polygons[(len(outer)-1)*N+i].use_smooth=False
        o.data.polygons[length-N+i].use_smooth=False
    return o
load('transmission')
# A recessed exhaust duct, rolled lip and internal tail cone.
jetZ=1.098
def exhaust(n,section,m):
    rings(n,[[(r*cos(a),y,jetZ+r*sin(a)) for a in span(0,2*pi,52)[:-1]] for y,r in section],m,False)
exhaust('Turbine opening',[(1.803,.201),(1.824,.197),(1.831,.193),(1.832,.178),(1.812,.175)],'Parker')
exhaust('Tailpipe socket',[(1.785,.183),(1.813,.181),(1.822,.177),(1.841,.176)],'Gunmetal')
exhaust('Scorched rim',[(1.816,.178),(1.849,.17),(1.894,.171),(1.946,.174),(1.952,.172),(1.949,.1635)],'Burnt')
exhaust('Rolled lip',[(1.947,.1738),(1.954,.173),(1.954,.164),(1.948,.1645)],'Titanium')
exhaust('Jet pipe inside',[(1.95,.164),(1.824,.162),(1.708,.153),(1.625,.136)],'Dark')
rod('Turbine shadow',(0,1.607,jetZ),(0,1.629,jetZ),.147,'Dark',32)
rod('Turbine outlet',(0,1.625,jetZ),(0,1.719,jetZ),.061,'Parker',24,.019)
for i in range(5):
    a=i*pi*.4
    rod('Exhaust spoke',(.033*cos(a),1.677,jetZ+.033*sin(a)),(.159*cos(a+.09),1.675,jetZ+.159*sin(a+.09)),.006,'Gunmetal',6)
part('Saddle',(0,1.315,1.845),'Cabin')
part('Boom',(0,3.55,1.748),'Saddle')
boomT=[(.18,.352,1.971,.25),(.624,.361,1.96,.255),(1.03,.33,1.931,.239),(1.31,.308,1.904,.232),(1.69,.26,1.875,.219),(2.11,.217,1.844,.204),(2.62,.19,1.801,.186),(2.89,.175,1.785,.171),(4.11,.14,1.704,.128),(5.12,.113,1.647,.108)]
tail_socket(boomT)
part('Saddle')
load('boom_root')
part('Engine')
# Heat shield raised above the outlet, open along the bottom.
def hood(v,t):
    a=rad(t)
    return V(((.215+.001*v)*sin(a),1.791+v*(.086+.031*cos(a)),jetZ+(.205-.014*v)*cos(a)))
patch('Heat shield',hood,span(0,1,6),span(-57,57,30),'Gunmetal',True,.007,.001)
tube('Heatshield edge',[hood(1,t) for t in span(-57,57,22)],.0035,'Parker',7)
# Divided vent inset below the jetpipe. Side lips folded into the lower cowling.
vanes=[(1.054,.571,.09,.008),(1.215,.596,.119,.036),(1.364,.666,.125,.054),(1.514,.723,.127,.065),(1.58,.756,.126,.073)]
def channel(q):
    y,z,w,h=q
    return [(a*w,y,z+h*b) for a,b in [(-1,.97),(-.99,-.36),(-.94,-.76),(-.73,-.98),(-.57,-1),(.57,-1),(.73,-.98),(.94,-.76),(.99,-.36),(1,.97)]]
mesh('Lower vent scoop',[v for q in vanes for v in channel(q)],[(i,i+1,i+11,i+10) for i in range(40) if i%10!=9],'Gunmetal',True,.001,.007)
poly('Lower duct',[(x,z) for x,y,z in channel(vanes[-1])],1,1.56,.006,'Dark',.001)
for d in (-1,0,1):
    poly('Vent divider',[(1.289,.58),(1.58,.683),(1.58,.794),(1.306,.706)],0,d*.037,.004,'Parker',.001)
for y,z,w,h in vanes[1:]:
    rivet((0,y,z-h),(0,.37,-1),.004,'Titanium')
load('empennage')
