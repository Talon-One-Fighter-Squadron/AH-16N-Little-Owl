"""Owl finish masters. Artwork in local airframe stations and 4K atlas coordinates.
No catalogue texture or logo is imported. Markings and paint are procedurally
printed onto our own Blender model's rib, seam, vent, and dirt relief."""
from pathlib import Path
from PIL import Image,ImageFont,ImageDraw,ImageFilter
import cv2,math,numpy as np
root=Path(__file__).resolve().parents[1];out=root/'Model/Maps'
W,H=4096,2048; rng=np.random.default_rng(88267)
relief=np.asarray(Image.open(out/'Skin.png'),np.float32)[:H]
def noise(k,l):
    return cv2.resize(rng.normal(size=(l,k)).astype(np.float32),(W,H),interpolation=cv2.INTER_CUBIC)
# Precut stencils. The two shells share the same station boundaries along the crown.
def mask(shapes,soft,jitter):
    plate=np.zeros((H,W),np.uint8)
    for seq in shapes:cv2.fillPoly(plate,[np.array(seq,np.int32)],255,lineType=cv2.LINE_AA)
    yy,xx=np.indices((H,W),np.float32)
    for i in range(2):
        q=noise(19,10)*jitter+noise(52,27)*jitter*.42+noise(195,97)*jitter*.074+noise(730,365)*.48
        if i:yy+=q
        else:xx+=q
    plate=cv2.remap(plate,xx,yy,cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE)
    return (cv2.GaussianBlur(plate,(0,0),soft).astype(np.float32)/255)[:,:,None]
def temperate():
    # Broad, staggered woodland shapes. Avoid evenly spaced bands and tiny
    # spots, especially around the upper hatch, exhaust and tail break.
    green=[
      [(-50,178),(193,200),(360,455),(535,510),(639,476),(820,575),(752,874),(639,1010),(419,1099),(313,1276),(361,1457),(161,1734),(-50,1650)],
      [(713,-50),(785,179),(924,319),(1242,309),(1409,430),(1420,561),(1627,711),(1589,827),(1415,870),(1306,1037),(1120,1091),(967,927),(988,647),(886,460),(641,313),(517,-50)],
      [(590,1490),(718,1312),(836,1380),(908,1310),(1160,1329),(1348,1458),(1531,1413),(1578,1513),(1398,1669),(1190,1746),(1177,1997),(757,1943)],
      [(1692,1168),(1829,1047),(1884,862),(1868,677),(1714,461),(1805,-40),(2283,-40),(2188,146),(2110,388),(2202,667),(2058,828),(2165,986),(2392,1068),(2286,1381),(2023,1266),(1861,1300)],
      [(2445,862),(2407,670),(2590,530),(2790,574),(2904,860),(2837,991),(2871,1089),(2729,1213),(2570,1135)],
      [(3033,1232),(3084,1034),(3331,955),(3316,869),(3457,760),(3547,779),(3585,1047),(3470,1176),(3325,1187),(3261,1328)],
      [(3369,1297),(3565,1303),(3650,1212),(3811,1320),(3876,1511),(3708,1550),(3356,1403)],
      [(3357,180),(3976,69),(3979,625),(3842,715),(3707,555),(3497,654),(3340,603)],
      [(2682,1714),(2759,1610),(2949,1607),(3092,1712),(3163,1999),(2666,2048)],
      [(1610,1755),(1819,1535),(2116,1582),(2318,1725),(2435,1975),(1867,2012)],
      [(75,1785),(303,1750),(366,2010),(106,2010)]]
    deep=[
      [(338,1755),(524,1540),(724,1518),(805,1640),(720,1832),(651,2098),(432,2098)],
      [(1301,1351),(1358,1181),(1465,1073),(1602,1088),(1570,1299),(1499,1450),(1378,1439)],
      [(1394,675),(1415,498),(1591,428),(1834,530),(1842,689),(1678,740)],
      [(2058,1356),(2238,1199),(2320,1094),(2479,1021),(2548,1091),(2406,1348)],
      [(2900,813),(3077,829),(3125,1005),(2985,1049),(2925,995)],
      [(3654,865),(3646,714),(3730,639),(3962,695),(4001,792),(3816,807)],
      [(1081,188),(1275,-90),(1626,25),(1563,185),(1292,244)]]
    clr=np.full((H,W,3),(120,120,109),np.float32)
    for poly,col,w,j in [(green,(69,79,48),17,28),(deep,(51,57,49),13,21)]:
        m=mask(poly,w,j);clr+=(np.array(col,np.float32)-clr)*m
    return clr
def mesa():
    # Hand-laid flow lines with long pointed trailing edges, following the
    # transition from the cabin down to the thinner tail.
    shapes=[
      [(-80,1087),(153,1114),(437,1280),(534,1317),(672,1473),(454,1396),(365,1435),(99,1343),(-80,1349)],
      [(269,647),(502,612),(610,838),(786,931),(906,1106),(725,1016),(643,914),(512,878),(372,798)],
      [(398,1547),(583,1578),(698,1542),(788,1583),(985,1608),(1081,1747),(858,1684),(612,1717)],
      [(665,255),(846,207),(930,351),(1088,404),(1193,565),(1014,478),(934,515),(801,440)],
      [(658,733),(820,631),(1133,862),(1187,1002),(1058,915),(964,947),(879,862)],
      [(878,939),(1104,1107),(1196,1226),(1357,1311),(1483,1486),(1532,1629),(1389,1519),(1320,1459),(1222,1448),(1127,1372)],
      [(1127,529),(1280,653),(1318,752),(1446,825),(1545,819),(1640,980),(1717,1025),(1795,1203),(1611,1087),(1495,1003),(1482,1062),(1405,952),(1271,870)],
      [(1029,-10),(1267,27),(1310,211),(1484,318),(1535,428),(1418,392),(1356,299),(1193,271)],
      [(1521,98),(1719,165),(1810,376),(1975,429),(2011,541),(1847,510),(1744,401),(1655,401)],
      [(1529,509),(1686,601),(1841,801),(2008,888),(2131,1041),(2089,1036),(1996,981),(2015,1087),(2141,1282),(2002,1190),(1836,1037),(1811,912),(1773,805)],
      [(1547,1178),(1729,1251),(1875,1381),(1921,1567),(1743,1405),(1664,1399)],
      [(1975,698),(2182,729),(2317,920),(2424,1006),(2472,1199),(2398,1172),(2240,995),(2212,1034),(2132,857)],
      [(2374,670),(2492,734),(2666,877),(2757,1105),(2606,1038),(2595,954),(2504,945)],
      [(2721,763),(2948,896),(3037,1100),(3062,1162),(2904,1026),(2872,947)],
      [(3048,898),(3154,886),(3310,1133),(3244,1121),(3148,1044)],
      [(3328,839),(3501,926),(3554,1038),(3654,1111),(3644,1185),(3461,1031)],
      [(3376,622),(3588,725),(3684,838),(3864,976),(3653,918),(3553,827),(3523,751)],
      [(3445,266),(3659,366),(3797,588),(3941,625),(4073,731),(3826,683),(3739,611),(3700,547)],
      [(3301,1086),(3582,1234),(3715,1383),(3641,1394),(3471,1288)],
      [(2029,1384),(2173,1480),(2348,1697),(2418,1743),(2467,1834),(2316,1786),(2148,1642)],
      [(221,1657),(471,1734),(644,1948),(451,1856),(388,1875)],
      [(2470,1333),(2741,1451),(2943,1702),(3043,1927),(2812,1727)],
      [(2877,1433),(3131,1512),(3222,1727),(3461,1940),(3310,1864),(3163,1737)]]
    m=mask(shapes,5.4,15)
    c=np.full((H,W,3),(182,157,136),np.float32)
    c+=(np.array((133,97,80),np.float32)-c)*m
    return c
# Draw the airframe codes from a single set of chamfered, tabular figures.
# Coordinates are on a 70 x 100 master. The paths are closed shapes, with
# counters for 4 and 6, so there are no cuts through the middle of a glyph.
figures={
 '2': [[(0,16),(16,0),(54,0),(70,16),(70,42),(55,56),(19,70),(19,82),(70,82),(70,100),(0,100),(0,67),(13,55),(51,40),(51,22),(47,18),(23,18),(19,22),(19,31),(0,31)]],
 '3': [[(0,16),(16,0),(54,0),(70,16),(70,40),(60,50),(70,60),(70,84),(54,100),(16,100),(0,84),(0,72),(19,72),(19,78),(23,82),(47,82),(51,78),(51,63),(47,59),(25,59),(25,41),(47,41),(51,37),(51,22),(47,18),(23,18),(19,22),(19,28),(0,28)]],
 '4': [[(39,0),(61,0),(61,61),(71,61),(71,78),(61,78),(61,100),(42,100),(42,78),(0,78),(0,59)],[(42,26),(20,61),(42,61)]],
 '6': [[(0,16),(16,0),(54,0),(70,16),(70,28),(51,28),(51,22),(47,18),(23,18),(19,22),(19,40),(54,40),(70,56),(70,84),(54,100),(16,100),(0,84)],[(19,57),(47,57),(51,61),(51,78),(47,82),(23,82),(19,78)]],
 '7': [[(0,0),(70,0),(70,17),(34,100),(12,100),(49,18),(0,18)]]
}
def stencil(img,side,kind):
    # Supersampled unit markings. 'side' follows the visible direction on each half.
    b=kind=='BDF'; pale=(211,210,185) if b else (49,44,39)
    base=Image.fromarray(np.clip(img,0,255).astype('uint8'))
    def ink(x,y,w,h,msg,color=pale,deg=0,bold=True):
        if msg.isdigit():
            d=Image.new('L',(4*(87*len(msg)-17),400))
            pen=ImageDraw.Draw(d)
            for n,digit in enumerate(msg):
                for j,path in enumerate(figures[digit]):
                    pen.polygon([((a+87*n)*4,b*4) for a,b in path],fill=0 if j else 224)
        else:
            font=ImageFont.truetype('C:/Windows/Fonts/bahnschrift.ttf',186)
            font.set_variation_by_name('SemiBold' if bold else 'Regular')
            x0,y0,x1,y1=font.getbbox(msg)
            d=Image.new("L",(x1-x0+12,y1-y0+12))
            ImageDraw.Draw(d).text((6-x0,6-y0),msg,font=font,fill=218)
        d=d.resize((int(w)*4,int(h)*4),Image.Resampling.LANCZOS)
        if deg:d=d.rotate(deg*side,expand=True,resample=Image.Resampling.BICUBIC)
        d=d.resize((round(d.width/4),round(d.height/4)),Image.Resampling.LANCZOS)
        if side<0:d=d.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
        base.paste(color,(int(x-d.width/2),int(y-d.height/2),int(x-d.width/2)+d.width,int(y-d.height/2)+d.height),d)
    pen=ImageDraw.Draw(base)
    # Airframe registrations, fin recognition bars, slim pylon walk limits
    # and a stencil band on the waist of the boom.
    num='327' if b else '642'
    ink(3068,1028,139,40,'6'+num,(190,193,174) if b else (44,40,35),-3.8)
    ink(3683,711,89,35,num,pale)
    ink(1580,1323,33,7,'FUEL',pale,0,True)
    ink(1895,1294,59,10,'EXHAUST',pale,-3,True)
    ink(2611,1786,66,12,'STEP',pale,0,True)
    ink(3286,1724,74,10,'NO STEP',pale,0,True)
    ink(1294,1560,78,11,'LIFT  HERE',pale,0,True)
    ink(1370,1192,44,10,'OIL',pale,0,True)
    ink(1424,1458,54,8,'GROUND',pale,0,True)
    ink(2872,381,95,38,num,pale)
    # Distinct tactical ID across both sides, matching the tip fence cap.
    accent=(173,162,104) if b else (132,49,35)
    dark=(38,43,39) if b else (60,54,46)
    for a,c,y in [(3560,3980,466),(2080,2412,1588)]:
        pen.rectangle((a,y,c,y+17),dark)
        pen.rectangle((a,y+19,c,y+25),accent)
    for y in (1610,1619):
        pen.line([(2150,y),(2345,y)],fill=dark,width=2)
    # Small warning stamps with thin cut lines, scaled to the access panels.
    for x,y,r in [(1670,1162,13),(1854,1241,11),(3236,1044,11),(1357,1172,9)]:
        for f,c in [(1,(73,55,37)),(.83,(195,151,75)),(.57,dark)]:
            t=r*f
            pen.polygon([(x,y-t),(x+.9*t,y+.6*t),(x-.9*t,y+.6*t)],fill=c)
    for x,y in [(1489,1554),(2269,1028),(609,1477)]:
        pen.line([(x,y-12),(x,y+7)],pale,2)
        pen.polygon([(x-5,y+3),(x+5,y+3),(x,y+12)],fill=pale)
    for x in [2683,3159]:
        for j in range(5):
            u=x+9*j
            pen.polygon([(u,1556),(u+5,1556),(u+13,1576),(u+8,1576)],pale)
    return np.asarray(base,np.float32)
def build(b):
    base=temperate() if b else mesa()
    # Dark rubber abrasion guard on the nose; keep the service plate readable.
    base[:845,2715:3030]=np.array((64,71,57) if b else (137,108,86),np.float32)
    # Thin chipped leading edge and darker lower body. Keep tail geometry outside the wash.
    y=np.arange(H,dtype=np.float32)[:,None]
    weight=np.clip((y-1400)/300.,0.,1.)
    base[:,0:2100]*=(1-.19*weight)[:,:,None]
    base[1690:,0:700]/=(1-.19*weight[1690:])[:,:,None]
    # Soft abrasion on the underside and the service hatches. Etch and
    # Wear still drive the cockpit, landing pad and moving light response.
    grime=np.clip((relief-49)*1.35,-56,63)
    name='OwlTemperate' if b else 'OwlMesa'
    tex=Image.new('RGB',(W,2*H))
    for side in (1,-1):
        skin=stencil(base,side,'BDF' if b else 'PALA')
        coat=(np.clip(skin.mean(2)/100,.7,1.75))[:,:,None]
        grain=noise(680,159)*.63+noise(123,56)*1.35
        skin+=grime*coat+grain[:,:,None]
        pic=Image.fromarray(np.clip(skin,0,255).astype(np.uint8))
        if side<0:pic=pic.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
        tex.paste(pic,(0,0 if side>0 else H))
    tex.save(out/(name+'.png'),compress_level=3)
    print(name,tex.size)
for b in [True,False]:build(b)
