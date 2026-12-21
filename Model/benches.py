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
    rod('Line beam',(-.625,.024,2.035),(.625,.024,2.035),.027,'Gunmetal',12)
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
        # The stowed rope packs hang on the inside of the beam. The clear edge is the feeding fairlead.
        part('Anchor'+side,p(.612,.024,2.035),'Cabin')
        rod('Line beam',p(.576,.024,2.035),p(1.778,.024,2.081),.027,'Gunmetal',14,.022)
        rod('Upper strut',p(.447,.332,2.08),p(1.427,.024,2.068),.015,'Parker',10)
        rod('Forward strut',p(.534,-.366,2.006),p(1.229,.024,2.06),.015,'Parker',10)
        for a in (.619,.666,1.206,1.427,1.739):
            z=2.035+(a-.576)*.038
            rod('Beam coupling',p(a-.021,.024,z),p(a+.021,.024,z+.002),.033,'Parker',14)
            rivet(p(a,-.011,z),(0,-1,0),.0076,'Titanium')
        for i in (-1,1):
            rib('Fairlead ear',1.77,.024+i*.035,2.038,.084,.009,.101,'Gunmetal',.007)
            rivet(p(1.77,.024+i*.042,2.019),(0,i,0),.011,'Steel')
        rod('Roller',p(1.77,-.009,2.019),p(1.77,.057,2.019),.027,'Titanium',14)
        rod('Roller spool',p(1.77,-.001,2.019),p(1.77,.049,2.019),.028,'Rubber',14)
        rib('Reserve bag',1.518,.024,2.078,.325,.14,.135,'Nylon',.027)
        for a in (1.423,1.612):
            rib('Pack strap',a,.024,2.078,.029,.148,.148,'Parker',.011)
            rib('Pack slide',a,-.055,2.071,.036,.008,.027,'Titanium',.003)
        dimring('Fairlead bail',p(1.775,.024,1.989),(0,1,0),.031,.006,'Parker',16)
        part('Bench'+side)
    part('Cabin')
troop_fit()
