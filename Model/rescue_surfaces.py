"""Original woven nylon, reflective tape, scuffed alloy and paint textures.
Loaded by rescue_art.py inside Blender. The same pixel data drives Blender
inspection and the in-game URP material. No external texture inputs.
"""
import numpy as np
import zlib
from math import atan2
TILE=256
N=4*TILE
PAD=16
def region(mat,uv):
    i=list(swatches).index(mat)
    return tuple((TILE*j+PAD+(TILE-2*PAD)*max(0,min(1,x)))/N for j,x in zip((i%4,i//4),uv))
def projector(name,mat,xyz):
    # Metric box projection in piece space keeps fabric weave and brushing
    # aligned along the length of each part, including the lifting bows.
    lo=V(tuple(min(p[i] for p in xyz) for i in range(3)))
    hi=V(tuple(max(p[i] for p in xyz) for i in range(3)))
    span=hi-lo
    mid=(hi+lo)*.5
    axes=sorted(range(3),key=lambda i:-span[i])
    wrap=name in ('Foam cell','Reflective strip','Flotation cinch','Piping seam')
    def uv(p,n):
        dominant=max(range(3),key=lambda j:abs(n[j]))
        a,b=[j for j in axes if j!=dominant]
        if name=='Data plate' and dominant==1:
            u=.5+(p.x-mid.x)*(-1 if mid.y>0 else 1)/span.x
            v=.5+(p.z-mid.z)/span.z
        elif wrap:
            axis=1 if abs(mid.x)>.1 else 0
            cross=1-axis
            if abs(n[axis])>.99996:
                u=.5+(p[cross]-mid[cross])/span[cross]
                v=.5+(p.z-mid.z)/span.z
            else:
                # Continuous cloth wrap with the join on the underside.
                a=(p[cross]-mid[cross])/span[cross]
                b=(p.z-mid.z)/span.z
                u=.5+(p[axis]-mid[axis])/span[axis]
                v=.5+atan2(a,b)/(2*pi)
                if b<0 and abs(a)<.0001:v=0 if n[cross]<0 else 1
            if mid.y<0:u=1-u
            if mid.x<0:v=1-v
        else:
            scale=max(span[a],span[b],.225 if name not in ('Cup washer','Nyloc','Bearing cover') else .145)
            u=.5+(p[a]-mid[a])/scale
            v=.5+(p[b]-mid[b])/scale
            if name in ('Upper drum shroud','Davit main beam','Side shear web','Base extrusion','Davit upper flange','Davit lower flange','Bent gusset flange','Root rib','Contoured load spreader','Back pad','Drain slat'):
                u=.5+(p[a]-mid[a])/max(.09,span[a])
                v=.5+(p[b]-mid[b])/max(.085,span[b])
            if mid.y<0:u=1-u
            if mid.x<0:v=1-v
        return region(mat,(u,v))
    return uv
def png_bytes(array):
    # UV origin is at the bottom. The PNG container stores scanlines top down.
    def chunk(key,buf):
        return struct.pack('>I',len(buf))+key+buf+struct.pack('>I',zlib.crc32(key+buf))
    h,w,c=array.shape
    data=b''.join(b'\x00'+row.tobytes() for row in array[::-1])
    return (b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',w,h,8,{3:2,4:6}[c],0,0,0))
        +chunk(b'IDAT',zlib.compress(data,8))+chunk(b'IEND',b''))
def placard():
    plate=np.ones((TILE,TILE,3),dtype=np.float32)*np.array([39,38,37])
    # Condensed equipment identification type and lock inspection legend.
    digits={'0':'6999996','1':'2622227','2':'691248f','3':'e11611e','4':'99f1111','5':'f88e11e',
            '6':'688e996','7':'f112448','8':'6996996','9':'6997116','A':'699f999','C':'7888887',
            'D':'e99999e','E':'f88e88f','G':'788b997','H':'999f999','I':'7222227','L':'888888f',
            'M':'9ff9999','N':'99dbb99','O':'6999996','P':'e99e888','R':'e99ea99','S':'788611e',
            'T':'f222222','U':'9999996','V':'9999966','W':'9999ff9','Y':'9996222','-':'000f000',
            '/':'1122448',' ':'0000000'}
    def text(line,x,y,sz,c):
        for ch in line:
            for row,h in enumerate(digits[ch]):
                m=int(h,16)
                for j in range(4):
                    if m&(8>>j):
                        yp=y+(6-row)*sz;xp=x+j*sz
                        plate[yp:yp+sz,xp:xp+sz]=c
            x+=5*sz
    plate[161:221,27:229]=[131,100,49]
    text('NO STEP',43,177,4,29)
    text('WCH-16',37,119,3,179)
    text('SERIES 02',37,91,2,143)
    plate[78:81,34:222]=104
    text('SAR / 0219',37,49,2,171)
    for i in range(24):
        x=159+i*3
        plate[106:141,x:x+(1+i%2)]=131 if i%5 else 36
    return plate
def texture_set(geometry):
    # Raycast vertex occlusion, projected onto the atlas as local contact
    # shading. Splat over a short radius to avoid aliasing on the wire cage.
    W=N//4
    coverage=np.zeros((W,W),np.float64)
    occlusion=coverage.copy()
    for verts,triangles,far in geometry:
        a=np.array(verts)[np.unique(triangles)]
        u,v=np.floor(a[:,6:8].T*W).astype(int)
        np.add.at(coverage,(v,u),1)
        np.add.at(occlusion,(v,u),a[:,8])
    def blur(a):
        for d in (0,1,0,1,0,1):
            a=(np.roll(a,-1,d)+2*a+np.roll(a,1,d))*.25
        return a
    ao=(blur(occlusion)+.10)/(blur(coverage)+.10)
    def resize(q,size):
        h,w=q.shape
        x,y=[np.linspace(0,i-1.001,size) for i in (w,h)]
        X=x.astype(int);Y=y.astype(int);x-=X;y-=Y
        tmp=q[:,X]*(1-x)+q[:,X+1]*x
        return tmp[Y]*(1-y[:,None])+tmp[Y+1]*y[:,None]
    ao=resize(ao,N)
    paint=np.zeros((N,N,3),np.uint8);packed=np.zeros((N,N,4),np.uint8)
    normal=np.zeros_like(paint)
    y,x=np.mgrid[:TILE,:TILE]
    u=(x-PAD)/(TILE-2*PAD);v=(y-PAD)/(TILE-2*PAD)
    def sat(v):return np.clip(v,0,1)
    def edge(d,width):return sat(1-abs(d)/width)
    def bytes8(v):return np.clip(np.rint(v),0,255).astype(np.uint8)
    for i,(key,(colour,metal,rough)) in enumerate(swatches.items()):
        rng=np.random.default_rng(7391+i*313)
        def noise(h,w=None):
            return resize(rng.standard_normal((h,h if w is None else w)),TILE)
        def strokes(n,maxlen):
            mask=np.zeros_like(u)
            for j in range(n):
                ix,iy=rng.integers(0,TILE,2)
                r=rng.uniform(.9,1.4)
                a=rng.uniform(-pi,pi)
                L=rng.uniform(2,maxlen)
                q=np.s_[max(iy-int(L+2),0):iy+int(L+2),max(ix-int(L+2),0):ix+int(L+2)]
                s=(x[q]-ix)*cos(a)+(y[q]-iy)*sin(a)
                t=(x[q]-ix)*sin(a)-(y[q]-iy)*cos(a)
                mask[q]+=edge(t,r)*edge(s,L)**.6*rng.uniform(.18,1)
            return mask
        q=np.s_[i//4*TILE:(i//4+1)*TILE,i%4*TILE:(i%4+1)*TILE]
        base=np.array(tuple(bytes.fromhex(colour)),float)
        rgb=np.broadcast_to(base,(TILE,TILE,3)).copy()
        grain=rng.standard_normal(u.shape)
        broad=noise(7)
        small=noise(36)
        wear=noise(96)
        h=grain*.056
        micro=.026*grain+.015*small+.026*broad
        light=np.maximum(.50,ao[q])
        d=np.minimum.reduce((u,1-u,v,1-v))
        rim=edge(d-.013,.027)
        if key in ('marine','strap','piping','seat','tape'):
            # Sun-bleached cover, oxidised seams. Faint woven warp and
            # weft alternate along each flotation cell and restraint.
            weave=(np.sin(2*pi*(x+y)/4.3)*np.cos(2*pi*(x-y)/5.1))
            weave+=.23*np.sin(x*pi*.71)+.26*np.cos((y+small)*pi*.69)
            fade=1.8*grain+3*small+4.6*broad+2*wear+5.3*weave
            h+=.092*weave+.06*wear
            micro+=.035*weave
            if key=='marine':
                # Two cloth pressure creases and worn double lock stitch.
                pressure=edge(abs(u-.50)-.356,.078)
                ridges=np.sin(36*v+1.75*broad+.48*small)*sat(pressure*1.85)
                salt=sat(.12+.095*broad+.05*wear+.07*small+.35*rim)
                h+=.17*ridges
                scuff=strokes(135,16)
                rgb+=fade[...,None]*.77+ridges[...,None]*6.9
                rgb+=salt[...,None]*[24,36,32]+scuff[...,None]*[27,40,44]
                light*=1-.30*pressure-.09*edge(abs(u-.5)-.232,.084)
                seam=edge(abs(u-.5)-.375,.013)
                thread=seam*(np.cos(y*1.21)>-.14)
                rgb+=(-24*seam+36*thread)[...,None]
                h+=thread*.23-seam*.18
                # Topstitch around the sloping cap seam.
                rgb+=((.45*weave+.4*grain+1)*rim*11)[...,None]
            elif key=='tape':
                checks=((np.floor((x+y)/7)+np.floor((x-y)/7))%2-.5)*10
                old=sat(.11+.12*small+.15*wear+.25*edge(d,.12))
                rgb+=(fade*.8+checks)[...,None]-old[...,None]*[30,35,43]
                h+=.009*checks
                light*=1-.23*edge(abs(u-.5)-.48,.07)
                micro+=.05*old
            else:
                rgb+=(fade*.66)[...,None]+rim[...,None]*10
                micro+=.04*wear
        elif key=='plate':
            rgb=placard()+(grain*3+small*1.5+wear*1.7)[...,None]
            h*=.52
        else:
            # Powder coat, oil smudges and irregular edge wear. Bare stainless
            # receives longitudinal tool marks instead of enamel edge chips.
            cut=strokes(75,29)
            scuff=strokes(110,6)
            brush=noise(240,8)
            exposed=sat(rim*(.42+.36*wear+.35*small+.22*grain)+scuff*.4+cut*.68)
            rgb+=(2.4*grain+1.8*small+2.7*broad+1.2*wear)[...,None]
            if key in ('stainless','bright','wire','anodised','bronze'):
                rgb+=(4*brush+13*scuff+26*cut)[...,None]
                micro+=.048*brush
                h+=brush*.09
            elif key in ('housing','graphite'):
                # Match the aircraft finish in patina.py. The cantilever is
                # exposed to the sky on three faces. Slightly darken its base
                # coat and give it the same satin response as the canopy sill.
                wash=noise(6,10)*.72+noise(23,32)*.54+noise(42,65)*.28
                polish=noise(140,15)*.36+noise(32,132)*.22
                chips=sat(scuff*.11+cut*.27+rim*sat(.2+.30*wear+.15*broad+.16*grain)*.55)
                variation=wash*2.40+grain*1.46+polish*1.7
                rgb=np.broadcast_to(base,(TILE,TILE,3)).copy()
                rgb+=(variation+chips*58)[...,None]
                metal=metal+chips*.47+grain*.008
                micro=wash*.023+polish*.025+grain*.013-chips*.087
                # The hull coating has very fine pores. Coarse tangent bumps
                # here turn into broad bright highlights in the game.
                h=chips*.15+variation*.0026
                light*=1-.075*edge(d-.044,.026)
            elif key in ('latch','caution'):
                rgb+=exposed[...,None]*[56,56,54]
                micro-=exposed*.118
                metal=metal+.25*exposed
                h-=exposed*.1
                light*=1-.10*edge(d-.046,.029)
            else:
                rgb+=(scuff*10+cut*10)[...,None]
        paint[q]=bytes8(np.maximum(rgb,4)*(light[...,None]**.56))
        packed[q+(0,)]=bytes8(255*metal)
        packed[q+(1,)]=bytes8(255*light)
        packed[q+(3,)]=bytes8(255*sat(1-rough-micro))
        dy,dx=np.gradient(h)
        a=np.stack((-dx,-dy,np.ones_like(u)),axis=2)
        normal[q]=bytes8(127.5+127.5*a/np.linalg.norm(a,axis=2)[...,None])
    return paint,packed,normal
