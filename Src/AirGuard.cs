using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace AH16N {
    // Both seats and their dismounted formation share a single intercom.
    // Only the local player's radio can start a call. Two simultaneous locks
    // share the same brief hold, even when both gunners have different targets.
    internal sealed class LockNet {
        System.Func<int,float> speak;
        float nextCall,finish;
        internal LockNet(System.Func<int,float> speak){this.speak=speak;}
        internal void Disconnect(){speak=null;finish=0;}
        internal float Notify(int seat,float now){
            if(speak==null)return now;
            if(now<nextCall)return Max(now,finish);
            float length=speak(seat);
            if(length<=0)return now;
            nextCall=now+10f;
            return finish=now+length;
        }
    }
    internal struct LockNotice {
        Unit announced;
        float until;
        internal bool Waiting(Unit target,float now)=>target&&target==announced&&now<until;
        internal bool Hold(LockNet net,int seat,Unit target,float now){
            if(net==null)return false;
            if(target!=announced){announced=target;until=net.Notify(seat,now);}
            return now<until;
        }
    }
    internal static class AirWatch {
        internal const string MissileName="IRM-S2";
        const string MissileKey="AAM3";
        // Match the S2's original physics origin. ShoulderRound handles the
        // short visible round and exhaust independently of the collider.
        internal const float SpawnOffset=1.25f;
        internal const string Description="Fit up to two pilot-fired GAU-19s inboard. Select SQUAD and press Fire while parked to dismount, or hover within 24 m of firm ground to fast-rope. Land near survivors to recover them. Two AT and two FIM-92 gunners carry two rounds each. Park near a friendly munitions truck to rearm gunners aboard. AA gunners engage aircraft out to 2 nm from their own side in flight or from formation on the ground.";
        static MissileDefinition round;
        internal static MissileDefinition Round(){
            if(!round&&Encyclopedia.Lookup.TryGetValue(MissileKey,out var item))round=item as MissileDefinition;
            return round;
        }
        internal static V Centre(Unit u)=>u.rb?u.rb.worldCenterOfMass:u.transform.position;
        internal static bool Airborne(Unit u)=>u is Aircraft plane&&plane&&!plane.disabled&&plane.radarAlt>1.5f&&!plane.IsLanded();
        internal static bool Hostile(Unit owner,Unit u){
            if(!owner||owner.disabled||owner==u||!Airborne(u))return false;
            var ours=owner.NetworkHQ;
            var theirs=u.NetworkHQ;
            return ours&&theirs&&ours!=theirs&&ours.IsTargetPositionAccurate(u,75);
        }
        internal static bool Clear(V from,V to)=>
            !Physics.Linecast(from,to,PhysicsLayers.StaticsMask|PhysicsLayers.ShipsMask,QueryTriggerInteraction.Ignore);
        internal static bool SafeExit(V from,V forward)=>
            !Physics.SphereCast(from,.15f,forward,out _,6f,PhysicsLayers.OnlySolid,QueryTriggerInteraction.Ignore);
        internal static bool SafeLock(Rider person,Unit owner,Unit contact){
            if(!Round()||!Spawner.i||!owner||!owner.IsServer||!Hostile(owner,contact))return false;
            V muzzle=person.TubeEnd;
            V ray=person.TubeLook*V.forward,point=Centre(contact);
            return V.Dot(ray,(point-muzzle).normalized)>=.9986f&&Clear(muzzle,point)&&SafeExit(muzzle,ray);
        }
        internal static Missile Fire(Rider person,Unit owner,Unit contact,V velocity){
            var look=person.TubeLook;
            V muzzle=person.TubeEnd,ray=look*V.forward;
            var shot=Spawner.i.SpawnMissile(Round(),muzzle+ray*SpawnOffset,look,velocity+ray*32f,contact,owner);
            if(shot)ShoulderRound.Show(shot,muzzle,velocity);
            return shot;
        }
    }

    internal sealed partial class Transport {
        readonly List<TrackingInfo> sky=new List<TrackingInfo>(24);
        internal LockNet radio;
        float scanAfter;
        bool stowing;
        bool WeaponsRaised=>roster!=null&&(roster[2].airDraw>0||roster[5].airDraw>0);
        static void DropTrack(Passenger p){
            p.airTarget=null;p.airSettle=0;p.call=default;
        }
        bool Ready(Passenger p,float now){
            var r=riders[p.seat];
            return r!=null&&r.Root&&r.HasTube&&p.seatTime<=0&&p.rounds>0&&now>=p.reloadAt&&
                (!p.inFlight||p.inFlight.disabled)&&BenchOK(p.seat==2?0:1);
        }
        bool InArc(int seat,V worldDelta)=>AirArc.Inside(worldDelta)&&AirArc.Side(seat,transform.InverseTransformDirection(worldDelta));
        void WatchSky(){
            var left=roster[2];var right=roster[5];
            if(stowing||PickingUp||team.ammo<=0||left.rounds<=0&&right.rounds<=0||
                air.disabled||!air.IsServer||!air.LocalSim||
                air.simplePhysics||!air.rb||air.radarAlt<1.5f||air.IsLanded()||!air.NetworkHQ){
                DropTrack(left);DropTrack(right);
                return;
            }
            float now=Time.time;
            if(now<scanAfter)return;
            scanAfter=now+.16f;
            bool port=Ready(left,now),starboard=Ready(right,now);
            if(!port)DropTrack(left);
            if(!starboard)DropTrack(right);
            if(!(port||starboard)||!AirWatch.Round())return;
            // One scan for both seats. Hold the previous clear contact while
            // it remains in sector to avoid flicking between nearby aircraft.
            air.NetworkHQ.GetTargetsWithinRange(sky,transform,AirArc.Radius,false);
            V pos=transform.position;
            Unit l=null,r=null;
            float ld=float.MaxValue,rd=float.MaxValue;
            foreach(var t in sky){
                if(t==null||!t.TryGetUnit(out Unit u)||!(u is Aircraft)||!u||u==air)continue;
                V point=AirWatch.Centre(u),delta=point-pos;
                V local=transform.InverseTransformDirection(delta);
                bool isLeft=local.x<0;
                if(!(isLeft?port:starboard))continue;
                var p=isLeft?left:right;
                if(!AirArc.Inside(delta)||!AirArc.Side(p.seat,local))continue;
                float score=u==p.airTarget?0:delta.sqrMagnitude;
                if(score>=(isLeft?ld:rd)||!AirWatch.Hostile(air,u))continue;
                var other=isLeft?right:left;
                if(other.lastVictim==u&&other.inFlight&&!other.inFlight.disabled)continue;
                V eye=transform.TransformPoint(Rider.Seat(p.seat)+V.up*.64f);
                if(!AirWatch.Clear(eye,point))continue;
                if(isLeft){ld=score;l=u;}else{rd=score;r=u;}
            }
            SelectTrack(left,l);SelectTrack(right,r);
        }
        static void SelectTrack(Passenger p,Unit target){
            if(p.airTarget==target)return;
            DropTrack(p);
            // Finish lowering the tube if the previous contact broke away.
            if(p.airDraw<=0)p.airTarget=target;
        }
        bool CoverSeat(Passenger p,Rider person){
            var target=p.airTarget;
            if(!target&&p.airDraw<=0)return false;
            float now=Time.time,dt=Min(.08f,Time.deltaTime);
            if(target){
                V delta=AirWatch.Centre(target)-transform.position;
                if(target.disabled||!InArc(p.seat,delta)){
                    DropTrack(p);target=null;
                }else{
                    V desired=transform.InverseTransformDirection(delta).normalized;
                    p.airAim=p.airDraw<=0?desired:V.RotateTowards(p.airAim,desired,dt*2.05f,0);
                }
            }
            bool up=target||now<p.airHeld&&!stowing;
            p.airDraw=MoveTowards(p.airDraw,up?1:0,dt/(up?1.07f:.85f));
            p.airShock=MoveTowards(p.airShock,0,dt*4.52f);
            if(p.airDraw<=0)return false;
            person.SitArmed(p.seat,transform,now,transform.TransformDirection(p.airAim),p.airDraw,p.airShock);
            if(!target||p.airDraw<1)return true;
            V muzzle=person.TubeEnd,ray=person.TubeLook*V.forward;
            var localRay=transform.InverseTransformDirection(ray);
            if(!AirArc.Side(p.seat,localRay)||V.Dot(ray,(AirWatch.Centre(target)-muzzle).normalized)<.9986f||
                !AirArc.ClearsRotor(transform.InverseTransformPoint(muzzle),localRay)){
                p.airSettle=0;return true;
            }
            p.airSettle+=dt;
            if(p.airSettle<.14f||p.call.Waiting(target,now))return true;
            // The bench only exposes the short gap from the cap to the cabin.
            // Recheck after the voice cue as well as before announcing a lock.
            V cap=person.TubeRear,back=ray*-.55f;
            foreach(var mate in riders){
                if(mate==null||mate==person||!mate.InRearPath(cap,back,.075f))continue;
                p.airSettle=0;return true;
            }
            if(!Ready(p,now)||!AirWatch.SafeLock(person,air,target)){
                DropTrack(p);p.reloadAt=now+.95f;return true;
            }
            if(p.call.Hold(radio,p.seat,target,now))return true;
            DropTrack(p);
            var shot=AirWatch.Fire(person,air,target,air.rb.GetPointVelocity(muzzle));
            if(!shot){p.reloadAt=now+.95f;return true;}
            p.lastVictim=target;p.inFlight=shot;p.rounds--;p.airShock=1;
            p.airHeld=now+.46f;p.reloadAt=now+8;
            LittleOwl.Log.LogInfo("FIM-92 seat "+p.seat+" "+AirWatch.MissileName+" #"+shot.persistentID.Id+
                " to "+target.definition.jsonKey+" #"+target.persistentID.Id+", remaining "+p.rounds);
            return true;
        }
    }
}
