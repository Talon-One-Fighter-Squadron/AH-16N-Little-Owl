"""M134 side elevation for a colour-tinted, 2:1 weapon selector.
Original paths. Visual study of the Dillon Aero gallery and the broadside
photo cited in SOURCES. The fixed installation omits the rear hand grips."""
from PIL import Image, ImageDraw
from pathlib import Path
from math import sin,cos,pi
scale=5
target=Path(__file__).resolve().parent/'Maps'/'Status'/'SixBarrel.png'
target.parent.mkdir(parents=True,exist_ok=True)
mask=Image.new('L',(512*scale,256*scale))
pen=ImageDraw.Draw(mask)
def point(p):return tuple(round(a*scale) for a in p)
def line(xy,w=2.6,t=255):
    pen.line([point(v) for v in xy],fill=t,width=round(w*scale),joint='curve')
def plate(xy,w=4.3,t=25):
    pen.polygon([point(v) for v in xy],fill=t)
    line(xy+xy[:1],w)
def oval(x,y,r,h,w=3.2,t=14):
    plate([(x+r*cos(i*pi/40),y+h*sin(i*pi/40)) for i in range(80)],w,t)
def case(l,top,r,bt,w=1.9,t=11):
    plate([(l,top),(r,top),(r,bt),(l,bt)],w,t)
def draw():
    # Barrel bundle, one centre clamp, thin cylindrical muzzle sleeve.
    for y in [116,127,139,151]:
        plate([(43,y),(320,y-1.6),(320,y+8),(43,y+7)],1.45,6)
    plate([(6,113),(8,111),(52,111),(54,113),(54,156),(52,158),(8,158),(6,156)],2.0,9)
    line([(50,113),(50,156)],1.2,198)
    case(164,109,179,159,2.1,10)
    oval(172,136,3.4,3.4,1.5)
    line([(166,154),(166,158)],1.2)
    # Rear bearing, scalloped housing and end cap
    plate([(317,103),(325,102),(328,107),(351,107),(354,99),(406,99),
           (414,106),(448,106),(448,150),(442,150),(442,160),(377,160),
           (367,165),(340,165),(337,169),(319,169),(317,166)],2.05,7)
    case(319,102,327,168,1.35,4)
    plate([(330,102),(334,96),(370,96),(381,114),(368,117),(330,117)],1.65,6)
    line([(377,113),(386,113),(400,124),(407,136),(407,143)],1.75)
    line([(394,113),(401,114),(415,127),(416,138)],1.25,209)
    case(445,102,454,146,2.0,10)
    plate([(454,98),(478,98),(483,103),(498,103),(498,135),(489,135),
           (489,144),(454,144)],1.95,8)
    case(458,101,481,142,1.3,3)
    case(489,106,503,133,1.7,3)
    line([(493,110),(498,110)],1.35)
    line([(493,129),(498,129)],1.35)
    # Cylindrical drive, junction housing, connector and cable
    plate([(335,94),(338,91),(349,91),(352,77),(356,73),(438,73),
           (445,78),(445,111),(439,115),(351,115),(351,120),(336,120)],2.05,12)
    for x in (351,358,367,438):
        line([(x,76 if x>353 else 83),(x,113)],1.25 if x in (367,438) else 1.85)
    oval(375,82,4.2,3.3,1.45)
    line([(372,108),(379,108)],1.6)
    plate([(384,77),(384,54),(388,51),(409,51),(413,54),(413,77)],1.8,9)
    for x in (389,407):oval(x,56,1.45,1.45,1.0)
    case(413,55,426,72,1.7)
    case(422,54,427,73,1.4)
    plate([(428,55),(437,55),(443,61),(443,71),(428,71)],1.7,0)
    oval(477,108,6.1,6.1,1.7)
    cab=[(443,63),(460,71),(469,77),(474,84),(477,93),(477,109)]
    line(cab,7.1)
    line(cab,3.65,8)
    # Lower feeder, casting ears, curved shield edge and support straps
    case(344,132,386,144,1.8)
    for x in (356,381):
        oval(x,130,3.4,3.4,1.7)
    plate([(329,150),(337,150),(341,143),(385,143),(388,151),(430,151),
           (437,145),(458,145),(470,159),(470,179),(437,179),
           (432,190),(420,190),(415,197),(405,197),(405,192),
           (384,192),(382,199),(376,199),(373,188),(344,188),
           (339,181),(329,180)],1.95,7)
    line([(343,145),(343,189)],2)
    line([(385,148),(385,189)],1.75)
    case(345,143,382,147,1.2,18)
    case(355,166,372,177,1.3,22)
    case(327,156,351,160,1.6)
    case(336,149,343,154,1.7)
    for x in (391,401,414,418):
        line([(x,151),(x,188)],1.4,235)
    line([(389,160),(427,160)],1.5)
    line([(389,183),(427,183)],1.5)
    plate([(424,143),(424,138),(433,138),(436,145),(436,182),
           (433,189),(421,190),(425,180)],1.85,4)
    line([(439,147),(466,177)],1.7)
    line([(450,146),(469,165)],1.2,196)
    for x,y in ((334,96),(335,165),(393,134),(429,144),(421,192)):
        oval(x,y,2.3,2.3,1.4)
draw()
out=Image.new('RGBA',(512,256),'white')
out.putalpha(mask.resize(out.size,Image.Resampling.LANCZOS))
out.save(target)
