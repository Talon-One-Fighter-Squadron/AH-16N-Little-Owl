"""Optional inboard assemblies. The aircraft's outboard hooks are independent."""
def make_scout(s):
    L='L' if s>0 else 'R'
    x=s*.785
    y=-.072
    z=.652
    part('Scout'+L,(x,y,.836),'Pylon'+L)
    def length(n,r,a,b,m='Parker',ox=0,oz=0,w=None,N=20,bv=.00094):
        return rod(n,(x+s*ox,a,z+oz),(x+s*ox,b,z+oz),r,m,N,w,bv)
    # Bridge, mounting ears and a flexible conduit returning around the yoke.
    box('Beam shoe',(x,y,.812),(.143,.309,.030),'Parker',.005)
    for i in (-1,1):
        box('Cradle saddle',(x+s*.069*i,y,.791),(.022,.284,.046),'Gunmetal',.003)
        poly('Cradle ear',[(.057,.796),(.082,.778),(-.038,.674),(-.118,.641),(-.153,.665),(-.136,.788)],0,x+s*i*.068,.014,'Parker',.004)
        for t in (-.169,.019):
            rivet((x+s*i*.081,t,.794),(s*i,0,0),.008,'Steel')
        rod('Cradle pin',(x+s*i*.05,-.105,.702),(x+s*i*.086,-.105,.702),.022,'Gunmetal',14,b=.0013)
        rivet((x+s*i*.087,-.105,.702),(s*i,0,0),.011,'Titanium')
    length('Gear case',.069,-.222,-.012,'Parker',bv=.005)
    length('Cowl',.066,-.011,.129,'Gunmetal',w=.053,bv=.004)
    for a,b,r,m in [(-.263,-.243,.057,'Gunmetal'),(-.241,-.224,.076,'Parker'),(-.218,-.202,.072,'Titanium'),(-.042,-.021,.071,'Parker'),(.016,.029,.067,'Parker'),(.116,.135,.057,'Parker'),(.135,.152,.044,'Steel')]:
        length('Bearing shell',r,a,b,m)
    for t in range(10):
        th=t*pi/5
        dx,dz=.063*cos(th),.063*sin(th)
        rivet((x+s*dx,-.243,z+dz),(0,-1,0),.005,'Steel')
        length('Lug',.0045,-.192,-.059,'Gunmetal',dx*1.1,dz*1.1,N=8)
    # The motor, lead and lower feed housing stay still as the cluster rotates.
    length('Drive motor',.036,-.185,-.006,'Gunmetal',.082,.064,N=24,bv=.0034)
    for a in [-.186,-.163,-.151,-.019,-.006]:
        length('Motor band',.037,a,a+.004,'Parker',.082,.064,N=24)
    length('Motor end bell',.029,-.208,-.183,'Parker',.082,.064,N=20)
    length('Reduction casting',.032,-.222,-.175,'Gunmetal',.067,.041,N=20)
    length('Connector barrel',.015,-.078,-.024,'Parker',.082,.122,N=16)
    length('Knurl',.018,-.057,-.045,'Steel',.082,.122,N=16)
    box('Switch junction',(x+s*.082,-.098,z+.114),(.047,.054,.046),'Parker',.0032)
    for yy in (-.116,-.08):rivet((x+s*.106,yy,z+.129),(s,0,0),.003,'Titanium')
    box('Aft connecting box',(x+s*.064,.076,z+.024),(.068,.077,.079),'Gunmetal',.006)
    box('Loom socket',(x+s*.105,.068,z+.045),(.018,.039,.032),'Parker',.004)
    tube('Loom',[(x+s*u,fy,z+fz) for u,fy,fz in [(.083,-.03,.122),(.086,-.006,.122),(.088,.036,.111),(.091,.056,.098),(.095,.065,.082),(.1,.068,.048)]],.0065,'Rubber',10)
    length('Feed housing',.038,-.194,.048,'Parker',.08,-.05,N=20,bv=.004)
    length('Feed cap',.032,.043,.089,'Gunmetal',.08,-.05,N=20,w=.024)
    for t in (-.189,-.096,-.073,-.047,-.03,.006,.038):
        length('Feeder ferrule',.042,t,t+.007,'Steel' if t==-.03 else 'Gunmetal',.08,-.05,N=20)
    box('Chute shield',(x+s*.092,-.142,z-.042),(.067,.088,.081),'Gunmetal',.006)
    box('Shield rail',(x+s*.12,-.14,z-.001),(.013,.095,.01),'Parker',.002)
    box('Feeder placard',(x+s*.126,-.14,z-.061),(.0024,.036,.019),'Titanium',.001)
    for j in range(3):box('Data mark',(x+s*.1273,-.14,z-.056-.005*j),(.0006,.028,.0013),'Parker',0)
    for t in (-.174,-.112):
        rivet((x+s*.128,t,z-.013),(s,0,0),.004,'Steel')
    # Segmented exterior of the flexible feed fairing.
    def arc(u):
        t=u*1.61-.11
        return V((x+s*(-.056-.037*cos(t)),-.072+.011*sin(t),z+.072+.075*sin(t)))
    tube('Feed return',[(x-s*.081,-.074,z-.011),arc(0),arc(.5),arc(1),(x-s*.047,-.072,.824)], .012,'Parker',10)
    for j in range(13):
        u=j/12
        box('Conduit rib',arc(u),(.021,.046,.0076),'Titanium' if j%6==0 else 'Gunmetal',.0013,(0,s*(u*92-6),0))
    part('Cluster'+L,(x,-.262,z),'Scout'+L)
    # Six individually shaded tubes with open front rims and recessed dark bores.
    length('Cluster drive',.049,-.306,-.247,'Gunmetal',N=24,bv=.0013)
    length('Spindle',.009,-.809,-.305,'Parker',N=10)
    for t in range(6):
        th=(t+.5)*pi/3
        dx,dz=.034*cos(th),.034*sin(th)
        xc=x+s*dx;zc=z+dz
        length('Barrel root',.014,-.408,-.299,'Parker',dx,dz,.016,N=12)
        length('Tube',.011,-.829,-.403,'Gunmetal',dx,dz,.012,N=14)
        length('Heat tint',.0112,-.848,-.813,'Burnt',dx,dz,N=14)
        length('Muzzle crown',.0123,-.856,-.845,'Steel',dx,dz,N=16)
        length('Bore',.0083,-.85664,-.8557,'Blackout',dx,dz,N=16,bv=0)
        dimring('Crown edge',(xc,-.856,zc),(0,-1,0),.0092,.00132,'Gunmetal',14)
    # A short, open-ended sleeve and a single middle band distinguish the
    # silhouette at gameplay scale. The six bore rims are visible from ahead.
    a=-.548
    length('Cluster ring',.053,a-.015,a+.015,'Titanium',N=28,bv=.0012)
    length('Ring bead',.0538,a-.014,a-.01,'Steel',N=28,bv=.0007)
    for j in range(6):
        d=V((cos(pi*j/3),0,sin(pi*j/3)))
        rivet(V((x,a,z))+d*.053,d,.0056,'Gunmetal')
    def section(ypos,radius):
        return [V((x+radius*cos(k*pi/20),ypos,z+radius*sin(k*pi/20))) for k in range(40)]
    lip=[(-.765,.0465),(-.765,.0505),(-.769,.052),(-.853,.052),(-.855,.0505),(-.855,.0465),(-.853,.046),(-.766,.046),(-.765,.0465)]
    rings('Muzzle sleeve',[section(p,r) for p,r in lip],'Parker',end=False)
    length('Crown carrier',.047,-.849,-.839,'Gunmetal',N=36,bv=.001)
    for j in range(6):
        d=V((cos(pi*j/3),0,sin(pi*j/3)))
        rivet(V((x,-.850,z))+d*.026,(0,-1,0),.0034,'Titanium')
    for key in ('Scout'+L,'Cluster'+L):
        COL[key].hide_render='--clean' in args
        COL[key].hide_viewport='--clean' in args and '--export' not in args
for s in (-1,1):make_scout(s)
part('Cabin')
