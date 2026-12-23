# Purpose-built compact, three-display flight deck. Face frames point towards the crew.
part('Nose')
material('FaceGlass',(11,19,23),.18,.24)
material('Tactical',(10,18,22),.15,.22)
material('PFD',(12,20,27),.15,.22)
material('PowerPage',(12,19,20),.15,.22)
material('RadioLED',(12,21,20),.12,.19)
material('Caution',(201,102,27),.03,.43)
material('Warning',(135,24,28),.02,.43)
R=V((-1,0,0))
Y=V((0,1,0))
Z=V((0,0,1))
class Face:
    def __init__(self,origin,tilt):
        self.a=(tilt,0,0) if isinstance(tilt,(int,float)) else tilt;self.M=basis(self.a);self.o=V(origin);self.up=self.M@Z;self.normal=self.M@Y;self.right=self.M@R
    def p(self,x,z,y):return self.o+x*self.right+z*self.up+y*self.normal
    def card(self,n,x,z,w,h,y=0,d=.009,m='Parker',r=.004):
        return rounded(n,self.p(x,z,y-d*.5),(w,d,h),r,m,self.M,min(.0013,d*.19),2)
    def text(self,t,x,z,h=.006,y=.0007,w=0):
        return label(t,self.p(x,z,y),self.right,self.up,h,m='DeckInk',w=w)
    def dial(self,x,z,r=.009,y=.006,mark='Stencil'):
        rod('Rotary trim',self.p(x,z,y-.001),self.p(x,z,y+.015),r,'Gunmetal',12,r*.93,.0008)
        rod('Dial face',self.p(x,z,y+.015),self.p(x,z,y+.0158),r*.79,'Rubber',12)
        box('Index',self.p(x,z+r*.48,y+.016),(.0013,.0008,r*.65),mark,0,self.M)
    def toggle(self,x,z,txt,y=0,guard=False):
        rod('Switch nut',self.p(x,z,y-.001),self.p(x,z,y+.004),.0068,'Titanium',6)
        rod('Toggle',self.p(x,z,y+.004),self.p(x,z-.006,y+.019),.0022,'Steel',7,.0032)
        # Keep a minimum gap to the next switch and to the raised guard.
        tag='STRB' if txt=='STROBE' else txt
        width=.024 if y>.005 else .040
        self.text(tag,x,z+.018,.0104,y+.00065,w=min(width,.0104*regions[tag][2]/regions[tag][3]))
        if guard:
            self.card('Guard',x,z,.016,.023,y+.024,.012,'Red',.0022)
            for k in (-1,1):self.card('Cage',x+k*.008,z,.002,.023,y+.017,.016,'Parker',.001)
    def screw(self,x,z,y=.0003):rivet(self.p(x,z,y),self.normal,.0024,'Titanium',6)
    def panel(self,n,x,z,w,h,y=0,m='Gunmetal',d=.008):
        self.card(n,x,z,w,h,y,d,m,.007)
        for a in (-1,1):
            for b in (-1,1):self.screw(x+a*(w*.5-.007),z+b*(h*.5-.007),y+.0001)
    def key(self,x,z,w=.012,h=.008,y=.007,t=None):
        box('Tactile key',self.p(x,z,y+.0015),(w,.0045,h),'Rubber',.001,self.M)
        if t:self.text(t,x,z,.0103 if t.isdigit() else (.006 if t in ('•','+','-') else .009),y+.00415)
    def display(self,name,key,x,z,w,h):
        self.panel('Instrument tray',x,z,w+.049,h+.045,.007,'Parker',.019)
        self.card('Screen recess',x,z,w+.006,h+.006,.008,.009,'Rubber',.004)
        plate('Glass - '+name,self.p(x,z,.009),self.up,self.right,w,h,name)
        for i in (-1,1):
            for j in range(5):
                self.key(x+i*(w/2+.013),z+(.4-j/5)*h,.009,.013)
            self.dial(x+i*(w/2+.013),z-h/2-.006,.0074)
        for j in range(5):self.key(x+w*(.38-.19*j),z-h/2-.012,.013,.007)
        self.text(key,x,z+h/2+.0118,.0125,.00785)
        self.text('BRT',x-w/2+.014,z+h/2+.0116,.0105,.0079)
        self.text('MODE',x+w/2-.017,z+h/2+.0116,.0105,.0079)
load('pedestal')
# Transmission tunnel, keypad and radio head
part('Cabin')
box('Tunnel',(0,-.728,.93),(.198,.938,.147),'Parker',.019)
poly('Radio rack',[(-1.198,.867),(-1.164,1.12),(-1.055,1.142),(-.535,.987),(-.535,.873)],0,0,.202,'Gunmetal',.013)
console=Face((0,-.831,1.084),73.4)
console.panel('Radio stack',-.027,0,.133,.383,0,d=.013)
console.panel('Lighting console',.07,0,.053,.383,0,d=.013)
console.text('AUDIO',-.027,.174,.012)
console.card('Radio recess',-.027,.132,.113,.054,.004,.012,'Parker',.004)
plate('Radio window',console.p(-.027,.132,.0043),console.up,R,.102,.042,'RadioLED')
for i,k in enumerate(['COM 1','COM 2','VOL']):
    console.dial(-.066+.038*i,.079,.010,0)
    console.text(k,-.066+.038*i,.098,.0096)
for j,row in enumerate([['1','2','3','CLR'],['4','5','6','ENT'],['7','8','9','SET'],['•','0','+','-']]):
    for i,k in enumerate(row):
        console.key(-.069+i*.028,.037-j*.022,.024,.018,0,k)
for i,k in enumerate(['VHF','INT','XPDR']):
    console.toggle(-.065+i*.038,-.077,k)
console.panel('Cover',-.027,-.135,.109,.06,.004,'Parker')
console.text('EMERGENCY',-.027,-.126,.0115,.0045)
console.text('JETTISON',-.027,-.144,.0105,.0045)
for j,k in enumerate(['FLOOD','DIM','RNG','BRT','RDR','LASER','IFF','TST']):
    z=.153-j*.041
    if j<4:console.dial(.07,z,.009,0);console.text(k,.07,z+.0165,.0096)
    else:console.toggle(.07,z,k)
# Lower footwell spans the glazing and returns into the cabin sills.
part('Nose')
floorSt=[(-1.806,.142,.766),(-1.73,.285,.751),(-1.615,.39,.749),(-1.49,.468,.765),(-1.338,.511,.789),(-1.196,.546,.814),(-1.07,.573,.833),(-.85,.59,.846),(-.77,.59,.855)]
# Return the footwell inside the curved sill, including its lower edge.
def floor_envelope(stations):
    from mathutils.bvhtree import BVHTree
    C.view_layer.update();graph=C.evaluated_depsgraph_get()
    v=[];faces=[]
    for item in ITEMS:
        if not item.name.startswith(('Longeron','Belly fairing','Chin glazing','Lower bow')):continue
        ob=item.evaluated_get(graph);me=ob.to_mesh();idx=len(v)
        v.extend(ob.matrix_world@pt.co for pt in me.vertices)
        faces.extend([idx+j for j in face.vertices] for face in me.polygons)
        ob.to_mesh_clear()
    shell=BVHTree.FromPolygons(v,faces)
    for y in span(-1.749,stations[-1][0],41):
        w,z=interp(y,stations)
        bottom=interp(y,profile)[1]
        z=max(z,bottom+.084)
        for h in (-.038,-.009,.013):
            for side in (-1,1):
                hit,_,_,d=shell.ray_cast(V((0,y,z+h)),V((side,0,0)),.95)
                if d is not None:w=min(w,d-.014)
        if w<.021:raise ValueError('Footwell must clear keel')
        yield y,w,z
floorSt=list(floor_envelope(floorSt))
rings('Pedal floor',[[(sx*w,y,z+sz) for sx,sz in [(-1,-.033),(1,-.033),(1,0),(-1,0)]] for y,w,z in floorSt],'Gunmetal',True,.004,False)
for s in (-1,1):
    tube('Sill trim',[(s*w,y,z) for y,w,z in floorSt],.009,'Parker')
    for k in range(4):
        d=.21+.042*k
        tube('Deck rib',[(s*d,y,z+.002) for y,w,z in floorSt if w>d+.009],.0025,'Parker',6)
load('seats')
# overhead panel
ceiling=Face((0,-.209,2.067),-78)
ceiling.panel('Overhead',0,0,.321,.201,.003,'Parker',.082)
for k,t in enumerate(('MAIN','STBY','INV','AVIONICS','AUX','ELT')):
    ceiling.toggle((k-2.5)*.044,.044,t,.003,k==5)
for k in range(9):
    ceiling.dial((k-4)*.032,-.031,.008,.004)
ceiling.text('RADIO',0,-.067,.012,.004)
