# Open rotor well. The two forward cowl cheeks wrap the gearbox independently.
part('Cowl',(0,.541,2.341),'Cabin')
cowl=[(-.265,.27,2.23,.021),(-.197,.288,2.304,.116),(-.12,.31,2.361,.177),(.062,.322,2.387,.197),(.327,.331,2.37,.215),(.606,.319,2.335,.229),(.944,.303,2.323,.229),(1.215,.278,2.31,.226),(1.386,.261,2.308,.213),(1.424,.254,2.309,.204)]
def skirt(y,a,s,off=0):
    w,z,h=interp(y,cowl)
    top=spow(cos(a),.456)
    return V((s*(w+off)*spow(sin(a),.437),y+(.078*top if y>1.395 else max(0,y-1.19)*.38*top),z+(h+off)*top))
# Radiused front rising into the shroud. Deep cutout through centreline at the mast.
for s in (-1,1):
    T=[(-.258,.248,2.258,.032,.022),(-.222,.248,2.294,.059,.09),(-.181,.247,2.32,.072,.128),(-.125,.238,2.347,.081,.164),(-.019,.23,2.373,.092,.193),(.084,.211,2.388,.11,.198),(.185,.187,2.383,.14,.201),(.29,.158,2.398,.17,.181)]
    def shroud(y,a):
        offset,z,w,h=interp(y,T)
        t=spow(cos(a),.59);u=spow(sin(a),.558)
        slide=max(.0,.117-y)*.28*t
        return (s*(offset+w*u),y+slide,z+h*t)
    rings('Gearbox cheek',[[shroud(y,a) for a in span(0,pi*2,32)[:-1]] for y in span(-.258,.29,24)],'Carbon')
    tube('Cheek leading seam',[shroud(y,.138) for y in span(-.258,.218,23)],.0023,'Gunmetal',6)
    for y in (-.106,.061,.163):
        w,c,h=interp(y,cowl)
        rivet((s*w,y,c),(s,0,0),.004,'Parker',6)
    # Thin rolled edges on the side scoops at the bottom of the fairing.
    shed=[(-.276,2.228),(-.237,2.356),(.106,2.343),(.096,2.246)]
    poly('Cowl inlet fence',shed,0,s*.368,.014,'Panel',.003)
    poly('Inlet floor',[(-.28,2.213),(-.233,2.237),(.11,2.259),(.111,2.204)],0,s*.337,.079,'Gunmetal',.003)
    beam('Inlet flange',(s*.372,-.266,2.358),(s*.372,.107,2.345),.03,.008,'Titanium',.0015)
    poly('Flow guide',[(.167,2.193),(.086,2.408),(.112,2.428),(.234,2.192)],0,s*.384,.018,'Carbon',.003)
    box('Snubber foot',(s*.333,-.311,2.217),(.051,.059,.017),'Parker',.003)
    rod('Snubber',(s*.334,-.309,2.222),(s*.343,-.287,2.275),.013,'Titanium',9,.008)
# Full rear housing with a raked trailing edge.
Yc=[.189,.21,.24,.27,.326]+span(.365,1.381,21)+[1.406,1.424]
def fairSection(y,a):
    v=skirt(y,a,1)
    if y<.31:
        f=((.31-y)/.121)**1.6
        v.x*=1-.395*f
        v.z=2.339+(v.z-2.339)*(1-.146*f)
    return v
rings('Aft drive cowl',[[fairSection(y,a) for a in span(0,pi*2,48)[:-1]] for y in Yc],'Carbon')
tube('Aft crimp',[skirt(1.392,a,1,.001) for a in span(0,pi*2,48)[:-1]],.004,'Gunmetal',6,True)
rounded('Inside transmission bulkhead',(0,.233,2.402),(.392,.079,.289),.045,'Parker',b=.01)
# Shadowed drive shaft, swashplate, bell cranks and service lines visible between the two raised shoulders.
part('Mast',(0,0,2.398),'Cabin')
def collar(name,z0,z1,r,t,m='Gunmetal',k=24):
    return rod(name,(0,0,z0),(0,0,z1),r,m,k,t,.0025)
collar('Gearbox foot',2.223,2.298,.155,.151)
collar('Casting',2.274,2.4,.13,.098,'Parker')
collar('Gearbox ring',2.351,2.367,.128,.125,'Titanium')
collar('Mast bearing',2.391,2.41,.118,.11)
collar('Shaft',2.398,2.596,.064,.056,'Steel')
for j in range(8):
    a=(j+.4)*pi/4;v=V((cos(a),sin(a),0))
    rod('Stud',v*.109+V((0,0,2.364)),v*.109+V((0,0,2.375)),.008,'Titanium',6)
for s in (-1,1):
    tube('Hydraulic return',[(s*.117,-.013,2.302),(s*.131,-.014,2.372),(s*.127,-.023,2.423),(s*.078,-.07,2.452),(s*.067,.078,2.487),(s*.136,.133,2.491)],.009,'Rubber',9)
    rod('Hydraulic cylinder',(s*.126,-.096,2.277),(s*.112,-.104,2.373),.025,'Gunmetal',12,.016)
    rod('Control strut',(s*.112,-.104,2.373),(s*.073,-.118,2.576),.008,'Steel',9)
    rod('Rod end',(s*.111,-.105,2.364),(s*.109,-.11,2.39),.016,'Titanium',10)
    rod('Scissor link',(s*.079,-.027,2.487),(s*.147,-.045,2.536),.010,'Gunmetal',8)
    rod('Return link',(s*.147,-.045,2.536),(s*.119,-.066,2.582),.01,'Titanium',8)
    oval('Pivot nut',(s*.147,-.045,2.536),(.015,.013,.014),'Steel',10,6)
part('Engine')
