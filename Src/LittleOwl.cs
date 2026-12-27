using System;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using NuclearOption.PhysicalHUD;

namespace AH16N {
    [BepInPlugin(Id,"AH-16N Little Owl • Flight deck","1.0.8.53")]
    [BepInDependency("com.nikkorap.blueprinter",BepInDependency.DependencyFlags.SoftDependency)]
    public sealed partial class LittleOwl:BaseUnityPlugin {
        const string Id="local.littleowl.flightdeck";
        public const string Key="AH16N_LittleOwl";
        internal static ManualLogSource Log;
        internal static ConfigEntry<int> EyeOffset;
        static ConfigEntry<int> cyclicSoftening,pedalSoftening,leverSmoothing;
        static ConfigEntry<bool> gauAssist;
        Harmony patches;
        internal static bool IsBird(Aircraft a) => a && ((Unit)a).definition && ((Unit)a).definition.jsonKey==Key;
        void Awake(){
            Log=Logger;
            EyeOffset=Config.Bind("Cockpit","EyeHeightOffsetCm",0,
                new ConfigDescription("Little Owl seated eye height adjustment in cm. Zero aligns with the pilot's helmet. Positive raises the view. Applied on spawn.",
                    new AcceptableValueRange<int>(-10,5)));
            cyclicSoftening=Config.Bind("Handling","CyclicSofteningPercent",14,
                new ConfigDescription("Reduce pitch and roll sensitivity near center by this percentage. Full response from half stick. Zero turns off the stick curve.",
                    new AcceptableValueRange<int>(0,25)));
            pedalSoftening=Config.Bind("Handling","PedalSofteningPercent",12,
                new ConfigDescription("Reduce yaw sensitivity near center by this percentage. Full response from half travel. Zero turns off the pedal curve.",
                    new AcceptableValueRange<int>(0,25)));
            leverSmoothing=Config.Bind("Handling","CollectiveSmoothingMs",25,
                new ConfigDescription("Smoothing time in milliseconds for small collective movements. Big steps and both stops stay immediate. Zero turns it off.",
                    new AcceptableValueRange<int>(0,70)));
            patches=new Harmony(Id);
            TerrainVoice.Install(patches);
            GauDrive.PatchReports(patches);
            gauAssist=Config.Bind("Handling","Gau19AimAssist",true,
                "Use damped Brawler tracking for the fixed GAU-19s on a selected target. Fades inside 500 m and disengages at 300 m. Turn off for manual aiming.");
            Patch(typeof(ControlsFilter),"GetAim",nameof(GunSolution),true);
            AirframeArmor.Install(patches);
            GauStructures.Install(patches);
            Hydra.Install(patches);
            Patch(typeof(UnitRegistry),"RegisterUnit",nameof(PilotRegistered),true);
            Patch(typeof(UnitRegistry),"Clear",nameof(ForgetPilots),true);
            UnitRegistry.onUnitDisabled+=PilotRemoved;
            if(UnitRegistry.allUnits!=null)foreach(var u in UnitRegistry.allUnits)PilotRegistered(u);
            Patch(typeof(Rewired.InputManager_Base),"Awake",nameof(Controls));
            Patch(typeof(Aircraft),"Awake",nameof(OnAirframe),true);
            Patch(typeof(LiveryBehaviour),"SetLivery",nameof(ApplyFinish),true);
            Patch(typeof(Aircraft),"FilterInputs",nameof(PilotResponse));
            RotorInflow.Install(patches,Logger);
            RotorBalance.Install(patches,Logger);
            FlightDeck.InstallScrapeGuard(patches);
            Patch(typeof(TurbineEngine),"UseFuel",nameof(RunningFuel));
            Patch(typeof(UnitCargo),"SetLimits",nameof(FitPod),true);
            Patch(typeof(CarriedUnit),"Deploy",nameof(SideRelease));
            Patch(typeof(CargoDeploymentSystem),"Initialize",nameof(ShortCanopy));
            Patch(typeof(Hardpoint),"ShowPylon",nameof(ShowKit),true);
            Patch(typeof(Hardpoint),"SpawnMount",nameof(SeatKit),true);
            Patch(typeof(Hardpoint),"RemoveMount",nameof(ShowKit),true);
            Patch(typeof(MountedTroops),"Fire",nameof(Rappel),true);
            Patch(typeof(MountedTroops),"CheckCaptureConditions",nameof(OnBoardOnly));
            Patch(typeof(Container),"InitializeUnit",nameof(SoldierSpawned),true);
            Patch(typeof(Container),"UnitDisabled",nameof(Casualty));
            Patch(typeof(Unit),"RecordDamage",nameof(DismountHit));
            Patch(typeof(BulletSim),"AddBullet",nameof(GuardUnderFire),true);
            Patch(typeof(Explosion),"SimulateForce",nameof(BlastMotion),true);
            Patch(typeof(DamageEffects),"BlastFrag",nameof(FragMotion),true);
            Patch(typeof(MountedTroops),"AttachToHardpoint",nameof(SquadBalance),true);
            Patch(typeof(Weapon),"GetFullAmmo",nameof(TeamSeats),true);
            Patch(typeof(LandingGear),"LandingGear_OnSetGear",nameof(FixedSkids));
            Patch(typeof(FlareEjector),"Awake",nameof(LoadFlares));
            Patch(typeof(FlareEjector),"Fire",nameof(PopPair));
            Patch(typeof(FlareEjector),"Update",nameof(FlapMotion));
            OwlHeat.Install(patches);
            SquadStoresGuard.Install(patches);
            Patch(typeof(NavLights),"SetState",nameof(Blackout));
            Patch(typeof(TargetCam),"TargetCam_OnSetGear",nameof(ParkedCamera));
            Patch(typeof(TargetCam),"SetLandingCam",nameof(EndTargetDwell));
            Patch(typeof(TacScreen),"Initialize",nameof(Tactical),true);
            Patch(typeof(PhysicalRPMGauge),"Initialize",nameof(ScaleGauge));
            var dock=AccessTools.Method(typeof(PhysicalHUDAppManager),"UpdateVisorDocking");
            if(dock!=null)patches.Patch(dock,prefix:new HarmonyMethod(typeof(LittleOwl),nameof(GlassFocus)),
                postfix:new HarmonyMethod(typeof(LittleOwl),nameof(RestoreVisor)));
            Log.LogInfo("Installed Little Owl avionics and skid support. Adaptive cyclic and pedal response enabled.");
        }
        void OnDestroy(){
            UnitRegistry.onUnitDisabled-=PilotRemoved;
            ForgetPilots();patches?.UnpatchSelf();BasketArt.Release();Hydra.Release();StingerArt.Release();
            Rider.ReleaseUniform();
            Sentry.ClearCoordination();
            JavelinHands.Release();JavelinArt.Release();JavelinRoundArt.Release();JavelinPuff.Release();
            Transport.ReleaseRadio();
            OwlAudio.Release();
        }
        void Patch(Type type,string method,string callback,bool after=false){
            var target=AccessTools.Method(type,method);
            if(target==null){Logger.LogWarning(type.Name+"."+method+" is missing. Check game compatibility.");return;}
            var hook=new HarmonyMethod(typeof(LittleOwl),callback);
            if(after)patches.Patch(target,postfix:hook);else patches.Patch(target,prefix:hook);
        }
        // The native turbine already debits its tanks once per second, using
        // squared shaft power. A running scout still has to keep the compressor,
        // rotor train and accessories turning at low load. Blend a governed idle
        // share into that same debit. Do not double-count fuel at rated power or
        // bypass the native fuel, fire, repair and mass accounting.
        static void RunningFuel(TurbineEngine __instance,ref float __0,float ___maxFuelConsumption){
            var plane=__instance.aircraft;
            if(!IsBird(plane)||!plane.Ignition||!__instance.IsOperable()||___maxFuelConsumption<=0f)return;
            float spool=Mathf.InverseLerp(.12f,.94f,__instance.GetRPMRatio());
            __0+=.32f*spool*Mathf.Max(0,___maxFuelConsumption-__0);
        }
        // When reading the panel let the native HUD stay on the windscreen.
        // Temporarily gate only the game's visor re-centering interpolation.
        static void GlassFocus(PhysicalHUDAppManager __instance,out bool __state){
            __state=false;
            var a=__instance.Aircraft;
            if(!__instance.IsVisorDockingAllowed||!IsBird(a)||a.disabled||!GameManager.IsLocalAircraft(a))return;
            var cam=CameraStateManager.i;
            if(!cam||!cam.mainCamera||cam.followingUnit!=a||CameraStateManager.cameraMode!=CameraMode.cockpit)return;
            Vector3 dir=a.transform.InverseTransformDirection(cam.mainCamera.transform.forward);
            if(dir.y>=-.174f||dir.y<-.745f||dir.x<-.37f||dir.z<.347f)return;
            __state=true;
            __instance.SetVisorDockingAllowed(false);
        }
        static void RestoreVisor(PhysicalHUDAppManager __instance,bool __state){
            if(__state&&__instance)__instance.SetVisorDockingAllowed(true);
        }
        // No fictitious 'Nav Lights On' reports on the blackout airframe.
        static bool Blackout(Aircraft ___aircraft)=>!IsBird(___aircraft);
        // OnTouchdown turns the stock feed off at 20 cm. Do not switch it
        // back on if the fixed-gear selector is operated while on the pad.
        // IsLanded() uses five metres and would blank the image in a hover.
        static bool ParkedCamera(Aircraft ___aircraft,Aircraft.OnSetGear __0){
            if(!IsBird(___aircraft)||!GameManager.IsLocalAircraft(___aircraft)||___aircraft.radarAlt>.20f)return true;
            return __0.gearState!=LandingGear.GearState.Extending&&__0.gearState!=LandingGear.GearState.LockedExtended;
        }
        // While a released target is still on a three-second visual hold, the
        // native gear callback sees no targets yet retains a live camera. The
        // stock mount change needs the lens idle to complete the handover.
        static void EndTargetDwell(TargetCam __instance,Aircraft ___aircraft,Camera ___cam,TargetCam.CamMode ___currentMode){
            if(!IsBird(___aircraft)||!GameManager.IsLocalAircraft(___aircraft)||!___cam||!___cam.enabled||
                ___currentMode==TargetCam.CamMode.landingMode||!___aircraft.weaponManager||
                ___aircraft.weaponManager.GetTargetList().Count>0)return;
            __instance.CancelTarget();
        }
        static void Tactical(TacScreen __instance,Aircraft __0){
            if(!IsBird(__0))return;
            var deck=__0.GetComponent<FlightDeck>();
            if(deck)deck.Connect(__instance);
        }
        // Use the gun sight's existing trajectory simulation. The helicopter's
        // control filter skips the fixed-wing assist even when it draws a lead.
        static void GunSolution(ControlsFilter __instance,Aircraft ___aircraft,Unit __0,GlobalPosition? __1,GlobalPosition? __2){
            var a=___aircraft;
            if(!gauAssist.Value||!IsBird(a)||!a.LocalSim||!a.weaponManager||!GameManager.IsLocalAircraft(a)||
               !a.TryGetComponent<FlightDeck>(out var deck))return;
            var station=a.weaponManager.currentWeaponStation;
            if(!__0||!__1.HasValue||!__2.HasValue||station==null||!GauStructures.IsOwlMount(station.WeaponInfo)){
                deck.gunAssist.Clear();
                return;
            }
            deck.gunAssist.Observe(__instance,station,__0,__1.Value);
        }
        // Shape the local pilot's request once, before the game computes its
        // raw input vector and applies stability and flight-assist corrections.
        static void PilotResponse(Aircraft __instance){
            var a=__instance;
            if(!IsBird(a)||!a.LocalSim||!Time.inFixedTimeStep||!a.TryGetComponent<FlightDeck>(out var deck))return;
            if(a.disabled||a.Player==null||!GameManager.IsLocalAircraft(a)||!a.TryGetPilotPlayerState(out _)||a.HasEjected()){
                deck.gunAssist.Clear();
                deck.inAutoHover=false;
                deck.CancelDeparture();
                deck.response=default;
                return;
            }
            if(a.IsAutoHoverEnabled()){
                deck.gunAssist.Clear();
                if(!deck.inAutoHover)RotorInflow.EnterHover(a);
                deck.inAutoHover=true;
                deck.CancelDeparture();
                deck.response=default;
                return;
            }
            deck.inAutoHover=false;
            var c=a.GetInputs();
            if(c==null){deck.response=default;deck.gunAssist.Clear();return;}
            deck.DepartureTrim(c);
            ControlResponse.Cyclic(ref c.pitch,ref c.roll,cyclicSoftening.Value);
            c.yaw=ControlResponse.Pedals(c.yaw,pedalSoftening.Value);
            deck.response.Shape(ref c.pitch,ref c.roll,ref c.yaw,Time.fixedDeltaTime);
            if(gauAssist.Value)deck.gunAssist.Step(a,c);
            else deck.gunAssist.Clear();
            c.throttle=deck.response.Lever(c.throttle,Time.fixedDeltaTime,leverSmoothing.Value);
            deck.CollectiveTrim(c);
        }
        static void OnAirframe(Aircraft __instance){
            if(!IsBird(__instance))return;
            // The stock proximity scan queues a capture for a slow aircraft
            // hundreds of metres away, including during an empty recall.
            // Only the Owl's own definition opts out. Its two boarding paths
            // explicitly hand a pilot to the game after entering the cabin.
            ((Unit)__instance).definition.captureCapacity=0;
            if(!__instance.GetComponent<FlightDeck>())
                __instance.gameObject.AddComponent<FlightDeck>().Attach(__instance);
            if(!__instance.GetComponent<GroundRecovery>())
                __instance.gameObject.AddComponent<GroundRecovery>();
            SurfaceWash.Attach(__instance);
        }
        // The stock gear selector still controls the landing camera, HUD and weapon safety.
        // Only replace the event copy received by one of the four fixed shock struts.
        static void FixedSkids(LandingGear __instance,Aircraft ___aircraft,ref Aircraft.OnSetGear __0){
            if(IsBird(___aircraft)&&__instance.name.StartsWith("Fixed skid ",StringComparison.Ordinal))
                __0.gearState=LandingGear.GearState.LockedExtended;
        }
        static void FitPod(UnitCargo __instance,UnitPart __1){
            if(!__1||!IsBird(__1.parentUnit as Aircraft) || !__1.name.StartsWith("Pylon",StringComparison.Ordinal))return;
            var t=__instance.transform;
            if(t==__1.transform)return;
            if(t.parent&&t.parent.name.StartsWith("LB station ",StringComparison.Ordinal)){
                var shift=t.localPosition;shift.y=-.443f;t.localPosition=shift;return;
            }
            var offset=__1.transform.InverseTransformPoint(t.position);
            offset.y=-.576f;
            t.position=__1.transform.TransformPoint(offset);
        }
        // Each HUD app is instantiated by the game. Preserve the stock setup if a player
        // switches aircraft and an app instance is reused by the UI.
        static void ScaleGauge(PhysicalRPMGauge __instance, Aircraft __0,ref float ___rpmWarningThreshold,ref float ___maxRpm){
            var mark=__instance.GetComponent<ScaleMemory>();
            if(IsBird(__0)){
                if(!mark){
                    mark=__instance.gameObject.AddComponent<ScaleMemory>();
                    mark.alert=___rpmWarningThreshold;mark.limit=___maxRpm;
                }
                ___rpmWarningThreshold=431;___maxRpm=500;
            } else if(mark){
                ___rpmWarningThreshold=mark.alert;___maxRpm=mark.limit;Destroy(mark);
            }
        }
    }
    internal sealed class ScaleMemory:MonoBehaviour { public float alert,limit; }
}
