"""Original woven fabric, webbing, rubber, visor and metal swatches for one skinned draw."""
from pathlib import Path
from PIL import Image
import numpy as np
def generate():
    R=np.random.default_rng(171512)
    S=1024
    out=np.zeros((S,S,3),np.uint8)
    def noise(w,h,scale):
        m=R.normal(0,1,(max(2,int(h/scale)),max(2,int(w/scale)))).astype(np.float32)
        return np.asarray(Image.fromarray(m).resize((w,h),Image.Resampling.BICUBIC))
    tone=[(61,65,53),(83,79,61),(103,99,80),(39,42,39),(21,24,25),(52,51,44),(70,61,50),(115,105,83),(57,63,62),(84,87,76),(147,152,133),(23,40,49)]
    for i in range(13):
        if i==0:x,y,w,h=0,0,512,512
        else:
            x,y,w,h=[(u*256,v*256,256,256) for v in range(4) for u in range(4) if v>=2 or u>=2][i-1]
        b=noise(w,h,82);fern=noise(w,h,37)+noise(w,h,21)*.6+noise(w,h,7)*.5+noise(w,h,3)*.4
        yy,xx=np.mgrid[0:h,0:w]
        weave=np.cos(xx*2.6+yy*.32)*np.sin(yy*2.33-xx*.25)*5+np.sin((xx+yy)*1.3)*2
        if i==0:
            v=fern+b*.94
            base=np.array([(55,53,42),(67,73,58),(81,85,67),(98,96,75),(115,105,84),(82,75,59)])[np.searchsorted([-1.42,-.79,.07,.94,1.62],v)]
            base[(noise(w,h,8)>.99)&(b<-.1)]=(49,51,40)
            base[(noise(w,h,6)>1.2)&(b>.24)]=(123,119,92)
        else:base=np.array(tone[i-1])
        if i<=3 or i in (6,7,8):amount=b*3+fern*1.32+weave+noise(w,h,1)*4.7
        else:amount=b*2.3+fern+noise(w,h,1)*2.5
        if i==12:amount=55*np.exp(-((yy-79)/18)**2)+np.maximum(0,104-yy)*.384
        out[y:y+h,x:x+w,:]=np.clip(base+amount[:,:,None],0,255).astype(np.uint8)
    Image.fromarray(out).save(Path(__file__).parent/'Maps/FieldKit.png',optimize=True)
if __name__=='__main__':generate()
