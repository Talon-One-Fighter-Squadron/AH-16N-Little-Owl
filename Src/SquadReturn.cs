using UnityEngine;
using NuclearOption.Networking;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N {
    // A manifest belongs to one mounted kit, not to a faction, prefab or
    // global pool. The same entry travels on every trip, even after a fall.
    internal sealed class Passenger {
        internal readonly int seat;
        internal Sentry outside;
        internal int rounds;
        internal float health=100f,reloadAt;
        internal Missile inFlight;
        internal Unit lastVictim;
        internal Unit airTarget;
        internal LockNotice call;
        internal V airAim;
        internal float airDraw,airHeld,airShock,airSettle;
        internal float seatTime;
        internal const int FullLoad=2;
        internal Passenger(int slot){seat=slot;rounds=Rider.Specialist(slot)?FullLoad:0;}
        internal bool OnFoot=>outside&&outside.CanReturn;
    }

    internal sealed partial class Transport {
        Passenger[] roster;
        float clearTime,landTime,queryAt,allowNext,noticeUntil;
        bool canCollect,collecting,interrupted;
        FactionHQ watching;
        Airbase regroup;
        GlobalPosition landingPad;
        Q landingFacing;
        int parkedCount;
        // Inside seats must reach their doors before the adjacent bench
        // positions fill. Kneeling positions are approached independently.
        static readonly int[] priority={7,6,2,5,0,3,1,4};
        readonly float[] flankAvailable=new float[2];
        readonly float[] retrySeat=new float[8];
        internal const float PickupRadius=24f;
        internal bool PickingUp=>collecting;
        internal int Extractable{
            get{
                int n=0;
                if(roster!=null)foreach(var p in roster)if(p.OnFoot)n++;
                return n;
            }
        }
        bool PickupCue=>collecting||Time.time<noticeUntil;
        float PickupOpacity=>collecting?1:SmoothStep(0,1,(noticeUntil-Time.time)/.38f);
        void BeginRoster(){
            ResetSupply();
            PrepareRadio();
            radio=new LockNet(ReportLock);
            stowing=false;scanAfter=0;
            roster=new Passenger[8];for(int i=0;i<8;i++)roster[i]=new Passenger(i);
            canCollect=collecting=interrupted=false;
            queryAt=clearTime=landTime=noticeUntil=allowNext=0;
            flankAvailable[0]=flankAvailable[1]=0;
            for(int i=0;i<8;i++)retrySeat[i]=0;
        }
        void EndRoster(){
            ResetSupply();
            EndRadio();
            sky.Clear();stowing=false;
            ForgetCapture();
            if(roster!=null)foreach(var p in roster)if(p.outside)p.outside.StandDown();
            roster=null;collecting=canCollect=false;noticeUntil=0;
        }
        void ForgetCapture(){
            if(watching)watching.onAirbaseAdded-=CapturedHere;
            watching=null;regroup=null;
        }
        // Listen only while this kit has a ground deployment. No world
        // search, capture polling, or reaction to an already friendly pad.
        void ArmAfterDeparture(bool grounded){
            ForgetCapture();
            canCollect=interrupted=false;
            clearTime=landTime=noticeUntil=0;
            if(grounded&&air.NetworkHQ){
                watching=air.NetworkHQ;
                watching.onAirbaseAdded+=CapturedHere;
            }
        }
        static bool InField(Airbase field,V at){
            if(!field||!field.center||field.SavedAirbase==null)return false;
            float radius=((ICapturable)field).CaptureRange;
            return radius>0&&(at-field.center.position).sqrMagnitude<=radius*radius;
        }
        void CapturedHere(Airbase field){
            if(!this||!isActiveAndEnabled||!watching||!field||field.CurrentHQ!=watching||
                !CanBoard||air.NetworkHQ!=watching||!InField(field,transform.position))return;
            // A capture can finish mid-dismount. Defer boarding until the
            // exit animation, post assignments and normal lockout finish.
            regroup=field;
        }
        void RefreshPassengers(){
            // The pilot may have switched stations, or the game may have
            // advanced the selector when the final passenger dismounted.
            var selected=air.weaponManager?air.weaponManager.currentWeaponStation:null;
            void UpdateStation(WeaponStation station){
                if(station==null||station.Weapons==null||!station.Weapons.Contains(team))return;
                refresh?.Invoke(station,null);notify?.Invoke(station,null);
            }
            var stations=air.weaponStations;
            if(stations!=null){
                for(int j=0;j<stations.Count;j++){
                    var station=stations[j];
                    if(station!=selected&&station!=null&&station.Weapons!=null&&station.Weapons.Contains(team)){
                        UpdateStation(station);break;
                    }
                }
            }
            UpdateStation(selected);
        }
        internal bool Owns(Sentry s)=>s&&roster!=null&&s.seat>=0&&s.seat<8&&
            roster[s.seat].outside==s&&riders!=null&&riders[s.seat]==null;
        bool ValidKit=>Active&&air.IsServer&&air.LocalSim&&!air.disabled&&air.rb&&
            hp!=null&&hp.part&&!hp.part.IsDetached()&&hp.part.hitPoints>0&&team.isActiveAndEnabled;
        bool CanBoard=>ValidKit&&deck&&Parked()&&air.transform.up.y>.98f;
        bool CloseEnough(Sentry s){
            V delta=s.transform.position-transform.position;
            return Abs(delta.y)<3f&&delta.sqrMagnitude<=PickupRadius*PickupRadius;
        }
        internal bool Door(int i,out V floor){
            floor=V.zero;
            int side=i<3||i==7?0:1;
            return CanBoard&&BenchOK(side)&&DryStep(i,out floor);
        }
        internal void MissedDoor(Sentry s){
            // If the way is obstructed, leave this person at their post
            // instead of calling them back every frame.
            if(Owns(s))retrySeat[s.seat]=Time.time+2.7f;
        }
        internal bool FreePassage(int i){
            // One person at a time through the same interior doorway.
            if(i==3&&roster[6].seatTime>0||i==1&&roster[7].seatTime>0)return false;
            return true;
        }
        bool AnyClimbing(){
            foreach(var p in roster)if(p.seatTime>0||p.OnFoot&&p.outside.returning)return true;
            return false;
        }
        void StopPickup(bool aborted){
            if(!collecting)return;
            if(aborted)foreach(var p in roster)if(p.outside)p.outside.StandDown();
            // A passenger already supported by the bench finishes settling,
            // even if the pilot departs while others are still approaching.
            interrupted|=aborted;
            if(AnyClimbing())return;
            collecting=false;
            Status=interrupted?"HOLD":"ABOARD";
            lockout=noticeUntil=Time.time+1.7f;
            canCollect=false;landTime=clearTime=0;
            LittleOwl.Log.LogInfo("Squad pickup "+(interrupted?"interrupted":"complete")+
                ", aboard "+team.ammo+", returned "+(team.ammo-parkedCount)+", still deployed "+Extractable);
        }
        void Recall(float dt){
            if(roster==null)return;
            if(!deck&&air)deck=air.GetComponent<FlightDeck>();
            if(!ValidKit||!deck){
                if(watching)ForgetCapture();
                if(collecting)StopPickup(true);
                return;
            }
            float now=Time.time;
            dt=Min(.1f,dt);
            if(watching&&deck.RailsDown==0&&air.radarAlt>1.8f)ForgetCapture();
            if(regroup){
                var field=regroup;
                ForgetCapture();
                if(CanBoard&&air.NetworkHQ&&field.CurrentHQ==air.NetworkHQ&&InField(field,transform.position)){
                    foreach(var p in roster){
                        if(!p.OnFoot||!Owns(p.outside)||!CloseEnough(p.outside)||
                            !InField(field,p.outside.transform.position))continue;
                        canCollect=true;
                        LittleOwl.Log.LogInfo("Local base captured, calling squad back to the parked Owl");
                        break;
                    }
                }
            }
            // Without a local capture, a fresh landing is required.
            if(!collecting&&!canCollect){
                if(deck.RailsDown==0&&air.radarAlt>1.8f&&Extractable>0)clearTime+=dt;
                else clearTime=0;
                if(clearTime>=.8f)canCollect=true;
                return;
            }
            if(!CanBoard){
                if(collecting)StopPickup(true);
                landTime=0;return;
            }
            if(collecting&&(interrupted||(transform.position-landingPad.ToLocalPosition()).sqrMagnitude>.215f||
                Q.Angle(transform.rotation,landingFacing)>8f)){StopPickup(true);return;}
            if(landTime<=0){
                landingPad=transform.position.ToGlobalPosition();landingFacing=transform.rotation;
                for(int i=0;i<8;i++)retrySeat[i]=0;
                allowNext=flankAvailable[0]=flankAvailable[1]=0;
            }
            if(!collecting&&(transform.position-landingPad.ToLocalPosition()).sqrMagnitude>.037f){landTime=0;return;}
            landTime+=dt;
            if(landTime<.73f||now<queryAt||now<lockout)return;
            queryAt=now+.14f;
            bool pending=false;
            foreach(var i in priority){
                var p=roster[i];var soldier=p.outside;
                if(!p.OnFoot||!Owns(soldier)||!CloseEnough(soldier)||soldier.returning)continue;
                if(!soldier.cleared||!soldier.holding){pending=true;continue;}
                int side=i<3||i==7?0:1;
                if(now<allowNext||now<flankAvailable[side]||!FreePassage(i)){pending=true;continue;}
                // The furthest inside riders must have their passage open.
                int via=side==0?7:6;
                if((i==1||i==3)&&roster[via].OnFoot&&roster[via].outside.returning){pending=true;continue;}
                if(now<retrySeat[i])continue;
                if(!Door(i,out var gate)||!soldier.RecallTo(this,gate)){
                    retrySeat[i]=now+1.15f;
                    continue;
                }
                if(!collecting){
                    collecting=true;interrupted=false;parkedCount=team.ammo;
                    LittleOwl.Log.LogInfo("Automatic squad pickup started, aboard "+parkedCount);
                }
                flankAvailable[side]=now+1.26f;
                allowNext=now+.24f;
            }
            if(!collecting){queryAt=now+.39f;return;}
            Status="BOARDING";
            if(!pending&&!AnyClimbing())StopPickup(false);
        }
        // Frame of ownership transfer. The guard remains a live damageable
        // target right up to the moment their weight lands on the bench.
        internal bool Receive(Sentry s){
            if(!collecting||interrupted||!CanBoard||!Owns(s)||!s.CanReturn||!s.returning||
                team.ammo>=8||!Door(s.seat,out var gate)||(gate-(s.transform.position-V.up*.645f)).sqrMagnitude>.24f)return false;
            int i=s.seat;
            var passenger=roster[i];
            var person=s.person;
            if(person==null||!person.Root||!s.StorePassenger(passenger,team.transform))return false;
            riders[i]=person;
            passenger.outside=null;
            passenger.seatTime=SeatingDuration(i);
            float kg=team.info.massPerRound;
            hp.ModifyMass(kg);
            load.SetValue(team,System.Convert.ToSingle(load.GetValue(team))+kg);
            team.ammo++;
            strength.SetValue(team,(float)team.ammo);
            if((bool)passive.GetValue(team))air.ModifyCaptureStrength(1);
            RefreshPassengers();
            LittleOwl.Log.LogInfo("Squad returned seat "+i+", aboard "+team.ammo+", launcher rounds remaining "+passenger.rounds);
            return true;
        }
    }
    internal sealed partial class Sentry {
        UnitPart healthPart;
        bool embarked;
        internal bool CanReturn=>!lost&&!embarked&&unit&&!unit.disabled&&unit.IsServer&&
            healthPart&&healthPart.hitPoints>0&&person!=null&&person.Root&&isActiveAndEnabled;
        internal void RestorePassenger(Passenger p){
            healthPart=unit.GetComponent<UnitPart>();
            if(p==null)return;
            p.outside=this;
            rounds=p.rounds;reloadAt=p.reloadAt;inFlight=p.inFlight;lastVictim=p.lastVictim;
            if(healthPart)healthPart.hitPoints=Min(healthPart.hitPoints,p.health);
        }
        internal bool StorePassenger(Passenger p,Transform mount){
            if(!CanReturn||p.outside!=this||!mount||!unit.ServerObjectManager)return false;
            p.rounds=rounds;p.health=healthPart.hitPoints;p.reloadAt=reloadAt;
            p.inFlight=inFlight;p.lastVictim=lastVictim;
            embarked=true;
            if(contributing){unit.ModifyCaptureStrength(-1);contributing=false;}
            if(detail!=null&&detail.soldiers[seat]==this){
                detail.soldiers[seat]=null;detail.placed=Max(0,detail.placed-1);
            }
            OnLoss();enabled=false;
            // Preserve the rendered rig, including its launcher, through the
            // ownership change. No kill, ragdoll, or second passenger prefab.
            person.Root.SetParent(mount,true);
            if(body)body.enabled=false;
            unit.ServerObjectManager.Destroy(unit.gameObject);
            return true;
        }
    }
}
