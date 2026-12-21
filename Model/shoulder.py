"""Original handheld launcher prop for the transport kit. Local +Z points forward
in the game. The carry and shoulder poses share this one pivot and one mesh.
"""
def shoulder_kit():
    h=2.46
    part('TubeKit',(0,0,h),'Cabin')
    material('Moss',(71,78,60),.135,.57)
    material('Lichen',(84,90,70),.165,.49)
    material('Bumper',(41,40,38),.037,.71)
    def xyz(x,y,z):return V((-x,-z,h+y))
    def slab(name,x,y,z,w,d,l,m,b):
        return box(name,xyz(x,y,z),(w,l,d),m,b)
    def disk(name,x,y,z0,z1,r,m,n=24,r2=None):
        return rod(name,xyz(x,y,z0),xyz(x,y,z1),r,m,n,r2)
    def ring(name,z0,z1,r,m,n=32,r2=None):
        return disk(name,0,0,z0,z1,r,m,n,r2)
    # Slightly crowned moulded bumpers, with flats on the perimeter.
    def tyre(name,z,a,profiles,mat):
        section=[]
        for d,r,f in profiles:
            points=[]
            for i in range(32):
                t=i*math.tau/32
                scale=1+f*(1/cos((t+pi/8)%(pi/4)-pi/8)-1)
                points.append(xyz(scale*r*cos(t),scale*r*sin(t),z+a*d))
            section.append(points)
        rings(name,section,mat)
    ring('Fibre case',-.508,.505,.0688,'Moss')
    for z,d in ((-.49,.035),(-.119,.029),(.005,.032),(.337,.026),(.436,.031)):
        ring('Retaining band',z,z+d,.0718,'Lichen')
        for u in (z-.005,z+d):
            ring('Band edge',u,u+.005,.072,'Bumper')
    ring('Tail stripe',-.426,-.383,.0695,'Yellow')
    ring('Inspection band',.407,.416,.0695,'Yellow')
    for z in (-.353,-.144,.063,.308):
        ring('Stamped joint',z,z+.003,.0698,'Lichen')
    for a in (-1,1):
        at=a*.456
        tyre('Bumper ramp',at,a,[(0,.0695,0),(.012,.078,.43),(.018,.088,.73),(.021,.092,.98),(.029,.093,1)],'Parker')
        tyre('Overmould',at,a,[(.024,.092,1),(.03,.099,1),(.039,.103,1),(.092,.104,1),(.099,.103,1),(.109,.101,.96),(.122,.097,.72),(.128,.089,.52),(.132,.080,.05),(.132,.073,0)],'Bumper')
        for j in range(3):
            d=.043+.018*j
            tyre('Soft tread',at,a,[(d,.103,1),(d+.004,.1056,1),(d+.011,.106,1),(d+.014,.103,1)],'Bumper')
        ring('Lip',a*.588,a*.591,.075,'Parker')
        ring('Recess',a*.591,a*.592,.066,'Dark')
        ring('Cover',a*.592,a*.593,.056,'Bumper')
        ring('Cap inner',a*.593,a*.594,.052,'Parker')
        for b in (-1,1):
            slab('Retaining seam',b*.069,-.011,a*.232,.003,.009,.303,'Lichen',.0012)
    slab('Cheek pad',0,.07,-.017,.101,.034,.225,'Bumper',.014)
    slab('Shoulder pad',.003,-.069,-.067,.085,.032,.16,'Parker',.012)
    for j in range(6):
        slab('Pad rib',.002,-.084,-.126+.023*j,.069,.005,.009,'Bumper',.0017)
    # Slightly offset sight with nested, stepped surrounds and shaded objective.
    slab('Sight shoe',-.036,-.045,.206,.12,.065,.174,'Moss',.013)
    slab('Optical group',-.097,-.012,.211,.12,.129,.187,'Bumper',.021)
    slab('Sight cap',-.092,.04,.246,.113,.043,.117,'Moss',.011)
    slab('Receiver',-.037,-.099,.203,.165,.086,.173,'Parker',.014)
    slab('Rubberised panel',-.122,-.081,.204,.026,.069,.105,'Bumper',.01)
    slab('Service panel',-.157,.005,.212,.012,.071,.114,'Parker',.005)
    slab('Service emboss',-.1635,.004,.212,.003,.057,.097,'Bumper',.0014)
    for z in (.17,.254):
        for y in (-.017,.025):rod('Captive bolt',xyz(-.164,y,z),xyz(-.167,y,z),.0034,'Lichen',7)
    for j in range(5):
        slab('Cooling vein',-.166,.008,.188+.012*j,.003,.027,.005,'Parker',.001)
    for j in range(7):
        slab('Moulded fluting',-.136,-.083,.171+.011*j,.004,.045,.004,'Parker',.001)
    for a in (-1,1):
        x=-.035+a*.084
        slab('Grip tang',x,-.116,.208,.051,.041,.074,'Moss',.008)
        slab('Grip moulding',x,-.171,.21,.041,.117,.046,'Bumper',.013)
        for j in range(4):
            slab('Grip ridge',x,-.151-j*.018,.21,.041,.006,.044,'Parker',.0026)
        slab('Grip heel',x,-.228,.211,.046,.019,.054,'Parker',.006)
        for z in (.161,.261):disk('Cross pin',x,-.111,z,z+.005,.006,'Lichen',8)
    for y,r in ((.013,.039),(-.049,.018)):
        for z0,z1,s,m in ((.303,.317,1.17,'Parker'),(.317,.328,1.03,'Bumper'),(.328,.332,.94,'Parker'),(.332,.333,.8,'Dark'),(.333,.334,.69,'Optics')):
            disk('Receiver lens',-.103,y,z0,z1,r*s,m,20)
    disk('Ocular body',-.101,.012,.116,.083,.035,'Parker',20,.029)
    disk('Ocular cup',-.101,.012,.084,.06,.03,'Bumper',20,.044)
    disk('Eye lens',-.101,.012,.06,.059,.029,'Blackout',20)
    for x in (-.144,-.063):
        for y in (-.052,.046):disk('Counterbore',x,y,.302,.309,.0046,'Lichen',8)
    # Field data panel and etched marks, no text atlas from the game.
    for a in (-1,1):
        slab('Batch panel',a*.068,.006,-.213,.003,.031,.104,'Bumper',.001)
        for k,l in enumerate((.072,.047,.065)):
            slab('Proof stripe',a*.0699,.014-k*.007,-.242+.5*l,.0009,.002,l,'Lichen',0)
        for k in range(4):
            slab('Index tick',a*.069,.007,-.324+.007*k,.001,.01,.003,'Lichen',0)
    for z in (-.289,.372):
        slab('Keeper',.003,-.07,z,.052,.016,.037,'Moss',.003)
        tube('Sling eye',[xyz(x,y,z) for x,y in ((-.02,-.077),(-.019,-.093),(-.015,-.096),(.015,-.096),(.019,-.093),(.02,-.077))],.0035,'Parker',6)
    part('Cabin')
shoulder_kit()
