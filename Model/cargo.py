# Fixed equipment and floor in the rear compartment. The removable pods are separate mesh groups.
part('Cabin')
rounded('Rear sill floor',(0,.003,.837),(1.279,.935,.048),.021,'Gunmetal',b=.007)
part('MissionRack',(0,-.16,.94),'Cabin')
# Shallow transverse electronics rack. The space behind it is open to the other door.
bay=Face((0,-.162,.942),-4.5)
def rackBox(n,dx,y,z,dims,m,bv=.003):
    box(n,bay.p(-dx,z,y),dims,m,bv,bay.M)
rackBox('Equipment plinth',0,0,-.043,(1.243,.285,.072),'Parker',.007)
rackBox('Mounting channel',0,0,-.005,(1.228,.226,.025),'Titanium')
rackBox('Avionics tray',0,0,.341,(1.145,.187,.681),'Parker',.006)
rackBox('Retaining lip',0,0,.684,(1.186,.209,.026),'Gunmetal')
rackBox('Top rim',0,0,.697,(1.178,.202,.006),'Titanium',.0014)
for side in (-1,1):
    for h in (.166,.35,.513):
        rackBox('Equipment bead',0,side*.096,h,(1.134,.009,.011),'Gunmetal',.001)
    for i in range(5):
        dx=(i-2)*.225
        rackBox('Rib',dx,side*.097,.339,(.018,.014,.657),'Gunmetal',.001)
        rackBox('Lift clip',dx+.074,side*.104,.645,(.018,.027,.084),'Parker')
        rackBox('Latch pin',dx+.074,side*.108,.683,(.024,.024,.009),'Titanium',.001)
        rackBox('Access cover',dx+.045,side*.101,.272,(.089,.009,.132),'Gunmetal')
    for i in range(22):
        dx=(i-10.5)*.05
        rackBox('Panel stop',dx,side*.11,.022,(.019,.018,.032),'Gunmetal',.002)
part('Cabin')
# Restrained soft covers over the aft wall, tied into the floor via two angled straps.
rounded('Aft lining',(0,.499,1.331),(1.118,.141,.919),.089,'Parker',(-5,0,0),.01)
for s in (-1,1):
    side='L' if s==1 else 'R'
    part('MissionRack')
    right=(0,s,0)
    end=s*.572
    rackBox('Rack end',end,0,.342,(.028,.183,.678),'Gunmetal')
    rackBox('Louver panel',s*.593,0,.344,(.022,.11,.663),'Panel',.004)
    for f in (-1,1):
        rackBox('Slide',s*.586,f*.087,.332,(.024,.012,.647),'Titanium',.001)
        rackBox('Shield angle',s*.606,f*.052,.346,(.007,.011,.639),'Gunmetal',.0014)
        for z in (.067,.311,.645):
            rivet(bay.p(-.6*s,z,f*.086),(s,0,0),.005,'Steel')
    for z in (.125,.364,.572):
        rackBox('Louver cutout',s*.605,0,z,(.006,.037,.086),'Dark',.002)
        for j in range(5):
            rackBox('Slat',s*.61,.001,z+j*.014-.028,(.007,.034,.0055),'Titanium',.0008)
    tube('Tie handle',[bay.p(-x*s,z,y) for x,y,z in [(.589,-.087,.358),(.639,-.088,.306),(.647,-.078,.301),(.647,.078,.301),(.639,.088,.306),(.589,.087,.358)]],.004,'Titanium',7)
    for f in (-1,1):
        rod('Isolation foot',(s*.539,-.156+f*.097,.853),(s*.539,-.156+f*.097,.914),.022,'Rubber',9)
        p=bay.p(-.492*s,.097,f*.091)
        tube('Equipment loom',[p,p+V((0,.028*f,-.025)),p+V((0,.047*f,-.092)),p+V((.028*s,.076*f,-.147)),p+V((.061*s,.095*f,-.157))],.006,'Parker',8)
    # Aft packs have tapered surfaces. Webbing follows their profile and terminates in a tie-down.
    def bayWall(y,z,w):return V((s*w,y+.067*(z-.85),z))
    profilePack=[(.105,.846),(.504,.846),(.5,1.779),(.116,1.769)]
    rings('Stowed pack',[[bayWall(y,z,w) for y,z in profilePack] for w in (.039,.575)],'Duck',True,.014,False)
    for z in (1.148,1.401):
        beam('Cargo strap',bayWall(.102,z,.584),bayWall(.483,z,.584),.012,.034,'Parker',.002)
        beam('Cargo strap',bayWall(.096,z,.028),bayWall(.096,z,.583),.012,.035,'Parker',.002)
        box('Buckle',bayWall(.089,z,.433),(.063,.015,.043),'Titanium',.004)
        box('Fold',bayWall(.083,z,.433),(.054,.009,.033),'Rubber',.002)
    for y in (.079,.48):
        p=bayWall(.301,1.308,.59)
        v=bayWall(y,.856,.601)
        d=(p-v).normalized()
        # Flat woven sides of the restraint
        sidevec=V((1,0,0)).cross(d)*.013
        mesh('Stay web',[p-sidevec,p+sidevec,v+sidevec,v-sidevec],[(0,1,2,3)],'Nylon',False,0,.003)
        dimring('Lashing eye',v,(s,0,0),.013,.003,'Titanium',11)
    dimring('Tension ring',bayWall(.301,1.306,.593),(s,0,0),.018,.003,'Titanium',12)
    beam('Fastening',bayWall(.301,1.318,.589),bayWall(.301,1.413,.589),.015,.028,'Parker',.002)
    tube('Lock wire',[bayWall(.122,1.762,.537),(.562*s,.229,1.808),(.602*s,.442,1.838),(.611*s,.488,1.837)],.0031,'Titanium',6)
    beam('Edge tape',bayWall(.122,.86,.584),bayWall(.122,1.759,.584),.012,.027,'Parker',.001)
    part('Cabin')
    # Cabin ceiling attachment and the visible part of the transmission cover.
    rod('Tie-down socket',(.578*s,.48,1.837),(.632*s,.48,1.837),.026,'Parker',12)
    part('MissionRack')
    beam('Upper track',(.32*s,-.303,1.964),(.389*s,.404,1.952),.042,.022,'Gunmetal')
    part('Cabin')
    # These fixtures must remain supported with the mission rack removed.
    beam('Headset carrier',(s*.304,-.291,1.895),(s*.309,-.270,2.188),.056,.035,'Parker',.005)
    rod('Headset jack',(s*.201,-.330,1.964),(s*.289,-.287,1.974),.013,'Gunmetal',10)
    beam('Rear rack seat',(s*.383,.344,1.950),(s*.383,.344,2.030),.045,.035,'Gunmetal',.003)
    box('Ceiling connector',(.283*s,-.317,1.834),(.176,.096,.18),'Gunmetal',.008,(-12,0,0))
    for i in range(4):
        box('Circuit protector',(s*.273+(i-1.5)*.032,-.366,1.838),(.015,.016,.053),'Parker',.001,(-12,0,0))
    tube('Headset lead',[(s*.337,-.381,1.866),(s*.321,-.395,1.781),(s*.246,-.398,1.754),(s*.214,-.378,1.795),(s*.201,-.334,1.939),(s*.209,-.321,1.978)],.004,'Rubber',7)
    part('Cabin')
    # The payload centre sits below the mounted short pylon between both sway braces.
    x=1.432*s;yc=-.052;zc=.491
    part('Cargo'+side,(x,yc,zc),'Pylon'+side)
    # Faceted hull, ramped ends, chamfered corners, elastomer seal, access hatches.
    def bin_ring(y,w,base,top,c=.047):
        return [(x+dx,yc+y,z) for dx,z in [(-w+c,base),(w-c,base),(w,base+c),(w,top-.028),(w-.028,top),(-w+.028,top),(-w,top-.028),(-w,base+c)]]
    def skin_bin(n,t,m,b):
        rings(n,[bin_ring(*i) for i in t],m,True,b,False)
    skin_bin('Forward end frame',[(-.862,.211,.302,.642),(-.752,.264,.268,.642),(-.718,.266,.258,.642)],'Carbon',.009)
    skin_bin('Rear end frame',[(.718,.266,.258,.642),(.781,.234,.279,.642),(.848,.19,.32,.642)],'Carbon',.009)
    box('Pod deck',(x,yc,.27),(.524,1.446,.032),'Carbon',.006)
    box('Pod liner',(x-s*.249,yc,.464),(.033,1.443,.356),'Parker',.005)
    for sign in (-1,1):
        box('Locking foot',(x+s*.214,yc+.711*sign,.45),(.033,.013,.287),'Gunmetal',.003)
        box('Liner brace',(x-s*.226,yc+.56*sign,.436),(.009,.062,.293),'Gunmetal',.002)
    for j in range(10):
        u=x+s*(j-4.5)*.0478
        for y in [-.631,.631]:
            rod('Pod roller',(u,yc+y-.047,.281),(u,yc+y+.047,.281),.0154,'Titanium',12)
    skin_bin('Pod seal',[(-.866,.205,.642,.668,.006),(-.756,.26,.642,.668,.006),(.65,.26,.642,.668,.006),(.848,.187,.642,.668,.006)],'Rubber',.003)
    skin_bin('Pod lid',[(-.872,.204,.652,.726,.012),(-.753,.267,.652,.726,.012),(.652,.267,.652,.726,.012),(.857,.187,.652,.726,.012)],'Panel',.006)
    box('Lug bridge',(x,yc,.729),(.163,.349,.0179),'Titanium',.003)
    for y in (-.547,.547):
        part('Cargo'+side)
        box('Pod hatch',(x,yc+y,.73),(.366,.398,.013),'Gunmetal',.006)
        box('Pod hatch flange',(x,yc+y,.737),(.345,.367,.012),'Carbon',.004)
        for d in (-1,1):
            rod('Hinge',(x-s*.16,yc+y+.079*d,.743),(x-s*.16,yc+y+.136*d,.743),.012,'Titanium',8)
            rivet((x+s*.154,yc+y+d*.156,.744),Z,.006,'Steel')
        box('Hand pull',(x+s*.13,yc+y,.748),(.028,.104,.012),'Parker',.003)
        box('Hinge block',(x+s*.269,yc+y,.679),(.044,.213,.04),'Gunmetal',.004)
        for j in (-1,1):
            rod('Door hinge plate',(x+s*.287,yc+y+j*.063,.669),(x+s*.287,yc+y+j*.105,.669),.015,'Gunmetal',12)
        part('CargoDoor'+side,(x+s*.287,yc,.669),'Cargo'+side)
        rod('Door barrel',(x+s*.287,yc+y-.061,.669),(x+s*.287,yc+y+.061,.669),.014,'Titanium',14)
        box('Door knuckle',(x+s*.276,yc+y,.636),(.028,.082,.069),'Parker',.002)
        box('Stiffening rail',(x+s*.277,yc+y,.471),(.017,.04,.315),'Gunmetal',.004)
        box('Latch housing',(x+s*.287,yc+y,.564),(.033,.077,.116),'Parker',.006)
        box('Toggle catch',(x+s*.303,yc+y,.567),(.018,.046,.081),'Titanium',.005)
        for a in (-1,1):
            rivet((x+s*.312,yc+y,.568+a*.026),(s,0,0),.005,'Steel')
    box('Pod door',(x+s*.253,yc,.461),(.032,1.421,.346),'Carbon',.009)
    box('Lower door bead',(x+s*.27,yc,.318),(.021,1.416,.056),'Gunmetal',.007)
    for y in (-.292,.292):
        box('Rub rail',(x+s*.269,yc+y,.461),(.021,.027,.299),'Panel',.004)
        for z in (.342,.583):rivet((x+s*.281,yc+y,z),(s,0,0),.006,'Titanium')
    for z in (.347,.57):
        for u in (-1,1):
            box('Draw bead',(x+s*.269,yc+u*.416,z),(.014,.163,.028),'Panel',.006)
    part('Cargo'+side)
    for d in (-1,1):
        box('Wear runner',(x+d*.16,yc,.254),(.033,1.286,.025),'Parker',.006)
    part('CargoDoor'+side)
    for j in range(15):
        rivet((x+s*.268,yc-.599+j*.083,.61),(s,0,0),.005,'Titanium')
    label('cargo',(x+s*.272,yc,.526),right,Z,.025)
    label('carry',(x+s*.272,yc,.381),right,Z,.019)
    box('Placard',(x+s*.273,yc,.455),(.006,.309,.071),'Parker',.002)
    label('unit',(x+s*.278,yc,.455),right,Z,.043)
    COL['CargoDoor'+side].hide_render='--pods' not in args
    COL['CargoDoor'+side].hide_viewport='--pods' not in args and '--export' not in args
    part('Cargo'+side)
    for dx in (-1,1):
        box('Corner cap',(x+dx*.176,yc-.867,.474),(.029,.022,.232),'Gunmetal',.005)
    label('lift',(x,yc-.867,.486),(1,0,0),Z,.034)
    COL['Cargo'+side].hide_render='--pods' not in args
    COL['Cargo'+side].hide_viewport='--pods' not in args and '--export' not in args
# Removable inserts are also individually rendered after unloading. They share the
# native cargo footprint and sit inside the lidded pod without intersecting its walls.
for fuel in (True,False):
    tag='SupplyFuel' if fuel else 'SupplyAmmo'
    part(tag,(0,0,0))
    if fuel:
        rounded('Bladder skid',(0,0,-.142),(.417,1.382,.04),.016,'Gunmetal',b=.004)
        rounded('Flexible cell',(0,0,-.003),(.411,1.374,.273),.06,'Duck',b=.018)
        for y in (-.513,-.197,.27,.554):
            rounded('Retention band',(0,y,-.003),(.423,.047,.29),.064,'Nylon',b=.005)
        for y in (-.413,.437):
            rod('Fill port',(0,y,.11),(0,y,.156),.058,'Gunmetal',14)
            rod('Dust cover',(0,y,.148),(0,y,.165),.046,'Titanium',16)
            box('Tab',(0,y,.167),(.067,.015,.011),'Parker',.003)
        for s in (-1,1):
            box('Contents card',(s*.207,.031,0),(.005,.353,.086),'Parker',.002)
            label('fuelbox',(s*.211,.031,0),(0,s,0),Z,.033)
    else:
        box('Pallet skid',(0,0,-.144),(.422,1.37,.037),'Gunmetal',.011)
        for y in (-.456,0,.456):
            rounded('Transit case',(0,y,-.009),(.407,.432,.237),.012,'Nylon',b=.006)
            rounded('Sealing ring',(0,y,.112),(.42,.443,.02),.007,'Rubber',b=.002)
            rounded('Case lid',(0,y,.139),(.421,.445,.041),.012,'Duck',b=.004)
            for s in (-1,1):
                for dy in (-.14,.14):
                    box('Latch',(s*.211,y+dy,.088),(.016,.053,.089),'Titanium',.004)
                label('ammo',(s*.205,y,-.023),(0,s,0),Z,.028)
    for y in (-.631,.631):
        box('Pallet foot',(0,y,-.16),(.433,.065,.016),'Parker',.003)
    COL[tag].hide_render=True
    COL[tag].hide_viewport='--export' not in args
part('Cabin')

