"""Original overhead damage masks from Little Owl planform in local metres."""
from PIL import Image,ImageDraw
from pathlib import Path
import math
target=Path(__file__).resolve().parent/'Maps'/'Status'
target.mkdir(parents=True,exist_ok=True)
out=(256,512)
ss=3
canvas=lambda:Image.new('RGBA',(out[0]*ss,out[1]*ss),(255,255,255,0))
base=canvas()
def xy(x,y):return (round((128+62*x)*ss),round((138+62*y)*ss))
def curve(p,wd=2.0,a=218):
    ImageDraw.Draw(base).line([xy(x,y) for x,y in p],(255,)*3+(a,),round(wd*ss),joint='curve')
def oval(x,y,r,h=None):
    return [(x+r*math.sin(a*math.pi/32),y+(h or r)*math.cos(a*math.pi/32)) for a in range(64)]
def reflect(p):return p+[(-x,y) for x,y in p[::-1]]
def save(im,name):
    im.resize(out,Image.Resampling.LANCZOS).save(target/(name+'.png'))
def mark(name,*shapes):
    mask=canvas();d=ImageDraw.Draw(mask)
    for p in shapes:
        d.polygon([xy(x,y) for x,y in p],(255,255,255,255))
        curve(p+[p[0]],2.75)
    save(mask,name)
mark('Nose',reflect([(0,-1.965),(.204,-1.931),(.405,-1.804),(.548,-1.625),(.658,-1.35),(.72,-1.016),(.73,-.853),(.646,-.644),(.478,-.464),(.29,-.375),(0,-.334)]))
mark('Cabin',reflect([(.725,-.796),(.792,-.461),(.793,.206),(.748,.644),(.651,1.028),(.538,1.212),(.323,1.426),(.337,-.282)]))
mark('Engine',reflect([(.317,-.232),(.322,.166),(.281,1.135),(.219,1.427),(0,1.477)]))
mark('Saddle',reflect([(.262,1.424),(.197,2.54)]))
mark('Boom',reflect([(.197,2.565),(.122,4.47),(.086,5.116)]))
mark('Cowl',reflect([(.217,.127),(.188,1.131),(.079,1.244),(0,1.29)]))
mark('Keel',reflect([(.09,-1.774),(.154,-1.641),(.2,-.962),(.19,-.496),(0,-.451)]))
mark('Heel',[(-.1,4.478),(-.018,4.522),(-.018,5.026),(-.092,5.155)])
mark('Mast',oval(0,0,.26))
mark('Radome',oval(0,0,.145))
mark('Gimbal',oval(0,-1.635,.145))
mark('Fin',[(-.051,4.29),(.047,4.29),(.058,5.411),(-.058,5.411)])
mark('TailDrive',[(-.371,4.688),(-.182,4.687),(-.181,5.657),(-.371,5.657)])
for sign,side in [(-1,'L'),(1,'R')]:
    shape=lambda points:[(x*sign,y) for x,y in points]
    mark('Post'+side,shape([(.73,-.798),(.71,-.622),(.662,-.234),(.524,-.281),(.597,-.562),(.63,-.738)]))
    mark('Cover'+side,shape([(.676,.394),(.697,.66),(.546,1.106),(.304,1.471),(.242,1.33),(.364,.726),(.452,.418)]))
    mark('Bow'+side,shape([(.116,-1.92),(.311,-1.812),(.487,-1.651),(.661,-1.336),(.678,-.961),(.562,-.866),(.462,-1.29),(.269,-1.64),(.111,-1.753)]))
    mark('Skid'+side,shape([(.862,-1.984),(.88,-2.036),(.958,-2.004),(.978,.678),(.862,.678)]),shape([(.43,-.823),(.455,-.685),(.93,-.957),(.93,-1.072)]),shape([(.394,.613),(.93,.433),(.93,.59),(.416,.761)]))
    mark('Pylon'+side,shape([(.715,-.221),(1.581,-.218),(1.581,.123),(.713,.123)]),shape([(1.336,-.421),(1.53,-.417),(1.53,.45),(1.328,.455)]))
    mark('Tailplane'+str(-sign),shape([(.065,5.015),(1.073,5.15),(1.073,5.477),(.064,5.427)]))
    curve(shape([(.086,-1.93),(.12,-1.277),(.19,-.737),(.22,-.38)]))
    curve(shape([(.12,-1.803),(.34,-1.625),(.506,-1.345),(.686,-.974)]))
    curve(shape([(.728,-.352),(.739,.482),(.67,.822)]))
    curve(shape([(.14,1.66),(.1,2.45),(.043,4.28)]),1.6,170)
    for z in (-.063,.32):curve(shape([(.345,z),(.756,z+.081)]),1.8)
    curve(shape([(.19,.349),(.19,.956),(.14,1.04),(.063,1.04)]))
    for i in range(6):
        a=i*math.pi/3
        curve([(math.cos(a)*.125,math.sin(a)*.125),(math.cos(a)*.337,math.sin(a)*.337)],2,180)

curve([(-.221,2.33),(.221,2.33)])
curve([(-.166,3.046),(.166,3.046)])
curve([(0,-1.927),(0,-.325)],1.75)
for k in range(28):
    t=math.pi*k/14
    curve([(1.847*math.cos(t+a),1.847*math.sin(t+a)) for a in (.01,.08,.135)],1.35,147)
save(base,'Airframe')

# The selection tile is about 24 pixels high at normal HUD scale.
# A short, round cabin, skids, six swept tips and the T tail distinguish
# the scout. Keep the narrow boom legible in the smallest mip level.
def inventory_symbol():
    scale=8
    icon=Image.new('RGBA',(128*scale,128*scale),(255,255,255,0))
    brush=ImageDraw.Draw(icon)
    def poly(p,a=255):
        brush.polygon([(int((64+x)*scale),int(y*scale)) for x,y in p],fill=(255,255,255,a))
    for i in range(6):
        a=math.radians(5+i*60)
        poly([(x*math.cos(a)-y*math.sin(a),51+x*math.sin(a)+y*math.cos(a)) for x,y in [
            (6,-1.9),(16,-2.6),(44,-2.6),(49,-1.1),(49,3.0),(43,2.1),(16,2.1),(6,1.5)]])
    poly(reflect([(0,18),(4,18.6),(8,21),(11,26),(13,31),(13.5,40),(13.2,50),(12.1,56),(9,62),(5.9,65),(3.25,87),(2.25,109),(1.85,125),(0,127)]))
    for k in (-1,1):
        poly([(x*k,y) for x,y in [(10,40),(26,41.5),(26,48),(11,49)]])
        poly([(x*k,y) for x,y in [(14.7,30),(17.7,30),(17.7,62),(14.7,62)]])
        poly([(x*k,y) for x,y in [(11,55),(16,56),(16,59),(10,58)]])
    poly(reflect([(0,107),(18,110),(18,116),(0,114.9)]))
    for k in (-1,1):
        poly([(x*k,y) for x,y in [(16.3,108),(19,108),(19,118),(16.3,118)]])
    icon.resize((256,256),Image.Resampling.LANCZOS).save(target/'Owl.png')
inventory_symbol()
