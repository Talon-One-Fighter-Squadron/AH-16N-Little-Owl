# Formed aluminium buckets, sewn cushions and restraints, in cabin coordinates.
# A lofted cushion has a domed top and relaxed edges, rather than an edge bevel.
def cushion(name,center,dims,orient,ma,crease=0):
    M=basis(orient)
    w,d,h=dims
    out=[]
    for t in [-.9998,-.977,-.917,-.829,-.571,-.324,-.044,.261,.544,.776,.902,.974,.9998]:
        width=(1-abs(t)**6)**.326
        row=[]
        for a in span(0,2*pi,20)[:-1]:
            x=width*spow(sin(a),.68)
            y=width*spow(cos(a),.68)
            # slight padding compression around the stitching at the lumbar seam
            p=crease*exp(-((t+.385)/.048)**2)
            v=V((x*w*.5,y*d*.5*(1-p),t*h*.5))
            row.append(V(center)+M@v)
        out.append(row)
    return rings(name,out,ma)
def web(name,path,width,ma='Nylon',hem=True):
    W=V((width*.5,0,0))
    vv=[V(p)+W*s for p in path for s in [-1,1]]
    mesh(name,vv,[(i,i+1,i+3,i+2) for i in range(0,len(vv)-2,2)],ma,True,0,.002)
    if hem:
        for sign in (-1,1):
            tube('Edge seam',[V(v)+sign*W*.916 for v in path],.00073,'Gunmetal',5)
for s in (-1,1):
    x=.348*s;side='L' if s>0 else 'R'
    part('Cabin')
    seatBegin=len(ITEMS)
    # Slide rails and scalloped supports.
    for dx in (-.139,.139):
        box('Seat rail',(x+dx,-.484,.872),(.032,.634,.024),'Parker',.004)
        box('Track guide',(x+dx,-.522,.892),(.023,.491,.018),'Titanium',.003)
        poly('Seat underframe',[(-.307,.891),(-.321,.952),(-.418,1.014),(-.749,.992),(-.788,.964),(-.787,.933),(-.732,.897)],0,x+dx,.029,'Gunmetal',.005)
        for y in (-.725,-.344):rivet((x+dx,y,.909),Z,.0079)
    rounded('Seat pan',(x,-.593,.971),(.37,.394,.042),.019,'Parker',b=.004)
    rounded('Seat back',(x,-.405,1.342),(.376,.041,.697),.043,'Parker',(-14,0,0),.008)
    beam('Lumbar brace',(x-.156,-.383,1.327),(x+.156,-.383,1.327),.027,.034,'Gunmetal')
    for u in (-1,1):
        rod('Stretcher',(x+.179*u,-.481,1.006),(x+.18*u,-.322,1.632),.011,'Gunmetal',10)
        rod('Bucket pivot',(x+u*.146,-.429,.992),(x+u*.186,-.429,.992),.019,'Steel',10)
    cushion('Seat cushion',(x,-.612,1.02),(.367,.115,.434),(-88,0,0),'Nylon')
    cushion('Roll front',(x,-.779,1.037),(.359,.122,.128),(-76,0,0),'Nylon')
    # Four individually stuffed vertical rolls, each returning into the bucket lip.
    for k in range(4):
        dx=(k-1.5)*.089
        c=(x+dx,-.462-.006*abs(k-1.5),1.357)
        cushion('Padded back',c,(.099,.089,.583),(-14,0,-6*(k-1.5)),'Duck',.023)
        for sign in (-1,1):
            tube('Upholstery cord',[V(c)+basis((-14,0,-6*(k-1.5)))@V((sign*.043,-.018,z)) for z in (-.247,-.171,.143,.238)],.0011,'Nylon',5)
    for u in (-1,1):
        # Inertia reel, shoulder webs, adjusters and lap buckle.
        rod('Belt reel',(x+u*.116,-.288,1.574),(x+u*.061,-.288,1.574),.031,'Parker',12)
        path=[(x+u*d,y,z) for d,y,z in [(.098,-.285,1.578),(.104,-.298,1.674),(.108,-.324,1.693),(.11,-.376,1.689),(.109,-.417,1.641),(.099,-.459,1.568),(.092,-.503,1.404),(.089,-.538,1.267),(.078,-.574,1.132),(.074,-.597,1.089),(.056,-.65,1.08),(.044,-.71,1.082)]]
        web('Shoulder harness',path,.038,'Rubber')
        p=V((x+u*.096,-.481,1.499))
        box('Adjuster',p,(.047,.009,.028),'Titanium',.0026,(-14,0,0))
        box('Web return',p+V((0,-.004,0)),(.036,.005,.014),'Parker',.0008,(-14,0,0))
        for n in (-1,1):
            rod('Keeper loop',p+V((-.021,-.001,n*.011)),p+V((.021,-.001,n*.011)),.0021,'Steel',8)
        box('Buckle tongue',(x+u*.045,-.708,1.087),(.043,.058,.01),'Gunmetal',.003)
        box('Buckle inset',(x+u*.045,-.724,1.093),(.024,.014,.003),'Rubber',.001)
        beam('Lap strap',(x+u*.079,-.624,1.079),(x+u*.17,-.52,1.071),.034,.007,'Rubber',.001)
    rod('Quick release',(x-.016,-.682,1.082),(x-.016,-.682,1.098),.025,'Gunmetal',16)
    box('Release bar',(x-.016,-.682,1.101),(.042,.009,.008),'Parker',.001)
    # Bring the backrest and harness up with the occupied bucket. Leave the
    # front of the cushion clear of the cyclic gaiter. Keep the rail stops.
    for seat in ITEMS[seatBegin:]:
        if seat.name.startswith(('Seat rail','Track guide','Flush fastener','Seat underframe')):continue
        for v in seat.data.vertices:
            y,z=v.co.y,v.co.z
            travel=.053*min(1,max(0,(y+.83)/.19))
            v.co.y-=travel+.137*max(0,z-1.068)
    # Heel runners and the two linked pedal horns on each side.
    for u in (-1,1):
        k=x+u*.088
        box('Heel channel',(k,-1.143,.819),(.112,.369,.019),'Titanium',.008)
        box('Heel pad',(k,-1.148,.834),(.091,.338,.013),'Rubber',.005)
        for y in (-1.276,-1.015):rivet((k,y,.841),Z,.004,'Gunmetal')
        box('Pedal bracket',(k,-1.333,.803),(.062,.081,.032),'Gunmetal',.005)
        rod('Rockshaft',(k-.034,-1.326,.819),(k+.034,-1.326,.819),.01,'Titanium',10)
        part('Pedal'+side+('A' if u<0 else 'B'),(k,-1.326,.819),'Nose')
        rod('Pedal crank',(k,-1.326,.819),(k,-1.279,.973),.012,'Parker',12,.009)
        rod('Pedal pivot',(k-.063,-1.279,.973),(k+.063,-1.279,.973),.011,'Titanium',10)
        rod('Foot bar',(k-.053,-1.279,.973),(k+.053,-1.279,.973),.0175,'Rubber',12)
        for i in range(7):
            d=(i-3)*.012
            rod('Grip ridge',(k+d-.002,-1.279,.973),(k+d+.002,-1.279,.973),.0186,'Parker',9)
        part('Cabin')
    # Curved cyclic shaft with forward swan neck followed by a tilted palm grip.
    pivot=(x,-.868,.854)
    rod('Gaiter ring',(x,-.868,.841),(x,-.868,.863),.067,'Titanium',18,.062,.002)
    for j in range(4):
        h=.856+.016*j
        rod('Stick boot',(x,-.868,h),(x,-.868,h+.024),.06-.009*j,'Rubber',14,.045-.009*j)
    part('Cyclic'+side,pivot,'Cabin')
    gripStart=len(ITEMS)
    shaft=[(x,y,z) for y,z in [(-.868,.876),(-.868,.912),(-.882,.958),(-.917,1.05),(-.945,1.133),(-.95,1.19),(-.945,1.229),(-.928,1.263),(-.903,1.287),(-.873,1.3),(-.843,1.303),(-.802,1.303),(-.792,1.311),(-.791,1.339)]]
    tube('Cyclic stick',shaft,.013,'Parker',14)
    rod('Grip collar',(x,-.793,1.323),(x,-.793,1.339),.021,'Gunmetal',13)
    poly('Stick grip',[(-.81,1.334),(-.824,1.393),(-.856,1.446),(-.857,1.467),(-.825,1.478),(-.788,1.42),(-.773,1.363),(-.773,1.334)],0,x,.036,'Parker',.007)
    rod('Grip head',(x,-.837,1.445),(x,-.853,1.481),.024,'Gunmetal',13,.027,.002)
    rod('Hat switch',(x,-.846,1.466),(x,-.859,1.493),.013,'Rubber',10,.016)
    box('Switch housing',(x-.017,-.843,1.454),(.032,.032,.032),'Parker',.005,(21,0,0))
    rod('Hat trim',(x-.021,-.832,1.46),(x-.026,-.821,1.463),.009,'Titanium',9)
    box('Trigger guard',(x,-.84,1.407),(.015,.014,.036),'Gunmetal',.004,(26,0,0))
    box('Trigger',(x,-.844,1.419),(.013,.017,.012),'Red',.002,(26,0,0))
    # Reduce the reach above the lap without shifting the gimbal or the boot.
    for grip in ITEMS[gripStart:]:
        for v in grip.data.vertices:
            k=max(0,min(1,(v.co.z-.93)/.356))
            v.co.z-=.059*k*k*(3-2*k)
            v.co.y-=.086*k*k*(3-2*k)
    arm=x+.217
    part('Cabin')
    # Fixed pivot housing joins the bucket lug and the moving collective.
    rod('Lever bearing',(x+.174,-.481,1.008),(arm+.009,-.423,1.012),.022,'Parker',14,.019,.001)
    rod('Lever boss',(arm-.012,-.423,1.012),(arm+.012,-.423,1.012),.024,'Gunmetal',14,.024,.002)
    part('Collective'+side,(arm,-.423,1.012),'Cabin')
    rod('Collective lever',(arm,-.413,1.011),(arm,-.74,1.129),.013,'Gunmetal')
    rod('Twist grip',(arm,-.589,1.074),(arm,-.786,1.145),.019,'Rubber',16)
    for k in (-.736,-.626):
        a=V((arm,k,1.011-(k+.413)*.361))
        rod('Grip clamp',a,a+V((0,-.011,.004)),.020,'Titanium')
    box('Collective head',(arm,-.802,1.151),(.054,.073,.061),'Parker',.009,(-18,0,0))
    for u in (-1,1):
        rod('Collective trim',(arm+.013*u,-.791,1.159),(arm+.013*u,-.787,1.184),.009,'Red' if u==1 else 'Steel')
    part('Cabin')

# Starboard extinguisher. Base faces forward and the valve sits aft beside
# the seat. Two tabs on the outboard bucket frame support the channel.
x=-.579; z=1.017; base=-.910; shoulder=-.689
box('Bottle heel',(x+.006,-.794,.973),(.044,.248,.009),'Parker',.0025)
for y in (-.773,-.687):
    box('Bottle stand',(-.554,y,.960),(.072,.027,.020),'Gunmetal',.002)
    rivet((-.543,y,.969),Z,.004,'Steel',10)
for y in (-.863,-.732):
    box('Bottle saddle',(x,y,.979),(.048,.025,.009),'Rubber',.002)
    rod('Bottle band',(x,y-.006,z),(x,y+.006,z),.040,'Parker',24,.04,.001)
    box('Bottle clasp',(x-.038,y,z+.004),(.009,.019,.014),'Titanium',.0015)
    box('Latch',(x-.043,y,z+.004),(.003,.012,.009),'Steel',.0009)
rod('Cabin extinguisher',(x,base,z),(x,shoulder,z),.038,'Red',24,.038,.004)
rod('Bottle foot rim',(x,base-.004,z),(x,base+.010,z),.039,'Red',24,.039,.0018)
rod('Bottle base',(x,base-.005,z),(x,base-.003,z),.031,'Red',24,.031,.0004)
oval('Shoulder',(x,shoulder-.003,z),(.038,.022,.038),'Red',20,10)
rod('Bottle label',(x,-.837,z),(x,-.768,z),.0384,'Stencil',24)
for y in (-.833,-.828,-.781):
    rod('Label rule',(x,y,z),(x,y+.0018,z),.0388,'Parker',24)
rod('Neck',(x,-.679,z),(x,-.640,z),.012,'Titanium',12)
rod('Safety pin',(x-.023,-.654,z),(x+.023,-.654,z),.003,'Parker',8)
dimring('Safety ring',(x-.022,-.654,z+.010),(1,0,0),.010,.0014,'Titanium',12)
box('Lever',(x,-.680,z+.035),(.015,.077,.011),'Parker',.002,(-28,0,0))
rod('Head coupling',(x,-.648,z),(x,-.648,z+.021),.009,'Gunmetal',10)
part('Cabin')
