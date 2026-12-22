# Safety markings are kept off the glazing and painted only onto the structure.
for s in (-1,1):
    right=(0,s,0)
    part('Cover'+('L' if s==1 else 'R'))
    label('oil',skin(.973,1.679,s,.006),right,Z,.013,bend=lambda p:skin(p.y,p.z,s,.006),nx=5,ny=2)
    label('access',skin(.707,1.127,s,.006),right,Z,.012,bend=lambda p:skin(p.y,p.z,s,.006),nx=5,ny=2)
    part('Boom')
    warning_at=4.419 if s>0 else 4.208
    label('danger',tail(warning_at,axisZ(warning_at)+.033,s,.004),right,Z,.033,bend=lambda p:tail(p.y,p.z,s,.006),nx=7,ny=3)
    part('Keel')
    # placard on the front doorway threshold
    label('rescue',skin(-.819,.879,s,.005),right,Z,.025,bend=lambda p:skin(p.y,p.z,s,.008),nx=12,ny=3)
    part('Pylon'+('L' if s==1 else 'R'))
    label('nstep',(s*1.081,-.061,.922),(s,0,0),(0,s,0),.035)
    for y in (-.17,.054):
        box('Pylon socket key',(s*.772,y,.877),(.051,.032,.077),'Parker',.006)
# A dark turbine core, visible only through a separated rear fairing.
part('Engine')
rod('Turboshaft case',(0,.619,1.37),(0,1.4,1.334),.233,'Gunmetal',22,.19)
for j in range(8):
    y=.764+j*.068;z=1.369-.042*(y-.61)
    rod('Compressor band',(0,y,z),(0,y+.013,z),.236-j*.005,'Burnt' if j>=5 else 'Titanium',20)
for s in (-1,1):
    for z in (1.274,1.332,1.395):
        tube('Feed line',[(s*.224,.644,z),(s*.261,.736,z),(s*.258,.849,z+.034),(s*.24,1.147,z+.044),(s*.152,1.26,z+.073)],.014,'Titanium',8)
part('Cabin')
