using System;
using Cysharp.Threading.Tasks;
using UnityEngine;
using HarmonyLib;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace AH16N {
    // Pylon damage and bullet lookup use convex colliders directly on the
    // AeroPart. Refit just the two small clevises, always from Blender's
    // original vertices. The bench itself never moves or scales.
    internal sealed class CarrierFit : MonoBehaviour {
        sealed class Hull {
            public MeshCollider collider;
            public Mesh basis,pose;
            public V[] original,vertices;
            public V position;public Q rotation;
            public void Fit(bool visible,V origin,Transform shoe){
                if(!collider)return;
                collider.enabled=visible;
                if(!visible||position==shoe.localPosition&&rotation==shoe.localRotation)return;
                position=shoe.localPosition;rotation=shoe.localRotation;
                if(position==origin&&rotation==Q.identity){
                    collider.sharedMesh=basis;
                    return;
                }
                if(!pose){
                    original=basis.vertices;vertices=new V[original.Length];
                    pose=Instantiate(basis);pose.name=basis.name;
                }
                for(int j=0;j<vertices.Length;j++)vertices[j]=position+rotation*(original[j]-origin);
                collider.sharedMesh=null;
                pose.vertices=vertices;pose.RecalculateBounds();
                collider.sharedMesh=pose;
            }
        }
        Hull primary,tip;
        void Awake(){
            foreach(var hit in GetComponents<MeshCollider>()){
                var m=hit.sharedMesh;if(!m)continue;
                if(m.name.StartsWith("LB_Hull_Tip",StringComparison.Ordinal))
                    tip=new Hull{collider=hit,basis=m};
                else if(m.name.StartsWith("LB_Hull_Pylon",StringComparison.Ordinal)&&m.name.EndsWith("_1",StringComparison.Ordinal))
                    primary=new Hull{collider=hit,basis=m};
            }
        }
        public void Seat(Transform first,Transform second,V inner,V end){
            primary?.Fit(true,inner,first);
            tip?.Fit(second.gameObject.activeSelf,end,second);
        }
        void OnDestroy(){
            if(primary!=null&&primary.pose)Destroy(primary.pose);
            if(tip!=null&&tip.pose)Destroy(tip.pose);
        }
    }
    public sealed partial class LittleOwl {
        static bool Station(Hardpoint hp){
            var p=hp?.part;
            return p&&IsBird(p.parentUnit as Aircraft)&&(p.name=="PylonL"||p.name=="PylonR");
        }
        static float HalfSpan(string key){
            switch(key){
                case "IRMS1_double":return .329f;
                case Hydra.Key:return .212f;
                case "AGM1_double_compact":case "AGM1_triple":case "AGM1_quad":case "AGM_scanner1_double_compact":return .258f;
                case "ATGM1_quad":return .192f;
                default:return .188f;
            }
        }
        // Retain both independent selectors, including an auxiliary-only load.
        // The transform is also the native weapon's firing and jettison origin.
        static void ShowKit(Hardpoint __instance){
            if(__instance?.HardpointIndex==6){CabinKit(__instance);return;}
            if(!Station(__instance))return;
            var p=__instance.part;
            int i=p.name=="PylonL"?0:1;
            string side=i==0?"L":"R";
            var plane=(Aircraft)p.parentUnit;
            var wm=plane.weaponManager?plane.weaponManager:plane.GetComponentInChildren<WeaponManager>(true);
            if(!wm||wm.hardpointSets==null||wm.hardpointSets.Length<6)return;
            var main=wm.hardpointSets[i].hardpoints[0];
            var aux=wm.hardpointSets[i+4].hardpoints[0];
            var inside=p.transform.Find("Inner stop");var outside=p.transform.Find("Outer stop");
            var tip=p.transform.Find("LB_Tip"+side);
            var inShoe=p.transform.Find("LB_Shoe"+side);
            if(!inside||!outside||!tip||!inShoe||!main.transform||!aux.transform)return;
            var first=main.mount.WeaponMount;var second=aux.mount.WeaponMount;
            string a=first&&main.GetSpawnedPrefab()?first.jsonKey:null;
            string b=second&&aux.GetSpawnedPrefab()?second.jsonKey:null;
            bool paired=a!=null&&b!=null;
            int sign=i==0?-1:1;
            float w=HalfSpan(a??b);
            bool delivery=a=="UnitCargo";
            // Flat narrow pairs use the underside. The outer missile pair is
            // vertical, centred on the end face of the bench. Only a broad
            // canister or a delivery door needs the opposite face kept free.
            bool twin=b=="AGM1_double_compact"||b=="AGM_scanner1_double_compact"||b=="IRMS1_double";
            bool vertical=paired&&(twin||w>.2f)&&!delivery&&a!="IRMS1_double";
            bool stacked=paired&&!vertical&&(delivery||HalfSpan(a)>.2f||HalfSpan(b)>.2f);
            float x=delivery||stacked?1.432f:vertical?1.195f:Mathf.Max(1.084f,.937f+w);
            V low=inside.localPosition+new V(sign*(x-1.129f),0,0);
            V end=stacked?low+V.up*.132f:outside.localPosition;
            Q roll=stacked?Q.AngleAxis(180f,V.forward):Q.identity;
            if(vertical){
                // The ordinary 33 mm shoe sits 3 mm into the end cap, with
                // its centre on the spar axis. The two rounds straddle it.
                end=outside.localPosition+new V(sign*.049f,.066f,0);
                roll=Q.AngleAxis(sign*90f,V.forward);
            }
            main.transform.localPosition=low;
            aux.transform.localPosition=paired?end:low;
            aux.transform.localRotation=roll;
            inShoe.localPosition=low;
            tip.SetLocalPositionAndRotation(end,roll);
            tip.gameObject.SetActive(paired);
            var fit=p.GetComponent<CarrierFit>();if(!fit)fit=p.gameObject.AddComponent<CarrierFit>();
            fit.Seat(inShoe,tip,inside.localPosition,outside.localPosition);
            var body=main.transform.Find("LB_Cargo"+side);
            if(!body)return;
            var hatch=body.Find("LB_CargoDoor"+side);
            if(hatch)hatch.GetComponent<MeshRenderer>().enabled=body.GetComponent<MeshRenderer>().enabled;
        }
        static void SeatKit(Hardpoint __instance){
            if(__instance?.HardpointIndex==6){CabinKit(__instance);return;}
            if(!Station(__instance))return;
            ShowKit(__instance);
            var mount=__instance.mount.WeaponMount;
            var go=__instance.GetSpawnedPrefab();
            if(!go||!mount)return;
            if(mount.jsonKey==Hydra.Key){
                // Interleave the two pods in the native station list. Each
                // round keeps the same physical tube through partial reloads.
                if(go.TryGetComponent<HydraRack>(out var rack)){
                    OwlLaser.Bind(__instance.part.parentUnit as Aircraft);
                    foreach(var t in rack.tubes)if(t&&t.round)
                        t.round.priority=2*t.index+__instance.HardpointIndex;
                }
            }else if(mount.jsonKey=="LB_Rotary_L"||mount.jsonKey=="LB_Rotary_R"){
                GauDrive.AttachLight(go,mount.jsonKey=="LB_Rotary_L",__instance.part.parentUnit as Aircraft);
            }else if(mount.jsonKey=="LB_GAU19_L"||mount.jsonKey=="LB_GAU19_R"){
                GauDrive.Attach(go,mount.jsonKey=="LB_GAU19_L",__instance.part.parentUnit as Aircraft);
                BenchCradle.Fit(__instance.part.parentUnit as Aircraft,__instance.HardpointIndex);
            }else if(mount.jsonKey=="IRMS1_double"){
                var offset=go.transform.localPosition;offset.y=-.101f;
                go.transform.localPosition=offset;
            }else if(mount.jsonKey=="RocketPod1_single"){
                var offset=go.transform.localPosition;offset.y=-.052f;
                go.transform.localPosition=offset;
            }else if(mount.jsonKey=="AGM1_triple"||mount.jsonKey=="AGM1_quad"||mount.jsonKey=="AGM1_double_compact"||mount.jsonKey=="AGM_scanner1_double_compact"){
                FitShortRack(go.transform,mount.jsonKey=="AGM1_quad");
            }
        }
        // The standard deep external carriers sit below skid height. Keep
        // every stock launcher, round, collider and flight setting at 1:1.
        // Only substitute the carrier and its socket positions
        // on the instance attached to this aircraft. No prefab edits.
        static void FitShortRack(Transform root,bool four){
            Transform plate=four?root:root.Find("pylon");
            if(!plate)return;
            var shell=plate.GetComponent<MeshRenderer>();
            if(!shell)return;
            shell.enabled=false;
            var web=plate.GetComponent<BoxCollider>();
            if(web){
                web.center=new V(0,-.186f,0);
                web.size=new V(.032f,.370f,.284f);
            }
            foreach(Transform round in root){
                if(!round||round==plate||!round.name.StartsWith("agm1",StringComparison.OrdinalIgnoreCase))continue;
                var pos=round.localPosition;
                bool center=!four&&Math.Abs(pos.x)<.01f;
                bool bottom=center||four&&pos.y<-.36f;
                float x=center?0f:Mathf.Sign(pos.x)*.139f;
                round.SetLocalPositionAndRotation(new V(x,bottom?-.396f:-.118f,0),Q.identity);
            }
        }
        static bool Compact(UnitDefinition d)=>d&&(d.jsonKey=="LB_Fuel180"||d.jsonKey=="LB_Ammo194");
        static void ShortCanopy(CargoDeploymentSystem __instance,Unit __0,ref float ___chuteDelay,ref float ___relativeDescentRate){
            if(!__0||!Compact(__0.definition))return;
            // Let the cassette fall below the landing gear before the pilot chute
            // opens. Tune the instantiated harness only, leaving transport rigs alone.
            ___chuteDelay=.84f;
            ___relativeDescentRate=.54f;
            foreach(var chute in __instance.GetComponentsInChildren<Parachute>(true)){
                void Rig(string name,object value)=>AccessTools.Field(typeof(Parachute),name)?.SetValue(chute,value);
                Rig("canopyMass",14f);Rig("lineSlackLength",3.84f);
                Rig("lineSpring",1560f);Rig("maxRadius",1.14f);
                Rig("damping",.68f);Rig("openRate",.92f);
                // The game integrates distance through air. This pack needs
                // substantially less air travel to inflate than an Ibis pallet.
                Rig("chuteDrag",AnimationCurve.EaseInOut(0,.38f,.19f,1));
                Rig("chuteScaleHorizontal",AnimationCurve.EaseInOut(0,.035f,.215f,1));
                Rig("chuteScaleVertical",new AnimationCurve(new Keyframe(0,.06f),new Keyframe(.075f,.77f),new Keyframe(.15f,1.04f),new Keyframe(.23f,1)));
            }
        }
        // The stock cargo station handles loadout, station selection, RPC and accounting.
        // Only replace the deployment path of our two cartridges carried in our own pods.
        static bool SideRelease(CarriedUnit __instance,UnitPart ___part,ref UniTask __result){
            if(!___part||!IsBird(___part.parentUnit as Aircraft))return true;
            var type=__instance.GetDefinition();
            if(!Compact(type))return true;
            if(___part.name!="PylonL"&&___part.name!="PylonR")return true;
            var s=___part.name=="PylonL"?"L":"R";
            var panel=___part.transform.Find("LB station "+s+"/LB_Cargo"+s+"/LB_CargoDoor"+s);
            if(!panel)return true;
            __result=RollOff(__instance,___part,(___part.parentUnit as Aircraft),panel,s=="L"?-1:1,type);
            return false;
        }
        static float Ease(float t)=>Mathf.SmoothStep(0,1,Mathf.Clamp01(t));
        static async UniTask RollOff(CarriedUnit item,UnitPart support,Aircraft plane,Transform hatch,int side,UnitDefinition type){
            var tray=item.transform;
            var home=tray.localPosition;
            try{
                float t0=Time.time;
                for(;;){
                    if(!item||!hatch||!plane||!support)return;
                    float t=Time.time-t0;
                    hatch.localRotation=Q.AngleAxis(108f*side*Ease(t/.47f),V.forward);
                    float lead=Ease((t-.51f)/.762f);
                    tray.localPosition=home+V.right*(side*.617f*lead);
                    if(t>=1.272f)break;
                    await UniTask.Yield(PlayerLoopTiming.Update);
                }
                // Inherit this station's translational and angular motion. There is no
                // rear exit ramp or ejector force. Gravity finishes the short drop.
                var where=tray.position;
                var orientation=tray.rotation;
                var drift=support.rb?support.rb.GetPointVelocity(where):plane.rb.linearVelocity;
                if(plane.IsServer){
                    var supply=Spawner.i.SpawnUnit(type,where,orientation,drift,plane,plane.Player) as Container;
                    if(supply){
                        if(supply.rb&&!supply.rb.isKinematic)supply.rb.linearVelocity=drift;
                        if(plane.radarAlt>8.5f)supply.RpcAirdrop(plane);
                        else supply.DeployFromRamp(plane);
                        supply.gameObject.AddComponent<ImpactDetector>().Initialize(type.impactTolerance,true);
                    }else Log.LogWarning("Unable to spawn supply "+type.jsonKey);
                }
                item.gameObject.SetActive(false);
                t0=Time.time;
                while(hatch&&Time.time-t0<.73f){
                    hatch.localRotation=Q.AngleAxis(108f*side*(1-Ease((Time.time-t0-.19f)/.54f)),V.forward);
                    await UniTask.Yield(PlayerLoopTiming.Update);
                }
            }finally{
                if(hatch)hatch.localRotation=Q.identity;
                if(item)Destroy(item.gameObject);
            }
        }
    }
}
