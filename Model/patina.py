"""Weathering and registration for the aircraft's exterior skin.
Coordinates of reinforcement and grease lines are airframe stations in metres.
Non-overlapping atlas regions for mast, front fairing, pylons and other small parts.
"""
from pathlib import Path
import sys,random,math
P=Path(__file__).resolve().parent
sys.path.insert(0,str(P.parent/'py'))
import numpy as np
from PIL import Image, ImageFilter,ImageDraw,ImageChops
R=random.Random(16529)
gen=np.random.default_rng(9550)
W,H=4096,2048
size=(W,H)
def pt(y,z):
    return (round((y+2.25)*512),round((3.75-z)*512))
def layer():
    pic=Image.new('L',size,0)
    return pic,ImageDraw.Draw(pic)
def brush(t,a,b,w,c):t.line([pt(*a),pt(*b)],int(c),w)
def dot(t,a,r,c):
    x,y=pt(*a);t.ellipse((x-r,y-r,x+r,y+r),int(c))
def noise(w,h):
    return np.asarray(Image.fromarray(gen.standard_normal((h,w),dtype=np.float32)).resize(size,Image.Resampling.BICUBIC))
def blur(im,r=0):
    return np.array(im.filter(ImageFilter.GaussianBlur(r)) if r else im,dtype=np.float32)/255
fissure,dark=layer()
dirt,shade=layer()
abrasion,chip=layer()
grit,dimple=layer()
polish,wipe=layer()
rust,smoke=layer()
panel,tone=layer()
# One broken line of nicks along the side that sees tool wear.
def scarf(a,b,rate=.31,c=154,width=1):
    d=math.dist(a,b)
    if d<.0001:return
    vec=((b[0]-a[0])/d,(b[1]-a[1])/d)
    for j in range(int(d*rate*220+.5)):
        u=R.random()*d
        l=min(.029,R.expovariate(142))
        v=R.gauss(0,.0025)
        base=(a[0]+u*vec[0]+v*vec[1],a[1]+u*vec[1]-v*vec[0])
        end=(base[0]+l*vec[0]+R.gauss(0,.0015),base[1]+l*vec[1]+R.gauss(0,.0015))
        brush(chip,base,end,R.randint(1,width),R.uniform(.15,1)*c)
def weld(a,b,detail=True,spacing=.026,shadeAmount=161,wear=.17):
    brush(shade,a,b,6,shadeAmount)
    brush(dark,a,b,1,194 if detail else 88)
    scarf(a,b,wear*1.15)
    if spacing<=0:return
    d=math.dist(a,b);steps=max(2,int(d/spacing))
    for i in range(steps):
        u=(i+.5)/steps
        x=a[0]+u*(b[0]-a[0])+.009*(b[1]-a[1])/d
        z=a[1]+u*(b[1]-a[1])-.009*(b[0]-a[0])/d
        rivet(x,z,detail)
def rivet(x,z,detail=True):
    dot(shade,(x,z),4,R.randint(98,168))
    dot(dimple,(x,z),2,154 if detail else 121)
    dot(dimple,(x,z),1,44)
    dot(chip,(x-.0005,z+.0012),0,R.randint(36,119))
    if R.random()<.14:
        brush(shade,(x,z),(x+R.uniform(.001,.022),z-R.uniform(.012,.082)),R.choice([2,3]),R.randint(37,143))
def hatch(x,y,w,h,r):
    a,b=(x-w*.5,y-h*.5),(x+w*.5,y+h*.5)
    coords=(*pt(a[0],b[1]),*pt(b[0],a[1]))
    for t,c,th in [(tone,45,0),(shade,183,8),(dark,175,2)]:
        t.rounded_rectangle(coords,r*512,outline=c,width=th) if th else t.rounded_rectangle(coords,r*512,fill=c)
    for s in [-1,1]:
        scarf((a[0],y+s*h/2),(b[0],y+s*h/2),.43,208,2)
        scarf((x+s*w/2,a[1]),(x+s*w/2,b[1]),.33,211,2)
        for u in [-1,1]:
            rivet(x+s*(w*.5-r*.69),y+u*(h*.5-r*.69))
# Aft clamshell and boom saddle. Recessed fasteners continue around the cylinder.
for a,b in [((.55,1.389),(1.754,1.326)),((.547,.832),(.546,2.019)),((.891,.56),(.852,1.887)),((1.237,1.353),(1.218,1.679)),((1.534,1.338),(1.54,1.484))]:
    weld(a,b,True,.023,188,.37)
for a,b in [((.541,1.344),(.86,1.815)),((.557,1.458),(1.313,1.411)),((.541,.871),(.881,.894)),((.57,1.039),(.893,1.05)),((.547,1.218),(.871,1.224)),((-.399,.582),(.796,.574)),((-.006,.845),(.532,.823)),((-.053,.775),(.537,.756)),((-.574,.821),(-1.102,.869)),((-.59,.836),(-.065,2.054)),((-.669,.904),(-.134,2.097))]:
    weld(a,b,False,.019,63,.043)
for pos in [(.673,1.703,.191,.152,.028),(.974,1.679,.218,.184,.033),(.676,1.551,.091,.05,.011),(.649,1.025,.103,.102,.009),(.681,2.425,.198,.122,.014),(1.248,2.418,.124,.084,.01),(1.71,1.965,.174,.116,.017),(2.147,1.806,.242,.088,.026),(1.028,2.048,.119,.119,.058),(2.404,1.831,.083,.083,.04),(4.57,1.67,.165,.057,.006)]:
    hatch(*pos)
for q in [.328,.832,1.312]:
    weld((q,2.15),(q,2.59),True,.018)
weld((.294,2.214),(1.373,2.191),False,.018,103)
weld((.381,2.542),(1.335,2.491),False,.018,88)
seam=[(.384,2.084),(.583,2.014),(.856,1.893),(1.119,1.743),(1.477,1.529),(1.695,1.393),(1.819,1.298)]
for a,b in zip(seam,seam[1:]):weld(a,b,True,.018,229,.35)
for a,b in [((.868,2.178),(2.509,1.952)),((1.051,1.961),(2.57,1.786)),((1.391,1.711),(2.156,1.653)),((1.437,1.552),(1.448,2.091)),((1.852,1.313),(1.862,2.055)),((2.067,1.437),(2.07,2.004)),((2.31,1.604),(2.314,1.966))]:
    weld(a,b,False,.019,78,.052)
for y in (2.544,2.82,3.415,4.312,4.868):
    weld((y,1.586),(y,1.78+(5.-y)*.086),True,.024,162,.25)
for a,b in [((2.52,1.73),(4.928,1.57)),((2.541,1.931),(5.054,1.735)),((4.39,1.694),(5.069,2.881)),((4.458,1.625),(4.811,.793)),((4.973,1.702),(5.417,2.845)),((4.825,2.256),(5.174,2.272))]:
    weld(a,b,False,.028,101,.13)
# Boot scuffs and rubbed handrails at the cabin entries.
for a,b in [((-1.43,.874),(-.579,.837)),((-.64,.87),(-.102,2.055)),((-.501,.882),(.019,2.042)),((-.332,.864),(.494,.872))]:
    scarf(a,b,.78,189,2)
    brush(wipe,a,b,14,94)
# A larger UV island for the nose, including the curved surface of the narrow mask.
def mask(x,z):return (3.36+x*1.64,1.012+1.625*z)
for x in (-.142,.142):
    weld(mask(x,.725),mask(x,1.573),True,.059,145,.45)
weld(mask(-.146,1.062),mask(.146,1.062),True,0,168,.39)
for z,r in ((1.423,.073),(.913,.094)):
    a=mask(0,z)
    for j in range(72):
        pp=[(a[0]+r*1.64*math.cos(k*math.pi/36),a[1]+r*1.625*math.sin(k*math.pi/36)) for k in [j,j+1]]
        brush(shade,*pp,12,188)
        if R.random()<.3:brush(chip,*pp,2,R.randint(36,169))
# Upper faces of stub wings. Substrate comes through the lacquer near the attachment.
for k in [-.13,.13]:
    weld((3.116,.414+1.52*k),(4.221,.414+1.52*k),False,.044,125,.5)
    scarf((3.08,.414+1.52*k),(4.26,.414+1.52*k),.62,186,3)
for j in range(3300):
    x=R.uniform(-2.2,5.55);y=R.uniform(.01,3.55)
    length=min(.083,R.expovariate(95));angle=R.random()*math.pi
    brush(chip,(x,y),(x+length*math.cos(angle),y+length*math.sin(angle)),1,R.randint(18,71))
for j in range(210):
    x=R.uniform(-1.22,.505);y=R.uniform(.73,.852)
    brush(chip,(x,y),(x+R.uniform(.002,.051),y+R.uniform(-.014,.018)),1,R.randint(10,75))
# Directional wash and localized dirt around service doors.
for x,z,r in [(.647,1.023,26),(.969,1.48,34),(.686,1.652,43),(1.241,2.414,26),(.868,1.075,19),(1.65,1.038,55),(1.541,.911,21),(1.317,2.068,48),(1.778,1.255,34)]:
    dot(smoke,(x,z),r,138)
    for i in range(27):
        xx=x+R.gauss(0,.023);zz=z+R.gauss(0,.018)
        brush(shade,(xx,zz),(xx+R.uniform(.001,.069),zz-R.uniform(.003,.194)),R.randint(1,5),R.randint(14,91))
for i in range(250):
    sx,sz=R.uniform(.633,1.63),R.uniform(1.334,1.38)
    brush(shade,(sx,sz),(sx+.008,sz-R.uniform(.031,.187)),R.randint(1,3),R.randint(17,71))
for i in range(120):
    x=R.uniform(1.763,2.04);z=R.uniform(1.10,1.491)
    brush(smoke,(x,z),(x+R.uniform(.104,.518),z+.071+R.uniform(-.012,.131)),R.randint(4,26),R.randint(47,120))
def save(key,data):
    Image.fromarray(np.clip(data,0,255).astype('uint8')).save(P/'Maps'/(key+'.png'),compress_level=4)
grain=gen.standard_normal((H,W),dtype=np.float32)
fog=noise(12,7)*.72+noise(37,23)*.53+noise(83,44)*.4+noise(286,142)*.32
scrub=noise(31,681)*.36+noise(63,823)*.18+noise(1032,46)*.32
smut=blur(rust,13)
ingress=blur(dirt,3)*.74+blur(dirt,13)*.58
groove=blur(fissure,.6)+blur(grit,.54)
scrapes=np.maximum(0,blur(abrasion,.60)*(1.03+grain*.19))
satin=blur(polish,6)
var=fog*2.9+grain*1.73+scrub*1.71+blur(panel)*13
paint=48.6+var-14*ingress-17*groove-18*smut+70*scrapes+17*satin
save("Skin",np.stack((paint+.7+smut*9,paint+.55+smut*2,paint-.55-smut*3),axis=-1))
metal=51+scrapes*130+grain*2.3+satin*51-41*smut
gloss=128+fog*7+scrub*8+grain*3.3-31*ingress-35*groove+scrapes*22+38*satin-23*smut
save("Wear",np.stack((metal,metal,metal,gloss),axis=-1))
# Match the tangent basis installed by the Unity importer.
height=scrapes*.16-groove*.83+var*.0025+blur(grit,.32)*.31
dy,dx=np.gradient(height)
q=127.5/np.sqrt(1+dx*dx+dy*dy)
save("Etch",np.stack((127.5-q*dx,127.5+q*dy,127.5+q),axis=-1))
print('FINISH',size,round(paint.mean(),2),round(gloss.mean(),2))
