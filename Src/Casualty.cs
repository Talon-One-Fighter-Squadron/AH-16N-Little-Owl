using UnityEngine;
using NuclearOption.Networking;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N {
    public sealed partial class LittleOwl {
        // Aimed misses count too. Use the actual gun discharge, not selection
        // or an aim update. No per-frame proximity scan or global target change.
        static void GuardUnderFire(Unit ___owner,Unit __8,Turret ___turret,Gun ___gun,bool ___visualOnly){
            if(___visualOnly)return;
            // For plain ammunition AddBullet's explicit target is often null.
            // The firing turret/weapon still carries the native target.
            Unit aimed=__8;
            if(aimed==null&&___turret)aimed=___turret.GetTarget();
            if(aimed==null&&___gun)aimed=___gun.GetTarget();
            if(!(aimed is Container c)||!c.definition||c.definition.jsonKey!=Transport.GuardId||!c.IsServer)return;
            var s=c.GetComponent<Sentry>();
            if(s&&!s.lost)s.detail?.Incoming(c,___owner);
        }
        static void DismountHit(Unit __instance,PersistentID __0,float __1){
            if(!(__instance is Container c)||!c.definition||c.definition.jsonKey!=Transport.GuardId)return;
            var s=c.GetComponent<Sentry>();
            if(!s||s.lost||__1<=0||!__0.TryGetUnit(out var source)||!source)return;
            if(c.IsServer)s.detail?.Incoming(c,source);
            var diff=c.transform.position-source.transform.position;
            s.impulse=V.ProjectOnPlane(diff,V.up).normalized*Lerp(.33f,1.12f,Clamp01(Sqrt(__1/1350f)));
        }
    }

    // A short, local position-based simulation of the actual last living pose.
    // Nothing here is a Unit, projectile, collider or AI target. Physics and
    // capture are retired by the game at the instant a lethal hit is registered.
    internal sealed partial class LastPose : MonoBehaviour {
        Rider rider;
        GlobalPosition basePosition;
        Q frame;
        float life,scale,clock,awakeFor;
        bool airborne,hit,fromSeat,atSea,hasFloor;
        V tumble;
        internal void FromSeat(Rider r,int slot,V velocity,V outward,bool crash){
            fromSeat=airborne=true;
            rider=r;scale=transform.localScale.x;
            var forward=V.ProjectOnPlane(outward,V.up);
            if(forward.sqrMagnitude<.01f)forward=V.forward;
            frame=Q.LookRotation(forward.normalized,V.up);
            float side=(slot&1)==0?1:-1;
            tumble=new V((crash?2.23f:1.52f)+.24f*Sin(slot),side*.46f,side*(.53f+.24f*Cos(slot)));
            StartPose(r,slot,transform.position-V.up*.89f,V.zero,velocity);
        }

        // Follow the pelvis instead of anchoring the renderer at a predicted
        // impact point many metres away. This also keeps culling bounds valid.
        void TrackFall(ref V origin){
            var hip=origin+frame*(pos[0]*scale);
            var probe=hip+V.up*1.34f;
            bool solid=Physics.Raycast(probe,V.down,out var contact,3.5f,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore);
            float sea=WaterManager.GetPositionOnWater(hip).y;
            atSea=!solid||contact.point.y<sea;
            float y=atSea?sea:contact.point.y;
            hasFloor=hip.y-y<1.29f;
            V next=new V(hip.x,hasFloor?y:hip.y-.89f,hip.z);
            V delta=Q.Inverse(frame)*(next-origin)/scale;
            for(int j=0;j<used;j++){pos[j]-=delta;prev[j]-=delta;}
            basePosition=next.ToGlobalPosition();origin=next;
        }
        float sinceHit,impactSpeed;
        System.Action<Rider,V,float> onTouch;
        const float interval=1f/110;
        const int count=28;
        int used=25;
        readonly V[] pos=new V[count],prev=new V[count];
        readonly float[] size={.143f,.145f,.094f,.059f,.099f,.062f,.053f,.109f,.087f,.082f,.095f,.064f,.051f,.108f,.086f,.083f,
            .148f,.049f,.049f,.045f,.060f,.098f,.098f,.047f,.047f,.104f,.104f,.090f};
        readonly float[] inverseMass={.23f,.18f,.27f,.64f,.39f,.86f,1.2f,.44f,.5f,.76f,.39f,.86f,1.2f,.44f,.5f,.76f,
            .5f,1.1f,1.1f,1.08f,.76f,.38f,.22f,1.3f,1.3f,.45f,.45f,.29f};
        struct Limit {
            public int a,b;
            public float min,max,weight;
        }
        readonly Limit[] links=new Limit[135];
        int edges;
        const int cells=21;
        const float spacing=.16f;
        readonly float[] floor=new float[cells*cells];
        void Bound(int a,int b,float min,float max,float strength=1){
            links[edges++]=new Limit{a=a,b=b,min=min,max=max,weight=strength};
        }
        void Join(int a,int b,float stiffness=1){
            float d=(pos[a]-pos[b]).magnitude;
            Bound(a,b,d,d,stiffness);
        }
        void Triangle(int a,int b,int c){Join(a,b);Join(a,c);Join(b,c);}
        void MeasureFloor(V origin){
            // Many passengers can land on one frame. A five-by-five grid
            // handles these impacts, keeping the detailed footfall grid for troops.
            int stride=fromSeat?5:1;
            for(int i=0;i<cells;i+=stride)for(int j=0;j<cells;j+=stride){
                V probe=origin+frame*(new V(i-cells/2,0,j-cells/2)*scale*spacing);
                floor[i+j*cells]=0;
                if(!Physics.Raycast(probe+V.up*1.25f,V.down,out var hit,2.85f,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore))continue;
                floor[i+j*cells]=Clamp((hit.point.y-origin.y)/scale,-1.07f,1.02f);
            }
        }
        float Elevation(V p){
            float a=Clamp(cells/2+p.x/spacing,0,cells-1.001f);
            float b=Clamp(cells/2+p.z/spacing,0,cells-1.001f);
            int stride=fromSeat?5:1;
            int i=(int)a/stride*stride,j=(int)b/stride*stride;
            int k=i+j*cells;
            float u=(a-i)/stride,v=(b-j)/stride;
            return Lerp(Lerp(floor[k],floor[k+stride],u),Lerp(floor[k+cells*stride],floor[k+cells*stride+stride],u),v);
        }
        internal void Begin(Rider r,int slot,Transform from,V impulse){
            rider=r;scale=transform.localScale.x;
            frame=Q.LookRotation(V.ProjectOnPlane(from.forward,V.up),V.up);
            var ground=from.position-.645f*V.up;
            StartPose(r,slot,ground,impulse,V.zero);
        }
        internal void Release(Rider r,int slot,V velocity,V ground,Q pose,System.Action<Rider,V,float> touchdown){
            rider=r;scale=transform.localScale.x;frame=pose;airborne=true;
            onTouch=touchdown;
            StartPose(r,slot,ground,V.zero,velocity);
        }
        void StartPose(Rider r,int slot,V ground,V impulse,V falling){
            basePosition=ground.ToGlobalPosition();
            if(!fromSeat)MeasureFloor(ground);
            Q align=Q.Inverse(frame)*transform.rotation;
            V center=Q.Inverse(frame)*(transform.position-ground)/scale;
            r.StartCollapse(pos,center,align);
            if(r.HasTube){
                used=count;
                Triangle(25,26,27);
                Bound(27,21,.197f,.592f,.44f);
                Bound(27,2,.195f,.866f,.49f);
                Bound(27,0,.195f,.969f,.4f);
                Bound(27,3,.158f,1.03f);
                foreach(int tip in new[]{25,26}){
                    Bound(tip,16,.231f,1.5f);Bound(tip,1,.191f,1.52f);Bound(tip,0,.198f,1.62f);
                }
            }
            // Pelvis and shoulder girdle remain solid. The spine yields between
            // them instead of rotating all the limbs around the same pivot.
            Triangle(0,7,13);Triangle(1,7,13);Join(0,1);
            Triangle(1,4,10);Triangle(2,4,10);Join(1,2);
            foreach(int n in new[]{1,2,4,10}){Join(n,21);Join(n,22);}
            Join(21,22);Join(0,22,.68f);Join(0,21,.49f);Join(0,2,.29f);
            Join(7,4,.12f);Join(13,10,.12f);
            Bound(7,10,.514f,.711f);Bound(13,4,.514f,.711f);
            Join(2,16);Bound(16,1,.60f,.705f);Bound(16,4,.207f,.41f);Bound(16,10,.207f,.41f);
            Bound(16,21,.41f,.595f);Bound(16,22,.365f,.57f);
            Triangle(3,19,20);Bound(3,22,.17f,.53f,.58f);Bound(20,22,.145f,.52f,.42f);
            Bound(20,2,.162f,.612f,.64f);Bound(19,16,.178f,1.2f);
            for(int j=0;j<2;j++){
                int upper=4+j*6,elbow=upper+1,wrist=upper+2,hip=upper+3,knee=upper+4,foot=upper+5,toe=17+j,fingers=23+j;
                Join(upper,elbow);Join(elbow,wrist);Join(wrist,fingers);Join(elbow,fingers,.48f);
                Bound(upper,wrist,.196f,.544f);Bound(upper,fingers,.175f,.658f);
                Join(hip,knee);Join(knee,foot);Join(foot,toe);Join(knee,toe,.29f);
                Bound(hip,foot,.387f,.77f);Bound(knee,1,.266f,.478f);
                Bound(knee,21,.429f,.77f);Bound(knee,22,.249f,.76f);
                Bound(foot,0,.455f,.87f);Bound(toe,0,.322f,.986f);
                Bound(wrist,22,.16f,.688f);Bound(wrist,21,.225f,.843f);
                Bound(elbow,1,.212f,.631f);Bound(elbow,22,.179f,.591f);
                Bound(wrist,16,.212f,.852f);Bound(elbow,16,.215f,.626f);
                Bound(knee,16,.283f,1.432f);Bound(knee,3,.18f,1.282f);
                Bound(knee,elbow,.153f,.923f);Bound(foot,j==0?14:8,.177f,.96f);
            }
            Bound(8,14,.18f,.664f);Bound(9,15,.284f,.985f);Bound(17,18,.137f,.97f);
            Bound(6,12,.114f,.692f);Bound(5,11,.174f,.889f);
            Bound(19,6,.094f,.68f);Bound(20,12,.082f,.57f);
            // Modest impulse and a failing support side. Knees, feet and rifle
            // continue with different inertia. Keep some momentum if hit running.
            float k=(slot&1)==1?-1:1;
            V drift=V.forward*(r.lastPose.run*2.06f);
            V direction=Q.Inverse(frame)*impulse+new V(.125f*Sin(slot*2.1f)+k*.22f,0,.19f+.19f*Cos(slot*4.2f));
            for(int i=0;i<used;i++){
                float weight=Clamp01((pos[i].y-.135f)/.91f);
                V velocity=drift+direction*weight;
                if(i==0||i==1)velocity+=new V(-.11f*k,-.166f,.055f);
                if(i==6||i==12||i==23||i==24)velocity+=V.down*.34f;
                if(i==16)velocity*=.66f;
                if(i==3||i==19||i==20)velocity+=new V(-k*.16f,-.14f,.29f);
                if(airborne){
                    V body=pos[i]-pos[0];
                    velocity=Q.Inverse(frame)*falling/scale+V.Cross(fromSeat?tumble:new V(.618f,k*.328f,-k*.63f),body);
                    if(i==6||i==12)velocity+=new V(i==6?-1:1,-.66f,.123f);
                }
                prev[i]=pos[i]-velocity*interval;
            }
            r.Place(ground,frame,scale);
            r.Drape(pos);
            if(!airborne||fromSeat)CatchRecent();
        }
        void TimeStep(){
            float drag=airborne&&!hit?.99945f:life<.73f||awakeFor>1.64f?.994f:.982f;
            if(airborne&&!hit){
                float current=V.Distance(pos[0],prev[0])*scale/interval;
                impactSpeed=Max(impactSpeed,current);
            }
            for(int i=0;i<used;i++){
                V d=(pos[i]-prev[i])*drag;
                prev[i]=pos[i];pos[i]+=V.ClampMagnitude(d,airborne&&!hit?.50f:.071f)-V.up*(9.81f*interval*interval/scale);
            }
            for(int pass=0;pass<9;pass++){
                for(int j=0;j<edges;j++){
                    var c=links[(pass&1)==0?j:edges-1-j];
                    V axis=pos[c.b]-pos[c.a];float d=axis.magnitude;
                    if(d<.00001f||d>=c.min&&d<=c.max)continue;
                    float w=inverseMass[c.a],u=inverseMass[c.b];
                    V push=axis*((d-Clamp(d,c.min,c.max))*c.weight/(d*(w+u)));
                    pos[c.a]+=push*w;pos[c.b]-=push*u;
                }
                if(fromSeat&&!hasFloor)continue;
                for(int i=0;i<used;i++){
                    float limit=(fromSeat&&!hit?0:Elevation(pos[i]))+size[i];
                    if(pos[i].y>limit)continue;
                    if(airborne&&!hit&&i<25){
                        hit=true;sinceHit=life;
                        if(fromSeat){
                            if(atSea)Destroy(gameObject,.56f);
                            else MeasureFloor(basePosition.ToLocalPosition());
                        }
                    }
                    float down=pos[i].y-prev[i].y;
                    pos[i].y=limit;
                    if(pass==0||pass==8){
                        prev[i]=V.Lerp(prev[i],pos[i],life<.62f?.29f:.55f);
                        prev[i].y=limit+Min(0,down)*.061f;
                    }
                }
            }
        }
        void LateUpdate(){
            if(rider==null){Destroy(gameObject);return;}
            float dt=Min(.115f,Time.deltaTime);
            life+=dt;
            V ground=basePosition.ToLocalPosition();
            if(life>21&&awakeFor<=0){
                var camera=CameraStateManager.i?CameraStateManager.i.mainCamera:null;
                if(!camera||life>48||(camera.transform.position-ground).sqrMagnitude>1600||V.Dot(camera.transform.forward,ground-camera.transform.position)<0){
                    Destroy(gameObject);return;
                }
            }
            rider.Place(ground,frame,scale);
            if(life<2.6f||airborne||awakeFor>0){
                awakeFor=Max(0,awakeFor-dt);
                clock+=dt;
                while(clock>=interval){
                    if(fromSeat&&!hit)TrackFall(ref ground);
                    TimeStep();clock-=interval;
                }
                if(fromSeat)rider.Place(ground,frame,scale);
                if(!airborne||fromSeat&&hit&&!atSea)FollowFloor(ref ground);
                rider.Drape(pos);
                if(airborne&&hit&&life-sinceHit>=.32f){
                    airborne=false;life=.32f;
                    V point=pos[0];point.y=Elevation(point);
                    var report=onTouch;onTouch=null;
                    report?.Invoke(rider,ground+frame*(point*scale),impactSpeed);
                }
            }
        }
    }
    internal sealed partial class Rider {
        internal void StartCollapse(V[] pos,V origin,Q align){
            seated=-1;
            for(int i=0;i<16;i++){
                pos[i]=origin+align*poseP[i];poseR[i]=align*poseR[i];
            }
            pos[16]=pos[2]+poseR[2]*new V(0,.145f,.022f);
            pos[17]=pos[9]+poseR[9]*new V(0,-.061f,.157f);
            pos[18]=pos[15]+poseR[15]*new V(0,-.061f,.157f);
            pos[19]=pos[3]+poseR[3]*new V(0,.304f,0);
            pos[20]=pos[3]-poseR[3]*new V(0,.348f,0);
            pos[21]=pos[1]+poseR[1]*new V(0,.224f,-.12f);
            pos[22]=pos[1]+poseR[1]*new V(0,.229f,.083f);
            pos[23]=pos[6]+poseR[6]*(V.down*.105f);
            pos[24]=pos[12]+poseR[12]*(V.down*.105f);
            if(HasTube){
                ReleaseGloves();
                pos[27]=origin+align*tube.localPosition;
                tube.localRotation=align*tube.localRotation;
                V half=tube.localRotation*(V.forward*.543f);
                pos[25]=pos[27]+half;pos[26]=pos[27]-half;
            }
        }
        internal void Drape(V[] pos){
            seated=-1;
            Q Align(int id,V axis,V dir){
                Q prior=poseR[id];
                return dir.sqrMagnitude<.00001f?prior:(Q.FromToRotation(prior*axis,dir)*prior).normalized;
            }
            Q Torso(V right,V up,int id){
                V fwd=V.Cross(right,up);
                return fwd.sqrMagnitude<.000001f?poseR[id]:Q.LookRotation(fwd,up);
            }
            Q waist=Torso(pos[13]-pos[7],pos[1]-pos[0],0);
            Q chest=Torso(pos[10]-pos[4],pos[2]-pos[1],1);
            Q neck=Align(2,new V(0,.145f,.022f),pos[16]-pos[2]);
            neck=Q.RotateTowards(chest,neck,43);
            Bone(0,pos[0],waist);Bone(1,pos[1],chest);Bone(2,pos[2],neck);
            if(seal)seal.SetLocalPositionAndRotation(pos[2],Q.Slerp(chest,neck,.53f));
            Bone(3,pos[3],Align(3,V.up,pos[19]-pos[20]));
            if(HasTube){
                Q q=tube.localRotation;
                Q align=Q.FromToRotation(q*V.forward,pos[25]-pos[26]);
                tube.SetLocalPositionAndRotation((pos[25]+pos[26])*.5f,(align*q).normalized);
            }
            for(int j=0;j<2;j++){
                int i=4+6*j;
                Bone(i,pos[i],Align(i,V.down,pos[i+1]-pos[i]));
                Bone(i+1,pos[i+1],Align(i+1,V.down,pos[i+2]-pos[i+1]));
                Bone(i+2,pos[i+2],Align(i+2,V.down,pos[23+j]-pos[i+2]));
                Bone(i+3,pos[i+3],Align(i+3,V.down,pos[i+4]-pos[i+3]));
                Bone(i+4,pos[i+4],Align(i+4,V.down,pos[i+5]-pos[i+4]));
                Bone(i+5,pos[i+5],Align(i+5,new V(0,-.061f,.157f),pos[17+j]-pos[i+5]));
            }
            Render();
        }
    }
}
