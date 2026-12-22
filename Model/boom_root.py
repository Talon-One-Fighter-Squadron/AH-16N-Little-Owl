"""Continuous boom root skin, with a formed lower web over the turbine doors.
Each fore/aft station defines the joint width, the height of the return and
the beam of the crown. Dimensions in metres in the airframe coordinate frame.
"""
# The exposed diagonal edge follows the door. Keep the small turned-under
# bottom at the exhaust instead of collapsing both sides onto the centreline.
root_rails=[
    #  y    half sole   equator Z  radius   first lower control X
    (.23,     .131,    2.193,     .130,     .131),
    (.304,    .305,    2.150,     .299,     .304),
    (.359,    .371,    2.121,     .369,     .371),
    (.422,    .406,    2.094,     .404,     .405),
    (.513,    .428,    2.061,     .426,     .427),
    (.613,    .436,    2.026,     .435,     .435),
    (.734,    .412,    1.988,     .405,     .410),
    (.850,    .384,    1.956,     .374,     .380),
    (1.015,   .342,    1.931,     .339,     .339),
    (1.205,   .293,    1.915,     .308,     .294),
    (1.407,   .228,    1.898,     .277,     .236),
    (1.565,   .158,    1.885,     .257,     .183),
    (1.687,   .110,    1.876,     .245,     .137),
    (1.794,   .079,    1.867,     .236,     .102),
    (1.867,   .067,    1.862,     .230,     .079),
    (2.012,   .055,    1.851,     .221,     .064),
    (2.220,   .040,    1.835,     .210,     .054),
    (2.423,   .030,    1.817,     .200,     .050)]
# Independent underside curvature means the return can go tangent to the
# cylindrical tube without disturbing the highlight along the upper half.
root_return=[(1.684,1.400),(1.762,1.344),(1.808,1.307),(1.838,1.291),
             (1.868,1.293),(1.918,1.327),(2.025,1.407),(2.157,1.489),
             (2.279,1.552),(2.376,1.596),(2.459,1.615),(2.536,1.618)]
def root_smooth(y,a,b):
    q=max(0.,min(1.,(y-a)/(b-a)))
    return q*q*q*(10+q*(6*q-15))
def fairZ(y):
    if y<1.684:
        # Seat the forward lip into the curved crown before it meets the
        # engine doors. Continue the same edge under the transmission.
        return splitHeight(y)-.045*(1-root_smooth(y,.216,.466))
    _,c,h=interp(y,boomT)
    t=root_smooth(y,2.30,2.48)
    return (1-t)*interp(y,root_return)[0]+t*(c-h)
@lru_cache(None)
def root_section(y):
    w,c,h=interp(y,boomT)
    bx,mid,r,handle=interp(y,root_rails)
    # A single section prescription for the mesh, surface attachments,
    # internal frames and collision skin. Both equations meet at a vertical
    # tangent on the shoulder. The rim is the exact 64-point ferrule profile.
    return bx,mid,r,handle,fairZ(y),w,c,h,root_smooth(y,1.893,2.478)
def root_xy(y,u):
    bx,mid,r,handle,base,w,c,h,mix=root_section(y)
    a=pi*u
    xw=w*spow(sin(a),.87)
    zw=c-h*spow(cos(a),.87)
    if mix>=1:return xw,zw
    if u>=.5:
        x=r*spow(sin(a),.87)
        z=mid+(c+h-mid)*spow(-cos(a),.87)
    elif u<1/32:
        x=bx*u*32
        z=base
    else:
        t=(32*u-1)/15
        v=1-t
        # Start narrow above the nozzle. Roll the skin out into the round
        # section with no straight-to-arc crease across the visible flank.
        x=bx*v**3+3*handle*t*v*v+r*t*t*(3-2*t)
        d=mid-base
        z=base+d*t*(1.13-t*(.34-.21*t))
    return x+(xw-x)*mix,z+(zw-z)*mix
def fairing(y,u,matched=True):
    x,z0=root_xy(y,u)
    return V((s*x,y,z0))
def saddle_at(y,z,side,offset=0):
    # Invert the actual strip height for each fastener or panel sample.
    lo=0.;hi=1.
    for _ in range(19):
        u=.5*(lo+hi)
        if root_xy(y,u)[1]<z:lo=u
        else:hi=u
    x,zz=root_xy(y,.5*(lo+hi))
    return V((side*(x+offset),y,zz))
def form_root():
    knots=sorted({p[0] for p in root_rails+root_return}|{2.56,2.57})
    stations=[]
    for a,b in zip(knots,knots[1:]):
        stations.extend(span(a,b,max(1,math.ceil((b-a)/.037)))[:-1])
    stations.append(knots[-1])
    verts=[];faces=[]
    for y in stations:
        # No split in the upper surface. The crown and the heel on the
        # centreline are shared vertices, so reflections cross continuously.
        for i in range(64):
            x,z=root_xy(y,1-abs(32-i)/32)
            verts.append((x if i<=32 else -x,y,z))
    for j in range(len(stations)-1):
        for i in range(64):
            a=64*j+i;b=64*j+(i+1)%64
            faces.append((a,a+64,b+64,b))
    # An explicit return keeps narrow, steeply raked stations nested.
    # A normal offset can fold the inner wall through itself by the door.
    n=len(verts)
    for x,y,z in verts[:n]:
        _,_,r,_,floor,w,c,h,t=root_section(y)
        k=.007/(r+t*(w-r))
        dz=.007/(c+h-floor)
        verts.append((x*(1-k),y,z+.007-2*dz*(z-floor)))
    faces.extend([tuple(n+i for i in reversed(face)) for face in faces[:]])
    for j in range(64):
        i=(j+1)%64
        a=n-64+i;b=n-64+j
        faces.append((j,i,n+i,n+j))
        faces.append((a,b,n+b,n+a))
    o=mesh('Dorsal saddle',verts,faces,'Carbon',True)
    for f in o.data.polygons[-128:]:f.use_smooth=False
    for edge in o.data.edges:
        i,j=edge.vertices
        if i%64==j%64 and i%64 in (1,63) and stations[(max(i,j)%n)//64]<2.12:
            edge.use_edge_sharp=True
form_root()
for s in (-1,1):
    # The flange folds back over its own sheet rather than standing proud
    # as a pipe. The dark joint is recessed just below the hem.
    def flange(y,k):
        x,z=root_xy(y,1/32)
        return V((s*(x+.0026-.0016*abs(k)**3),y,z+.012*k))
    clamps=span(.33,1.849,82)
    patch('Saddle flange',flange,clamps,[-1,-.92,-.4,.4,.92,1],'Gunmetal',s<0,.004,.0007)
    tube('Panel separator',[flange(y,-1.06) for y in clamps],.0021,'Seal',7)
    for j in span(.424,1.819,42):
        rivet(flange(j,.12),(s,0,.14),.0038,'Titanium',6)
