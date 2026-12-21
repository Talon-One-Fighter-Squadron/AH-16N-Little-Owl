"""Mechanical instrument silkscreens in a six-cell square atlas, clockwise from -132 degrees."""
from PIL import Image,ImageDraw,ImageFont
from pathlib import Path
import math
D=Path(__file__).parent/'Maps'
sheet=Image.new("RGB",(1536,1024),(19,23,24))
case=(18,22,23);paper=(238,240,228);aged=(194,199,185);green=(108,170,129);yellow=(220,176,70);red=(191,51,46)
def font(size,b='bahnschrift.ttf'):
    typeface=ImageFont.truetype(str(Path('C:/Windows/Fonts')/b),size)
    typeface.set_variation_by_axes([560,84])
    return typeface
def polar(r,a):
    a=math.radians(a)
    return (256+r*math.sin(a),256-r*math.cos(a))
def text(x,y,msg,sz=30,col=paper):draw.text((x,y),msg,col,font(sz),anchor='mm')
for i,(title,unit,mn,mx,step,fine,arc) in enumerate([
    ('AIRSPEED','KNOTS',0,240,30,5,[(0,40,aged),(40,188,green),(188,216,yellow),(216,240,red)]),
    ('ROTOR','RPM',0,600,100,10,[(0,390,red),(390,440,yellow),(440,525,green),(525,600,red)]),
    ('VSI','M/S',-10,10,5,1,[(-10,-6,red),(-6,-2,yellow),(-2,8,green)]),
    ('TORQUE','PERCENT',0,120,20,5,[(0,90,green),(90,100,yellow),(100,120,red)]),
    ('TURBINE','PERCENT',0,120,20,5,[(0,60,yellow),(60,104,green),(104,120,red)]),
    ('FUEL','PERCENT',0,100,20,5,[(0,14,red),(14,20,yellow),(20,100,green)])
]):
    face=Image.new("RGB",(512,512),case)
    draw=ImageDraw.Draw(face)
    def angle(v):return -132+(v-mn)*264/(mx-mn)
    draw.ellipse((15,15,497,497),fill=(23,27,27),outline=(75,78,73),width=2)
    draw.ellipse((38,38,474,474),fill=(20,24,25),outline=(34,37,39),width=3)
    for lo,hi,c in arc:draw.arc((35,35,477,477),angle(lo)-90,angle(hi)-90,c,width=10)
    for v in range(mn,mx+1,fine):
        a=angle(v)
        large=(v-mn)%step==0
        draw.line([polar(222,a),polar(189 if large else 205,a)],paper,8 if large else 5)
        if large:text(*polar(153,a),str(v),40 if abs(v)<100 else 37)
    text(256,322,title,38)
    text(256,360,unit,27,aged)
    draw.ellipse((235,235,277,277),fill=case,outline=(86,94,91),width=4)
    sheet.paste(face,(512*(i%3),512*(i//3)))
sheet.save(D/'Dials.png')
