"""Original finish, fastener wear and cockpit silk screens. No source images."""
from pathlib import Path
import json,sys,random,math
D=Path(__file__).resolve().parent
sys.path.insert(0,str(D.parent/'py'))
import numpy as np
from PIL import Image,ImageDraw,ImageFont,ImageFilter,ImageChops
out=D/'Maps';out.mkdir(exist_ok=True)
gen=np.random.default_rng(62026);random.seed(62026)
n=1024
def freq(k):
    base=gen.standard_normal((k,k)).astype(np.float32)
    base=np.pad(base,2,mode='wrap')
    return np.array(Image.fromarray(base).resize((n,n),Image.Resampling.BICUBIC,box=(2,2,k+2,k+2)))
sand=freq(1024);mottle=freq(4)*.72+freq(8)*.7+freq(23)*.6+freq(65)*.36+freq(160)*.21
scuffs=Image.new("L",(n,n));ink=ImageDraw.Draw(scuffs)
for _ in range(1150):
    x=random.randint(0,n);y=random.randint(0,n);a=random.random()*math.pi
    length=min(27,random.expovariate(.17))
    if 25<x<n-25 and 25<y<n-25:
        ink.line([(x,y),(x+math.cos(a)*length,y+math.sin(a)*length)],random.randrange(8,68),1)
sc=np.asarray(scuffs.filter(ImageFilter.GaussianBlur(.42)))/255.
scale=mottle*.058+sand*.035+sc*1.6
def save(f,v):Image.fromarray(np.clip(v,0,255).astype('uint8')).save(out/f)
save('Coating.png',201+scale*161)
save('Microfinish.png',np.stack((np.full_like(mottle,255),np.full_like(mottle,255),np.full_like(mottle,255),211+mottle*10-sand*8+sc*130),axis=-1))
dy,dx=np.gradient(mottle*.68+sand*.065-sc*.55)
normal=np.stack((-dx,-dy,np.ones_like(dx)),axis=-1)
save('Surface.png',(normal/np.linalg.norm(normal,axis=-1,keepdims=True)+1)*127.5)
weave=np.fromfunction(lambda y,x: .10*np.cos((y-x)*np.pi/3)+.09*np.sin((x+y)*np.pi/3)+.055*np.sin(np.pi*x/2.5),(n,n))
save('Webbing.png',184+220*(weave+scale))
atlas=Image.new('RGBA',(2048,2048),(255,255,255,0));ink=ImageDraw.Draw(atlas)
regions={};x=y=hrow=8
def label(key,msg,sz=34,tint=(218,222,210,255),bold='arialbd.ttf',bridges=False):
    global x,y,hrow
    font=ImageFont.truetype(str(Path('C:/Windows/Fonts')/bold),sz)
    l,t,r,b=font.getbbox(msg)
    w=r-l+8;h=b-t+8
    if x+w>=2044:y+=hrow+10;x=hrow=8
    assert y+h<2044
    ink.text((x-l+4,y+4-t),msg,font=font,fill=tint)
    if bridges:
        for i,c in enumerate(msg):
            if c in '023456789ABDOPQRUS':
                a=x+4+font.getlength(msg[:i])+font.getlength(c)*.49
                ink.rectangle((int(a-sz*.012),y,int(a+sz*.012),y+h),(255,255,255,0))
    regions[key]=[x,y,w,h];x+=w+22;hrow=max(hrow,h)
grey=(114,116,109,255);light=(199,199,182,255)
for key,msg,sz in [('army','U.S. ARMY',184),('serial','25394',113),('fin','394',75),('danger','DANGER',66),('unit','AH-16N',60)]:
    label(key,msg,sz,grey,'arialbd.ttf',True)
for k,t in {'rescue':'RESCUE','jet':'JET A-1','battery':'BATTERY','carry':'MAX  200 KG','lift':'LIFT HERE','ammo':'AMMUNITION','fuelbox':'FUEL   180 KG','fuel':'FUEL','caution':'CAUTION','hot':'HOT   EXHAUST','access':'ACCESS','oil':'OIL','nstep':'NO STEP','cargo':'EXTERNAL   LOAD','tie':'TIE DOWN','harness':'PULL','code':'AH-16N'}.items():
    label(k,t,58,light,'bahnschrift.ttf')
# A condensed instrument face with added tracking. Draw each letter at its
# true bearing so the strokes stay separate at one or two pixels per stem.
def cockpit_type(msg):
    global x,y,hrow
    letter=ImageFont.truetype(str(Path("C:/Windows/Fonts")/"bahnschrift.ttf"),68)
    letter.set_variation_by_axes([565,82])
    gap=3.5
    glyphs=[];pen=0.
    for c in msg:
        glyphs.append((pen,c))
        pen+=letter.getlength(c)+gap
    left=letter.getbbox(msg[0])[0];top=min(letter.getbbox(c)[1] for c in msg)
    bottom=max(letter.getbbox(c)[3] for c in msg)
    w0=math.ceil(glyphs[-1][0]+letter.getbbox(msg[-1])[2]-left)+12
    h0=bottom-top+12
    if x+w0>=2036:y+=hrow+25;x=hrow=12
    assert y+h0<2036,(msg,y,h0)
    for offset,c in glyphs:ink.text((x-left+6+round(offset),y+6-top),c,font=letter,fill=(226,233,224,255))
    regions[msg]=[x,y,w0,h0]
    x+=w0+24;hrow=max(hrow,h0)

for t in ['ATT','NAV','ENG','HOLD','VHF','COM 1','COM 2','INT','VOL','XPDR','TST','ON','OFF','TRIM','ARM','SAFE','LASER','CM','WPN','CTRL','IFF','BRT','MAP','V/S','BARO','RALT','PWR','RNG','MODE','RDR','TGT','FIRE','LOW RPM','CHIP','GEN','HYD','FUEL LOW','MASTER','WARN','CAUT','RPM','TQ','TOT','LDG','POS','STROBE','FLOOD','DIM','BAT','START','PUMP','IGN','CUTOFF','VENT','WIPER','FLIGHT','AVIONICS','AUDIO','RADIO','LIGHTS','MENU','CLR','ENT','FREQ','SET','1','2','3','4','5','6','7','8','9','0','•','+','-','LOCK','DN','UP','EMERGENCY','JETTISON','ELT','FD','BIT','ALT','AUX','MAIN','TEST','STBY','INV','MUTE','HOT MIC','ICS','LOW','FUEL','STRB']:
    if t not in regions:cockpit_type(t)
# Sparse wear in the paint stencil without touching the cockpit's readable markings.
for key in ['army','serial','fin','danger','unit']:
    x0,y0,w0,h0=regions[key]
    sub=np.array(atlas.crop((x0,y0,x0+w0,y0+h0))).astype(np.float32)
    chip=np.asarray(Image.fromarray(gen.normal(0,1,(h0//2,w0//3)).astype(np.float32)).resize((w0,h0)))
    fade=np.asarray(Image.fromarray(gen.normal(0,1,(5,34)).astype(np.float32)).resize((w0,h0)))
    sub[:,:,:3]*=(1.-.085*fade+chip*.092)[:,:,None]
    sub[:,:,3]*=chip+fade*.13<1.81
    atlas.paste(Image.fromarray(np.uint8(sub.clip(0,255))),(x0,y0))
atlas.save(out/'Legend.png');(out/'Legend.json').write_text(json.dumps(regions,indent=1))
print('Atlas',len(regions),'regions, height',y+hrow)
