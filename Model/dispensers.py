"""Twin 12-place countersunk flare cassettes with independent hinged shields."""
flare_pivots={}
def cassettes():
    data=[]
    def axis(v):return (-v.x,v.z,-v.y)
    def datum(name,pt,vec):data.append((name,*axis(pt-V((0,0,1.23))),*axis(vec)))
    for sign,side in ((1,'L'),(-1,'R')):
        part('Cover'+side)
        # Match the normal of the local belly panel. Seats conform to skin.
        yy,zz=1.232,.783
        N=(skin(yy+.01,zz,sign)-skin(yy-.01,zz,sign)).cross(skin(yy,zz+.01,sign)-skin(yy,zz-.01,sign)).normalized()*sign
        U=(V((0,sign,0))-N*N.y*sign).normalized()
        W=N.cross(U)
        orient=Matrix((U,W,N)).transposed()
        P=skin(yy,zz,sign)+N*.021
        def at(x,y=0,z=0):return P+orient@V((x,y,z))
        def edge(a,b,r):
            return [(sx*(a-r)+r*cos(t),sy*(b-r)+r*sin(t))
                for k,(sx,sy) in enumerate(((1,1),(-1,1),(-1,-1),(1,-1)))
                for t in span(k*pi/2,(k+1)*pi/2,5)]
        pad=[at(x,y) for x,y in edge(.098,.075,.016)]
        rings('Magazine • recessed backing',[[skin(p.y,p.z,sign,-.004) for p in pad],
          [skin(p.y,p.z,sign,.003) for p in pad],[at(x,y,-.005) for x,y in edge(.093,.071,.014)],
          [at(x,y,0) for x,y in edge(.09,.068,.011)]],'Carbon')
        box('Magazine • elastomer gasket',at(0,0,.001),(.176,.127,.006),'Rubber',.0025,orient)
        box('Magazine • rim',at(0,0,.006),(.171,.121,.009),'Gunmetal',.0037,orient)
        box('Magazine • liner',at(0,0,.010),(.136,.102,.004),'Blackout',.0018,orient)
        # The fretted lips surround dull breakaway foil. No luminous parts.
        for i in range(12):
            col=(i%4-1.5)*.032*sign;row=(1-i//4)*.032
            rows=[[(col+dx,row+dy) for dx,dy in edge(a,a,.003)]
                 for a in (.0151,.0144,.0125,.0121)]
            rings('Socket • pressed lip',[[at(x,y,h) for x,y in w] for w,h in zip(rows,(.0111,.0155,.0155,.0119))],'Parker',False)
            box('Socket • film',at(col,row,.012),(.0231,.0231,.0011),'Rubber',.00055,orient)
            box('Socket • seal',at(col,row,.01255),(.012,.0013,.0002),'Gunmetal',.00008,orient)
            datum(side+('%02d'%i),at(col,row,.020),N)
        for x in (-.076,.076):
            for y in (-.043,.043):
                rod('Magazine • ear',at(x,y,.010),at(x,y,.0128),.0043,'Parker',14)
                rod('Magazine • fastener',at(x,y,.0126),at(x,y,.013),.0025,'Titanium',6)
        # The small hinged hood is clear of every cartridge, even in the cold pose.
        for x in (-.078,.078):
            box('Magazine • hinge foot',at(x,.059,.013),(.011,.014,.018),'Carbon',.003,orient)
            rod('Magazine • tip',at(x-.0046,.059,.021),at(x+.0046,.059,.021),.0062,'Parker',12)
        pivot=at(0,.059,.021)
        datum(side+'hinge',pivot,U)
        name='Shutter'+side
        part(name,pivot,'Cover'+side)
        flare_pivots[name]=(pivot,U)
        rod('Deflector • rolled hinge',pivot-U*.074,pivot+U*.074,.0049,'Parker',14)
        box('Deflector • lip',at(0,.075,.021),(.139,.032,.0032),'Carbon',.0013,orient)
        box('Deflector • rolled edge',at(0,.09,.022),(.138,.003,.0048),'Gunmetal',.0013,orient)
        for i in (-1,0,1):
            box('Deflector • stiffener',at(.045*i,.075,.0228),(.007,.022,.0018),'Parker',.0008,orient)
        print('CASSETTE',side,tuple(round(i,4) for i in P),tuple(round(i,4) for i in N),flush=True)
    if '--export' in args:
        (WR/'Baked'/'Countermeasures.tsv').write_text('\n'.join('\t'.join([k]+['%.7f'%v for v in nums]) for k,*nums in data))
    part('Cabin')
cassettes()
