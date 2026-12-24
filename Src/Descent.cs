using System;
using System.Reflection;
using UnityEngine;
using HarmonyLib;
using NuclearOption.Networking;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N {
    public sealed partial class LittleOwl {
        static void Rappel(MountedTroops __instance,Unit __0){
            if(!IsBird(__0 as Aircraft))return;
            var squad=__0.GetComponent<Transport>();
            if(squad&&squad.team==__instance)squad.Request();
        }
        static bool OnBoardOnly(MountedTroops __instance,Aircraft ___attachedAircraft){
            if(!IsBird(___attachedAircraft))return true;
            var plane=___attachedAircraft.GetComponent<Transport>();
            return !plane||plane.team!=__instance||plane.Embarked;
        }
        static void SoldierSpawned(Container __instance){
            if(!__instance||!__instance.definition||__instance.definition.jsonKey!=Transport.GuardId)return;
            var s=__instance.GetComponent<Sentry>();
            if(!s)s=__instance.gameObject.AddComponent<Sentry>();
            s.Bind(__instance);
        }
        static void Casualty(Container __instance){
            if(!__instance||!__instance.definition||__instance.definition.jsonKey!=Transport.GuardId)return;
            var s=__instance.GetComponent<Sentry>();
            if(s)s.Lost();
        }
    }
    internal sealed partial class Transport {
        internal bool Embarked=>!active&&team&&team.ammo>0;
        internal string Status="BOARD";
        internal bool active,hauling;
        internal float excessHeight;
        internal float elapsed;
        internal FastLine[] ropes;
        internal Perimeter group;
        internal int delivered,engaged;
        internal int[] phase=new int[8];
        // Neither the release nor the removal path can subtract the same mass twice.
        static readonly FieldInfo strength=AccessTools.Field(typeof(MountedTroops),"captureStrength");
        static readonly FieldInfo passive=AccessTools.Field(typeof(MountedTroops),"captureActive");
        static readonly FieldInfo load=AccessTools.Field(typeof(MountedTroops),"mass");
        static readonly int[] seats={1,4,2,5,0,3,7,6};
        static readonly float[] arcs={-25,-69,-112,-156};
        // A passenger always takes the same sector, including after a
        // partial dismount followed by a fast-rope at the same spot.
        static readonly int[] sectors={0,1,3,1,2,3,0,2};
        static readonly MethodInfo refresh=AccessTools.Method(typeof(WeaponStation),"AccountAmmo");
        static readonly MethodInfo notify=AccessTools.Method(typeof(WeaponStation),"Updated");
        class Trip {
            internal int index,line;
            internal Passenger passenger;
            internal float start,step,span,drop;
            internal float clock,airborneAt;
            internal GlobalPosition foot,departure;
            internal Q leaveTurn;
            internal bool committed;
            internal GlobalPosition destination;
            internal Q facing;
            internal bool failed;
        }
        Trip[] trips;
        float stopAt,excess,lockout;
        bool cut,landedDuringDrop;
        static float B(float x)=>Rider.Blend(x);
        public static bool Surface(V start,float length,out V floor)=>Support(start,length,out floor,out _);
        public static bool Support(V start,float length,out V floor,out V normal){
            floor=start;normal=V.up;
            if(!Physics.Raycast(start,V.down,out var hit,length,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore))return false;
            floor=hit.point;normal=hit.normal;
            return hit.normal.y>.77f;
        }
        internal static bool Stable(V center,Q facing){
            if(!Support(center+V.up*.65f,1.35f,out var point,out var normal)||normal.y<.88f)return false;
            for(int j=0;j<8;j++){
                V edge=point+facing*Q.Euler(0,45*j,0)*(V.forward*.48f);
                if(!Support(edge+.66f*V.up,1.39f,out var p,out V n))return false;
                if(V.Dot(n,normal)<.969f||Abs(V.Dot(p-point,normal))>.042f)return false;
            }
            return true;
        }
        internal static bool FreeLanding(V from,V to,out V land){
            land=from;
            for(int z=1;z<=7;z++){
                V trial=V.Lerp(from,to,z/7f);
                if(!Surface(trial+V.up*1.55f,3.35f,out var ground)||Abs(ground.y-land.y)>.52f)return false;
                V cross=ground-land;
                if(Physics.SphereCast(land+V.up*.78f,.243f,cross.normalized,out _,cross.magnitude,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore))return false;
                land=ground;
            }
            return true;
        }
        bool BenchOK(int side){
            if(!air||!air.weaponManager||!lines[side])return false;
            var arm=air.weaponManager.hardpointSets[side].hardpoints[0].part;
            return arm&&!arm.IsDetached()&&arm.hitPoints>0;
        }
        internal string Condition(){
            if(!Active||air.disabled||!air.rb)return "EMPTY";
            if(team.ammo==0)return "CLEAR";
            if(!BenchOK(0)||!BenchOK(1))return "KIT FAIL";
            excessHeight=0;
            bool unsupported=false,nearSurface=false;
            for(int i=0;i<2;i++){
                V anchor=lines[i].position;
                bool clear=Support(anchor,Max(60,air.radarAlt+9f),out V floor,out _);
                if(clear&&floor.y<WaterManager.GetPositionOnWater(floor).y+.08f)clear=false;
                float distance=clear?anchor.y-floor.y:air.radarAlt+2;
                // During the first contact frame, or on a bouncing skid,
                // wait for the suspension before committing to either exit.
                if(clear&&air.transform.position.y-floor.y<1.34f)nearSurface=true;
                if(!clear)unsupported=true;
                excessHeight=Max(excessHeight,distance-FastLine.Limit);
            }
            if(excessHeight>.001f)return "TOO HIGH";
            if(unsupported)return "NO LZ";
            if(Abs(air.rb.linearVelocity.y)>1.45f||air.rb.linearVelocity.sqrMagnitude>5.76f)return "SLOW";
            if(air.transform.up.y<.98f||air.rb.angularVelocity.sqrMagnitude>.29f)return "LEVEL";
            // LAND only changes the camera. The fixed runners decide the exit.
            if(!deck)deck=air.GetComponent<FlightDeck>();
            if(!deck)return "KIT FAIL";
            if(deck.RailsDown!=0)return Parked()?"ON FOOT":"SETTLE";
            if(nearSurface)return "SETTLE";
            return "READY";
        }
        void Deny(string reason){Status=reason;lockout=Time.time+1.75f;}
        bool FindPost(int index,V origin,V from,Q look,out V point){
            point=from;
            for(int j=0;j<12;j++){
                var axis=look*Q.Euler(0,(j%3-1)*6,0)*V.forward;
                float radius=j<3?4.76f:j<6?4.17f:j<9?5.29f:3.63f;
                V spot=origin+axis*(radius+.32f*Sin(index*1.53f));
                bool free=true;
                foreach(var t in trips)if(t!=null&&(spot-t.destination.ToLocalPosition()).sqrMagnitude<2.65f*2.65f){free=false;break;}
                if(!free)continue;
                if(FreeLanding(from,spot,out point)&&Stable(point,look))return true;
            }
            return false;
        }
        bool PlanLines(V origin,Q heading,V[] floors,float max,out int count){
            count=0;
            float deploy=Sqrt(2*max/9.81f)+.11f;
            for(int line=0;line<2;line++){
                int wave=0;
                for(int rank=0;rank<4;rank++){
                    int index=seats[2*rank+line];
                    if(riders[index]==null||!riders[index].Root)continue;
                    var from=floors[line];
                    float angle=(line==0?1:-1)*arcs[sectors[index]];
                    var look=heading*Q.Euler(0,angle,0);
                    if(!FindPost(index,origin,from,look,out var point))return false;
                    float step=index>=6?2.52f:index%3==1?1.02f:1.42f;
                    float depth=lines[line].position.y-from.y;
                    float span=Max(.27f,(depth-1.76f)/5.27f+.328f);
                    float gap=Max(1.75f,span*.5f+.46f);
                    float begin=deploy-.42f+(line==1?.236f:0)+wave*gap;
                    trips[index]=new Trip{index=index,line=line,start=begin,step=step,span=span,
                        destination=point.ToGlobalPosition(),facing=look};
                    wave++;count++;
                }
            }
            return true;
        }
        internal void Request(){
            if(active||stowing||PickingUp||!Active||air.disabled||Time.time<lockout||team.ammo<=0)return;
            PilotRequest();
            var reason=Condition();
            bool parked=reason=="ON FOOT";
            if(!parked&&reason!="READY"){Deny(reason);return;}
            // Let the gunner sling the tube before using the normal exit pose.
            // Request rechecks the landing zone after this short transition.
            if(WeaponsRaised){stowing=true;return;}
            if(!Encyclopedia.Lookup.TryGetValue(GuardId,out var definition)||!definition.unitPrefab){Deny("KIT FAIL");return;}
            var floors=new V[2];
            float max=0;
            for(int i=0;i<2;i++){
                var top=lines[i].position;
                if(!Surface(top,29,out floors[i])){Deny("NO LZ");return;}
                float height=top.y-floors[i].y;
                if(height<1.53f||height>FastLine.Limit){Deny("NO LZ");return;}
                max=Max(height,max);
            }
            V origin=(floors[0]+floors[1])*.5f;
            Q heading=Q.LookRotation(V.ProjectOnPlane(transform.forward,V.up),V.up);
            trips=new Trip[8];int count=0;
            if(parked){
                if(!PlanWalk(origin,heading,out count)){Deny("NO LZ");return;}
            }else if(!PlanLines(origin,heading,floors,max,out count)){Deny("NO LZ");return;}
            if(count==0)return;
            if((bool)passive.GetValue(team)){
                air.ModifyCaptureStrength(-Convert.ToSingle(strength.GetValue(team)));passive.SetValue(team,false);
            }
            foreach(var trip in trips)if(trip!=null)trip.passenger=roster[trip.index];
            ArmAfterDeparture(parked);
            group=new Perimeter{radio=radio,carrier=this};active=true;hauling=cut=landedDuringDrop=false;
            foreach(var trip in trips)if(trip!=null)group.Reserve(trip.index,trip.destination);
            delivered=engaged=0;elapsed=stopAt=excess=0;
            walking=parked;
            if(walking){
                Status="EXITING";
                LittleOwl.Log.LogInfo("Ground dismount started, "+count+" seats");
                return;
            }
            Status="LINES";
            var fabric=transform.Find("LB_MissionRack")?.GetComponent<MeshRenderer>()?.sharedMaterial;
            if(!fabric)fabric=riders[Array.FindIndex(trips,t=>t!=null)].Root.GetComponent<SkinnedMeshRenderer>().sharedMaterial;
            ropes=new FastLine[2];
            for(int i=0;i<2;i++)ropes[i]=new FastLine(lines[i],lines[i].position.y-floors[i].y,i==0?-1:1,fabric);
            LittleOwl.Log.LogInfo("Rappel started, "+count+" seats, line "+max.ToString("0.00")+" m");
        }
        void Debit(int seat,bool keep=false){
            if(!team||riders[seat]==null)return;
            var mass=team.info.massPerRound;
            hp.ModifyMass(-mass);
            load.SetValue(team,Max(0,Convert.ToSingle(load.GetValue(team))-mass));
            team.ammo=Max(0,team.ammo-1);strength.SetValue(team,(float)team.ammo);
            RefreshPassengers();
            if(!keep&&riders[seat].Root){
                riders[seat].Root.gameObject.SetActive(false);
                Destroy(riders[seat].Root.gameObject);
            }
            riders[seat]=null;
        }
        static bool PlaceGuard(Aircraft source,Perimeter detail,Trip t,V ground,Q turn,Rider person,bool recovering,bool fatal){
            if(!source||!source.IsServer)return false;
            var definition=Encyclopedia.Lookup[GuardId];
            var u=Spawner.i.SpawnUnit(definition,ground+V.up*.645f,turn,V.zero,source,source.Player) as Container;
            if(!u)return false;
            var s=u.GetComponent<Sentry>();
            if(!s)s=u.gameObject.AddComponent<Sentry>();
            s.Bind(u);
            if(fatal){
                // This person's visible body is already falling. Retire the
                // native unit through impact damage, leaving a single pose.
                s.lost=true;s.enabled=false;
                if(s.person!=null&&s.person.Root)s.person.Root.gameObject.SetActive(false);
                u.GetComponent<UnitPart>().TakeDamage(0,0,1,0,146,PersistentID.None);
                return false;
            }
            V post=t.destination.ToLocalPosition();
            var delta=post-ground;
            bool besideLine=detail.carrier&&!detail.carrier.walking&&delta.sqrMagnitude<2.8f*2.8f;
            if(besideLine||delta.sqrMagnitude>64||!detail.Room(t.index,ground,post)||!FreeLanding(ground,post,out _)){
                // Drift or an obstructed route may invalidate the planned
                // point. Search outward from this exit in the same sector.
                post=ground;
                // Sweep around a blocked side too. A drifting line can put
                // the last arrival between several occupied sectors.
                for(int k=0;k<48;k++){
                    int j=k%16;
                    float turnBy=(j%2==1?-1:1)*((j+1)/2)*22.5f;
                    float length=k<16?3.65f:k<32?5.05f:2.9f;
                    V nearby=ground+t.facing*Q.Euler(0,turnBy,0)*V.forward*length;
                    if(!detail.Room(t.index,ground,nearby,k<32?2.55f:2.1f))continue;
                    if(!FreeLanding(ground,nearby,out var alt)||!Stable(alt,t.facing))continue;
                    post=alt;break;
                }
            }
            detail.Reserve(t.index,post.ToGlobalPosition());
            s.RestorePassenger(t.passenger);
            s.Begin(t.index,ground,post,turn,t.facing,person.lastPose,recovering?person:null);
            detail.Register(t.index,s);
            return true;
        }
        bool Touch(Trip t,V ground,Q turn){
            if(!team||!air)return false;
            if(air.IsServer&&!PlaceGuard(air,group,t,ground,turn,riders[t.index],false,false))return false;
            Debit(t.index);phase[t.index]=4;delivered++;
            return true;
        }
        void Loose(Trip trip,Q heading){
            int seat=trip.index;
            var person=riders[seat];
            if(person==null||!person.Root)return;
            var source=air;
            var section=group;
            V start=person.Root.position;
            V velocity=air&&air.rb?V.ClampMagnitude(air.rb.linearVelocity,12):V.zero;
            velocity.y=Clamp(velocity.y-3.65f,-8.42f,-1.18f);
            V water=WaterManager.GetPositionOnWater(start);
            bool clear=Support(start+V.up*.35f,1600,out var point,out _);
            if(!clear&&point.y>=start.y)point=water;
            float height=Max(0,start.y-.64f-point.y);
            float time=(Sqrt(velocity.y*velocity.y+2*9.81f*height)+velocity.y)/9.81f;
            V forecast=start+V.ProjectOnPlane(velocity,V.up)*time;
            bool surface=Support(forecast+V.up*1.22f,1600,out var ground,out _);
            if(!surface&&ground.y>=forecast.y)ground=water;
            bool drowned=ground.y<water.y+.03f;
            if(drowned)ground.y=water.y;
            section.falling++;phase[seat]=5;
            person.Root.SetParent(null,true);
            Debit(seat,true);
            LittleOwl.Log.LogInfo("End of rope, seat "+seat+" height "+height.ToString("F2")+" m");
            person.Root.gameObject.AddComponent<LastPose>().Release(person,seat,velocity,ground,heading,
                (r,contact,speed)=>{
                    bool fatal=drowned||!surface||speed>=8.48f;
                    bool back=false;
                    try{
                        if(source&&source.IsServer&&!drowned)
                            back=PlaceGuard(source,section,trip,contact,heading,r,true,fatal);
                        else if(drowned&&r.Root)UnityEngine.Object.Destroy(r.Root.gameObject,.5f);
                        if(back&&r.Root)UnityEngine.Object.Destroy(r.Root.gameObject);
                        LittleOwl.Log.LogInfo("Rope impact, seat "+seat+" at "+speed.ToString("F2")+" m/s, "+(back?"recover":"lost"));
                    }finally{
                        section.falling=Max(0,section.falling-1);
                        section.CheckFormation();
                    }
                });
        }

        // Relative to the moving aircraft until the hands touch. Once clear the
        // rider follows the solved rope and samples the terrain under their boots.
        void Slide(Trip t,float dt){
            int i=t.index,line=t.line;
            Rider r=riders[i];
            if(r==null||!r.Root||t.failed)return;
            float tick=elapsed-t.start;
            if(tick<=0){r.Sit(i,transform,Time.time);return;}
            var rope=ropes[line];int sign=line==0?-1:1;
            V outboard=V.ProjectOnPlane(transform.right*sign,V.up).normalized;
            V dir=V.ProjectOnPlane(transform.forward,V.up).normalized;
            Q side=Q.LookRotation(outboard,V.up);
            float scale=Rider.Size(i);
            float u=Clamp01(tick/t.step);
            // Resolve the cabin crossing separately. Hands cannot start to
            // reach the rope until the passenger has cleared the doorway.
            float travel=i>=6?Clamp01((u-.442f)/.558f):u;
            if(i>=6&&travel<=0){Cabin(r,i,u/.442f);phase[i]=1;return;}
            Bench(i,travel,side,out V local,out Q turn,out float shift,out var move);
            float f=Clamp01((tick-t.step)/Max(.01f,t.span));
            float slide=f<.19f?f*f/.38f:f>.74f?.775f-(1-f)*(1-f)/.52f:f-.095f;
            slide=Clamp01(slide/.775f);
            float brake=B((f-.73f)/.27f);
            float available=Min(Min(rope.Paid,FastLine.MaxLength),rope.Height);
            float end=Max(.947f,available-.808f*scale);
            float wanted=Lerp(.947f,end,slide);
            if(t.drop<=0)t.drop=.947f;
            t.drop=MoveTowards(t.drop,wanted,Max(.0001f,dt)*7.48f);
            float down=Min(end,t.drop);
            bool gap=!rope.Terrain||rope.Height-available>.23f;
            if(gap)brake*=1-SmoothStep(0,1,Clamp01(rope.Height-available));
            float swing=Sin(PI*f);
            V drift=outboard*(.195f+.14f*swing)+dir*(.12f*Sin(tick*2.51f+i)*swing);
            if(shift>.08f)rope.Load(Max(.24f,down-.25f),drift*shift*(1-.76f*brake));
            float dropHeight=rope.Top.y-down;
            V center=rope.Level(dropHeight)-outboard*(.268f+.065f*swing);
            center.y=dropHeight;
            // Only correct for local slope at the end. The easing curve already
            // accounts for braking, so applying it to the whole drop twice would
            // put the hips below the feet for a few frames.
            if(brake>0&&!gap&&Surface(center+V.up*.63f,5.7f,out V actual))
                center.y+=brake*Clamp(actual.y-rope.Floor.y,-.38f,.38f);
            V hip=V.Lerp(transform.TransformPoint(local),center,shift);
            turn*=Q.Euler(0,sign*15*Sin(f*4.25f+i)*swing,0);
            float gripOffset=.032f*Sin(elapsed*7.3f+i)*swing;
            V hi=rope.Level(Min(rope.Top.y-.055f,hip.y+(.779f+gripOffset)*scale));
            V lo=rope.Level(Min(rope.Top.y-.166f,hip.y+(.545f-gripOffset)*scale));
            float ahead=.574f+.019f*Sin(elapsed*3.21f+i)+.097f*brake;
            V boot=rope.Level(hip.y-ahead*scale);
            r.Place(hip,turn,scale);
            V bootLocal=r.Root.InverseTransformPoint(boot);
            bootLocal.x=Clamp(bootLocal.x,-.104f,.104f);
            bootLocal.y=-ahead;
            bootLocal.z=Clamp(bootLocal.z,.13f,.352f-.135f*brake);
            // Open the feet as the boots clear the rope and prepare to land.
            move.brake=brake;move.boots=bootLocal;
            move.hi=r.Root.InverseTransformPoint(hi);move.lo=r.Root.InverseTransformPoint(lo);
            if(travel<1)BraceBench(r,travel,ref move);
            r.Pose(move);
            r.Render();
            phase[i]=u<1?1:f<.8f?2:3;
            if(f<1||down<end-.012f)return;
            if(gap||!Surface(hip+V.up*.35f,1.505f,out V floor)||hip.y-floor.y>.81f*scale+.224f||floor.y<WaterManager.GetPositionOnWater(floor).y+.03f){
                cut=true;Loose(t,turn);return;
            }
            if(!Touch(t,floor,turn))t.failed=true;
        }
        void Cycle(float dt){
            if(!active)return;
            if(!air||air.disabled||!team||!air.rb||!lines[0]||!lines[1]){Finish();return;}
            if(walking){WalkOff(dt);return;}
            if(ropes==null){Finish();return;}
            bool safe=air.rb&&air.rb.linearVelocity.sqrMagnitude<12.96f&&Abs(air.rb.linearVelocity.y)<2.5f&&
                air.radarAlt<FastLine.MaxLength&&transform.up.y>.954f&&BenchOK(0)&&BenchOK(1);
            if(!safe)excess+=dt;else excess=Max(0,excess-dt*2);
            // On touchdown, stop the queue. A rider already on a rope
            // finishes the descent before either line is pulled back.
            if(deck&&deck.Settled&&!hauling)landedDuringDrop=true;
            if((excess>.38f||landedDuringDrop)&&!hauling)cut=true;
            elapsed+=dt;
            for(int j=0;j<2;j++){
                var rope=ropes[j];
                rope.Advance(dt,elapsed,hauling,transform.right*(j==0?-1:1),-air.rb.linearVelocity);
                if(!rope.Terrain||rope.Height>FastLine.MaxLength||rope.Floor.y<WaterManager.GetPositionOnWater(rope.Floor).y+.08f)cut=true;
            }
            int waiting=0;engaged=0;
            for(int i=0;i<8;i++){
                var trip=trips[i];var person=riders[i];
                if(trip==null||person==null||!person.Root)continue;
                if(hauling||trip.failed||cut&&phase[i]<1||elapsed<trip.start){
                    person.Sit(i,transform,Time.time);person.Render();
                    if(!cut&&!trip.failed)waiting++;
                    continue;
                }
                if(phase[i]==0&&(!safe||deck&&deck.RailsDown>0||ropes[trip.line].Paid<ropes[trip.line].Height-.38f)){
                    trip.start+=dt;waiting++;
                    continue;
                }
                if(landedDuringDrop&&phase[i]==1&&elapsed-trip.start<.5f*trip.step){
                    // Reverse the approach while the passenger still has a seat.
                    trip.start+=dt*2.25f;
                    if(trip.start>=elapsed){
                        phase[i]=0;person.Sit(i,transform,Time.time);person.Render();
                        continue;
                    }
                }
                Slide(trip,dt);
                if(phase[i]<4)engaged++;
            }
            if(hauling){
                stopAt+=dt;
                bool stowed=ropes[0].Paid<=.057f&&ropes[1].Paid<=.057f;
                if(stowed||stopAt>4)Finish();
            }else if(waiting+engaged==0){
                hauling=true;group.Release();Status=cut||team.ammo>0?"RECOVER":"CLEAR";
                LittleOwl.Log.LogInfo("Rappel clear. On ground "+group.placed+", falling "+group.falling+", remaining "+team.ammo);
            }else Status=landedDuringDrop?"RECOVER":cut?"BREAK":engaged>0?"SLIDING":"LINES";
        }
        void Finish(){
            if(active&&group!=null&&team&&riders!=null&&trips!=null){
                for(int i=0;i<8;i++)
                    if((phase[i]==2||phase[i]==3)&&riders[i]!=null&&riders[i].Root&&trips[i]!=null)
                        Loose(trips[i],riders[i].Root.rotation);
            }
            if(group!=null)group.Release();
            if(ropes!=null)foreach(var line in ropes)line?.Dispose();
            ropes=null;active=hauling=walking=false;lockout=Time.time+.66f;
            Status=team&&team.ammo>0?"BOARD":"CLEAR";
            for(int i=0;i<8;i++)phase[i]=0;
        }
        void OnDestroy(){ForgetPassengers();Finish();EndRoster();RemoveCue();}
    }
}
