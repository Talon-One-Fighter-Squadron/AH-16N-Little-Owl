using System;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Obj=UnityEngine.Object;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

public static partial class LB {
    static WeaponMount[] scout;
    const int belt=800;
    static void Inboard(){
        // Both removable installations share one station type, so a pilot can
        // operate the pair with Fire Guns while an outer store is selected.
        var info=Obj.Instantiate(Ref<WeaponInfo>("Gun7.5mm"));
        info.weaponName="7.62 mm rotary gun";info.shortName="7.62 ROTARY";
        info.description="Fixed six-barrel gun in the short inboard cradle.";
        info.massPerRound=.024f;info.weaponPrefab=null;info.useWeaponDoors=false;
        info.weaponIcon=Planform("SixBarrel");
        info=Put(info,"Aircraft","LB_RotaryInfo");
        Assert(info.weaponIcon&&info.weaponIcon.name=="SixBarrel"&&info.weaponIcon.rect.width==512,"rotary HUD sprite");
        scout=new WeaponMount[2];
        for(int i=0;i<2;i++){
            string side=i==0?"L":"R";string id="LB_Rotary_"+side;
            var zone=zones["Pylon"+side];
            V pt=parts["Scout"+side].pivot;
            var station=At(zone.transform,"Inboard "+side,pt);
            var hp=new Hardpoint{transform=station,part=zone,HardpointIndex=2+i};
            var mount=ScriptableObject.CreateInstance<WeaponMount>();
            mount.jsonKey=id;mount.info=info;mount.ammo=belt;
            mount.mountName="7.62 mm rotary gun";
            mount.description="Independent inboard gun with an 800-round belt. Raise gear to arm.";
            mount.GearSafety=true;mount.GroundSafety=true;mount.sortWeapons=false;
            mount.colorable=false;mount.emptyCost=.0065f;mount.emptyMass=22f;
            mount.mass=mount.emptyMass+belt*info.massPerRound;mount.drag=.018f;mount.emptyDrag=.018f;
            mount.RCS=.005f;mount.emptyRCS=.005f;
            // Use the public game components for bullet simulation, flash and sound.
            // Geometry, attachment and rotating pivot all come from the Blender rig.
            var go=Obj.Instantiate(machinegun.prefab);go.name=id;
            go.transform.SetPositionAndRotation(V.zero,Q.identity);
            var gun=go.GetComponentInChildren<Gun>(true);Assert(gun,"native gun interface");
            foreach(var f in go.GetComponentsInChildren<MeshFilter>(true))StripVisual(f.transform);
            foreach(var c in go.GetComponents<MonoBehaviour>()){
                if(!c)continue;
                using(var so=new SerializedObject(c)){
                    if(so.FindProperty("colorableRenderers")!=null)Obj.DestroyImmediate(c);
                }
            }
            var rc=go.GetComponentsInChildren<Transform>(true).First(t=>t.name=="recoil");
            var flash=go.GetComponentsInChildren<Transform>(true).First(t=>t.name=="muzzle");
            var pivot=parts["Cluster"+side].pivot-pt;
            gun.transform.localPosition=new V(0,pivot.y,0);gun.name="Rotary drive "+side;
            rc.localPosition=V.zero;rc.localRotation=Q.identity;
            flash.position=new V(0,pivot.y,.798f);flash.rotation=Q.identity;
            foreach(var effect in flash.GetComponentsInChildren<ParticleSystem>(true)){
                var main=effect.main;main.startSizeMultiplier*=.62f;
            }
            ArtOn(rc,"Scout"+side,V.zero);
            var spin=ArtOn(rc,"Cluster"+side,pivot);
            using(var e=new Edit(gun)){
                e.Vals("info",info,"magazineCapacity",belt,"ammo",belt,"magazines",0,"startLoaded",true,
                    "fireRate",3000f,"spinTransform",spin.transform,"spinRate",3000f,"tracerSize",.62f,
                    "tracerRatio",6,"recoilImpulse",9f,"recoilTravel",.004f,"recoilRate",1.2f,"recoilReturnRate",10f,
                    "volume",.40f,"pitch",1.42f,"modifyPitch",true,"startPitchMultiplier",.77f,"pitchClimbRate",3.2f);
            }
            Assert(go.GetComponentsInChildren<MeshFilter>(true).All(f=>f.sharedMesh&&AssetDatabase.GetAssetPath(f.sharedMesh).StartsWith(folder)),"Gun art source");
            mount.prefab=SaveModel(go,"Aircraft",id);
            Obj.DestroyImmediate(go);
            scout[i]=Put(mount,"Aircraft",id+"_Mount");
            wm.hardpointSets[i+2]=new HardpointSet{
                name=(i==0?"Left":"Right")+" inboard",SymmetryName="Rotary guns",SymmetryWithPrev=false,
                precludingHardpointSets=new List<byte>(),weaponOptions=new List<WeaponMount>{null,scout[i]},
                hardpoints=new List<Hardpoint>{hp},dimensions=new V(.341f,.342f,1.27f),massLimit=46f
            };
        }
    }
}
