using System;
using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N {
    public sealed partial class LittleOwl {
        static void CabinKit(Hardpoint hp){
            if(!hp.part||!(hp.part.parentUnit is Aircraft a)||!IsBird(a))return;
            var go=hp.GetSpawnedPrefab();
            var mounted=go&&hp.mount.WeaponMount&&hp.mount.WeaponMount.jsonKey==RescueWinch.Key;
            var lift=a.GetComponent<RescueWinch>();
            if(!mounted&&lift)lift.Remove();
            LoadTeam(hp);
            if(!mounted)return;
            if(!lift)lift=a.gameObject.AddComponent<RescueWinch>();
            lift.Fit(a,go);
        }
    }
    // Private single-player station. Pilots remain game-owned, with their
    // original faction, damage state and mission identity, until Capture.
    [DefaultExecutionOrder(72)]
    internal sealed partial class RescueWinch:MonoBehaviour {
        internal const string Key="AH16N_Rescue";
        enum Phase { Docked,Lowering,Ready,Approach,Board,Raise,Transfer,Recall }
        Phase state;
        Aircraft air;
        GameObject mount;
        WeaponManager manager;
        WeaponInfo checkedInfo;
        bool hoistInfo;
        internal Transform davit,box;
        internal RescueCable cable;
        internal RescuePilot rider;
        RescueWake wake;
        readonly List<GameObject> hidden=new List<GameObject>();
        readonly List<MeshCollider> plates=new List<MeshCollider>();
        // The reticle and winch must agree on the speed of the basket.
        const float WaterSpeed=1.8f, SwimGrace=1.25f;
        static bool WithinPickupSpeed(bool water,V velocity)=>
            velocity.sqrMagnitude<(water?WaterSpeed*WaterSpeed:1.45f);
        // Wet describes the surface below, even when the basket is in air.
        // Let an already claimed swimmer follow a bobbing float. The initial
        // approach still requires sustained water contact and a clear path.
        bool Afloat=>cable.Wet&&cable.Draft>=.12f&&Abs(cable.Velocity.y)<1.05f;
        bool CanReach=>cable.Down||(state==Phase.Approach&&Afloat);
        float gripLost;
        float lastFire=-10,nextSearch,timer,weight,slow,hold;
        bool active;
        internal bool Equipped=>active&&air&&mount&&davit&&box;
        internal int Saved {get;private set;}
        internal float Load=>weight;
        internal bool ParkedBasket=>state==Phase.Docked;
        internal string ActionText=>state==Phase.Docked?"FIRE TO LOWER":
            state==Phase.Ready||state==Phase.Approach||state==Phase.Lowering?"FIRE TO RECALL":
            state==Phase.Recall?"EMPTY":state==Phase.Transfer?"TO CABIN":"HOLD HOVER";
        internal string Status {
            get{
                switch(state){
                    case Phase.Lowering:return cable.Paid>23.96f&&cable.Gap>.18f?"TOO HIGH":"LOWERING";
                    case Phase.Ready:return slow>.1f?"HOLD HOVER":cable.Wet?"AFLOAT":"ON GROUND";
                    case Phase.Approach:return rider!=null&&rider.Water?"SWIMMING":"APPROACH";
                    case Phase.Board:return "BOARDING";
                    case Phase.Raise:return "LIFTING";
                    case Phase.Transfer:return "TRANSFER";
                    case Phase.Recall:return "RECALL";
                    default:return Time.time<hold?"RESCUED":"STOWED";
                }
            }
        }
        void Notify(string s){
            if(air&&GameManager.IsLocalAircraft(air)&&AircraftActionsReport.i)AircraftActionsReport.i.ReportText(s,2.65f);
        }
        internal void Fit(Aircraft a,GameObject item){
            if(Equipped&&mount==item)return;
            if(active)Remove();
            if(!BasketArt.Ready())return;
            air=a;mount=item;active=true;enabled=true;
            var rack=transform.Find("LB_MissionRack");
            if(rack&&rack.gameObject.activeSelf){hidden.Add(rack.gameObject);rack.gameObject.SetActive(false);}
            manager=a.weaponManager?a.weaponManager:a.GetComponentInChildren<WeaponManager>(true);
            if(manager){
                manager.OnStationFiring+=Trigger;
                for(int i=0;i<2;i++){
                    var part=manager.hardpointSets[i].hardpoints[0].part;
                    if(!part)continue;
                    var side=i==0?"L":"R";
                    foreach(string name in new[]{"LB_Pylon"+side,"LB_Shoe"+side}){
                        var tr=part.transform.Find(name);
                        if(tr&&tr.gameObject.activeSelf){hidden.Add(tr.gameObject);tr.gameObject.SetActive(false);}
                    }
                    foreach(var plate in part.GetComponents<MeshCollider>()){
                        if(plate&&plate.sharedMesh&&plate.sharedMesh.name.StartsWith("LB_Hull_Pylon",StringComparison.Ordinal)){
                            if(plate.enabled)plates.Add(plate);
                            plate.enabled=false;
                        }
                    }
                }
            }
            davit=BasketArt.Hoist(transform);
            davit.localPosition=new V(1.79f,.765f,.015f);
            box=BasketArt.Basket(transform);
            cable=new RescueCable(a,davit,box);
            FitWinchSound();
            state=Phase.Docked;
            lastFire=-10;hold=0;Saved=0;
            LittleOwl.Log.LogInfo("Rescue winch fitted to the starboard cabin.");
        }
        bool Live=>Equipped&&air.rb&&!air.disabled&&air.IsServer&&air.LocalSim&&!air.simplePhysics&&!air.rb.isKinematic;
        void Enter(Phase next){state=next;timer=0;if(next==Phase.Docked){wake?.Dispose();wake=null;}}
        bool HoistSelected(){
            var station=manager.currentWeaponStation;
            if(station==null)return false;
            var info=station.WeaponInfo;
            if(!info)return false;
            // WeaponInfo definitions are assets. Recheck when the selected
            // definition changes without materializing its name every HUD frame.
            if(!ReferenceEquals(info,checkedInfo)){
                checkedInfo=info;
                hoistInfo=info.name=="AH16N_HoistInfo";
            }
            return hoistInfo;
        }
        void Trigger(){
            if(!Live||!manager||!GameManager.IsLocalAircraft(air)||!HoistSelected())return;
            float elapsed=Time.time-lastFire;lastFire=Time.time;
            if(elapsed<.28f)return;
            if(state==Phase.Docked){
                var ground=GetComponent<GroundRecovery>();
                if(ground&&ground.Busy){Notify("Pilot boarding   /   Hold position");return;}
                cable.Park(true);Enter(Phase.Lowering);nextSearch=Time.time;hold=0;
                Notify("Basket lowering   /   Fire to recall");
            }else if(state==Phase.Lowering||state==Phase.Ready||state==Phase.Approach){
                ReleasePilot();Enter(Phase.Recall);Notify("Basket returning");
            }
        }
        void ReleasePilot(){
            if(rider!=null){rider.Release(cable!=null?cable.Velocity:V.zero);rider=null;}
            weight=0;
        }
        void Cancel(){
            ReleasePilot();
            if(davit&&box&&air&&cable!=null)cable.Park();
            Enter(Phase.Docked);
        }
        void FixedUpdate(){
            if(!active)return;
            if(!Equipped){Remove();return;}
            if(!Live){
                if(state!=Phase.Docked)Cancel();
                else cable.StopDocked();
                return;
            }
            if(state==Phase.Docked){cable.StepDocked(Time.fixedDeltaTime);return;}
            float dt=Time.fixedDeltaTime;timer+=dt;
            if(rider!=null&&!rider.Valid){
                ReleasePilot();Enter(Phase.Recall);
            }
            bool up=state==Phase.Recall||state==Phase.Raise||state==Phase.Transfer;
            if(rider!=null)weight=rider.Mass*(state==Phase.Board?SmoothStep(0,1,InverseLerp(.26f,1.84f,timer)):state==Phase.Approach?0:1);
            bool wetBoard=state==Phase.Board&&rider!=null&&rider.Water;
            cable.Step(dt,up,weight,wetBoard?timer/RescuePilot.SeatTime:0,
                wetBoard?rider.BoardingSide*rider.Mass:0);
            MeasureTravel(dt);
            bool quiet=CanReach&&WithinPickupSpeed(cable.Wet,cable.Velocity);
            slow=quiet?0:slow+dt;
            switch(state){
                case Phase.Lowering:
                    if(cable.Rest>=.18f)Enter(Phase.Ready);
                    break;
                case Phase.Ready:
                    if(!cable.Down){Enter(Phase.Lowering);break;}
                    if(quiet&&Time.time>=nextSearch){
                        nextSearch=Time.time+.36f;
                        rider=RescuePilot.Find(air,cable.Base,cable.Wet,cable.Orientation);
                        if(rider!=null){Enter(Phase.Approach);Notify(rider.Water?"Pilot swimming to basket":"Pilot moving to basket");}
                    }
                    break;
                case Phase.Approach:
                    bool escaped=rider.Water?(slow>SwimGrace||cable.Gap>.54f):slow>.27f;
                    if(escaped||timer>26||rider.Water!=cable.Wet||!rider.Advance(cable.Base,cable.Orientation,dt)){
                        ReleasePilot();nextSearch=Time.time+1;Enter(Phase.Lowering);break;
                    }
                    if(rider.AtSide&&quiet){gripLost=0;Enter(Phase.Board);}
                    break;
                case Phase.Board:
                    // After a hand is on the rail, ordinary drift is shared.
                    // Still release before seating if pulled clear or towed hard.
                    if(rider.Water&&timer<1.14f){
                        // A braced swimmer is moving with the rail. Tolerate a
                        // brief swing under load, but never relax the water check.
                        float towLimit=weight>=rider.Mass*.2f?3.6f:2.7f;
                        bool pulled=cable.Draft<.05f||cable.Velocity.sqrMagnitude>towLimit*towLimit;
                        gripLost=pulled?gripLost+dt:0;
                    }
                    if(timer<1.14f&&(rider.Water?(!cable.Wet||gripLost>.24f||cable.Gap>.54f):slow>.16f)){
                        ReleasePilot();nextSearch=Time.time+1;Enter(Phase.Lowering);break;
                    }
                    if(timer>=RescuePilot.SeatTime&&rider.InBasket){
                        Enter(Phase.Raise);Notify("Pilot secured   /   Winching in");
                    }else if(timer>RescuePilot.SeatTime+2){
                        ReleasePilot();Enter(Phase.Recall);Notify("Boarding interrupted   /   Basket returning");
                    }
                    break;
                case Phase.Raise:
                    if(cable.Paid<=RescueCable.Dock+.006f)Enter(Phase.Transfer);
                    break;
                case Phase.Transfer:
                    if(timer>=RescuePilot.MoveTime&&rider.InBasket&&rider.EnteredCabin){
                        if(rider.Complete(air)){
                            Saved++;hold=Time.time+3;Notify("Pilot rescued");
                            LittleOwl.Log.LogInfo("Rescue complete through PilotDismounted.Capture. Aboard "+Saved);
                        }else ReleasePilot();
                        rider=null;weight=0;cable.Park();Enter(Phase.Docked);
                    }else if(timer>RescuePilot.MoveTime+2){
                        Cancel();Notify("Transfer interrupted");
                    }
                    break;
                case Phase.Recall:
                    if(cable.Paid<=RescueCable.Dock+.006f){cable.Park();Enter(Phase.Docked);Notify("Basket stowed");}
                    break;
            }
        }
        void LateUpdate(){
            if(!Equipped){if(active)Remove();return;}
            foreach(var plate in plates)if(plate&&plate.enabled)plate.enabled=false;
            UpdateWinchSound();
            if(state==Phase.Docked){cable.DrawDocked();UpdateGuide();return;}
            cable.Draw();
            if(rider!=null&&rider.Valid){
                float renderTime=Max(0,timer-Time.fixedDeltaTime+Clamp(Time.time-Time.fixedTime,0,Time.fixedDeltaTime));
                float seat=state==Phase.Approach?0:state==Phase.Board?Clamp01(renderTime/RescuePilot.SeatTime):1;
                rider.Animate(air,box,seat,state==Phase.Transfer?Clamp01(renderTime/RescuePilot.MoveTime):0);
            }
            UpdateGuide();
            if(wake==null&&cable.Draft>0)wake=new RescueWake();
            var swimmer=rider!=null&&rider.Water&&rider.Valid?rider:null;
            wake?.Update(box,cable.Draft,swimmer?.LeftWrist,swimmer?.RightWrist,swimmer?.Pelvis,swimmer?.Swimming??0);
        }
        void OnDisable(){QuietWinch();ReleaseGuide();if(active)Cancel();}
        void OnDestroy(){Remove();}
        internal void Remove(){
            QuietWinch();
            ReleaseGuide();
            if(!active)return;
            active=false;
            if(manager)manager.OnStationFiring-=Trigger;
            ReleasePilot();
            wake?.Dispose();wake=null;
            cable?.Dispose();cable=null;
            if(box)Destroy(box.gameObject);
            if(davit)Destroy(davit.gameObject);
            foreach(var child in hidden)if(child)child.SetActive(true);
            foreach(var plate in plates)if(plate)plate.enabled=true;
            hidden.Clear();plates.Clear();
            checkedInfo=null;manager=null;mount=null;air=null;
            enabled=false;
        }
    }
}
