"""Aft shaft and four blades. The physical control moment uses the existing
thrust station. Only the output shaft, rotating art and its hit volumes cant."""
tailCant=rad(8.5)
tailTilt=Matrix.Rotation(tailCant,3,'Y')
tr=V((.365,5.077,1.609))
def spindle(x):return tr+tailTilt@V((x-.365,0,0))
part('TailDrive',(.205,5.077,1.65),'Fin')
# Neck, flange, angular transmission case and projecting output shaft.
def neck_at(y):
    return V((0,y,1.665-(y-4.825)*.056))
for a,b,r,s,mat in ((4.829,4.849,.108,.106,'Gunmetal'),(4.848,4.863,.085,.072,'Carbon'),
        (4.862,4.985,.072,.069,'Carbon'),(4.985,4.995,.069,.089,'Gunmetal'),
        (4.994,5.012,.091,.091,'Parker'),(5.011,5.026,.088,.073,'Gunmetal')):
    rod('Drive flange',neck_at(a),neck_at(b),r,mat,24,s,.0012 if r>.104 else 0)
for y,r in ((4.849,.093),(5.012,.079)):
    for a in span(pi/8,2*pi+pi/8,8)[:-1]:
        p=neck_at(y)+V((r*cos(a),0,r*sin(a)))
        rod('Flange head',p-V((0,.007,0)),p+V((0,.006,0)),.0063,'Titanium',6)
# Cast flats for the bearings and a closed inspection boss facing aft.
housing=[(-.056,1.621),(-.061,1.673),(-.038,1.711),(.01,1.727),(.054,1.704),
         (.065,1.66),(.051,1.604),(-.022,1.59)]
poly('Drive housing',housing,1,5.062,.104,'Gunmetal',.008)
for a,b,r,s,mat in ((5.103,5.139,.05,.047,'Gunmetal'),(5.138,5.144,.048,.048,'Parker'),
                      (5.143,5.152,.041,.036,'Carbon'),(5.151,5.158,.022,.022,'Parker'),
                      (5.157,5.163,.011,.01,'Titanium')):
    rod('Output rim',(0,a,1.656),(0,b,1.656),r,mat,18,s)
for side in (-1,1):
    poly('Casting web',[(5.005,1.724),(5.024,1.726),(5.099,1.7),(5.1,1.663),
                        (5.005,1.678)],0,side*.044,.008,'Parker',.001)
    beam('Cap ear',(side*.033,5.117,1.691),(side*.049,5.133,1.674),.016,.017,'Gunmetal',.001)
    rivet((side*.048,5.139,1.674),(0,1,0),.0054,'Titanium',6)
    rod('Carrier ribs',(.018,5.119,1.656+.036*side),(.101,5.119,1.646+.036*side),.004,'Parker',6)
rod('Service socket',(.026,5.076,1.705),(.033,5.076,1.732),.014,'Parker',8)
rod('Service nut',(.031,5.076,1.727),(.036,5.076,1.742),.0085,'Titanium',6)
# Bearing carrier and flexible boot. Every ring overlaps its own fixed shaft.
for xa,xb,ra,rb,mat in ((-.033,.107,.06,.056,'Gunmetal'),(.099,.117,.061,.058,'Parker'),
             (.115,.134,.055,.055,'Gunmetal'),(.131,.153,.048,.047,'Titanium'),
             (.15,.184,.044,.041,'Parker'),(.18,.204,.037,.036,'Titanium'),
             (.20,.254,.031,.029,'Parker'),(.25,.279,.022,.021,'Steel')):
    rod('Tail gearbox',spindle(xa),spindle(xb),ra,mat,18,rb)
for x in (.119,.126,.204,.223,.242):
    r=.057 if x<.14 else .036
    rod('Seal bellows',spindle(x-.006),spindle(x),r-.009,'Rubber',14,r)
    rod('Seal bellows',spindle(x),spindle(x+.006),r,'Rubber',14,r-.009)
# The external link runs underneath the body into the lower ear, with a
# visible triangular gap between it and the casing in the straight aft view.
poly('Bellcrank',[(-.022,1.616),(.002,1.615),(.02,1.539),(.134,1.523),(.153,1.498),(.001,1.519)],
     1,5.093,.021,'Parker',.0022)
poly('Fork plate',[(.095,1.638),(.128,1.647),(.16,1.526),(.145,1.501),(.126,1.501)],
     1,5.105,.019,'Gunmetal',.002)
for x,z in ((.14,1.515),(.003,1.535),(.114,1.63)):
    rod('Bellcrank pin',(x,5.07,z),(x,5.122,z),.0085,'Titanium',8)
    rod('Pivot washer',(x,5.105,z),(x,5.117,z),.0125,'Parker',10)
tube('Pitch tie',[(.033,4.829,1.575),(.03,4.933,1.573),(.019,5.006,1.575),(.005,5.087,1.533)],.0065,'Parker',8)
rod('Rod end',(.14,5.103,1.515),(.17,5.094,1.607),.0068,'Titanium',8)
# The insert ends at the bearing face. No stationary fingers inside the rotating grips.
rod('Output rim',spindle(.276),spindle(.288),.025,'Gunmetal',16,.023)

# The bore supports the output bearing up to the rotating journal. Local
# blade and shaft coordinates remain in the plane used by the game.
disk=part('TailRotor',tr,'TailDrive')
disk.rotation_mode='XYZ'
disk.rotation_euler.y=tailCant
def axle(a,b,r,m,r2=None):
    rod('Tail axle',tr+V((a,0,0)),tr+V((b,0,0)),r,m,16,r2)
axle(-.081,-.049,.020,'Titanium')
axle(-.05,-.017,.035,'Parker')
axle(-.019,.013,.026,'Titanium')
axle(.012,.044,.036,'Gunmetal')
axle(.043,.057,.026,'Titanium',.021)
axle(.056,.067,.014,'Parker')
tailRadius=.852
tailAngles=(54,95,234,275)
for k in range(4):
    a=rad(tailAngles[k]);u=V((0,cos(a),sin(a)));w=V((0,-sin(a),cos(a)))
    b=tr+V((((k%2)-.5)*.054,0,0))
    beam('Tail blade root',b,b+u*.093,.032,.028,'Titanium',.002)
    for k0,k1,r,m in [(.029,.069,.017,'Titanium'),(.066,.078,.020,'Parker'),
                      (.073,.11,.018,'Gunmetal'),(.105,.144,.018,'Parker')]:
        rod('Blade cuff',b+k0*u,b+k1*u,r,m,9)
    # Broad stepped grip and an off-axis arm on each blade.
    for side in (-1,1):
        A=b+V((side*.015,0,0))
        beam('Grip plate',A+u*.088,A+u*.15,.009,.039,'Gunmetal',.0015)
        rod('Grip pin',A+u*.136,A+u*.136+V((side*.009,0,0)),.007,'Titanium',8)
    for lo,hi,mat in [(.126,tailRadius-.024,'Parker'),(tailRadius-.024,tailRadius,'Gunmetal')]:
        R0=[(lo,.055 if lo>=.211 else .021)]
        if lo<.211:R0.extend([(.165,.031),(.211,.056)])
        R0.append((hi,.055))
        rings('Tail rotor blade',[[b+u*r+w*t+V((x,0,0)) for t,x in [(-c,-.009),(c,.004),(c,.011),(-c,-.004)]] for r,c in R0],mat,True,.0005,False)
    hand=1 if k%2 else -1
    joint=b+.084*u+hand*.066*w
    beam('Pitch clevis',b+.088*u+hand*.009*w,joint,.015,.014,'Gunmetal',.002)
    end=tr-V((.061,0,0))+.077*u+hand*.041*w
    rod('Pitch return',end,tr-V((.06,0,0))+.014*u,.007,'Parker',7)
    rod('Tail link',joint,end,.0048,'Titanium',7)
    rod('Link socket',end-V((.009,0,0)),end+V((.009,0,0)),.009,'Gunmetal',8)
    rod('Tail bolt',b+u*.104+V((-.024,0,0)),b+u*.104+V((.024,0,0)),.0085,'Titanium',8)
    rod('Clevis pin',joint-V((.011,0,0)),joint+V((.011,0,0)),.009,'Parker',8)
    rod('Pitch pin',joint-V((.014,0,0)),joint+V((.014,0,0)),.005,'Titanium',7)
