"""Metal frames, accessible mechanism and services inside the skins.
The section rims and driveshaft coupling are modelled on both sides of each seam.
"""
def web(name,y,z,w,h,inner,depth,count,material,finish,shape=1.0):
    # Each sector contains a pierced, flanged hole. The web is solid on both sides.
    vv=[];ff=[]
    def vtx(a,r,t):
        return (w*r*spow(sin(a),shape),y+depth*t,z+h*r*spow(cos(a),shape))
    for j in range(count):
        start=len(vv)
        for front in (-.5,.5):
            for lip in (0,1):
                for k in range(12):
                    a=pi*k/6
                    c=cos(a);d=sin(a)
                    m=max(abs(c),abs(d))
                    rd=(1+inner)/2
                    if lip==0:
                        u=pi/count*c/m;rd+=(1-inner)*.5*d/m
                    else:
                        t=min((1-inner)*.335,rd*1.9/count)
                        u=t*c/rd;rd+=t*d
                    vv.append(vtx(pi*2*j/count+u,rd,front))
        for k in range(12):
            a=start+k;b=start+(k+1)%12
            ff.extend([(a,b,b+12,a+12),(a+24,a+36,b+36,b+24),(a+12,b+12,b+36,a+36)])
    o=mesh(name,vv,ff,material,False)
    for r in (1,inner):
        tube('Rolled edge',[vtx(a,r,0) for a in span(0,2*pi,36)[:-1]],depth*.65,finish,7,True)
    return o

def inside():
    # A cross tube and two tapered keel rails carry the floor into the firewall.
    part('Cabin')
    for y,x,z in [(-1.081,.355,.737),(-.758,.394,.705),(-.332,.52,.678),(.128,.481,.682),(.561,.451,.717)]:
        beam('Seat pan frame',(-x,y,z),(x,y,z),.041,.066,'Parker',.003)
        for s in (-1,1):
            beam('Heel brace',(s*x,y,z),(s*.285,y,.801),.034,.029,'Titanium',.002)
            beam('Deck stringer',(s*x,y,z),(s*x,y,.8),.034,.044,'Gunmetal',.003)
    for s in (-1,1):
        beam('Keel flange',(s*.226,-1.08,.726),(s*.285,.621,.653),.051,.123,'Panel',.005)
        beam('Keel channel',(s*.226,-1.079,.69),(s*.285,.618,.614),.069,.012,'Titanium',.001)
        for j in range(8):
            y=-.962+j*.193
            t=(y+1.08)/1.701
            x=.226+.059*t;z=.726-.073*t
            rod('Web relief',(s*(x+.020),y,z),(s*(x+.026),y,z),.033,'Dark',12)
        tube('Trim cable',[(s*.355,-1.212,.79),(s*.362,-.915,.747),(s*.42,-.42,.703),(s*.389,.345,.72),(s*.371,.596,.691)],.011,'Rubber',8)
        tube('Hydraulics',[(s*.34,-.963,.747),(s*.364,-.817,.71),(s*.399,-.49,.68),(s*.38,.331,.698),(s*.38,.631,.691)],.007,'Steel',7)
        for y,z in [(-.761,.701),(.508,.729)]:
            rod('Gear socket',(s*.24,y,z),(s*.378,y,z-.017),.07,'Parker',12,.055)
            rod('Socket collar',(s*.34,y,z-.014),(s*.359,y,z-.016),.067,'Titanium',12)
        # Preserve the inner edge of the door if a post tears away.
        for f,a in [(crow,.056),(bridge,-.042)]:
            pts=[hull(f(k)+a,k,s,-.067) for k in span(44,120,20)]
            tube('Door roll frame',pts,.015,'Parker',8)
            for k,p in ((44,pts[0]),(120,pts[-1])):
                rod('Post end socket',p,hull(f(k)+a,k,s,-.022),.021,'Titanium',8,.018)
    box('Underfloor cell',(0,-.135,.723),(.433,1.275,.17),'Rubber',.032)
    for y in (-.657,-.172,.321):
        box('Tank band',(0,y,.727),(.449,.051,.188),'Parker',.011)
    # Rolled bulkhead and fastener strips stay behind a lost engine.
    for y in (.699,.719):
        pts=[hull(y,a,1,-.111) for a in span(0,360,46)[:-1]]
        for p in pts:p.z=min(p.z,splitHeight(y)-.056)
        tube('Firewall rim',pts,.014,'Titanium',8,True)
    for a in range(0,360,15):
        p=hull(.713,a,1,-.148)
        rod('Bulkhead bolt',p,p+V((0,.018,0)),.009,'Steel',6)
    for x in (-.235,0,.235):
        beam('Rear frame',(x,.712,.721),(x,.712,1.878),.029,.028,'Panel',.003)
    part('Engine')
    # Individual lower longerons, aft hoops and diagonals for the powerplant.
    for y in (.843,1.205,1.559):
        pts=[hull(y,a,1,-.052) for a in span(44,316,39)]
        tube('Cowling hoop',pts,.014,'Titanium',9)
        tube('Hoop flange',[p+V((0,.014,0)) for p in pts],.008,'Parker',7)
    for s in (-1,1):
        for angle in (54,112,141):
            pts=[hull(y,angle,s,-.074) for y in (.724,.843,1.205,1.559,1.69)]
            tube('Engine rail',pts,.017,'Parker',8)
            for p in pts[1:-1]:
                rod('Flange tab',p,p+V((s*.022,0,0)),.025,'Gunmetal',9)
                rod('Rail stud',p+V((s*.019,0,0)),p+V((s*.032,0,0)),.008,'Steel',6)
        for y in (.839,1.205):
            for angle in (54,133):
                pos=hull(y,angle,s,-.076)
                rod('Engine bearer',pos,(s*.167,1.038,1.313),.023,'Titanium',10,.014)
                rod('Bay fitting',pos-V((0,.022,0)),pos+V((0,.022,0)),.035,'Gunmetal',10)
                rod('Strut bolt',pos,pos+V((s*.03,0,0)),.014,'Steel',6)
        # Bundled services have independent bend radii and termination fittings.
        for i,m in enumerate(('Rubber','Burnt','Parker','Titanium')):
            z=1.497+.035*i
            p=[(s*.323,.711,z),(s*.348,.799,z-.013),(s*.375,.901,z-.145),(s*.397,.972,z-.286),(s*.391,1.072,z-.353),(s*.333,1.246,z-.38),(s*.266,1.32,z-.36),(s*.201,1.332,z-.299)]
            tube('Accessory line',p,(.016,.011,.009,.008)[i],m,9)
            for j in (0,3,6):
                a,b=map(V,p[j:j+2]);rod('Hose ferrule',a if j else a-V((0,.012,0)),a.lerp(b,.34),.018,'Steel' if i==0 else 'Titanium',7)
        for i in range(3):
            p=(s*.367,.807,1.017+i*.069)
            box('Service block',p,(.127,.208,.055),'Gunmetal',.011)
            rod('Fluid union',p,(s*.459,.807,p[2]),.025,'Titanium',8)
        box('Battery housing',(s*.202,.971,.939),(.207,.412,.234),'Parker',.027)
        for y in (.843,1.076):
            box('Retainer',(s*.205,y,.943),(.222,.038,.244),'Panel',.008)
    web('Compressor bulkhead',.863,1.36,.326,.327,.718,.019,14,'Titanium','Parker')
    rod('Hot section',(0,1.203,1.343),(0,1.494,1.28),.186,'Burnt',28,.161)
    rod('Gas collector',(0,1.463,1.298),(0,1.66,1.096),.167,'Parker',22,.147)
    for i in range(4):
        y=1.225+.055*i
        z=1.339-i*.012
        rod('Thermal collar',(0,y,z),(0,y+.02,z-.004),.194-i*.004,'Titanium' if i%2==0 else 'Parker',22)
    # A bolted and splined joint. The two torn ends have different internal construction.
    for key,y in [('Saddle',2.547),('Boom',2.589),('Boom',4.754)]:
        part(key)
        w,c,h=interp(y,boomT)
        # The saddle receives the hollow end of the tail tube. Leave room
        # for the returning wall and the rolled edge of its internal frame.
        inset=.031 if key=='Saddle' else .024
        web('Shear flange',y,c,w-inset,h-inset,.591,.013,10,'Titanium','Gunmetal',.88)
        for j in range(10):
            a=(j+.5)*.2*pi
            p=V(((w-.043)*spow(sin(a),.86),y,c+(h-.043)*spow(cos(a),.86)))
            rod('Shear rivet',p-V((0,.012,0)),p+V((0,.012,0)),.0056,'Steel',6)
    for name,front,end in [('Boom',2.572,4.814),('Saddle',1.17,2.565)]:
        part(name)
        def center(y):return V((0,y,interp(y,boomT)[1]))
        for a in [pi*j/3 for j in range(6)]:
            pts=[]
            for y in span(front,end,11):
                w,c,h=interp(y,boomT)
                if name=='Saddle':
                    low=max(fairZ(y)+.036,c-h+.047);high=min(c+h-.042,2.043)
                    z=(low+high)*.5+(high-low)*.5*cos(a)
                    x=max(.002,saddle_at(y,z,1).x-.038)*sin(a)
                    pts.append((x,y,z))
                else: pts.append(((w-.032)*sin(a),y,c+(h-.034)*cos(a)))
            tube('Tubular longeron',pts,.007,'Parker',6)
        rod('Shaft',center(front),center(end),.033,'Titanium',14)
        y=2.638 if name=='Boom' else 2.495
        rod('Tail drive splines',center(y-.042),center(y+.042),.058,'Parker',12)
        rod('Tail drive collar',center(y-.025),center(y+.025),.063,'Steel',16)
        for i in range(4):
            q=1.571*i+pi*.25
            rod('Bearing arm',center(y),center(y)+V((.158*sin(q),0,.158*cos(q))),.014,'Gunmetal',7)
        if name=='Saddle':
            # Seat the drive carrier inside the fixed shell ahead of the
            # removable sleeve. Keep the tie to the shear web on this side.
            for s in (-1,1):
                end=saddle_at(y,center(y).z,s,-.006)
                rod('Carrier support',center(y)+V((.051*s,0,0)),end,.010,'Gunmetal',9)
                rod('Frame tie',center(y)+V((.154*s,0,0)),center(2.55)+V((.154*s,0,0)),.008,'Parker',8)
    part('Saddle')
    rod('Transmission',(0,.431,2.373),(0,1.115,2.313),.109,'Gunmetal',23,.076)
    for y in (.49,.76,1.041):
        rod('Transmission ribs',(0,y,2.369-(y-.49)*.089),(0,y+.031,2.366-(y-.49)*.089),.122-(y-.49)*.067,'Titanium',20)
    for s in (-1,1):
        tube('Servo loom',[(s*.089,.358,2.339),(s*.131,.457,2.328),(s*.136,.708,2.3),(s*.117,1.066,2.255),(s*.084,1.167,2.239),(0,1.141,2.279)],.017,'Rubber',9)
        # Above the unbroken boom crown, housed inside the sloping cover.
        rod('Dorsal rail',(s*.167,.301,2.267),(s*.093,1.176,2.206),.021,'Parker',8)
    part('Cabin')
startRibs=len(ITEMS)
inside()
frameItems={o.name for o in ITEMS[startRibs:]}

