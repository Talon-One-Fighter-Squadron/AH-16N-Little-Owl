using UnityEngine;
using NuclearOption.Networking;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
namespace AH16N {
    // Small local routes on the actual landing surface. Offsets from a global
    // point stay valid if the game recenters the world on the player.
    internal sealed class ReturnPath {
        readonly GlobalPosition reference;
        readonly V[] points=new V[8];
        readonly float[] marks=new float[8];
        int n;
        internal float Length=>marks[n-1];
        internal V At(float metres){
            V origin=reference.ToLocalPosition();
            for(int j=1;j<n;j++)if(metres<=marks[j])
                return origin+V.Lerp(points[j-1],points[j],InverseLerp(marks[j-1],marks[j],metres));
            return origin+points[n-1];
        }
        ReturnPath(V from){reference=from.ToGlobalPosition();n=1;}
        void Add(V target){
            V relative=target-reference.ToLocalPosition();
            float span=V.Distance(relative,points[n-1]);
            if(span<.035f)return;
            marks[n]=marks[n-1]+span;points[n++]=relative;
        }
        static bool Level(V at,out V next){
            return Transport.Support(at+V.up*.75f,1.5f,out next,out V normal)&&normal.y>.835f&&
                   next.y>=WaterManager.GetPositionOnWater(next).y+.07f;
        }
        bool Walkable(){
            if(Length>38)return false;
            V from=At(0);
            for(int k=1;k<n;k++){
                V end=At(marks[k]),step=end-from;
                if(Physics.SphereCast(from+V.up*.92f,.269f,step.normalized,out _,step.magnitude,
                    PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore))return false;
                int m=Max(1,CeilToInt(step.magnitude/.414f));
                V last=from;
                for(int j=1;j<=m;j++){
                    if(!Level(from+step*((float)j/m),out var next)||Abs(next.y-last.y)>.29f)return false;
                    if(Physics.CheckCapsule(next+V.up*.37f,next+V.up*1.42f,.246f,
                        PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore))return false;
                    last=next;
                }
                from=end;
            }
            return true;
        }
        internal static ReturnPath Plan(Transform aircraft,V from,V entry,int side){
            Q yaw=Q.LookRotation(V.ProjectOnPlane(aircraft.forward,V.up).normalized,V.up);
            var dot=Q.Inverse(yaw)*(from-aircraft.position);
            V local=Q.Inverse(yaw)*(entry-aircraft.position);
            var way=new ReturnPath(from);
            // Crossing the centerline goes around the nose, never beneath the
            // cabin or through the tail rotor. Stop rather than cross a roof edge.
            bool Via(float x,float z){
                V candidate=aircraft.position+yaw*new V(x,local.y,z);
                if(!Level(candidate,out var level))return false;
                way.Add(level);return true;
            }
            if(dot.x*side<1.56f){
                if(dot.z<2.63f){
                    if(Abs(dot.x)<1.56f){
                        // Someone under the boom must step away from it first.
                        if(dot.z>-1.84f)return null;
                        float exit=dot.x<0?-1:1;
                        if(!Via(exit*2.57f,dot.z))return null;
                        if(exit*side>0){
                            if(!Via(side*2.46f,local.z))return null;
                            way.Add(entry);return way.Walkable()?way:null;
                        }
                    }
                    if(!Via(-side*2.62f,2.05f)||!Via(-side*1.88f,3.13f))return null;
                }
                if(!Via(side*1.95f,3.18f)||!Via(side*2.55f,2.25f))return null;
            }
            if(V.Distance(way.At(way.Length),entry)>1.43f&&!Via(side*2.63f,local.z))return null;
            way.Add(entry);
            return way.Walkable()?way:null;
        }
    }
    internal sealed partial class Transport {
        internal bool WaitForPassage(Sentry who,V forward){
            if(roster==null)return true;
            V here=who.transform.position;
            foreach(var p in roster){
                var other=p.outside;
                if(!p.OnFoot||!other.returning||other==who||other.called>=who.called)continue;
                V v=V.ProjectOnPlane(other.transform.position-here,V.up);
                if(v.sqrMagnitude<.86f&&V.Dot(v,forward)>.08f)return true;
            }
            return false;
        }
    }
    internal sealed partial class Sentry {
        Transport pickup;
        ReturnPath route;
        internal bool returning;
        internal float called;
        float outbound,metres,pace,finalStep,boardAt;
        Q walkHeading;
        bool startedReturn;
        float abortAt=-1;
        V abortOffset;
        Q abortFacing;
        internal bool RecallTo(Transport plane,V gate){
            if(!CanReturn||!holding||!cleared||returning||!plane||abortAt>=0)return false;
            route=moving?null:ReturnPath.Plan(plane.transform,transform.position-.645f*V.up,
                gate,seat<3||seat==7?-1:1);
            if(!moving&&route==null)return false;
            pickup=plane;returning=true;called=Time.time;victim=null;settled=0;
            batch?.Remove(this);
            startedReturn=false;
            return true;
        }
        internal void StandDown(){
            if(!returning)return;
            if(pickup)pickup.MissedDoor(this);
            returning=false;pickup=null;route=null;
            if(!startedReturn||!CanReturn)return;
            // Blend back from the actual last pose rather than popping back
            // to an old post when the helicopter lifts or an exit is blocked.
            startedReturn=false;
            V baseAt=transform.position-V.up*.645f;
            facing=guard=FlatHeading(person.Root.forward,walkHeading);
            landing=end=start=stop=baseAt.ToGlobalPosition();
            abortOffset=person.Root.position-baseAt;abortFacing=person.Root.rotation;
            person.Recover(person);abortAt=0;
            Fit(baseAt,facing,Rider.Size(seat));
            moving=false;nextStep=Time.time+1.93f;nextLook=Time.time+1.06f;
        }
        void Brace(float dt){
            float size=Rider.Size(seat);
            V ground=transform.position-.645f*V.up;
            abortAt+=dt;
            float span=Clamp01(abortAt/.63f),u=Smooth(span);
            var hip=V.up*floorLift+restPlane*(V.up*(seat%2==1?.422f:.412f)*size);
            person.Place(ground+V.Lerp(abortOffset,hip,u),Q.Slerp(abortFacing,restPlane,u),size);
            person.Rise(span);
            person.Pose(new Rider.Move{idx=seat,now=Time.time,reach=1,hang=1,release=1,kneel=1,patrol=1,
                vertical=Q.Inverse(restPlane)*V.up,soleNormalL=leftAnkle,soleNormalR=rightAnkle});
            person.Render();Footing(ground,facing,u,0,seat);
            SetBody(Lerp(1.588f,1.316f,u)*size);
            if(span>=1)abortAt=-1;
        }
        void SetBody(float height){
            if(!body)return;
            body.center=new V(0,height*.5f-.645f,.043f);
            body.size=new V(.514f,height,.526f);
        }
        void Approach(float dt){
            if(!pickup||!pickup.PickingUp||!pickup.Owns(this)||!CanReturn||
               !pickup.Door(seat,out var gate)){StandDown();return;}
            int side=seat<3||seat==7?-1:1;
            V feet=transform.position-V.up*.645f;
            if(!startedReturn){
                if(route==null)route=ReturnPath.Plan(pickup.transform,feet,gate,side);
                if(route==null){StandDown();return;}
                outbound=metres=pace=finalStep=boardAt=0;
                startedReturn=true;walkHeading=facing;
            }
            float size=Rider.Size(seat);
            if(boardAt>0){
                if((feet-gate).sqrMagnitude>.15f){StandDown();return;}
                boardAt=Min(1,boardAt+dt/1.05f);
                pickup.Climb(seat,person,feet,walkHeading,boardAt);
                if(boardAt>=1&&!pickup.Receive(this))StandDown();
                return;
            }
            outbound+=dt;
            float remaining=Max(0,route.Length-metres);
            V forward=V.ProjectOnPlane(route.At(metres+.65f)-feet,V.up);
            V towards=-pickup.transform.right*side;
            if(forward.sqrMagnitude<.0009f)forward=towards;
            Q desired=FlatHeading(forward,walkHeading);
            float pivot=1-Smooth((remaining-.06f)/.83f);
            desired=Q.Slerp(desired,FlatHeading(towards,desired),pivot);
            float rising=Smooth(outbound/.57f);
            walkHeading=Q.RotateTowards(walkHeading,desired,231f*dt*rising);
            bool pause=pickup.WaitForPassage(this,forward.normalized);
            if(outbound>4.7f+route.Length/1.6f){StandDown();return;}
            float maxRate=2.864f*size;
            float ease=1-Smooth((Q.Angle(walkHeading,desired)-30)/75);
            float goal=pause?0:Min(maxRate,Sqrt(9.8f*remaining))*Smooth((outbound-.322f)/.384f)*ease;
            pace=MoveTowards(pace,goal,dt*(goal>pace?6.48f:9.4f));
            metres=Min(metres+pace*dt,route.Length);
            V at=route.At(metres);
            if(!Transport.Support(at+.78f*V.up,1.56f,out var floor,out var normal)||normal.y<.80f||
                Abs(floor.y-feet.y)>.37f||floor.y<WaterManager.GetPositionOnWater(floor).y+.06f){
                StandDown();return;
            }
            float crouch=1-rising;
            float stride=metres/(1.252f*size),run=pace/maxRate;
            float swing=Sin(stride*2*PI);
            float gait=.827f-.035f*swing*swing*run;
            float level=Lerp(gait,seat%2==1?.422f:.412f,crouch);
            Q stance=Q.Slerp(walkHeading,restPlane,crouch);
            transform.SetPositionAndRotation(floor+V.up*.645f,walkHeading);
            var hips=new V(.023f*run*swing,level,.014f*run);
            person.Place(floor+V.up*(floorLift*crouch)+stance*hips*size,stance,size);
            var pose=new Rider.Move{idx=seat,now=Time.time,reach=1,hang=1,release=1,walk=stride,
                run=run,kneel=crouch,vertical=Q.Inverse(stance)*V.up,soleNormalL=leftAnkle,soleNormalR=rightAnkle};
            pose.soleL=Step(floor,walkHeading,-.117f,stride+.5f,size);
            pose.soleR=Step(floor,walkHeading,.117f,stride,size);
            person.Pose(pose);person.Render();Footing(floor,walkHeading,crouch,run,seat);
            SetBody(Lerp(1.66f,1.316f,crouch)*size);
            if(remaining>.035f||pace>.15f||Q.Angle(walkHeading,desired)>8||!pickup.FreePassage(seat)){finalStep=0;return;}
            if((gate-floor).sqrMagnitude>.14f){StandDown();return;}
            finalStep+=dt;
            if(finalStep>.075f)boardAt=.0001f;
        }
    }
}
