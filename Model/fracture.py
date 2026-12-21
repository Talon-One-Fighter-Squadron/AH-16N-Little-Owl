"""Fine stress crazing in an equal-angle projection of the clamshell.
R, G and B store three stages. Instanced only on the damaged aircraft.
"""
from pathlib import Path
from PIL import Image,ImageDraw
from math import cos,sin,pi
from random import Random

rng=Random(25376)
uniform=rng.uniform
sx=3
n=sx*2048
def layer(seeds):
    image=Image.new("L",(n,n),0)
    draw=ImageDraw.Draw(image)
    def segment(x,y,a,size,w,depth,shade):
        steps=max(1,round(size/10))
        length=size/steps
        t=a
        for i in range(steps):
            t=t*.74+.26*a+uniform(-.20,.20)
            u=x+length*cos(t)
            v=y+length*sin(t)
            b=.5+.5*(steps-i)/steps
            draw.line((sx*x,sx*y,sx*u,sx*v),int(min(255,shade*uniform(.77,1.09))),max(1,round(sx*b*w)))
            if depth and i<steps*.76 and rng.random()<.108:
                segment(u,v,t+rng.choice([-1,1])*uniform(.37,1.24),uniform(.12,.43)*size,w*.75,depth-1,shade*.84)
            x,y=u,v
    for x,y,r,k in seeds:
        offset=uniform(-pi,pi)
        for i in range(k):
            a=offset+(i+uniform(-.38,.38))*2*pi/k
            segment(x,y,a,uniform(.38,1.21)*r,uniform(1.28,2.92),2,uniform(186,249))
        for j in range(k*2):
            a=uniform(0,2*pi)
            segment(x,y,a,r*uniform(.046,.23),uniform(.55,1.95),1,uniform(91,208))
        for rad in (.048,.09,.166,.237):
            a=uniform(0,6.28)
            ring=[(x+r*rad*cos(a+i*.27)*uniform(.82,1.16),y+r*rad*sin(a+i*.27)*uniform(.78,1.14)) for i in range(24)]
            for p,q in zip(ring,ring[1:]):
                if rng.random()<.62:
                    draw.line(tuple(c*sx for pt in (p,q) for c in pt),rng.randint(87,233),rng.randint(2,7))
    return image.resize((2048,2048),Image.Resampling.LANCZOS)
fine=layer([(1492,1146,153,8)])
split=layer([(1492,1146,432,8),(884,1376,154,7)])
loss=layer([(610,777,379,12),(1501,841,318,9),(1162,1153,220,8)])
dest=Path(__file__).parent/'Maps'/'Crazing.png'
Image.merge('RGB',(fine,split,loss)).save(dest,optimize=True)
print(dest.name,dest.stat().st_size)
