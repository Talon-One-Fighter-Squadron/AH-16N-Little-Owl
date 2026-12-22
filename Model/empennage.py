"""Offset empennage. All coordinates are the same neutral metres as the boom.
The loft stations also generate the game hulls. Aft = +Y, starboard = -X.
The gearbox, skid and individual tailplane halves are separately breakable.
"""
finX=-.164
tailZ=2.903
halfT=.928
# (normalised chord, fraction of maximum full thickness). Small trailing return
# instead of a zero-thickness seam at glancing angles.
sectionT=((0,.033),(.003,.176),(.009,.307),(.023,.455),(.05,.623),(.098,.791),
          (.165,.916),(.255,.993),(.32,1.),(.48,.931),(.645,.767),(.82,.494),
          (.945,.247),(.994,.131),(1,.097))
def section_loop(st,at):
    return [at(st,u,v) for sign,table in ((1,sectionT),(-1,reversed(sectionT))) for u,d in table for v in [sign*d]]
# Z, leading Y, trailing Y, section thickness
fin_rows=((1.69,4.444,4.967,.064),(1.743,4.461,4.969,.063),
          (1.818,4.497,4.991,.062),(2.788,4.96,5.291,.043),
          (2.858,4.992,5.313,.042),(2.895,5.009,5.324,.041))
heel_rows=((.877,4.733,4.92,.026),(.899,4.727,4.921,.027),
           (1.477,4.494,4.95,.047),(1.56,4.461,4.954,.051),
           (1.714,4.445,4.966,.054))
def fin_profile(st,u,v):
    z,a,b,w=st
    return V((finX+v*w*.5,a+(b-a)*u,z))
def fin_surface(st,u,side,depth=0):
    t=next(i for i in range(1,len(sectionT)) if sectionT[i][0]>=u)
    a,h=sectionT[t-1];b,k=sectionT[t]
    return fin_profile(st,u,side*(h+(k-h)*(u-a)/(b-a)))+V((depth*side,0,0))
def fin_at(rows,z):
    i=next(i for i in range(1,len(rows)) if rows[i][0]>=z)
    return tuple(a+(b-a)*(z-rows[i-1][0])/(rows[i][0]-rows[i-1][0]) for a,b in zip(rows[i-1],rows[i]))
def emp_skin(owner,label,rows,material):
    part(owner)
    rings(label,[section_loop(st,fin_profile) for st in rows],material)
    # Inset joint on both faces. Running it along the actual section preserves
    # the highlight over the rounded leading edge and prevents floating rivets.
    for side in (-1,1):
        u=.56 if owner=='Fin' else .5
        tube('Aft spar lap',[fin_surface(st,u,side,.00025) for st in rows],.00188,'Parker',6)
        for z in span(rows[0][0]+.038,rows[-1][0]-.027,13 if owner=='Fin' else 9):
            st=fin_at(rows,z)
            rivet(fin_surface(st,u+.026,side),(side,0,0),.0031,'Fastener',6)
        tube('Folded trailing seam',[fin_surface(st,.944,side,0) for st in rows],.00128,'Gunmetal',6)
part('Fin',(finX,4.733,1.683),'Boom')
emp_skin('Fin','Upper fin',fin_rows,'Carbon')
# The boom runs all the way through to the aft transmission. Two contoured
# saddles attach the shear plate to the tube rather than passing through it.
for y in (4.552,4.767):
    w,zc,h=interp(y,boomT)
    cheek=[(-.082,zc+.074),(-.108,zc+.094),(-.162,zc+.079),(-.181,zc+.05),
           (-.181,zc-.058),(-.145,zc-.091),(-.087,zc-.073),(-.109,zc)]
    poly('Fin saddle',cheek,1,y,.083,'Gunmetal',.0038)
    for z in (zc-.057,zc+.051):
        rod('Mount sleeve',(-.197,y,z),(-.099,y,z),.016,'Parker',12)
        rivet((-.199,y,z),(-1,0,0),.0102,'Titanium',6)
flange=[(4.441,1.731),(4.509,1.765),(4.888,1.745),(4.971,1.713),(4.958,1.58),
        (4.905,1.546),(4.558,1.543),(4.465,1.58)]
poly('Tail shear plate',flange,0,finX,.064,'Gunmetal',.005)
poly('Fin cover',[(4.462,1.718),(4.527,1.755),(4.895,1.732),(4.929,1.709),
        (4.925,1.576),(4.882,1.559),(4.572,1.559),(4.487,1.589)],0,finX-.032,.0045,'Carbon',.0012)
for y in (4.552,4.767):
    for z in (1.589,1.705):
        rod('Spar washer',(-.197,y,z),(-.202,y,z),.014,'Parker',12)
        rod('Tie bolt',(-.201,y,z),(-.209,y,z),.009,'Titanium',6,.009,.0007)
for y in span(4.59,4.726,5):
    for z in (1.576,1.721):rivet((-.19825,y,z),(-1,0,0),.0032,'Fastener',6)
# Sacrificial ventral fin, passive dark red rear lens and curved skid.
part('Heel',(finX,4.816,1.16),'Fin')
emp_skin('Heel','Ventral fin',heel_rows,'Gunmetal')
for side in (-1,1):
    for z in (1.053,1.101,1.149):
        st=fin_at(heel_rows,z)
        rivet(fin_surface(st,.636,side),(side,0,0),.0036,'Fastener',7)
poly('Skid foot',[(4.759,.919),(4.879,.921),(4.896,.882),(4.886,.866),(4.763,.87)],0,finX,.03,'Carbon',.0028)
heel_path=[(finX,y,z) for y,z in ((4.828,.898),(4.834,.856),(4.951,.618),(4.966,.593),
            (4.985,.575),(5.009,.563),(5.036,.559),(5.069,.558),(5.096,.563),
            (5.116,.573),(5.13,.59),(5.14,.618))]
tube('Stinger',heel_path,.0155,'Parker',10)
rod('Wear shoe',heel_path[-2],heel_path[-1],.0165,'Gunmetal',10)
poly('Lens bracket',[(4.855,1.235),(4.973,1.216),(5.012,1.222),(5.012,1.18),
        (4.88,1.162),(4.855,1.173)],0,finX,.032,'Gunmetal',.0024)
rod('Lens socket',(finX,4.984,1.181),(finX,4.984,1.225),.027,'Parker',14,.024,.001)
rod('Aft lens',(finX,4.984,1.223),(finX,4.984,1.299),.0195,'Red',14,.017,.002)
rod('Aft lens crimp',(finX,4.984,1.22),(finX,4.984,1.231),.0225,'Titanium',14)
for side in (-1,1):
    rivet((finX+side*.016,4.936,1.191),(side,0,0),.0055,'Fastener',6)
# The crown fairing is fixed to the spar. The two T panels meet on the
# spar centreline. Section height falls to 18 mm at the end plates.
part('Fin')
poly('Crown saddle',[(4.986,2.834),(5.014,2.885),(5.331,2.893),(5.291,2.838)],0,finX,.079,'Gunmetal',.004)
for side in (-1,1):
    for y in (5.06,5.246):rivet((finX+side*.0395,y,2.859),(side,0,0),.0075,'Fastener',8)
poly('Top fairing',[(4.981,2.905),(5.047,2.934),(5.315,2.932),(5.443,2.909),(5.39,2.9)],0,finX,.057,'Carbon',.004)
rod('Stern fitting',(finX,5.36,2.926),(finX,5.46,2.926),.031,'Gunmetal',14,.028,.001)
rod('Stern reflector',(finX,5.459,2.926),(finX,5.465,2.926),.0195,'Titanium',14,.017)
t_rows=((0,4.945,5.427,.047),(.08,4.952,5.426,.046),(.863,5.039,5.409,.020),
        (halfT,5.046,5.406,.018))
def t_profile(sign):
    def foil(st,u,v):
        x,a,b,w=st
        return V((finX+sign*x,a+u*(b-a),tailZ+w*.5*v))
    return foil
fence=[(5.036,2.904),(5.194,3.172),(5.423,3.179),(5.428,3.168),(5.406,2.898),
       (5.329,2.634),(5.099,2.633),(5.076,2.645)]
for sign in (-1,1):
    part('Tailplane'+str(sign),(finX,5.202,tailZ),'Fin')
    foil=t_profile(sign)
    rings('Stabilizer',[section_loop(st,foil) for st in t_rows],'Panel')
    tube('Tailplane leading seam',[foil(st,.049,.623) for st in t_rows],.00145,'Parker',6)
    x=finX+sign*halfT
    poly('Tip fence',fence,0,x,.012,'Gunmetal',.002)
    poly('Tip shoe',[(5.047,2.896),(5.075,2.912),(5.349,2.908),(5.403,2.903),
                     (5.345,2.897),(5.071,2.893)],0,x-sign*.002,.016,'Carbon',.001)
    for y,z in ((5.084,.036),(5.145,.001),(5.204,-.009),(5.26,.009)):
        rivet((x+sign*.006,y,tailZ+z),(sign,0,0),.007,'Fastener',7)
    tube('Fence return',[(x+sign*.006,5.366,3.163),(x+sign*.006,5.201,3.155),
            (x+sign*.006,5.057,2.907),(x+sign*.006,5.102,2.653)],.0019,'Parker',6)
    tube('Fence heel',[(x,5.093,2.643),(x,5.322,2.643)],.0068,'Parker',7)
part('Fin')

# Narrow returns and a pair of tie straps over each lower fin splice.
for y in (4.552,4.767):
    poly('Spar strap',[(y-.013,1.573),(y+.013,1.573),(y+.013,1.723),(y-.013,1.723)],0,-.199,.0037,'Parker',.0008)
part('Heel')
for side in (-1,1):
    for z in (.919,.948,.977,.999):
        st=fin_at(heel_rows,z)
        rivet(fin_surface(st,.32,side),(side,0,0),.0032,'Fastener',6)
part('Fin')
# The section has a narrow lip directly above the mounting straps.
for side in (-1,1):
    st=fin_at(fin_rows,1.757)
    tube('Skin hem',[fin_surface(st,u,side,.001) for u in (.014,.055,.098,.16,.28,.43,.598,.82,.942,.991)],.002,'Parker',6)
    def serial_stamp(v):
        row=fin_at(fin_rows,v.z)
        return fin_surface(row,(v.y-row[1])/(row[2]-row[1]),side,.0028)
    label('fin',(finX,4.81,1.954),(0,side,0),(0,0,1),.073,bend=serial_stamp,nx=8,ny=3)
part('Boom')
# A folded end collar on the cut-off boom. The much narrower drive neck
# starts inside the lip, so the joint closes at both render distances.
for ya,yb,r0,r1,key in ((4.789,4.804,.1215,.1215,'Carbon'),(4.804,4.825,.123,.122,'Gunmetal'),
                          (4.824,4.837,.118,.115,'Parker'),(4.836,4.843,.112,.11,'Gunmetal')):
    rod('Tail cone cap',(0,ya,1.665),(0,yb,1.665),r0,key,32,r1,.0008)
for a in span(0,2*pi,24)[:-1]:
    rivet((.122*cos(a),4.814,1.665+.122*sin(a)),(cos(a),0,sin(a)),.0035,'Fastener',6)
part('Cabin')
