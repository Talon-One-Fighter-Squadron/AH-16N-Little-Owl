"""Synthesize an original 1024 paint atlas for the Owl game asset."""
import math, random
import numpy as np
from PIL import Image,ImageDraw,ImageFont
from pathlib import Path
import os
os.chdir(Path(__file__).parent)
rnd=random.Random(109)
rng=np.random.default_rng(108)
d=1024
def noise(scale):
    size=max(2,round(d/scale))
    return np.asarray(Image.fromarray(rng.standard_normal((size,size)).astype(np.float32)).resize((d,d),Image.Resampling.BICUBIC))
x,y=np.meshgrid(np.arange(d),np.arange(d))
color=np.full((d,d,3),60.,dtype=np.float32)
masks=np.full((d,d,4),255.,dtype=np.float32)
def paint(a,c,m,s,ao=255):
    color[a]=c
    masks[a]=[m,ao,0,s]
paint(y<664,[60,64,52],27,80)
# Stain at nose, heel and slightly brighter panel edges. Very restrained.
factor=1-.16*np.exp(-np.abs(x-1016)/29)-.24*np.exp(-np.abs(x-8)/72)+.05*np.sin(np.pi*y/662)
for u in [381,647]:
    factor-=.13*np.exp(-np.abs(x-u)/8)
for u in (9,380,647,1015):
    factor+=(abs(x-u)<2)*.2-(abs(x-u-3)<=1)*.24
color*=factor[:,:,None]
for i in range(2):
    xx,yy=x-(164+320*i),y-838
    r=np.hypot(xx,yy)
    a=(x>=320*i)&(x<320*(i+1))&(y>668)
    paint(a,[125,122,110] if not i else [77,76,69],128,87)
    mult=1-.15*np.exp(-abs(r-152)/4)
    pitch=154*.09/.20195
    for row,count in enumerate((3,4,3)):
        for j in range(count):
            dist=np.hypot(xx-(j-(count-1)/2)*pitch,yy-(row-1)*pitch)
            mult*=1-rnd.uniform(.2,.42)*np.exp(-abs(dist-31.5)/4.8)
    color[a]*=mult[a,None]
    masks[a,1]*=mult[a]
# Secondary patches, physically based material data for the shell fittings,
# inner paint gradients, rocket body, foil and tail feathers.
tints=[([43,48,41],60,80),([28,30,28],75,102),([121,127,123],177,122),
       ([103,101,90],170,84),([80,82,61],37,89),([157,115,39],30,96),
       ([184,188,182],39,88),([101,82,56],90,110),([34,33,30],50,82),
       ([130,138,131],177,134),([60,64,55],33,79),([163,164,160],127,110)]
for i,(c,m,s) in enumerate(tints):
    cx=705+90*(i%4);cy=725+114*(i//4)
    zone=(abs(x-cx)<45)&(abs(y-cy)<57)
    paint(zone,c,m,s)
    if i==8:
        depth=np.clip((y[zone]-cy+34)/68,0,1)
        masks[zone,1]=np.maximum(32,231-depth*1.8*231)
        color[zone]*=(.33+2.45*np.exp(-depth*6))[:,None]
    elif i==4:
        color[zone]*=(.94+.06*np.cos((y[zone]-cy)/20))[:,None]
def font(size):
    return ImageFont.truetype('C:/Windows/Fonts/consolab.ttf',size)
stamp=Image.new('L',(d,d))
side=Image.new('L',(d,332))
mark=ImageDraw.Draw(side)
def title(x,y,string,size=8,brightness=140):
    mark.text((x,y),string,fill=brightness,font=font(size))
title(400,51,'AH16N   10',12,185)
title(400,65,'10 RD  /  2.75 IN',8)
title(400,74,'LW LAUNCHER',8)
title(400,85,'S/N   18-0571',7)
title(494,25,'FWD',9)
mark.line((513,31,533,31),135,width=1)
mark.polygon([(532,28),(532,34),(540,31)],145)
title(857,53,'DO NOT STEP',9)
title(814,19,'FWD  >',11,194)
title(698,15,'LIFT',8)
title(313,15,'LIFT',8)
for x1 in [305,698]:
    mark.rectangle((x1-4,0,x1+20,7),fill=142)
mark.rectangle((102,82,140,103),fill=88)
mark.rectangle((104,84,138,101),fill=2)
title(107,85,'APKWS',8,146)
for line in range(4):
    mark.line((107,93+line*2,rnd.randint(126,136),93+line*2),fill=96,width=1)
for u in [53,59,734,740]:
    for z in range(16,323,40):
        mark.ellipse((u-1,z-1,u+1,z+1),fill=45)
stamp.paste(side,(0,332))
stamp.paste(side.rotate(180),(0,0))
for i in range(2):
    mk=ImageDraw.Draw(stamp)
    for k in range(12):
        t=(k+.5)*math.pi/6
        a,b=164+320*i+math.sin(t)*137,838+math.cos(t)*137
        mk.ellipse((a-3,b-3,a+3,b+3),180)
for k in range(70):
    u,v=rnd.randrange(8,1010),rnd.randrange(8,652)
    mk.line((u,v,u+rnd.randrange(1,16),v+rnd.randrange(-2,3)),fill=rnd.randrange(10,57))
for k in range(146):
    u,v=rnd.choice((9,380,647,1015)),rnd.randrange(8,652)
    u+=rnd.uniform(-2,2)
    mk.line((u,v,u+rnd.uniform(-1,1),v+rnd.randrange(1,7)),rnd.randrange(11,78))
# Worn, shallow holes in the endplate, between neighboring tube clusters.
for row,count in enumerate([2,3,3,2]):
    for j in range(count):
        u=164+round((j-(count-1)/2)*pitch)
        v=838+round((row-1.5)*pitch*.83)
        # A dark seat surrounded by brushed metal
        region=np.hypot(x-u,y-v)
        color[region<3.8]*=.73
        color[region<2.4]*=.25
# A UV island for the airborne paint and matching witness marks.
paint((x>322)&(x<637)&(y>674),[186,190,184],35,108)
mk.rectangle((323,670,636,1023),0)
for j in (0,1):
    h=751+155*j
    mk.rounded_rectangle((373,h,524,h+23),radius=3,outline=182,width=2)
    mk.text((383,h+4),'HYDRA     70 MM',font=font(14),fill=189)
    mk.text((549,h+4),'AH16N',font=font(10),fill=182)
    mk.rectangle((505,h+6,515,h+16),206)
    mk.rectangle((508,h+9,512,h+13),30)
    mk.line((532,h+11,539,h+11),fill=143,width=2)
    mk.line((532,h+4,532,h+19),fill=143,width=2)
a=np.asarray(stamp).astype(float)/255
grain=noise(1); wear=noise(4); cloud=noise(25); weather=noise(98)
a=np.clip(a*(.91+.14*wear+.08*grain),0,1)
color=color*(1-a[:,:,None])+np.where(((x>322)&(x<637)&(y>674))[:,:,None],np.array([53,55,51]),np.array([190,183,156]))*a[:,:,None]
color[332:340,300:326]=[152,121,51]
color[332:340,693:719]=[152,121,51]
color+=((grain*2.3+wear*1.3+cloud*1.5+weather*2)*(.4+.6*np.minimum(1,color[:,:,0]/50)))[:,:,None]
masks[:,:,3]+=grain*4+cloud*6+wear*6+weather*6-a*23
masks[:,:,0]+=np.floor(1.4*wear)
masks[:,:,3]=np.round(masks[:,:,3]/3)*3
masks[:,:,0]=np.round(masks[:,:,0]/3)*3
def out(name,data):
    Image.fromarray(np.uint8(np.clip(data,0,255))).save(name+'.png',compress_level=6)
out('OwlM261',np.round(color))
out('OwlM261_material',np.round(masks))
