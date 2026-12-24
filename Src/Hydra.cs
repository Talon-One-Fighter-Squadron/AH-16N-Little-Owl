using System;
using System.Collections.Generic;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;
using U=UnityEngine.Object;
using V=UnityEngine.Vector3;
namespace AH16N {
    // Everything stored in the game catalogue is created from private copies.
    // The inactive hierarchy owns the templates between menu and mission scenes.
    internal static partial class Hydra {
        internal const string Key="AH16N_M261", InfoKey="AH16N_HydraInfo";
        const string RoundKey="AH16N_Hydra70";
        static GameObject templates;
        static WeaponMount rack;
        static MissileDefinition round;
        static Missile flightTemplate;
        internal const float LaserRange=9800f;
        internal static bool InReach(float speed,float height,float targetHeight,float distance){
            if(!flightTemplate||distance>LaserRange)return false;
            // Close contacts are well inside the envelope. Use the same
            // range estimate as the HUD for more distant selections.
            return distance<=5000f||distance<=flightTemplate.CalcRange(speed,height,targetHeight,distance,0f,out _);
        }
        static WeaponInfo info;
        internal static bool Owns(WeaponInfo candidate)=>info&&candidate==info;
        internal static void Install(Harmony h){
            var bp=AccessTools.TypeByName("Blueprinter.PatchRunner");
            var complete=bp==null?null:AccessTools.Method(bp,"ApplyAllOps");
            if(complete==null){LittleOwl.Log.LogWarning("Blueprinter load callback unavailable for M261.");return;}
            h.Patch(complete,postfix:new HarmonyMethod(typeof(Hydra),nameof(Enroll)));
            void Before(Type t,string name,string fn){
                if(t==null)return;
                var m=AccessTools.DeclaredMethod(t,name);
                if(m!=null)h.Patch(m,prefix:new HarmonyMethod(typeof(Hydra),fn));
            }
            OwlLaser.Install(h);
            h.Patch(AccessTools.Method(typeof(Missile),"PenetrateObject"),
                prefix:new HarmonyMethod(typeof(Hydra),nameof(Impact)),
                postfix:new HarmonyMethod(typeof(Hydra),nameof(RestoreImpact)));
            Before(typeof(HardpointSet),"SpawnMounts",nameof(Limit));
            Before(typeof(LoadoutSelector),"GenerateLoadoutFromDropdowns",nameof(PrepareLoadout));
            Before(typeof(LoadoutSelector),"LoadDefaults",nameof(RestoreChoices));
            Before(typeof(Aircraft),"set_Networkloadout",nameof(CheckSaved));
            Before(typeof(WeaponManager),"SpawnWeapons",nameof(CheckSpawn));
        }
        // Scope direct-hit adjustments to the individual projectile during
        // this contact. Leave the game in charge of splash and hit effects.
        static void Impact(Missile __instance,IDamageable __0,V __2,ref float ___pierceDamage,out float __state){
            __state=0;
            if(__0==null||!(__0.GetUnit() is GroundVehicle vehicle))return;
            // Only the deployed Owl team's own AT round on an MBT.
            // Preserve stock damage on other vehicles and other shooters.
            if(vehicle.definition&&(vehicle.definition.jsonKey=="MBT1"||vehicle.definition.jsonKey=="MBT")&&
                __instance.owner is Container source&&source&&source.TryGetComponent<Sentry>(out var member)&&
                member.inFlight==__instance&&!member.AA&&__instance.definition&&__instance.definition.jsonKey=="Missile_G2G"){
                var plate=__0.GetArmorProperties();
                if(plate==null)return;
                // Both stock tanks have 100 HP critical parts. Budget one
                // direct hit through the game's angle and resistance pass.
                // A near miss never calls this path. No extra blast radius.
                float incidence=Mathf.Max(.5f,V.Dot(-__instance.transform.forward,__2));
                float direct=plate.pierceArmor+105f*Mathf.Max(.01f,plate.pierceTolerance);
                __state=___pierceDamage;
                ___pierceDamage=Mathf.Max(__state,direct/incidence);
                return;
            }
            if(!Owns(__instance.GetWeaponInfo()))return;
            var armour=__0.GetArmorProperties();
            if(armour==null||armour.pierceArmor<500f)return;
            __state=___pierceDamage;
            ___pierceDamage=Mathf.Min(__state,Mathf.Max(980f,armour.pierceArmor*1.55f));
        }
        static void RestoreImpact(ref float ___pierceDamage,float __state){
            if(__state>0f)___pierceDamage=__state;
        }
        static void Limit(HardpointSet __instance,Aircraft __0,ref Loadout.Mount __1){
            if(!rack||!__1.WeaponMount)return;
            var slots=__instance.hardpoints;
            int slot=slots!=null&&slots.Count==1?slots[0].HardpointIndex:-1;
            if(LittleOwl.IsBird(__0)&&Cabin(__0.loadout) is WeaponMount cabin&&cabin){
                if(!FitsCabin(cabin,slot,__1.WeaponMount))__1=Loadout.Mount.Empty;
                return;
            }
            if(__1.WeaponMount==rack){
                if(!LittleOwl.IsBird(__0)||(uint)slot>1u)__1=Loadout.Mount.Empty;
            }else if(LittleOwl.IsBird(__0)&&HasPod(__0.loadout)&&!AllowedWithPod(slot,__1.WeaponMount))
                __1=Loadout.Mount.Empty;
        }
        static void Enroll(Encyclopedia __0){
            var book=__0;
            if(!book||book.weaponMounts==null||book.aircraft==null)return;
            var owl=book.aircraft.Find(x=>x&&x.jsonKey==LittleOwl.Key);
            if(!owl||!owl.unitPrefab)return;
            var kit=book.weaponMounts.Find(x=>x&&x.jsonKey==Transport.Id);
            if(kit&&kit.info)kit.description=kit.info.description=AirWatch.Description;
            var sets=owl.unitPrefab.GetComponentInChildren<WeaponManager>(true)?.hardpointSets;
            if(sets==null||sets.Length!=7)return;
            // The stock blanket exclusion cannot distinguish a squad from
            // a hoist. Only the inner pair use the per-mount cabin rule.
            sets[2].precludingHardpointSets.Remove(6);
            sets[3].precludingHardpointSets.Remove(6);
            try{
                if(!rack){
                    var source=book.weaponMounts.Find(x=>x&&x.jsonKey=="RocketPod1_single");
                    var agm=book.weaponMounts.Find(x=>x&&x.jsonKey=="AGM1_quad");
                    if(!source||!agm||!PodArt.Ready())throw new InvalidOperationException("Missing pod dependencies");
                    Build(source,agm.info.weaponPrefab.GetComponent<Missile>());
                }
                if(Encyclopedia.WeaponLookup.TryGetValue(Key,out var other)&&other!=rack)
                    throw new InvalidOperationException("Mount key collision");
                if(Encyclopedia.Lookup.TryGetValue(RoundKey,out var existing)&&existing!=round)
                    throw new InvalidOperationException("Round key collision");
                // Scoring and supply use the projectile definition independent of its launcher.
                // Register both, including their indices for the local game's serializer.
                if(!book.missiles.Contains(round))book.missiles.Add(round);
                Encyclopedia.Lookup[RoundKey]=round;
                round.CacheMass();
                if(!book.weaponMounts.Contains(rack))book.weaponMounts.Add(rack);
                Encyclopedia.WeaponLookup[Key]=rack;
                void Register(INetworkDefinition network){
                    int index=book.IndexLookup.IndexOf(network);
                    if(index<0){index=book.IndexLookup.Count;book.IndexLookup.Add(network);}
                    network.LookupIndex=index;
                }
                Register(rack);Register(round);
                for(int side=0;side<2;side++){
                    var choices=sets[side].weaponOptions;
                    if(!choices.Contains(rack))choices.Add(rack);
                }
                LittleOwl.Log.LogInfo($"M261 registered on left/right main stations. {rack.ammo} rounds, {rack.mass:F1} kg per pod.");
            }catch(Exception ex){LittleOwl.Log.LogError("M261 registration failed: "+ex);}
        }
        static void Build(WeaponMount source,Missile reference){
            templates=new GameObject("Owl • local stores");
            templates.SetActive(false);
            U.DontDestroyOnLoad(templates);
            info=U.Instantiate(source.info);
            info.name=InfoKey;info.weaponName="APKWS";info.shortName="APKWS";
            info.description=$"{PodArt.Capacity} rockets per pod. Select targets and hold Fire to engage two at a time. Tanks get a second rocket. For manual fire, clear targets and press Fire again. Fits twin IRM-S1, AGM-48 or Eyeball tip racks.";
            // Only the Owl's private copy gets the shorter guided minimum.
            info.fireInterval=.22f;info.useWeaponDoors=false;
            info.targetRequirements.minRange=300f;
            info.targetRequirements.maxRange=source.info.targetRequirements.maxRange*1.15f;
            info.weaponIcon=HydraIcon.Draw();
            var obj=U.Instantiate(source.info.weaponPrefab,templates.transform,false);
            obj.name=RoundKey;
            // The clone must have its own stable prefab identity before the
            // local session collects the missile list at mission start.
            obj.GetComponent<Mirage.NetworkIdentity>().PrefabHash=Animator.StringToHash(LittleOwl.Key+"/"+RoundKey);
            info.weaponPrefab=obj;
            var m=obj.GetComponent<Missile>();
            round=U.Instantiate((MissileDefinition)m.definition);
            round.name=round.jsonKey=RoundKey;round.unitName=info.weaponName;round.description=info.description;
            round.unitPrefab=obj;round.code=info.shortName;
            // Game balance values. Full load fits within the existing 200 kg slot.
            round.mass=8.5f;round.value=.09f;
            m.definition=round;m.unitName=round.unitName;
            void Set(string name,object value)=>AccessTools.Field(typeof(Missile),name).SetValue(m,value);
            Set("info",info);Set("mass",round.mass);
            // The lighter Owl round lost much more speed in the stock game
            // curve. Tune the low-angle drag key on a private curve, keeping
            // the inherited motor, payload mass and turning drag intact.
            var stockCurve=(AnimationCurve)AccessTools.Field(typeof(Missile),"dragCurve").GetValue(m);
            var keys=stockCurve.keys;
            keys[0].value*=.68f;
            Set("dragCurve",new AnimationCurve(keys){
                preWrapMode=stockCurve.preWrapMode,postWrapMode=stockCurve.postWrapMode
            });
            flightTemplate=m;
            Set("torque",m.GetTorque()*1.10f);
            Set("blastYield",reference.GetYield()*.92f);Set("pierceDamage",reference.GetPierce()*.92f);
            var laser=obj.GetComponent<LaserSeeker>();
            if(!laser||!info.laserGuided||info.boresight)throw new InvalidOperationException("Expected the stock laser-guided rocket");
            var angle=AccessTools.Field(typeof(LaserSeeker),"maxSeekerAngle");
            angle.SetValue(laser,(float)angle.GetValue(laser)*OwlLaser.Scale);
            obj.AddComponent<RocketFins>().model=PodArt.Projectile(obj.transform);
            var skin=obj.GetComponent<MeshRenderer>();if(skin)skin.enabled=false;
            var body=obj.GetComponent<CapsuleCollider>();
            if(body){body.center=V.zero;body.height=1.80f;body.radius=.035f;}
            foreach(var fx in obj.GetComponentsInChildren<ParticleSystem>(true)){
                var t=fx.transform;var q=t.localPosition;
                if(t.parent==obj.transform&&q.z<-.95f){q.z=-.90f;t.localPosition=q;}
            }
            var holder=new GameObject("M261");
            holder.transform.SetParent(templates.transform,false);
            var box=holder.AddComponent<BoxCollider>();
            box.center=new V(0,-.244f,0);
            box.size=new V(.395f,.399f,1.683f);
            var original=source.prefab.GetComponent<BoxCollider>();if(original)box.sharedMaterial=original.sharedMaterial;
            var hub=holder.AddComponent<HydraRack>();
            hub.tubes=new HydraTube[PodArt.Capacity];
            var donor=source.prefab.GetComponentInChildren<MountedMissile>(true);
            for(int i=0;i<hub.tubes.Length;i++){
                var loc=PodArt.Tube(i);
                var w=U.Instantiate(donor,holder.transform,false);
                w.name="APKWS "+(i+1);
                w.info=info;w.ammo=1;w.priority=i*2;
                w.transform.SetLocalPositionAndRotation(box.center+new V(loc.x,loc.y,.05075f),Quaternion.identity);
                foreach(var r in w.GetComponentsInChildren<Renderer>(true))U.DestroyImmediate(r);
                foreach(var f in w.GetComponentsInChildren<MeshFilter>(true))U.DestroyImmediate(f);
                var seat=hub.tubes[i]=w.gameObject.AddComponent<HydraTube>();seat.index=i;seat.rack=hub;seat.round=w;
            }
            var mount=U.Instantiate(source);
            mount.name=mount.jsonKey=Key;mount.info=info;mount.prefab=holder;
            mount.ammo=PodArt.Capacity;mount.description=info.description;mount.emptyMass=38f;mount.sortWeapons=false;
            mount.emptyCost=.10f;mount.emptyDrag=mount.drag=.145f;mount.RCS=mount.emptyRCS=.008f;
            mount.Initialize();
            if(mount.ammo!=PodArt.Capacity||mount.info!=info||mount.mass>200f)throw new InvalidOperationException("M261 initialization");
            mount.mountName=$"APKWS x{PodArt.Capacity} (laser)";
            rack=mount;
        }
        internal static void Release(){
            flightTemplate=null;
            if(templates)U.Destroy(templates);
            if(rack)U.Destroy(rack);
            if(info)U.Destroy(info);
            if(round)U.Destroy(round);
            HydraIcon.Release();PodArt.Release();
        }
    }
    internal sealed class HydraRack:MonoBehaviour {
        public HydraTube[] tubes;
        Transform model;
        static readonly V Offset=new V(0,-.244f,0);
        uint mask;
        void Awake(){
            model=PodArt.Create(transform);model.localPosition=Offset;
        }
        internal void Show(int i,bool present){
            uint next=present?mask|(1u<<i):mask&~(1u<<i);
            if(next==mask)return;
            mask=next;
            if(model)PodArt.Ammo(model,mask);
        }
        void OnEnable(){
            if(!model)return;
            mask=0;
            foreach(var t in tubes)if(t&&t.gameObject.activeInHierarchy)mask|=1u<<t.index;
            PodArt.Ammo(model,mask);
        }
    }
    internal sealed class HydraTube:MonoBehaviour {
        public HydraRack rack;
        public MountedMissile round;
        public int index;
        void OnEnable(){if(rack)rack.Show(index,true);}
        void OnDisable(){if(rack&&rack.isActiveAndEnabled)rack.Show(index,false);}
    }
    // The stock LaserSeeker owns all flight behavior. This component only
    // animates the custom mesh until the last fin pose is reached.
    internal sealed class RocketFins:MonoBehaviour {
        public MeshFilter model;
        int pose;
        Missile missile;
        void Awake(){missile=GetComponent<Missile>();}
        void OnEnable(){pose=0;PodArt.Wings(model,0);}
        void LateUpdate(){
            if(pose>=8||!missile)return;
            float t=Mathf.InverseLerp(.085f,.16f,missile.timeSinceSpawn);
            int next=Mathf.RoundToInt(Mathf.SmoothStep(0f,1f,t)*8f);
            if(next!=pose){pose=next;PodArt.Wings(model,pose);}
        }
    }
}
