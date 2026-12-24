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
        internal float nextClaim;
        internal bool Reserved(Sentry self,Unit candidate){
            foreach(var guard in soldiers){
                if(!guard||guard==self)continue;
                if(!guard.lost&&guard.victim==candidate)return true;
                if(guard.lastVictim==candidate&&guard.inFlight&&!guard.inFlight.disabled)return true;
            }
            return false;
        }
        internal Unit FindVehicle(Sentry who){
            var hq=who.unit.NetworkHQ;
            if(!hq||Time.time<nextClaim)return null;
            hq.GetTargetsWithinRange(reports,who.transform,who.AA?AirArc.Radius:Sentry.Radius,false);
            float best=float.MaxValue;Unit pick=null;
            foreach(var t in reports){
                if(t==null||!t.TryGetUnit(out Unit gv)||!who.InRange(gv))continue;
                var diff=gv.transform.position-who.transform.position;
                float weight=diff.magnitude+V.Angle(diff,who.transform.forward)*.74f;
                // Only cast for a candidate that could beat the current choice.
                if(weight>=best||!who.Unobstructed(gv)||Reserved(who,gv))continue;
                best=weight;pick=gv;
            }
            return pick;
        }
    }
    internal sealed partial class Sentry {
        // Deliberately a game loadout. All tracks, projectile physics, hit
        // testing, damage, guidance, sound and effects come from Nuclear Option.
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
        MissileDefinition Round(){
            if(AA)return AirWatch.Round();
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
        static V Centre(Unit g)=>g.rb?g.rb.worldCenterOfMass:g.transform.position;
        internal bool InRange(Unit vehicle){
            if(AA){
                if(!AirWatch.Hostile(unit,vehicle))return false;
                V line=Centre(vehicle)-Eye;
                return AirArc.Inside(line)&&AirArc.Ground(line);
            }
            if(!CanEngage(vehicle)||vehicle.disabled||!vehicle.NetworkHQ||!unit||unit.disabled||!unit.NetworkHQ||
                vehicle.NetworkHQ==unit.NetworkHQ||!unit.NetworkHQ.IsTargetPositionAccurate(vehicle,75))return false;
            var delta=Centre(vehicle)-Eye;
            return !(delta.sqrMagnitude<Minimum*Minimum||delta.sqrMagnitude>Radius*Radius);
        }
        internal bool Unobstructed(Unit vehicle)=>
            AA?AirWatch.Clear(Eye,Centre(vehicle)):
                !Physics.Linecast(Eye,Centre(vehicle),PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore);
        internal bool Visible(Unit vehicle)=>InRange(vehicle)&&Unobstructed(vehicle);
        bool ClearLane(V from,V direction){
            foreach(var mate in detail.soldiers){
                if(!mate||mate==this||mate.lost)continue;
                V diff=mate.transform.position+.225f*V.up-from;
                float along=V.Dot(direction,diff);
                if(along<0||along>14)continue;
                if((diff-direction*along).sqrMagnitude<.716f)return false;
            }
            return !Physics.SphereCast(from,.145f,direction,out _,5.4f,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore);
        }
        void Review(float now){
            if(rounds<=0||!person.HasTube||now<nextLook)return;
            nextLook=now+.281f+.035f*(seat%3);
            if(victim){
                if(Visible(victim))obscured=0;
                else if(obscured<=0)obscured=now;
                if(victim.disabled||obscured>0&&now-obscured>.66f||now-started>10.5f||
                    AA&&draw>.02f&&Q.Angle(facing,FlatHeading(Centre(victim)-Eye,facing))>65){
                    victim=null;reloadAt=Max(reloadAt,now+1.65f);settled=0;return;
                }
                if(!moving&&draw<.02f&&Q.Angle(facing,FlatHeading(Centre(victim)-Eye,facing))>29)
                    StepTo(FlatHeading(Centre(victim)-Eye,facing),true);
                return;
            }
            if(moving||draw>.0001f||now<reloadAt||inFlight&&!inFlight.disabled||!Round())return;
            var found=detail.FindVehicle(this);
            if(!found)return;
            victim=found;
            call=default;
            detail.nextClaim=now+.513f;
            started=now;obscured=settled=0;
            StepTo(FlatHeading(Centre(found)-Eye,facing),true);
            nextStep=now+6.5f;
        }
        void Present(ref Rider.Move move,float dt){
            float now=Time.time;
            bool engage=victim&&!victim.disabled&&rounds>0;
            if(AA&&engage&&(obscured>0||Q.Angle(facing,FlatHeading(Centre(victim)-Eye,facing))>65))engage=false;
            if(engage){
                V dir=(Centre(victim)-person.Root.position-V.up*.607f).normalized;
                // Match the launch socket on the game's Emplacement1_ATGM. A
                // horizontal transform makes this prefab scrape the runway.
                V aim=AA?dir:V.RotateTowards(dir,V.up,10*Deg2Rad,0);
                if(lastAim.sqrMagnitude<.5f||draw<.003f)lastAim=aim;
                else lastAim=V.RotateTowards(lastAim,aim,dt*1.83f,0);
            }
            float targetDraw=now<waitAfterShot||engage&&!moving&&obscured<=0?1:0;
            draw=MoveTowards(draw,targetDraw,dt/(targetDraw>draw?1.48f:1.27f));
            shock=MoveTowards(shock,0,dt*4.52f);
            move.draw=draw;move.shock=shock;
            if(lastAim.sqrMagnitude>.5f)move.sight=Q.Inverse(person.Root.rotation)*lastAim;
            if(draw<.999f||moving||!engage)settled=0;
            else settled+=dt;
        }
        void TryLaunch(float now){
            if(!victim||moving||draw<.999f||settled<.48f||rounds<=0||now<reloadAt||
                !unit||unit.disabled||!unit.IsServer||!person.HasTube||!Spawner.i||call.Waiting(victim,now))return;
            var origin=person.TubeEnd;var look=person.TubeLook;
            V forward=look*V.forward;
            if(!Visible(victim)||!ClearLane(origin,forward)||V.Angle(forward,Centre(victim)-origin)>(AA?3f:14.2f)||
                AA&&!AirWatch.SafeLock(person,unit,victim)){
                settled=0;
                // Do not stay in a blocked shooting animation. Fold the launcher
                // and let the nearest member with a clear view take the contact.
                if(now-started>5.5f){victim=null;reloadAt=now+2.17f;}
                return;
            }
            var prefab=Round();
            if(!prefab){victim=null;return;}
            if(AA&&call.Hold(detail.radio,seat,victim,now))return;
            var missile=AA?AirWatch.Fire(person,unit,victim,V.zero):
                Spawner.i.SpawnMissile(prefab,origin+forward*.34f,look,V.zero,victim,unit);
            if(!missile){victim=null;reloadAt=now+1.52f;return;}
            inFlight=missile;lastVictim=victim;victim=null;
            rounds--;shock=1;settled=0;
            waitAfterShot=now+.53f;reloadAt=now+8f;nextStep=now+2.82f;
            LittleOwl.Log.LogInfo("Team "+unit.persistentID.Id+(AA?" FIM-92 "+AirWatch.MissileName+" #":" AT-145 #")+missile.persistentID.Id+
                " to "+lastVictim.definition.jsonKey+" #"+lastVictim.persistentID.Id+" at "+
                V.Distance(origin,lastVictim.transform.position).ToString("F0")+" m, remaining "+rounds);
        }
    }
}
