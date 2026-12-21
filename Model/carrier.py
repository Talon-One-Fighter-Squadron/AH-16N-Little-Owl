"""Low-profile carriers. Game objects supply the rounds at their normal scale."""
def compact_carrier(side,sign,count):
    group=('HangerTwin','HangerTriple','HangerQuad')[count-2]+side
    cx,cy=sign*1.432,-.052
    part(group,(cx,cy,SHOE_Z),'Pylon'+side)
    def p(x,y,z):return (cx+x,cy+y,z)
    def rib(n,x,y,z,w,d,h,m='Parker',b=.003):
        box(n,p(x,y,z),(w,d,h),m,b)
    # Two shared straps fit inside the thickness of the bench fitting.
    for t in (-1,1):
        rib('Yoke',0,t*.124,.807,.313,.043,.022,'Gunmetal')
        rib('Foot rail',t*.139,0,.797,.047,.484,.021)
        rib('Saddle strip',t*.139,0,.779,.034,.347,.021,'Gunmetal')
        for j in (-1,1):
            rib('Cap',t*.139,j*.235,.796,.039,.023,.024,'Gunmetal')
            rivet(p(.116*t,.124*j,.818),(0,0,1),.005,'Steel')
        if count==2:continue
        # An open pair of narrow uprights in the central gap, rather than
        # a solid fairing spanning the height and length of both rows.
        h=.449 if count==4 else .499
        rib('Open carrier post',0,.124*t,(h+.806)/2,.032,.044,.806-h)
        if count==4:
            rib('Rail tie',0,.124*t,.556,.306,.032,.015,'Gunmetal',.002)
            for j in (-1,1):
                rib('Pad',t*.139,.124*j,.556,.047,.062,.023,'Parker',.002)
            rib('Lower slide',t*.139,0,.556,.038,.462,.015,'Parker',.002)
            rib('Lower jaw',0,.124*t,.437,.146,.043,.027,'Gunmetal')
            for j in (-1,1):
                rib('End shoe',j*.065,.124*t,.429,.026,.073,.034)
                rivet(p(j*.077,.124*t,.427),(j,0,0),.004,'Steel')
    if count==3:
        rib('Centre slide',0,0,.505,.054,.446,.025)
        rib('Centre pad',0,0,.492,.039,.318,.014,'Gunmetal')
    COL[group].hide_render='--show'+str(count) not in args
    COL[group].hide_viewport=COL[group].hide_render and '--export' not in args
for s,side in [(1,'L'),(-1,'R')]:
    for count in (2,3,4):compact_carrier(side,s,count)
# The existing tip shoe also seats on the vertical end face. There is
# no separate beam below it and no adapter to remove when emptied.
part('Cabin')
