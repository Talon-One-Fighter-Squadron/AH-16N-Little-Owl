using System;
using System.Collections.Generic;
using UnityEngine;
using NuclearOption.Networking;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
namespace AH16N {
    internal sealed partial class Perimeter {
        internal LockNet radio;
        readonly List<TrackingInfo> reports=new List<TrackingInfo>(24);
        // Four specialists, two rounds each. Keep the history on this
        // deployment and count only successful releases, never lost locks.
        readonly Unit[] engaged=new Unit[8];
        int launches;
        internal void Fired(Unit target){
            if(launches<engaged.Length)engaged[launches++]=target;
        }
        int Expended(Unit target){
            int count=0;
            for(int i=0;i<launches;i++)if(engaged[i]==target)count++;
            return count;
        }
        internal float nextClaim,nextAirClaim;
        // Short memory local to one deployment. Repeated rounds in a burst
        // extend one entry without waking all the guards for every bullet.
        struct Attacker { internal Unit source; internal float until; }
        readonly Attacker[] threats=new Attacker[4];
        const float AlertTime=9f; // long enough for the launcher pair to reach their posts
        internal void Incoming(Unit receiver,Unit source){
            if(!source||source.disabled||!receiver||!receiver.NetworkHQ||!source.NetworkHQ||
                source.NetworkHQ==receiver.NetworkHQ)return;
            float now=Time.time;
            int slot=0;
            for(int i=0;i<threats.Length;i++){
                if(threats[i].source==source){
                    if(threats[i].until>now){threats[i].until=now+AlertTime;return;}
                    slot=i;break;
                }
                if(threats[i].until<threats[slot].until)slot=i;
            }
            threats[slot]=new Attacker{source=source,until=now+AlertTime};
            foreach(var guard in soldiers)
                if(guard&&!guard.lost&&guard.holding&&guard.rounds>0)guard.nextLook=Min(guard.nextLook,now+.08f);
        }
        internal bool FiringAtUs(Unit target){
            float now=Time.time;
            for(int i=0;i<threats.Length;i++)
                if(threats[i].until>now&&threats[i].source==target)return true;
            return false;
        }
        internal Unit Priority(Sentry who){
            float now=Time.time,best=float.MaxValue;
            Unit pick=null;
            for(int i=0;i<threats.Length;i++){
                if(threats[i].until<=now)continue;
                Unit u=threats[i].source;
                if(!u||!who.InRange(u)||Reserved(who,u)||Expended(u)>=2)continue;
                float d=(u.transform.position-who.transform.position).sqrMagnitude;
                if(d<best&&who.Unobstructed(u)){best=d;pick=u;}
            }
            return pick;
        }
        internal bool Reserved(Sentry self,Unit candidate){
            if(!self.AA&&Sentry.Inbound(self,candidate))return true;
            foreach(var guard in soldiers){
                if(!guard||guard==self)continue;
                if(!guard.lost&&guard.victim==candidate)return true;
                if(guard.lastVictim==candidate&&guard.inFlight&&!guard.inFlight.disabled)return true;
            }
            return false;
        }
        internal Unit FindVehicle(Sentry who){
            var hq=who.unit.NetworkHQ;
            if(!hq||Time.time<(who.AA?nextAirClaim:nextClaim))return null;
            var threat=Priority(who);
            if(threat)return threat;
            var observer=who.transform;
            hq.GetTargetsWithinRange(reports,observer,who.AA?AirArc.Radius:Sentry.Radius,false);
            if(reports.Count==0)return null;
            var eye=observer.position;var nose=observer.forward;
            float best=float.MaxValue;Unit pick=null;
            foreach(var t in reports){
                if(t==null||!t.TryGetUnit(out Unit gv))continue;
                if(who.AA?!(gv is Aircraft):!(gv is GroundVehicle||gv is Ship||gv is Building))continue;
                if(!gv)continue;
                int spent=Expended(gv);
                if(spent>=2||spent*10000f>=best)continue;
                var diff=gv.transform.position-eye;
                // An unengaged contact always outranks a second attempt.
                float weight=spent*10000f+diff.magnitude;
                if(weight>=best||!who.InRange(gv))continue;
                if(!who.AA&&Sentry.Covered(who,gv))weight+=2400f;
                weight+=V.Angle(diff,nose)*.74f;
                if(weight>=best||Reserved(who,gv))continue;
                // A kneeling teammate in the lane makes this a poor first
                // choice. Stepping to shoulder the tube may still open it up.
                if(!who.MatesClear(eye,diff.normalized,1.21f))weight+=5000f;
                // Only cast for a candidate that could beat the current choice.
                if(weight>=best||!who.Unobstructed(gv))continue;
                best=weight;pick=gv;
            }
            return pick;
        }
    }
    internal sealed partial class Sentry {
        // Use the game's own tracks, missiles, physics, damage model and FX.
        internal const float Minimum=300,Radius=1200;
        internal bool AA=>Rider.AntiAir(seat);
        LockNotice call;
        // The OTB-31 is a landing craft in the ship catalogue. Larger ships
        // and unrecognized watercraft stay outside the squad's target set.
        internal static bool CanEngage(Unit u)=>u && (u is GroundVehicle ||
            (u is Ship && u.definition && u.definition.jsonKey=="LandingCraft1"));
        internal Unit victim,lastVictim;
        internal Missile inFlight;
        internal int rounds;
        internal float nextLook;
        float reloadAt,settled,obscured,waitAfterShot,started;
        V lastAim;
        static MissileDefinition roundType;
        static bool warned;
        MissileDefinition Round()=>AA?AirWatch.Round():AntiTankRound();
        internal static MissileDefinition AntiTankRound(){
            if(roundType)return roundType;
            if(Encyclopedia.Lookup.TryGetValue("Missile_G2G",out var asset)&&asset is MissileDefinition builtIn)roundType=builtIn;
            if(!roundType){
                foreach(var record in Encyclopedia.Lookup.Values){
                    if(!record||!record.unitPrefab||record.jsonKey==null||record.jsonKey.IndexOf("ATGM",StringComparison.OrdinalIgnoreCase)<0)continue;
                    var w=record.unitPrefab.GetComponentInChildren<MissileLauncher>(true);
                    if(w&&w.missile&&w.missile.jsonKey=="Missile_G2G"){roundType=w.missile;break;}
                }
            }
            if(!roundType&&!warned){warned=true;LittleOwl.Log.LogWarning("The installed game has no AT-145 definition. Squad will keep its rifles.");}
            return roundType;
        }
        V Eye=>transform.position+V.up*.457f;
        static bool Depot(Unit g)=>g is Building&&g&&g.definition&&g.definition.jsonKey=="VehicleDepot1";
        static V Centre(Unit g)=>g.rb?g.rb.worldCenterOfMass:g.transform.position+(Depot(g)?V.up*4.5f:V.zero);
        internal bool InRange(Unit vehicle){
            if(AA){
                if(!AirWatch.Hostile(unit,vehicle))return false;
                V line=Centre(vehicle)-Eye;
                return AirArc.Inside(line)&&AirArc.Ground(line);
            }
            // Return fire at the armed depot only while it is attacking this
            // squad. Never take ordinary buildings as targets of opportunity.
            if(!(CanEngage(vehicle)||Depot(vehicle)&&detail.FiringAtUs(vehicle))||vehicle.disabled||!vehicle.NetworkHQ||!unit||unit.disabled||!unit.NetworkHQ||
                vehicle.NetworkHQ==unit.NetworkHQ||!unit.NetworkHQ.IsTargetPositionAccurate(vehicle,75))return false;
            var delta=Centre(vehicle)-Eye;
            return !(delta.sqrMagnitude<Minimum*Minimum||delta.sqrMagnitude>Radius*Radius);
        }
        internal bool Unobstructed(Unit vehicle){
            if(AA)return AirWatch.Clear(Eye,Centre(vehicle));
            if(!Physics.Linecast(Eye,Centre(vehicle),out var hit,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore))return true;
            return Depot(vehicle)&&hit.collider.transform.IsChildOf(vehicle.transform);
        }
        internal bool Visible(Unit vehicle)=>InRange(vehicle)&&Unobstructed(vehicle);
        internal bool MatesClear(V from,V direction,float toleranceSq){
            foreach(var mate in detail.soldiers){
                if(!mate||mate==this||mate.lost)continue;
                V diff=mate.transform.position+.225f*V.up-from;
                float along=V.Dot(direction,diff);
                if(along<0||along>14)continue;
                if((diff-direction*along).sqrMagnitude<toleranceSq)return false;
            }
            return true;
        }
        bool ClearLane(V from,V direction,float range){
            if(!MatesClear(from,direction,.716f))return false;
            // Check from the rear cap at the actual raised angle. A runner
            // can cross behind the tube after the gunner has taken a post.
            V cap=person.TubeRear,back=direction*-2f;
            foreach(var mate in detail.soldiers){
                if(!mate||mate==this||mate.lost||mate.embarked||mate.person==null)continue;
                if(mate.person.InRearPath(cap,back,.30f))return false;
            }
            // The last riders are still owned by the aircraft, so they are
            // not yet in MatesClear. Include them and the swept rotor disc.
            var carrier=detail.carrier;
            bool unloading=carrier&&carrier.group==detail;
            var craft=unloading?carrier.transform:detail.dropFrame;
            float length=Min(range-4f,36f);
            if(craft&&AirArc.CrossesDisc(craft,from,direction,length))return false;
            if(unloading){
                if(carrier.riders!=null)foreach(var r in carrier.riders){
                    if(r==null||r==person||!r.Root)continue;
                    if(r.InRearPath(cap,back,.30f))return false;
                    V offset=r.Root.position-from;
                    float ahead=V.Dot(offset,direction);
                    if(ahead>=0&&ahead<=range&&(offset-direction*ahead).sqrMagnitude<1.21f)return false;
                }
            }
            // The first frames after leaving a kneeling gunner's tube run
            // below the sightline. Check the lower path too, including pad
            // fixtures and vehicles. Only performed once the shot has settled.
            int solids=PhysicsLayers.OnlySolid;
            if(Physics.SphereCast(from,.16f,direction,out _,length,solids,QueryTriggerInteraction.Ignore))return false;
            V exit=from+direction*(AA?AirWatch.SpawnOffset:.34f);
            V low=(direction-V.up*(AA?.024f:.087f)).normalized;
            return !Physics.SphereCast(exit,.22f,low,out _,length,solids,QueryTriggerInteraction.Ignore);
        }
        void Review(float now){
            if(rounds<=0||now<nextLook||!person.HasTube)return;
            if(!ReferenceEquals(assignment,null)&&!victim)ForgetAssignment();
            nextLook=now+(AA?.17f:.281f)+.035f*(seat%3);
            if(victim&&!moving&&!detail.FiringAtUs(victim)){
                var attacker=detail.Priority(this);
                if(attacker){
                    victim=attacker;Coordinate();started=now;settled=obscured=0;call=default;
                }
            }
            if(victim){
                if(Visible(victim))obscured=0;
                else if(obscured<=0)obscured=now;
                if(victim.disabled||obscured>0&&now-obscured>.66f||now-started>10.5f||
                    AA&&draw>.02f&&Q.Angle(facing,FlatHeading(Centre(victim)-Eye,facing))>65){
                    victim=null;ForgetAssignment();reloadAt=Max(reloadAt,now+1.65f);settled=0;return;
                }
                if(!moving&&draw<.02f&&Q.Angle(facing,FlatHeading(Centre(victim)-Eye,facing))>29)
                    StepTo(FlatHeading(Centre(victim)-Eye,facing),true);
                return;
            }
            if(moving||draw>.0001f||now<reloadAt||inFlight&&!inFlight.disabled||!Round())return;
            var found=detail.FindVehicle(this);
            if(!found)return;
            victim=found;
            Coordinate();
            call=default;
            if(AA)detail.nextAirClaim=now+.18f;else detail.nextClaim=now+.19f;
            started=now;obscured=settled=0;
            var turn=FlatHeading(Centre(found)-Eye,facing);
            // A clear shot from the current kneeling position needs no sidestep.
            if(Q.Angle(facing,turn)>28f||!MatesClear(Eye,(Centre(found)-Eye).normalized,1.21f))
                StepTo(turn,true);
            nextStep=now+6.5f;
        }
        void Present(ref Rider.Move move,float dt){
            float now=Time.time;
            bool engage=victim&&!victim.disabled&&rounds>0;
            if(engage&&(obscured>0||Q.Angle(facing,FlatHeading(Centre(victim)-Eye,facing))>65))engage=false;
            if(engage){
                V dir=(Centre(victim)-person.Root.position-V.up*.607f).normalized;
                V aim=V.RotateTowards(dir,V.up,(AA?1.8f:14f)*Deg2Rad,0);
                if(lastAim.sqrMagnitude<.5f||draw<.003f)lastAim=aim;
                else lastAim=V.RotateTowards(lastAim,aim,dt*1.83f,0);
            }
            // Feet are planted for the final .44 s of StepTo. Begin reaching
            // for the tube as the knee settles, at the original animation rate.
            bool planted=!moving||(span-travel<.36f&&travel>=.82f*span);
            float targetDraw=now<waitAfterShot||engage&&planted&&obscured<=0?1:0;
            draw=MoveTowards(draw,targetDraw,dt/(targetDraw>draw?1.48f:1.27f));
            shock=MoveTowards(shock,0,dt*4.52f);
            move.draw=draw;move.shock=shock;
            if(lastAim.sqrMagnitude>.5f)move.sight=Q.Inverse(person.Root.rotation)*lastAim;
            if(draw<.999f||moving||!engage)settled=0;
            else settled+=dt;
        }
        void TryLaunch(float now){
            if(!victim||moving||draw<.999f||settled<(AA?.20f:.22f)||rounds<=0||now<reloadAt||
                !unit||unit.disabled||!unit.IsServer||!person.HasTube||!Spawner.i||call.Waiting(victim,now))return;
            if(!AA&&Inbound(this,victim))return;
            var origin=person.TubeEnd;var look=person.TubeLook;
            V forward=look*V.forward;
            V line=Centre(victim)-origin;
            if(!Visible(victim)||V.Angle(forward,line)>(AA?3f:16f)||!ClearLane(origin,forward,line.magnitude)||
                AA&&!AirWatch.SafeLock(person,unit,victim)){
                settled=0;
                // Do not stay in a blocked shooting animation. Fold the launcher
                // and let the nearest member with a clear view take the contact.
                if(now-started>5.5f){victim=null;ForgetAssignment();reloadAt=now+2.17f;}
                return;
            }
            var prefab=Round();
            if(!prefab){victim=null;ForgetAssignment();return;}
            if(AA&&call.Hold(detail.radio,seat,victim,now))return;
            var missile=AA?AirWatch.Fire(person,unit,victim,V.zero):
                JavelinFlight.Launch(prefab,person,unit,victim,line.magnitude);
            if(!missile){victim=null;ForgetAssignment();reloadAt=now+1.52f;return;}
            inFlight=missile;lastVictim=victim;detail.Fired(victim);victim=null;
            ForgetAssignment();
            rounds--;shock=1;settled=0;revealUntil=now+6f;
            waitAfterShot=now+.53f;reloadAt=now+8f;nextStep=now+2.82f;
            LittleOwl.Log.LogInfo("Team "+unit.persistentID.Id+(AA?" FIM-92 "+AirWatch.MissileName+" #":" AT-145 #")+missile.persistentID.Id+
                " to "+lastVictim.definition.jsonKey+" #"+lastVictim.persistentID.Id+" at "+
                V.Distance(origin,lastVictim.transform.position).ToString("F0")+" m, remaining "+rounds);
        }
    }
}
