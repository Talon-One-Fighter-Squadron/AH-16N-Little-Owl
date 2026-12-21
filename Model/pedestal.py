# Narrow instrument column, primary and backup instruments, cross-cabin display brackets.
# Local X on the panel goes to the right as viewed from either seat.
material('HoverPage',(14,19,24),.2,.18)
stampmat('DialPrint','Dials')
panel=Face((0,-1.490,1.465),9)
# The moulded shroud drops from the glare lip into the nose and widens towards the footwell.
outline=[(-1.875,.994),(-1.875,1.217),(-1.815,1.388),(-1.731,1.522),(-1.644,1.636),(-1.576,1.684),(-1.529,1.695),(-1.452,1.216),(-1.197,1.102),(-1.058,1.094),(-1.044,.82),(-1.314,.772),(-1.596,.777),(-1.767,.893)]
poly('Instrument pedestal',outline,0,0,.315,'Parker',.019)
sidewall=[(-1.828,1.07),(-1.822,1.235),(-1.774,1.375),(-1.697,1.496),(-1.613,1.598),(-1.579,1.625),(-1.562,1.624),(-1.492,1.182),(-1.203,1.056),(-1.141,.866),(-1.566,.841)]
# The side instruments share the stack's face, brow and backplane. The
# cable runs stay behind the panel, leaving clear sight through both footwells.
panel.card('Equipment flange',0,-.006,.336,.459,-.002,.035,'Parker',.025)
panel.card('Equipment panel',0,-.004,.326,.436,.001,.011,'Gunmetal',.018)
panel.card('Display carrier',0,.107,.869,.246,-.006,.060,'Parker',.026)
panel.card('Shield ledge',0,.229,.871,.013,.038,.108,'Parker',.006)
panel.card('Soft edge',0,.229,.865,.014,.041,.008,'Rubber',.006)
# Swept rear shoulders clear the curved canopy. Narrow at the outer end and
# flared where they tie into the instrument column.
for s in (-1,1):
    path=[]
    for x,lo,hi,deep,r in ((.148,-.072,.219,.185,.026),(.202,-.029,.219,.159,.025),(.344,-.002,.219,.109,.021),(.412,.005,.211,.08,.014)):
        path.append([panel.p(s*x,u+sz*r*sin(t),v+sy*r*cos(t))
            for u,v,sz,sy in ((hi-r,-.041-r,1,1),(hi-r,-deep+r,1,-1),(lo+r,-deep+r,-1,-1),(lo+r,-.041-r,-1,1))
            for t in span(0,pi/2,5)[::1 if sz==sy else -1]])
    rings('Display fairing',path,'Parker',True,.002,False)
    # One machined lip at each end, attached to the same full-width brow.
    panel.card('Hood return',s*.431,.192,.010,.080,.031,.081,'Parker',.005)
    panel.card('Display case',s*.299,.106,.264,.229,-.001,.021,'Gunmetal',.015)
    panel.display('PFD' if s<0 else 'Tactical','MAIN' if s<0 else 'AUX',s*.299,.106,.211,.174)
    for k in range(6):
        x=s*(.211+.016*k)
        deep=.159-(abs(x)-.202)*.352
        tube('Cooling rib',[panel.p(x,.047,-deep),panel.p(x,.15,-deep)],.0031,'Gunmetal',7)
    for k in (-1,1):
        panel.screw(s*.429,.105+k*.076,.001)
    poly('Removable side panel',sidewall,0,s*.1595,.006,'Parker',.003)
    path=[(s*.163,y,z) for y,z in sidewall]
    tube('Panel seal',path,.0023,'Parker',7,True)
    for i in (0,2,4,6,7,9,10):
        v=V(path[i]).lerp(V((s*.16,-1.49,1.16)),.065)
        rivet(v+V((s*.002,0,0)),(s,0,0),.004,'Titanium',6)
    for k in range(6):
        y=-1.669+.019*k
        tube('Instrument vent',[(s*.164,y,1.291),(s*.164,y-.013,1.355)],.004,'Parker',6)
    tube('Ground strap',[(s*.174,-1.396,1.102),(s*.186,-1.444,1.091),(s*.197,-1.457,.973),(s*.191,-1.478,.91),(s*.172,-1.527,.895)],.008,'Titanium',9)
    for z in (1.076,.916):
        p=V((s*.181,-1.414-.103*(1.076-z)/.16,z))
        rivet(p,(s,0,0),.005)
# Recessed instruments with calibrated dials and individually articulated hands.
for k in range(6):
    x=(-.115 if k<3 else .115);z=.099-(k%3)*.097
    radius=.0405
    panel.panel('Instrument backing',x,z,.093,.095,.004,'Parker')
    rod('Gauge case',panel.p(x,z,.003),panel.p(x,z,.0145),.045,'Gunmetal',60,.044,.0012)
    rod('Gauge recess',panel.p(x,z,.0144),panel.p(x,z,.015),radius,'Dark',64)
    dimring('Retaining bezel',panel.p(x,z,.015),panel.normal,.0414,.0022,'Parker',64)
    dimring('Glass edge',panel.p(x,z,.017),panel.normal,.0397,.00088,'Gunmetal',64)
    nx=[];coords=[];fs=[]
    for a in span(0,2*pi,64)[:-1]:
        nx.append(panel.p(x+radius*cos(a),z+radius*sin(a),.0156))
        coords.append(((k%3+.5+cos(a)*.498)/3,1-(k//3+.5-sin(a)*.498)/2))
    uvmap(mesh('Dial '+str(k),nx,[tuple(range(64))],'DialPrint',False),coords)
    for u in (-1,1):
        rivet(panel.p(x+u*.036,z+.036,.005),panel.normal,.0025,'Steel',6)
    p=panel.p(x,z,.0181)
    part('Pointer'+str(k),p,'Nose')
    arm=panel.up
    beam('Counterbalance',p-arm*.012,p+arm*.018,.0036,.0011,'Parker',0)
    beam('Luminous hand',p-arm*.006,p+arm*.031,.0026,.0014,'DialHand',0)
    beam('Warning tip',p+arm*.028,p+arm*.034,.0016,.0014,'Red',0)
    rod('Needle spindle',p-panel.normal*.003,p+panel.normal*.0014,.0052,'Parker',12)
    rod('Bearing cap',p+panel.normal*.001,p+panel.normal*.0024,.0027,'Titanium',12)
    part('Nose')
for i,name in enumerate(('PowerPage','HoverPage')):
    z=.078-.142*i
    panel.card('Integrated avionics',0,z,.124,.139,.007,.016,'Parker',.007)
    panel.card('Anti-glare lip',0,z,.106,.122,.010,.007,'Rubber',.003)
    plate('Glass - '+name,panel.p(0,z,.0105),panel.up,panel.right,.100,.118,name)
    for j in range(4):
        for s in (-1,1):panel.key(s*.057,z+.042-.028*j,.007,.017,.007)
    for u in (-1,1):
        panel.screw(u*.056,z+.064,.0075)
        panel.screw(u*.056,z-.064,.0075)
panel.panel('Short master strip',0,-.181,.315,.067,.006,'Gunmetal')
for i,k in enumerate(['BAT','GEN','PUMP','IGN','START','STROBE','POS','LDG','CM','ARM']):
    panel.toggle((i-4.5)*.028,-.182,k,.006,k=='ARM')
for s in (-1,1):
    panel.panel('Crew warning group',s*.078,.175,.151,.042,.006,'Gunmetal')
    for j,t in enumerate((['WARN','CAUT','LOW RPM'] if s<0 else ['FUEL LOW','CHIP','FIRE'])):
        x=s*.078+(j-1)*.041
        panel.card('Annunciator '+t,x,.175,.039,.023,.009,.005,'Rubber',.002)
        panel.card('Lens '+t,x,.175,.036,.018,.01,.002,'Warning' if t in ('FIRE','WARN') else 'Caution',.002)
        # Thin legends used to merge with their own shadows at low pixel density.
        if ' ' in t:
            high,low=t.split()
            panel.text(high,x,.1791,.00865,.01054)
            panel.text(low,x,.1709,.00865,.01054)
        else:
            panel.text(t,x,.175,.0118,.01054)
# Lower knee plate merges into the sloping radio head.
box('Pedestal heel',(0,-1.117,.989),(.257,.116,.233),'Gunmetal',.012)
for s in (-1,1):
    box('Tunnel corner',(s*.136,-1.123,1.085),(.033,.114,.092),'Parker',.005)
    for j in range(4):
        rivet((s*.137,-1.064,1.055+.021*j),(0,1,0),.005,'Titanium',7)
part('Cabin')
