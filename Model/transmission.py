# A narrow removable cover over the transmission. Stations run aft from
# the open shoulders to the return at the tail tube, in metres.
part('Cowl',(0,.541,2.341),'Cabin')
# y, outer half-width, foot, crown, half opening at mast, shoulder radius
cowl=[
    (-.263,.235,2.188,2.243,.192,.013),
    (-.244,.253,2.174,2.298,.176,.026),
    (-.213,.268,2.169,2.368,.169,.040),
    (-.164,.278,2.162,2.451,.174,.044),
    (-.108,.281,2.156,2.505,.187,.042),
    (-.037,.281,2.148,2.531,.218,.028),
    (.041,.280,2.136,2.535,.216,.028),
    (.127,.276,2.130,2.532,.170,.045),
    (.188,.272,2.122,2.529,.109,.042),
    (.231,.269,2.118,2.526,.061,.041),
    (.266,.267,2.116,2.524,.011,.040),
    (.279,.266,2.116,2.523,.002,.040),
    (.483,.252,2.115,2.511,0,.036),
    (.741,.227,2.083,2.489,0,.031),
    (.949,.203,2.039,2.467,0,.027),
    (1.094,.186,2.031,2.448,0,.023),
    (1.205,.172,2.025,2.433,0,.020)]
def cowlPoint(y,x,z):
    w,b,t,_,_=interp(y,cowl)
    # The entire rear bulkhead lies in one plane, including the rolled
    # corners. Ease the rake in ahead of it so there is no kink in the sides.
    f=max(0,min(1,(y-.695)/.51))
    return V((x*(1-.105*(t-z)/(t-b)), y+.535*(z-2.15)*f*f*(3-2*f), z))
def cowlLoop(y,s=0,inset=0,n=5):
    w,b,t,slot,r=interp(y,cowl)
    x0=(slot if s else -w)+inset
    x1=w-inset
    b+=inset;t-=inset
    r=min(r,.47*(x1-x0),.44*(t-b))
    loop=[]
    for j,(x,z) in enumerate(((x1-r,t-r),(x0+r,t-r),(x0+r,b+r),(x1-r,b+r))):
        for a in span(j*pi*.5,(j+1)*pi*.5,n):
            loop.append(cowlPoint(y,(s or 1)*(x+r*cos(a)),z+r*sin(a)))
    return loop
def cow(y,z,s,ofs=0):
    # Use the same side generators as the solid skin for panels and rivets.
    w,b,t,_,r=interp(y,cowl)
    h=max(0,b+r-z,z-t+r)
    x=w-r+sqrt(max(0,r*r-h*h))
    return cowlPoint(y,s*x,z)+V((s*ofs,0,0))
def cowlHatch(y,z,s,ofs=0):
    # Lay out the service cover in side elevation. Invert the station rake
    # before sampling the tapered wall to keep its edges square.
    a,b=.695,1.205
    for i in range(14):
        p=.5*(a+b)
        if cowlPoint(p,0,z).y<y:a=p
        else:b=p
    return cow(.5*(a+b),z,s,ofs)
# Rounded shoulders wrap an open well. The skins lap at the removable
# cover joint behind the swashplate. Keep the mast and pitch links clear.
for s in (-1,1):
    cheeks=[cowlLoop(y,s) for y in span(-.263,.279,36)]
    cheeks.append(cowlLoop(.285,s,.003))
    rings('Gearbox cheek',cheeks,'Carbon')
    for y,z in ((-.147,2.281),(-.127,2.394),(.154,2.419)):
        rivet(cow(y,z,s,.00025),(s,0,0),.0034,'Parker',6)
    # Low pressed stiffener on the front inspection cover.
    def cheekBead(y,v):
        u=(y+.176)/.388
        return cow(y,2.382-u*.123+v*.009,s,.0005+.006*(1-v*v)*min(1,u*18,(1-u)*18))
    patch('Cheek bead',cheekBead,span(-.176,.212,25),span(-1,1,6),'Carbon',s<0,.002)
# Back panel has a short rolled lip instead of a square-cut tube end.
sections=[cowlLoop(.277,0,.005),cowlLoop(.284,0,.001)]
sections.extend(cowlLoop(y) for y in span(.29,1.195,36))
sections.extend(cowlLoop(y,0,d) for y,d in [(1.201,.001),(1.204,.004),(1.205,.009)])
rings('Aft drive cowl',sections,'Carbon')
rounded('Inside transmission bulkhead',(0,.281,2.343),(.358,.053,.269),.036,'Parker',b=.007)
# Shadowed drive shaft, swashplate, bell cranks and service lines visible between the two raised shoulders.
part('Mast',(0,0,2.398),'Cabin')
def collar(name,z0,z1,r,t,m='Gunmetal',k=24):
    return rod(name,(0,0,z0),(0,0,z1),r,m,k,t,.0025)
collar('Gearbox foot',2.223,2.298,.155,.151)
collar('Casting',2.274,2.4,.13,.098,'Parker')
collar('Gearbox ring',2.351,2.367,.128,.125,'Titanium')
collar('Mast bearing',2.391,2.41,.118,.11)
collar('Shaft',2.398,2.596,.064,.056,'Steel')
for j in range(8):
    a=(j+.4)*pi/4;v=V((cos(a),sin(a),0))
    rod('Stud',v*.109+V((0,0,2.364)),v*.109+V((0,0,2.375)),.008,'Titanium',6)
for s in (-1,1):
    tube('Hydraulic return',[(s*.117,-.013,2.302),(s*.131,-.014,2.372),(s*.127,-.023,2.423),(s*.078,-.07,2.452),(s*.067,.078,2.487),(s*.136,.133,2.491)],.009,'Rubber',9)
    rod('Hydraulic cylinder',(s*.126,-.096,2.277),(s*.112,-.104,2.373),.025,'Gunmetal',12,.016)
    rod('Control strut',(s*.112,-.104,2.373),(s*.073,-.118,2.576),.008,'Steel',9)
    rod('Rod end',(s*.111,-.105,2.364),(s*.109,-.11,2.39),.016,'Titanium',10)
    rod('Scissor link',(s*.079,-.027,2.487),(s*.147,-.045,2.536),.010,'Gunmetal',8)
    rod('Return link',(s*.147,-.045,2.536),(s*.119,-.066,2.582),.01,'Titanium',8)
    oval('Pivot nut',(s*.147,-.045,2.536),(.015,.013,.014),'Steel',10,6)
part('Engine')
