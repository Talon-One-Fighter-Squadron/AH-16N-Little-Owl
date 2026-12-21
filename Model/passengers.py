"""Seated preview for transport. Aircraft export uses the neutral bind pose.
Pass --squad to put the eight occupants in the transport positions for a lighting / geometry review.
"""
def preview_riders():
    enabled='--squad' in args
    body={k[3:]:o for k,o in PARTS.items() if k.startswith('Man')}
    for k,co in COL.items():
        if k.startswith(('Man','NeckSeal','TubeKit')):co.hide_render=co.hide_viewport=True
        if k.startswith(('Bench','Anchor','JumpSeat')):co.hide_render=co.hide_viewport=not enabled
        if enabled and k.startswith(('Cargo','Pylon','Shoe','Scout','Cluster','Tip','MissionRack','CyclicR','CollectiveR')):
            co.hide_render=co.hide_viewport=True
    if not enabled:return
    up=V((0,0,1));down=-up
    origin=V(body['Hip']['pivot'])
    def sit(idx,center,heading,lean=0,cabin=0):
        group=bpy.data.collections.new('Occupant %02d'%idx);S.collection.children.link(group)
        root=bpy.data.objects.new('Rider %02d'%idx,None);group.objects.link(root)
        root.location=center;root.rotation_euler[2]=rad(heading)
        def joint(n,p,q=Quaternion()):
            src=body[n]
            obj=bpy.data.objects.new('%02d '%idx+n,None);group.objects.link(obj);obj.parent=root
            obj.location=p;obj.rotation_mode='QUATERNION';obj.rotation_quaternion=q
            for ob in src.children:
                if ob.type!='MESH':continue
                copy=ob.copy();group.objects.link(copy);copy.parent=obj
        def point(n):return V(body[n]['pivot'])-origin
        def vec(x=0,y=0,z=0):return V((x,-y,z))
        joint('Hip',V((0,0,0)))
        bent=Quaternion((1,0,0),rad(lean))
        chest=point('Torso')
        def upper(n):return chest+bent@(point(n)-chest)
        joint('Torso',chest,bent)
        joint('Head',upper('Head'),bent@Quaternion(up,rad([24,-7,-18,9,6,-6,-5,-4][idx-1]))@Quaternion((1,0,0),rad(6)))
        ang=[18,28,45,39,12,25,12,26][idx-1]
        gun=vec(-.009,.263 if not cabin else .226,.359 if not cabin else .39)
        turn=bent@Quaternion((0,1,0),rad(ang))@Quaternion((1,0,0),rad(7 if not cabin else 3))
        gun=chest+bent@(gun-chest)
        joint('Kit',gun,turn)
        def solve(a,b,t,pole,r,k):
            d=t-a
            length=max(abs(r-k)+.0002,min(r+k-.0003,d.length))
            f=d.normalized()
            fz=(r*r+length*length-k*k)/(2*length)
            j=a+fz*f+(pole-f.dot(pole)*f).normalized()*sqrt(max(0,r*r-fz*fz))
            return j,a+f*length
        for s,side in [(1,'L'),(-1,'R')]:
            hip=point('Thigh'+side)
            scale=1 if cabin==0 else .72
            ankle=vec(s*(.119 if cabin else .164),(.454 if cabin==1 else .379 if cabin else [.362,.427,.31,.392,.337,.367][idx-1])-.024*s,(-.218 if cabin==1 else -.268 if cabin else -.479+s*.021))
            knee,ankle=solve(hip,0,ankle,vec(s*.089,1,0),.431,.404)
            joint('Thigh'+side,hip,down.rotation_difference(knee-hip))
            joint('Shin'+side,knee,down.rotation_difference(ankle-knee))
            joint('Boot'+side,ankle,Quaternion(up,rad(13*s))@Quaternion((1,0,0),rad(6 if cabin else 19)))
            shoulder=upper('Arm'+side)
            grab=gun+turn@(vec(.006,.011,.114) if s>0 else vec(-.08,.0,-.089))
            wrist=grab+vec(s*.072,-.028,-.015)
            el,hand=solve(shoulder,0,wrist,vec(s*.46,-.31,-.8),.302,.27)
            joint('Arm'+side,shoulder,down.rotation_difference(el-shoulder))
            joint('Fore'+side,el,down.rotation_difference(hand-el))
            joint('Hand'+side,hand,down.rotation_difference(grab-wrist))
    for i,s in enumerate((1,-1)):
        for j in range(3):
            sit(1+j+3*i,((1.078+(j%2)*.044)*s,-.031+(j-1)*.577,1.03),(90+[-6,1,5][j])*s,[3,-4,7,1,5,-1][j+3*i])
    sit(7,(-.348,-.649,1.17),0,-6,1)
    sit(8,(-.043,.07,1.237),90,2,2)
    C.view_layer.update()
preview_riders()
