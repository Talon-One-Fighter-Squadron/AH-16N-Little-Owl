# Narrow instrument column, primary and backup instruments, cross-cabin display brackets.
# Local X on the panel goes to the right as viewed from either seat.
material('HoverPage',(14,19,24),.2,.18)
stampmat('DialPrint','Dials')
panel=Face((0,-1.179,1.345),9)
# The moulded shroud drops from the glare lip into the nose and widens towards the footwell.
outline=[(-1.875,.994),(-1.875,1.217),(-1.82,1.328),(-1.697,1.431),(-1.505,1.533),(-1.378,1.566),(-1.218,1.575),(-1.141,1.096),(-1.058,1.094),(-1.044,.82),(-1.314,.772),(-1.596,.777),(-1.767,.893)]
poly('Instrument pedestal',outline,0,0,.315,'Parker',.019)
sidewall=[(-1.828,1.07),(-1.822,1.235),(-1.767,1.319),(-1.677,1.396),(-1.508,1.483),(-1.326,1.512),(-1.25,1.513),(-1.19,1.094),(-1.144,1.069),(-1.141,.866),(-1.566,.841)]
panel.card('Equipment flange',0,-.006,.345,.459,-.002,.035,'Parker',.032)
panel.card('Equipment panel',0,-.004,.326,.436,.001,.011,'Gunmetal',.018)
panel.card('Shield ledge',0,.224,.338,.013,.044,.103,'Parker',.006)
panel.card('Soft edge',0,.225,.334,.012,.049,.008,'Rubber',.005)
for s in (-1,1):
    poly('Removable side panel',sidewall,0,s*.1595,.006,'Parker',.003)
    path=[(s*.163,y,z) for y,z in sidewall]
    tube('Panel seal',path,.0023,'Parker',7,True)
    for i in (0,2,4,6,7,9,10):
        v=V(path[i]).lerp(V((s*.16,-1.49,1.16)),.065)
        rivet(v+V((s*.002,0,0)),(s,0,0),.004,'Titanium',6)
    for k in range(6):
        y=-1.526+.019*k
        tube('Instrument vent',[(s*.164,y,1.291),(s*.164,y-.013,1.355)],.004,'Parker',6)
    # Elastomer mounting block, articulated display support, case and cooling fins.
    arm=V((s*.187,-1.241,1.348))
    p=V((s*.296,-1.204,1.379))
    box('Display root',arm,(.045,.088,.119),'Parker',.007)
    rod('Display support',arm,p,.023,'Titanium',12)
    rod('Tilt lock',p-Z*.048,p+Z*.048,.027,'Parker',14)
    # A primary video display in front of the left seat. Toe the secondary
    # display towards the crew to reduce foreshortening from either seat.
    M=Face((.315,-1.127,1.391),(14,0,3)) if s>0 else Face((-.323,-1.115,1.382),(14,0,-22))
    W=.216 if s>0 else .198
    H=.178 if s>0 else .163
    M.card('Display case',0,0,W+.054,H+.052,-.004,.059,'Gunmetal',.018)
    M.card('Display rear',0,0,W+.026,H+.025,-.064,.009,'Parker',.012)
    for a in (-1,1):
        for j in range(5):
            u=.034+.014*j
            box('Cooling rib',M.p((j-2)*.022,a*.044,-.074),(.009,.008,.052),'Gunmetal',.002,M.M)
    M.display('PFD' if s==1 else 'Tactical','MAIN' if s==1 else 'AUX',0,0,W,H)
    for j in (-1,1):
        o=M.p(j*.036,-.058,-.074);q=V((s*.196,-1.359,1.11+.029*j))
        rod('Data plug',o,o-M.normal*.025,.011,'Titanium',10)
        cable=[o-M.normal*.019,o-M.normal*.041,o-M.normal*.046-Z*.022,
            V((s*(.291-.029*j),-1.248,1.173)),V((s*(.263-.016*j),-1.263,1.103)),
            V((s*.24,-1.287,1.086+.012*j)),V((s*.228,-1.329,1.09+.024*j)),q]
        tube('Data loom',cable,.006 if j==1 else .0045,'Rubber',8)
        rod('Bushing',q,q-V((s*.032,0,0)),.013,'Parker',10)
        rod('Plug ring',q,q-V((s*.007,0,0)),.012,'Titanium',10)
    box('Wire tie',(s*.184,-1.359,1.11),(.035,.055,.105),'Parker',.006)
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
