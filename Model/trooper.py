"""Original troop kit. Pivots in a relaxed bind pose, one atlas, sixteen articulated segments.
The local game has no animated dismount rig. Keep all weights and pivots in this file's coordinate frame.
"""
def operator_mesh():
    a=material("FieldKit",(76,74,63),.047,.661)
    p=a.node_tree.nodes.get('Principled BSDF')
    a.node_tree.links.new(tex(a,"FieldKit").outputs[0],p.inputs['Base Color'])
    # Atlas zones: mottled field cloth, green, coyote, sand, carbon, rubber,
    # face wrap, leather, tape, phosphated steel, nickel, name strip, lens.
    rnd=random.Random(971)
    kit="FieldKit"
    def uv(o,k):
        me=o.data
        if k==0:x,y,w=0,0,512
        else:x,y,w=[(u*256,v*256,256) for v in range(4) for u in range(4) if v>=2 or u>=2][k-1]
        layer=me.uv_layers.new(name='UVMap')
        lo=V(tuple(min(v.co[i] for v in me.vertices) for i in range(3)))
        hi=V(tuple(max(v.co[i] for v in me.vertices) for i in range(3)))
        cent=(lo+hi)*.5
        scale=min(973 if k==0 else 1124,(w-27)/max(.05,max(hi-lo)))
        cut=(w-22-max(hi-lo)*scale)*.5
        ox=x+.5*w+rnd.uniform(-cut,cut);oy=y+w*.5+rnd.uniform(-cut,cut)
        if k==12:oy=y+106;scale=2550
        for f in me.polygons:
            ax=max(range(3),key=lambda i:abs(f.normal[i]))
            u,v=[(1,2),(0,2),(0,1)][ax]
            for j in f.loop_indices:
                co=me.vertices[me.loops[j].vertex_index].co-cent
                layer.data[j].uv=((ox+min(121,max(-121,co[u]*scale)) if k==12 else ox+co[u]*scale)/1024,1-(oy-co[v]*scale)/1024)
        return o
    H=.935
    def v(x,y,z):return V((x,y,z+H))
    def ctl(n,x,y,z):
        return part('Man'+n,v(x,y,z),'ManHip' if n!='Hip' else None)
    def soft(n,pt,d,k=0,rot=(0,0,0),seg=10,num=6):return uv(oval(n,v(*pt),d,kit,seg,num,rot),k)
    def sq(n,pt,d,k,b=0,rot=(0,0,0)):
        ob=box(n,v(*pt),d,kit,0,rot)
        if b>0:finish(ob,b,1)
        return uv(ob,k)
    def cyl(n,p,q,r,k,seg=8,r2=None):return uv(rod(n,v(*p),v(*q),r,kit,seg,r2),k)
    def cord(n,pts,r,k):return uv(tube(n,[v(*pt) for pt in pts],r,kit,5),k)
    # z / half width / fore-aft depth / y / lateral offset. Slightly uneven folds.
    def form(n,x,profile,k=0,N=10,p=.91,creases=0):
        loops=[]
        for j,row in enumerate(profile):
            z,w,d,y,off=(list(row)+[0,0])[:5]
            loop=[]
            for i in range(N):
                a=i*math.tau/N
                q=.55*sin(a*3.0+j*.63)+.45*cos(a*4.0-j*1.26)
                r=1+q*creases
                loop.append(v(x+off+w*r*spow(cos(a),p),y+d*r*spow(sin(a),p),z+creases*.057*sin(a*2+j)))
            loops.append(loop)
        return uv(rings(n,loops,kit),k)
    # Sling-mounted personal kit travels with its own bone, so that both hands
    # can leave the fore-end and take weight on the descent line.
    ctl('Hip',0,0,0)
    ctl('Kit',0,-.232,.352)
    def kitbox(n,x,z,w,d,h,ma=4,y=0,tilt=0,b=.002):
        return sq(n,(x,y-.232,z+.352),(w,d,h),ma,b,(0,tilt,0))
    def barrel(n,z,e,r,ma=4,x=0):
        cyl(n,(x,-.232,z+.352),(x,-.232,e+.352),r,ma,9)
    kitbox('Receiver body',-.007,-.026,.061,.052,.182,4,b=.004)
    kitbox('Ejection cover',.001,-.013,.02,.056,.092,9)
    kitbox('Latch',.011,-.081,.014,.064,.025,5)
    kitbox('Magazine',-.073,.001,.122,.029,.055,9,tilt=-8,b=.005)
    kitbox('Magazine heel',-.136,-.008,.01,.035,.056,4,tilt=-8)
    for z in [-.013,.002,.017]:kitbox('Pressing',-.086,z,.082,.032,.004,4,tilt=-8,b=0)
    kitbox('Pistol grip',-.072,-.093,.091,.034,.033,5,tilt=-17,b=.005)
    kitbox('Guard',-.053,-.047,.007,.015,.053)
    kitbox('Shoulder rest',-.018,-.21,.057,.039,.131,4,b=.007)
    kitbox('Stock comb',.009,-.187,.021,.042,.118,4)
    kitbox('Buttpad',-.029,-.266,.116,.038,.022,5)
    barrel('Tube',-.204,-.1,.018)
    barrel('Hand guard',.049,.205,.029,4)
    kitbox('Optic rail',.026,.046,.012,.023,.312,4)
    for i in range(10):
        kitbox('Rail rib',.032,.077+i*.013,.005,.028,.006,9,b=0)
        kitbox('Cooling slot',-.009,.077+i*.013,.013,.059,.007,5,b=0)
    kitbox('Sight foot',.042,-.013,.027,.033,.052,5)
    barrel('Reflex sight',-.049,.033,.021,4,.066)
    barrel('Sight window',.033,.034,.016,12,.066)
    kitbox('Sight post',.042,.169,.027,.022,.013,4)
    barrel('Barrel',.201,.334,.0105)
    barrel('Tip',.299,.334,.015,5)
    barrel('Muzzle',.334,.337,.009,9)
    kitbox('Tension loop',-.007,.058,.058,.071,.017,2)
    kitbox('Sling attachment',0,-.154,.033,.058,.022,2)
    ctl('Hip',0,0,0)
    form('Fatigues • yoke',0,[(-.096,.095,.063,.015),(-.063,.166,.102,.01),(-.006,.179,.111),(.083,.158,.108),(.116,.143,.085)],0,14,.78,.036)
    form('Harness belt',0,[(.048,.176,.124),(.054,.179,.128),(.097,.176,.124),(.101,.163,.116)],2,14,.74)
    sq('Quick release',(0,-.13,.076),(.076,.02,.04),9,.005)
    sq('Belt tongue',(0,-.142,.075),(.045,.006,.026),4)
    for s in [-1,1]:
        sq('Loop',(s*.103,-.115,.073),(.024,.017,.062),1,.003,(0,0,14*s))
        sq('Field dressing',(s*.162,.042,.043),(.052,.087,.095),1,.01)
        sq('Fold over',(s*.175,.042,.061),(.041,.089,.028),2,.003)
    ctl('Torso',0,0,.074)
    form('Blouse',0,[(.02,.126,.086),(.114,.163,.113),(.22,.159,.106),(.349,.189,.116),(.45,.2,.124),(.511,.184,.105),(.55,.128,.089),(.564,.061,.063)],0,14,.85,.041)
    form('Plate carrier',0,[(.134,.148,.114),(.149,.176,.139),(.298,.186,.147),(.43,.171,.136),(.502,.143,.123),(.52,.111,.101)],1,12,.64)
    sq('Back insert',(0,.124,.317),(.288,.045,.331),1,.024)
    for h in [.208,.27,.333,.396,.459]:
        sq('Back web',(0,.146,h),(.271,.012,.022),2)
    for i in (-1,0,1):
        x=i*.088
        sq('Front pouch',(x,-.142,.256),(.083,.066,.178),2,.008,(-4,0,0))
        sq('Lid',(x,-.157,.334),(.085,.063,.046),1,.006)
        sq('Lashing',(x,-.174,.254),(.021,.011,.149),1,.003)
        sq('Retainer',(x,-.189,.333),(.03,.013,.018),4)
    for z in (.376,.415,.454):sq('Chest web',(0,-.136,z),(.214,.014,.019),2)
    for s in (-1,1):
        cord('Shoulder yoke',[(s*.119,-.123,.394),(s*.119,-.106,.498),(s*.118,-.058,.552),(s*.119,.038,.557),(s*.121,.101,.502),(s*.119,.119,.43)],.031,1)
        sq('Fastex',(s*.119,-.131,.472),(.066,.017,.043),4,.006,(-13,0,0))
        sq('Web facing',(s*.119,-.142,.472),(.044,.011,.028),3,.002,(-13,0,0))
        for h in [.197,.244,.29,.338]:
            sq('Side web',(s*.18,.016,h),(.015,.138,.019),2)
    sq('Receiver pouch',(-.135,-.124,.378),(.063,.069,.102),1,.007)
    sq('Push to talk',(-.135,-.153,.409),(.057,.03,.07),4,.006)
    cyl('PTT cap',(-.135,-.167,.418),(-.135,-.174,.418),.017,9)
    cord('Radio lead',[(-.154,-.148,.4),(-.177,-.112,.444),(-.139,-.099,.529),(-.094,-.047,.555),(-.079,.015,.607)],.005,5)
    # Broad, flat webbing and a lower retention clip. The dark seam stands
    # away from the underlying olive carrier, even on the night variant.
    for t in (-1,0,1):
        sq('Reinforcement',(t*.089,-.179,.229),(.075,.013,.027),3,.001)
    sq('Chest ID',(.009,-.148,.43),(.127,.008,.045),4,.002)
    for x in (-.036,-.028,-.016,-.012,0,.008,.016,.027,.031,.039):
        sq('Reflector',(x,-.154,.431),(.003,.002,.016),8)
    sq('Guide',(.096,-.168,.365),(.034,.027,.043),9,.003,(-21,0,-12))
    for j in (-1,1):
        cord('Sling web',[(.127+j*.006,-.039,.548),(.119+j*.006,-.123,.499),(.097+j*.006,-.173,.377),(.054+j*.006,-.196,.339)],.008,2)
    # Soft collar and balaclava, neck overlaps the pivot even looking outboard.
    form('Collar',0,[(.482,.109,.078),(.546,.099,.092),(.57,.111,.086),(.597,.092,.075),(.623,.063,.069)],6,10,.94,.057)
    ctl('Head',0,0,.581)
    form('Face wrap',0,[(.552,.052,.069),(.588,.069,.07,-.027),(.608,.074,.092,-.035),(.666,.082,.105,-.023),(.701,.083,.102,-.015),(.759,.077,.093,-.009),(.783,.056,.072)],6,14)
    for s in (-1,1):
        soft('Chin pad',(s*.046,-.059,.613),(.031,.045,.021),1,seg=8,num=4)
    # Compound-curved, gasketed goggles wrap around the bridge.
    form('Goggle band',0,[(.662,.088,.105,-.012),(.709,.097,.115,-.012)],4,14,.83)
    for k in range(3):
        cord('Mask fold',[(-.071,-.057,.639-k*.017),(-.04,-.113,.638-k*.018),(0,-.133,.643-k*.019),(.041,-.107,.633-k*.017),(.072,-.057,.646-k*.019)],.0064-k*.0008,6)
    soft('Nose bridge',(0,-.126,.653),(.022,.02,.029),6,(10,0,0),8,5)
    for s in (-1,1):
        seal=[(s*x,y,z) for x,y,z in [(0,-.15,.702),(.016,-.151,.712),(.058,-.139,.713),(.088,-.104,.701),(.091,-.102,.678),(.065,-.132,.663),(.027,-.151,.661),(.012,-.148,.679),(0,-.145,.679)]]
        uv(rings('Goggle',[list(map(lambda t:v(*t),seal)),[v(x,y+.035,z) for x,y,z in seal]],kit,True,0,False),5)
        lens=[v(s*.045+(x-s*.045)*.887,y-.002,.689+(z-.689)*.765) for x,y,z in seal]
        uv(rings('Smoked visor',[lens,[t+V((0,.009,0)) for t in lens]],kit,True,0,False),12)
        cord('Lower seal',seal[4:],.003,4)
        cyl('Side comms',(s*.079,.006,.671),(s*.116,.006,.671),.056,4,11,.044)
        soft('Ear cup',(s*.112,.006,.671),(.018,.04,.048),1,seg=9,num=5)
        sq('Cup hinge',(s*.125,.019,.694),(.009,.02,.043),9,.003)
        cord('Strap',[(s*.092,.013,.666),(s*.075,-.042,.612),(s*.05,-.07,.593)],.009,2)
    cord('Mic',[(-.123,.004,.656),(-.135,-.057,.642),(-.099,-.115,.63),(-.031,-.148,.628)],.0038,4)
    soft('Mic tip',(-.022,-.149,.628),(.022,.011,.012),5,seg=7,num=4)
    form('Helmet lip',0,[(.703,.107,.123),(.712,.116,.14),(.728,.116,.143)],4,16)
    form('Ballistic shell',0,[(.714,.116,.14),(.735,.117,.141),(.787,.104,.12),(.82,.079,.095),(.835,.05,.058),(.84,.017,.022)],0,16,.94,.014)
    for s in (-1,1):
        sq('Helmet rail',(s*.112,-.002,.746),(.014,.139,.031),1,.005,(-6,0,0))
        sq('Hook patch',(s*.098,.006,.78),(.011,.092,.039),2,.003,(0,-s*27,0))
        for i in (-1,1):cyl('Stud',(s*.107,.044*i,.745),(s*.121,.044*i,.745),.006,9,6)
        cord('Shock cord',[(s*.097,-.059,.755),(s*.05,-.023,.831),(s*.062,.057,.818),(s*.089,.095,.757)],.003,1)
    sq('Rear battery',(0,.133,.745),(.119,.037,.06),4,.007,(11,0,0))
    sq('Optic shoe',(0,-.133,.756),(.063,.02,.079),1,.007,(-17,0,0))
    sq('Ratchet',(0,-.15,.77),(.037,.025,.041),9,.003)
    cyl('Lift arm',(-.046,-.153,.795),(.046,-.153,.795),.014,4)
    for s in (-1,1):
        x=.031*s
        cyl('Folded optic',(x,-.145,.755),(x,-.121,.846),.024,4,10,.021)
        cyl('Cap ring',(x,-.124,.836),(x,-.12,.852),.026,5,10)
        cyl('Objective',(x,-.12,.852),(x,-.119,.854),.019,12,10)
    for s,side in [(1,'L'),(-1,'R')]:
        x=.189*s
        ctl('Arm'+side,x,0,.484)
        form('Sleeve',x,[(.142,.039,.047),(.168,.063,.062),(.205,.066,.068,.007),(.212,.06,.061),(.25,.073,.072),(.28,.067,.074),(.297,.071,.077),(.308,.065,.069),(.323,.079,.076),(.343,.071,.073),(.415,.073,.087),(.468,.072,.083),(.507,.067,.069),(.533,.034,.051)],0,10,.91,.081)
        sq('Arm pocket',(x+s*.062,.002,.393),(.034,.121,.119),0,.009)
        sq('Unit tab',(x+s*.081,-.002,.409),(.007,.081,.058),1,.002)
        for j in (-1,1):sq('Tab mark',(x+s*.085,j*.013,.413),(.003,.032,.009),8,0,(-26*j,0,0))
        for j in (-1,1):
            sq('Bicep seam',(x+s*.074,.002,.38+j*.048),(.006,.115,.007),2,.001)
        ctl('Fore'+side,x,0,.182)
        form('Sleeve lower',x,[(-.124,.031,.032),(-.102,.043,.053),(-.082,.054,.052),(-.076,.046,.049),(-.025,.062,.06),(.032,.063,.068),(.107,.07,.064),(.125,.059,.071),(.168,.061,.06),(.196,.057,.059),(.224,.037,.033)],0,10,.95,.069)
        form('Cuff',x,[(-.109,.042,.048),(-.102,.052,.054),(-.081,.052,.055)],1,10)
        form('Forearm strap',x,[(.035,.062,.068),(.067,.069,.071)],1,10)
        sq('Cuff cinch',(x+s*.045,-.002,-.096),(.019,.038,.023),2,.003)
        ctl('Hand'+side,x,0,-.088)
        soft('Palm',(x,-.004,-.157),(.036,.047,.066),7,(0,0,0),9,6)
        form('Wrist seal',x,[(-.143,.037,.044),(-.108,.04,.043),(-.091,.035,.035)],4,8)
        sq('Backhand',(x+s*.023,-.007,-.162),(.024,.076,.058),1,.009)
        for j in range(4):
            y=(j-1.5)*.019-.005
            z=-.19+.006*abs(j-1)
            cyl('Grip',(x+.019*s,y,z+.012),(x+.002*s,y,z-.036),.012,7,6,.01)
            cyl('Tip',(x+.002*s,y,z-.036),(x-.026*s,y,z-.028),.011,4,6,.008)
        cyl('Thumb',(x,-.034,-.15),(x-.041*s,-.035,-.19),.016,7,7,.013)
        x=.102*s
        ctl('Thigh'+side,x,0,0)
        form('Trouser leg',x,[(-.474,.04,.039),(-.451,.068,.068),(-.421,.076,.084),(-.379,.084,.082),(-.353,.075,.077),(-.31,.084,.096),(-.227,.088,.093),(-.132,.094,.112),(-.036,.097,.105),(.016,.087,.092),(.052,.066,.08)],0,12,.94,.066)
        sq('Thigh pouch',(x+s*.085,.001,-.203),(.039,.135,.149),0,.013)
        sq('Pocket flap',(x+s*.103,.001,-.149),(.026,.138,.049),1,.006)
        sq('Pocket tab',(x+s*.115,.001,-.155),(.01,.02,.041),2)
        form('Knee strap',x,[(-.383,.087,.086),(-.352,.087,.086)],1,10)
        ctl('Shin'+side,x,0,-.431)
        form('Gaiter',x,[(-.786,.053,.055),(-.752,.064,.065),(-.723,.068,.069),(-.71,.06,.06),(-.69,.068,.066,.005),(-.639,.071,.073,.015),(-.578,.078,.083,.014),(-.516,.073,.08,.005),(-.499,.063,.075),(-.464,.078,.078),(-.427,.076,.08),(-.389,.048,.056)],0,10,.92,.065)
        form('Lower strap',x,[(-.541,.073,.087,.009),(-.511,.076,.089,.009)],1,10)
        soft('Kneepad',(x,-.065,-.448),(.074,.041,.094),1,seg=10,num=6)
        soft('Knee cap',(x,-.084,-.447),(.064,.028,.074),9,seg=9,num=5)
        for h in (-.471,-.448,-.425):sq('Kneepad rib',(x,-.109,h),(.068,.009,.009),4,.003)
        form('Laced boot top',x,[(-.864,.05,.058),(-.813,.061,.073),(-.76,.053,.057),(-.733,.059,.061)],7,10,.84)
        ctl('Boot'+side,x,0,-.835)
        form('Boot sole',x,[(-.935,.051,.124,-.062),(-.926,.058,.14,-.064),(-.901,.06,.14,-.064)],4,12,.64)
        form('Boot upper',x,[(-.906,.058,.137,-.065),(-.872,.059,.134,-.064),(-.856,.058,.122,-.06),(-.817,.055,.075,-.015),(-.796,.049,.062,-.002)],7,12,.71,.027)
        form('Toe cap',x,[(-.907,.055,.056,-.153),(-.883,.055,.054,-.151),(-.867,.047,.045,-.141)],6,10,.84)
        for dz in range(4):
            y=-.105+.015*dz;z=-.823+.016*dz
            cyl('Laces',(x-.033,y,z),(x+.033,y,z-.009),.003,2,5)
        for j in range(5):sq('Tread',(x,-.157+.048*j,-.933),(.079,.024,.007),5)
    part('Cabin')
operator_mesh()
