"""Editable Blender turn-up and control check. Neutral meshes were exported upstream.
The game integrates every rotor section in real time, so it has no baked flight path.
"""
def rig_controls():
    for i,reading in enumerate((0.,0.,.5,0.,0.,0.)):
        ob=PARTS['Pointer'+str(i)]
        ob.rotation_mode='QUATERNION';ob.rotation_quaternion=Quaternion(-panel.normal,rad(264*reading-132))
    if not any(a in args for a in ['--save','--spin','--rig']):return
    S.render.fps=60;S.frame_start=1;S.frame_end=961
    def key(obj,prop,val,frame):
        setattr(obj,prop,val);obj.keyframe_insert(data_path=prop,frame=frame)
    def rot(part,ang,f):
        obj=PARTS[part];obj.rotation_mode='XYZ'
        key(obj,'rotation_euler',tuple(rad(k) for k in ang),f)
    def smooth(t):return 0 if t<=0 else 1 if t>=1 else (3-2*t)*t*t
    def integrate(t):
        # Integral of the cubic speed ramp. No step in angular speed at the governor.
        u=min(1,max(0,(t-.85)/9.65))
        return 9.65*(u**3-.5*u**4)+max(0,t-10.5)
    bends=[]
    for ob in ITEMS:
        if not ob.parent.name.startswith('Blade'):continue
        ob.shape_key_add(name='Flight')
        keyblock=ob.shape_key_add(name='Suspended at rest')
        for pt in keyblock.data:
            t=max(0,min(1,(math.hypot(pt.co.x,pt.co.y)-.356)/3.794))
            pt.co.z-=.268*t*t*(1.27-.27*t)
        bends.append(keyblock)
    for nm,frame in [('Cold',1),('Turbine start',52),('Tail sweep',214),('Governor',631),('Controls',688),('Port supply',649),('Optics',763),('Starboard supply',778),('Neutral',955)]:S.timeline_markers.new(nm,frame=frame)
    for frame in range(1,962,6):
        t=(frame-1)/60
        speed=smooth((t-.85)/9.65);power=smooth((t-.23)/9.73)
        phi=integrate(t)*492*6
        rot('Head',(0,0,phi),frame)
        rot('TailRotor',(-6.18*phi,math.degrees(tailCant),0),frame)
        wag=smooth((t-10.4)/1.1)*smooth((15.84-t)/1.12)
        pitch=wag*sin((t-10.25)*1.9);roll=wag*cos((t-10.25)*1.9);ped=wag*sin((t-10)*2.3)
        collective=.11*speed+.53*wag
        if frame%24==1:
            for bend in bends:key(bend,'value',1/(1+speed*speed*26),frame)
        for side in ('L','R'):
            start=10.8 if side=='L' else 12.94
            sign=1 if side=='L' else -1
            rot('CargoDoor'+side,(0,-108*sign*smooth((t-start)/.48)*smooth((start+2-t)/.54),0),frame)
            spin=max(0,min(t-11.7,1.2)); overrun=max(0,min(1,t-12.9))
            rot('Cluster'+side,(0,3000*(spin+overrun-.5*overrun**2),0),frame)
            ramp=min(1,spin/.12)
            stop=min(1,overrun/.52)
            turn=.12*(ramp**3-.5*ramp**4)+max(0,spin-.12)+.52*(stop-stop**3+.5*stop**4)
            rot('GauSpin'+side,(0,2600*turn,0),frame)
            rot('Cyclic'+side,(9.5*pitch,9.5*roll,0),frame)
            rot('Collective'+side,(-13*collective,0,0),frame)
            rot('Pedal'+side+'A',(12*ped,0,0),frame)
            rot('Pedal'+side+'B',(-12*ped,0,0),frame)
        rot('Gimbal',(0,0,88*sin((t-10.6)*1.187)*wag),frame)
        rot('OpticalBall',(76*wag*(.56+.44*cos((t-10)*2.55)),0,0),frame)
        for i,v in enumerate((0,speed*.82,.5,.08*power+.72*collective,power/1.2,.895*smooth((t-.49)/1.42))):
            ob=PARTS['Pointer'+str(i)]
            key(ob,'rotation_quaternion',Quaternion(-panel.normal,rad(264*v-132)),frame)
    for k in range(6):
        ob=PARTS['Blade%02d'%(k+1)]
        a=rad(11+60*k);rotAxis=V((cos(a),sin(a),0))
        ob.rotation_mode='QUATERNION'
        for f,t in [(1,0),(54,0),(480,1.17),(643,1.27),(754,8.3),(821,7.6),(947,1.31),(961,1.31)]:
            key(ob,'rotation_quaternion',Quaternion(rotAxis,rad(t)),f)
    S.timeline_markers.new('Deflectors',frame=833)
    for name,(p,a) in flare_pivots.items():
        ob=PARTS[name];ob.rotation_mode='QUATERNION'
        for frame,amount in [(1,0),(831,0),(833,.50),(835,1),(864,1),(870,.57),(875,.19),(878,0),(961,0)]:
            key(ob,'rotation_quaternion',Quaternion(a,rad(58*amount)),frame)
    S.frame_set(int(arg('--frame',772 if '--spin' in args else 1)))
    S['README']='Metres. Play frames 1-961 for startup, controls and camera preview. Static display graphics are driven by the game plugin. Optional CargoL and CargoR collections attach to the pylons.'
    print('RIG',len(bends),'flexible sections',S.frame_end,'frames')
rig_controls()
