"""Removable six-place exterior bench kit, upper rope beam, and one rear cabin jump seat."""
def troop_fit():
    part('JumpSeat',(0,.084,1.10),'Cabin')
    for i in (-1,1):
        y=.07+i*.147
        box('Floor cleat',(-.056,y,.881),(.362,.036,.042),'Gunmetal',.003)
        for a in (-1,1):
            rod('Cross leg',(-.055+a*.133,y,.887),(-.055-a*.134,y,1.081),.0115,'Parker',10)
            rivet((-.055+a*.142,y,.902),Z,.0073,'Steel')
        rod('Folding stay',(-.239,y,.92),(-.299,y,1.636),.011,'Parker',10)
        rod('Pivot',(-.055,y-.018,.984),(-.055,y+.018,.984),.016,'Titanium',12)
    rounded('Jump seat pan',(-.035,.07,1.068),(.382,.363,.026),.026,'Parker',b=.007)
    cushion('Jump seat canvas',(-.043,.07,1.107),(.349,.078,.404),(-90,0,90),'Duck')
    cushion('Folded pad',(-.262,.07,1.377),(.34,.074,.529),(6,0,-90),'Nylon')
    for z in (1.23,1.48,1.562):
        beam('Seat harness',(-.219,.07-.163,z),(-.219,.07+.163,z),.017,.032,'Rubber',.002)
    # Traverse under the transmission with attachment ears below the blade envelope.
    # Route around the jump seat helmet, under the console. Straight socket ends.
    def traverse(x):
        t=max(0,min(1,(.527-abs(x))/.327))
        q=t*t*t*(10+t*(-15+6*t))
        return (x,.024-.095*q,2.035+.034*q)
    tube('Line beam',[traverse(x) for x in span(-.625,.625,56)],.020,'Gunmetal',12)
    for s,side in [(1,'L'),(-1,'R')]:
        part('Bench'+side,(s*.622,-.042,.879),'Pylon'+side)
        def p(x,y,z):return (x*s,y,z)
        def rib(n,x,y,z,w,d,h,m='Parker',b=.003):
            box(n,p(x,y,z),(w,d,h),m,b)
        # Cross tubes pick up at the existing floor hardpoints. Ribbed walking edge and recessed ties.
        for i in (-1,1):
            y=-.031+i*.429
            rib('Cross arm',.846,y,.851,.699,.055,.054,'Gunmetal',.006)
            rod('Cross arm stay',p(.469,y*.532,.741),p(1.142,y,.847),.019,'Parker',10)
            rib('Arm socket',.732,y,.849,.126,.072,.069,'Parker',.006)
            rib('Bench lug',1.123,y,.846,.129,.084,.061,'Parker',.006)
            for j in (-1,1):rivet(p(.729,y+j*.038,.85),(0,j,0),.011,'Steel')
        for x in (.91,1.217):rib('Extrusion',x,-.031,.873,.024,1.665,.042,'Parker',.006)
        rounded('Transport board',p(1.069,-.031,.897),(.373,1.718,.039),.059,'Panel',b=.005)
        for dx in (-1,1):
            rib('Wear strip',1.069+dx*.167,-.031,.921,.019,1.598,.009,'Gunmetal',.003)
            for i in range(7):rivet(p(1.069+dx*.165,-.76+i*.244,.926),Z,.0046,'Steel')
        for k in (-1,0,1):
            center=-.031+.563*k
            rounded('Non-slip seat',p(1.069,center,.921),(.308,.469,.017),.029,'Rubber',b=.005)
            for x in (.963,1.019,1.075,1.131,1.187):rib('Non-slip rib',x,center,.93,.008,.409,.003,'Nylon',.001)
            for a in (-1,1):
                y=center+.218*a
                rib('Lashing recess',.9,y,.926,.071,.039,.02,'Parker',.005)
                dimring('Tie eye',p(.904,y,.946),(1,0,0),.017,.0038,'Titanium',12)
        # The transverse beam stays on the cabin. The two stays land on the
        # jambs and turn in above the riders, clear of their shoulder tubes.
        part('Anchor'+side,p(.612,.024,2.035),'Cabin')
        def bent(name,points,bends,radius):
            pts=list(map(V,points))
            path=[pts[0]]
            for a,b,c,reach in zip(pts,pts[1:],pts[2:],bends):
                u=(a-b).normalized()*reach
                v=(c-b).normalized()*reach
                path.extend(b+u*(1-t)**2+v*t*t for t in span(0,1,6))
            tube(name,path+[pts[-1]],radius,'Gunmetal',12)
        def shoe(y,a,elbow,half):
            # Follow the shell rather than relying on a nominal cabin width.
            def face(d,k):return hull(y+d,a+k,s,.007)
            patch('Stay foot',face,[-half,0,half],[-3.3,0,3.3],'Parker',s>0,.009,.001)
            foot=face(0,0)
            axis=(V(elbow)-foot).normalized()
            rod('Swaged socket',foot-axis*.009,foot+axis*.058,.023,'Parker',12,.018)
            for k in (-2.38,2.38):
                q=face(0,k)
                rivet(q,q-hull(y,a+k,s),.0058)
            return foot-axis*.012
        # A small rise at the roof socket keeps the long outer reach level.
        bent('Line beam',[p(.603,.024,2.035),p(.695,.024,2.035),
            p(.857,.024,2.114),p(1.775,.024,2.114)],[.040,.044],.0185)
        rod('Beam socket',p(.608,.024,2.035),p(.681,.024,2.035),.029,'Parker',14,.023)
        rod('Beam pin',p(.644,-.006,2.035),p(.644,.054,2.035),.0068,'Titanium',10)
        front=p(1.012,-.024,2.016)
        # Run the aft tube level outboard of the elbow so the jump-seat
        # passenger can pivot through the opening under it.
        rear=p(1.042,.180,2.114)
        f=shoe(bridge(71)-.103,71,front,.033)
        # Narrow rear land between the door seal and the engine panel seam.
        r=shoe(aft(61)+.033,61,rear,.019)
        bent('Braced crosshead',[f,front,p(1.775,-.081,2.114),
            p(1.775,.129,2.114),rear,r],[.101,.058,.058,.101],.0148)
        # An open clevis straddles the spliced eye. Its lower cheeks and
        # the whipping meet the runtime line at (+/-1.775, .024, 1.989).
        rod('Head sleeve',p(1.775,-.013,2.114),p(1.775,.061,2.114),.021,'Parker',12)
        cheek=[(-.005,2.127),(.001,2.135),(.047,2.135),(.053,2.127),
               (.053,2.101),(.040,2.081),(.040,1.998),(.034,1.988),
               (.014,1.988),(.008,1.998),(.008,2.081),(-.005,2.101)]
        for k in (-1,1):
            # Draw the top of each cheek onto the bar beneath the sleeve,
            # so the coarse mesh also stays connected when the sleeve drops out.
            plates=[[p(1.775+k*(.022+dx-.061*(z-1.988)),y,z) for y,z in cheek]
                    for dx in (-.003,.003)]
            rings('Release cheek',plates,'Parker',True,0,False)
        rod('Release pin',p(1.743,.024,2.033),p(1.807,.024,2.033),.009,'Titanium',12)
        eye=[p(1.775,.014,1.995)]
        eye.extend(p(1.775,.024-.017*cos(t),2.033+.017*sin(t)) for t in span(0,pi,10))
        tube('Line eye',eye+[p(1.775,.034,1.995)],.0085,'Duck',9)
        rod('Eye whipping',p(1.775,.024,1.984),p(1.775,.024,2.006),.019,'Duck',12,.0205)
        for z in (1.991,1.998,2.005):
            dimring('Binding',p(1.775,.024,z),Z,.0197,.0018,'Nylon',12)
        part('Bench'+side)
    part('Cabin')
troop_fit()
