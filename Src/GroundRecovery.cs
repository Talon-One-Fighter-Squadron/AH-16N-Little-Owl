using UnityEngine;
using U=UnityEngine.Object;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
namespace AH16N {
    // Automatic rescue for this local aircraft only. The regular winch is
    // independent; no winch, cable or weapon input is used on a ground pickup.
    [DefaultExecutionOrder(75)]
    internal sealed class GroundRecovery:MonoBehaviour {
        enum Phase {Parked,Approach,Board}
        internal RescuePilot rider;
        Phase state;
        Aircraft air;
        FlightDeck deck;
        int side;
        bool basket;
        float next,stable,elapsed;
        GlobalPosition anchor;
        Q attitude;
        internal int Saved{get;private set;}
        internal bool Busy=>rider!=null;
        void Awake(){
            air=GetComponent<Aircraft>();deck=GetComponent<FlightDeck>();
            // A shallow bank at the aft bulkhead leaves the door clear without
            // toggling visible equipment while a pilot passes through.
            var rack=transform.Find("LB_MissionRack");
            if(rack){
                rack.localPosition=new V(0,-.290f,-.391f);
                rack.localScale=new V(.874f,1,.80f);
            }
        }
        void Notify(string s){
            if(air&&GameManager.IsLocalAircraft(air)&&AircraftActionsReport.i)AircraftActionsReport.i.ReportText(s,2.5f);
        }
        bool Available(out bool hoist){
            hoist=false;
            if(!air||!deck||!air.rb||air.disabled||!air.IsServer||!air.LocalSim||air.simplePhysics||
              air.rb.isKinematic||!GameManager.IsLocalAircraft(air)||!air.NetworkHQ||
              !deck.Settled||transform.up.y<.969f||air.rb.linearVelocity.sqrMagnitude>.1225f||
              air.rb.angularVelocity.sqrMagnitude>.0225f)return false;
            var w=GetComponent<RescueWinch>();hoist=w&&w.Equipped;
            if(hoist&&!w.ParkedBasket)return false;
            var transport=GetComponent<Transport>();
            if(transport&&transport.GroundDoorInUse)return false;
            return true;
        }
        void End(bool success){
            if(!success&&rider!=null)rider.CancelOnFoot();
            rider=null;state=Phase.Parked;elapsed=stable=0;next=Time.time+1.24f;
        }
        void OnDisable(){End(false);}
        void FixedUpdate(){
            if(!Available(out bool mounted)){
                if(Busy)End(false);stable=0;return;
            }
            float dt=Time.fixedDeltaTime;
            if(!Busy){
                if(stable<=0){anchor=transform.position.ToGlobalPosition();attitude=transform.rotation;}
                if((anchor.ToLocalPosition()-transform.position).sqrMagnitude>.0324f||Q.Angle(attitude,transform.rotation)>4){
                    stable=0;return;
                }
                stable+=dt;
                if(stable<.64f||Time.time<next)return;
                next=Time.time+.65f;
                rider=RescuePilot.FindOnFoot(air,mounted,out side);
                if(rider==null)return;
                basket=mounted;
                state=Phase.Approach;elapsed=0;
                Notify(side<0?"Pilot on foot   /   Boarding left":"Pilot on foot   /   Boarding right");
                return;
            }
            elapsed+=dt;
            if(!rider.Valid||basket!=mounted||elapsed>38||
               (anchor.ToLocalPosition()-transform.position).sqrMagnitude>.066f||Q.Angle(attitude,transform.rotation)>5f){
                End(false);return;
            }
            if(state==Phase.Approach){
                if(!rider.WalkRoute(dt)){End(false);return;}
                if(rider.AtSide){state=Phase.Board;elapsed=0;}
            }else if(state==Phase.Board&&elapsed>=rider.EntryTime){
                if(!rider.Complete(air)){End(false);return;}
                Saved++;
                Notify("Pilot rescued");
                LittleOwl.Log.LogInfo("Ground pickup complete, side "+side+", aboard "+Saved);
                End(true);
            }
        }
        void LateUpdate(){
            if(rider==null||!rider.Valid)return;
            float t=state==Phase.Board?Clamp01((elapsed-Time.fixedDeltaTime+Clamp(Time.time-Time.fixedTime,0,Time.fixedDeltaTime))/rider.EntryTime):0;
            rider.BoardOnFoot(t);
        }
    }
    internal sealed partial class RescuePilot {
        GroundRoute path;
        float progress;
        float entryZ;
        internal float EntryTime=>entryZ>.39f?3.82f:3.04f;
        internal static RescuePilot FindOnFoot(Aircraft a,bool basket,out int side){
            side=0;
            if(!a||!a.NetworkHQ||!a.IsServer)return null;
            float best=15;
            GroundRoute chosen=null;
            PilotDismounted pilot=null;
            V first=default;
            foreach(var candidate in U.FindObjectsByType<PilotDismounted>(FindObjectsInactive.Exclude,FindObjectsSortMode.None)){
                if(!candidate||!candidate.rb||candidate.disabled||!candidate.IsServer||
                    candidate.NetworkHQ!=a.NetworkHQ||candidate.IsSlung()||
                    candidate.animationState==PilotDismounted.PilotState.dead||
                    (caught?.GetValue(candidate) is bool capt&&capt)||
                    (waterFlag?.GetValue(candidate) is bool wet&&wet))continue;
                bool down=landed?.GetValue(candidate) is float age&&age>.2f;
                if(!down&&candidate.animationState!=PilotDismounted.PilotState.landing)continue;
                V pos=candidate.rb.position,local=a.transform.InverseTransformPoint(pos);
                float d=Flat(local).magnitude;
                if(d>best||Abs(local.y)>4||Abs(candidate.rb.linearVelocity.y)>.92f||
                    !Stand(pos,false,out V floor,out _)||Abs(pos.y-floor.y)>1.04f)continue;
                int door=basket||local.x<0?-1:1;
                var route=GroundRoute.Plan(a,pos,door,basket);
                if(route==null&&!basket){door=-door;route=GroundRoute.Plan(a,pos,door,false);}
                if(route==null||route.Points==null||route.Points.Length==0||route.Length>28)continue;
                side=door;best=d;first=floor;chosen=route;pilot=candidate;
            }
            if(!pilot)return null;
            var r=new RescuePilot(a,pilot,false,side,first);
            r.path=chosen;
            r.entryZ=chosen.EntryZ;
            return r.Claim()?r:null;
        }
        internal bool WalkRoute(float dt){
            V here=walk.floor.ToLocalPosition();
            float gap=path.Length-progress;
            V diff=Flat(path.At(progress+.162f)-here);
            bool final=gap<.76f;
            V inward=Flat(owner.transform.right)*-side;
            V dir=diff.normalized,look=dir;
            if(!final)look=Flat(path.At(progress+.48f)-here).normalized;
            float heading=Atan2(look.x,look.z)*Rad2Deg;
            if(final)heading=LerpAngle(Atan2(inward.x,inward.z)*Rad2Deg,heading,Ease(gap,.119f,.58f));
            last=walk;lastTick=Time.fixedTime;walk.time+=dt;
            walk.face=Q.RotateTowards(walk.face,Q.Euler(0,heading,0),dt*205);
            float alignment=V.Dot(walk.face*V.forward,dir);
            float target=1.47f*InverseLerp(-.14f,.85f,alignment);
            if(final)target=1.47f*Ease(gap,-.045f,.7f)*Lerp(.62f,InverseLerp(-.14f,.85f,alignment),Ease(gap,.36f,.73f));
            step=MoveTowards(step,target,dt*(target>step?2.9f:4.25f));
            float dist=Min(step*dt,gap);
            progress+=dist;
            if(!Stand(path.At(progress),false,out V foot,out V up)||Abs(foot.y-here.y)>.21f)return false;
            if(dist>.0001f&&Physics.Linecast(here+V.up*.62f,foot+V.up*.62f,PhysicsLayers.StaticsMask|PhysicsLayers.ShipsMask,QueryTriggerInteraction.Ignore))return false;
            walk.floor=foot.ToGlobalPosition();walk.up=V.Slerp(walk.up,up,dt*10);
            walkingVelocity=dir*(dist/dt);
            walk.phase+=dist*(2*PI/1.31f)*(alignment<-.1f?-1:1);
            walk.gait=MoveTowards(walk.gait,Clamp01(step/1.31f),dt*4);
            AtSide=final&&gap<.056f&&step<.19f&&V.Dot(inward.normalized,walk.face*V.forward)>.966f;
            return true;
        }
        // A moving skid may now occupy the spot where boarding began. Verify
        // both the support and the standing capsule before restoring physics.
        bool SetDown(V wanted,out V foot){
            foot=wanted;
            int mask=PhysicsLayers.StaticsMask|PhysicsLayers.ShipsMask;
            if(!Physics.Raycast(wanted+V.up*.48f,V.down,out var hit,1.02f,mask,QueryTriggerInteraction.Ignore)||
               hit.normal.y<.865f||hit.point.y<WaterManager.GetPositionOnWater(hit.point).y+.055f)return false;
            foot=hit.point;
            if(owner){
                V local=owner.transform.InverseTransformPoint(foot);
                if(local.y> -2.38f&&local.y<.64f){
                    float across=Abs(local.x);
                    if(across<1.26f&&local.z> -1.71f&&local.z<2.43f)return false;
                    if(across<1.55f&&local.z> -6.2f&&local.z< -4)return false;
                    // Some visible stores do not have solid colliders.
                    if(entryZ>.39f&&across<2.24f&&local.z> -1.41f&&local.z<entryZ-.036f)return false;
                }
            }
            return !Physics.CheckCapsule(foot+V.up*.337f,foot+V.up*1.43f,.259f,
                Physics.AllLayers,QueryTriggerInteraction.Ignore);
        }
        V ExitPoint(){
            V lastSafe=walk.floor.ToLocalPosition();
            if(SetDown(lastSafe,out V foot))return foot;
            V away=owner?Flat(owner.transform.right)*side:walk.face*V.back;
            if(owner&&V.Dot(lastSafe-owner.transform.position,away)<0)away=-away;
            away.Normalize();
            V above=V.up*.68f;
            for(int j=1;j<=8;j++){
                V position=lastSafe+away*(j*.245f);
                if(Physics.Linecast(lastSafe+above,position+above,PhysicsLayers.StaticsMask|PhysicsLayers.ShipsMask,
                    QueryTriggerInteraction.Ignore))break;
                if(SetDown(position,out foot))return foot;
            }
            // A wall or the edge of the landing may prevent a sidestep.
            // Prefer the nearest free part of the already checked walk.
            if(path!=null){
                for(float d=progress-.22f;d>0;d-=.27f)
                    if(SetDown(path.At(d),out foot))return foot;
                if(SetDown(path.At(0),out foot))return foot;
            }
            return lastSafe;
        }
        internal void CancelOnFoot(){
            if(p&&owned&&p.rb&&!p.disabled&&!Captured){
                V floor=ExitPoint();
                if((floor-walk.floor.ToLocalPosition()).sqrMagnitude>.0001f)walkingVelocity=V.zero;
                V exit=floor+V.up*.412f;
                p.transform.SetPositionAndRotation(exit,walk.face);p.rb.position=exit;
            }
            Release(V.zero);
        }
    }
}
