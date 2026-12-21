"""Two independent underside shoes on the unextended plank.
For the compact pair the outer socket sits flush with the edge of the plank.
Two-round stores fit vertically on the exposed end. Cargo uses both faces.
"""
SOCKET_IN=1.129
SOCKET_END=1.530
SHOE_Z=.813
TIP_FACE=1.579
PLANK_AXIS=.879
for sign,side in ((1,'L'),(-1,'R')):
    for name,end in (('Shoe',False),('Tip',True)):
        n=name+side
        px=sign*(SOCKET_END if end else SOCKET_IN)
        py=-.052
        part(n,(px,py,SHOE_Z),'Pylon'+side)
        def face(x,y,z):return (px+x,py+y,z)
        # A recessed tongue, restrained by transverse bolts. The load rail
        # carries the rest. No secondary pedestal or outrigger.
        bias=sign*.013 if end else 0
        rings('Recessed shoe',[[face(dx*w-c,dy*d,z) for dx,dy in ((-1,-1),(1,-1),(1,1),(-1,1))]
              for z,c,w,d in ((SHOE_Z,bias,.046,.147),(.823,bias,.051,.156),(.846,bias*2.0,.047,.122))],'Parker',True,.003,False)
        for u in (-1,1):
            rod('Shoe trunnion',face(-.055-bias,.101*u,.826),face(.055-bias,.101*u,.826),.006,'Gunmetal',12)
            for j in (-1,1):rivet(face(.055*j-bias,.101*u,.826),(j,0,0),.004,'Titanium')
        if end:
            COL[n].hide_render='--tips' not in args
            COL[n].hide_viewport='--tips' not in args and '--export' not in args
part('Cabin')
