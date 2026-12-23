using System;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Obj=UnityEngine.Object;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

public static partial class LB {
    static WeaponMount[] scout,heavy;
    static Material flashMaterial;
    const int scoutBelt=800,heavyBelt=400;
    // Owl-only WeaponInfo clone. Leave a small margin above the Linebreaker
    // hull (175), well below the game's explosive 20 mm pod (400).
    const float gauPierce=205f;
    static WeaponInfo RotaryInfo(bool gau){
        var info=Obj.Instantiate(Ref<WeaponInfo>(gau?"Gun12.7mm_Rotary":"Gun7.5mm"));
        info.weaponName=gau?"GAU-19 12.7 mm":"7.62 mm rotary gun";
        info.shortName=gau?"GAU-19":"7.62 ROTARY";
        info.description=gau?"Three-barrel rotary gun with an armor-piercing belt for light vehicles. One red tracer every five rounds.":"Fixed six-barrel gun in the short inboard cradle.";
        if(gau)info.pierceDamage=gauPierce;
        else info.massPerRound=.024f;
        info.weaponPrefab=null;info.useWeaponDoors=false;
        var icon=gau?"Gau19":"SixBarrel";
        info.weaponIcon=Planform(icon);
        info=Put(info,"Aircraft",gau?"LB_GAU19Info":"LB_RotaryInfo");
        Assert(info.gun&&info.weaponIcon&&info.weaponIcon.name==icon&&info.weaponIcon.rect.size==new Vector2(512,256),icon+" HUD sprite");
        return info;
    }
    // Match the game's rotary 12.7 mm tracer intensity. The native gun
    // schedules and draws the tracers on live projectiles. Audio clips
    // are references resolved from the installed game by Blueprinter.
    static void RotaryEffects(Edit edit,Gun reference){
        using(var so=new SerializedObject(reference)){
            edit.P("tracerColor").colorValue=so.FindProperty("tracerColor").colorValue;
            foreach(string key in new[]{"fireStart","fireSustained","fireEnd"}){
                var clip=so.FindProperty(key).objectReferenceValue as AudioClip;
                Assert(clip&&AssetDatabase.GetAssetPath(clip).StartsWith(stock),"rotary "+key);
                edit.Vals(key,clip);
            }
        }
    }
    static WeaponMount BuildRotary(string side,WeaponInfo info,Gun rotarySource){
        bool gau=rotarySource!=null;
        string id=(gau?"LB_GAU19_":"LB_Rotary_")+side;
        int belt=gau?heavyBelt:scoutBelt;
        string fixedArt=(gau?"Gau19":"Scout")+side,spinningArt=(gau?"GauSpin":"Cluster")+side;
        V pt=parts[fixedArt].pivot;
        Assert((pt-parts["Scout"+side].pivot).sqrMagnitude<1e-9f,"shared inboard socket");
        var mount=ScriptableObject.CreateInstance<WeaponMount>();
        mount.jsonKey=id;mount.info=info;mount.ammo=belt;
        mount.mountName=info.weaponName;
        mount.description=gau?"Three-barrel 12.7 mm rotary gun. 400 armor-piercing rounds with red tracers. Raise gear to arm.":
            "Independent inboard gun with an 800-round belt. Raise gear to arm.";
        mount.GearSafety=true;mount.GroundSafety=true;mount.sortWeapons=false;
        mount.colorable=false;mount.emptyCost=gau?.012f:.0065f;mount.emptyMass=gau?48f:22f;
        mount.mass=mount.emptyMass+belt*info.massPerRound;
        mount.drag=mount.emptyDrag=gau?.023f:.018f;
        mount.RCS=mount.emptyRCS=gau?.006f:.005f;
        // Retain the fixed gun's native ballistics, safety and fire controls.
        // The visual mesh, bearing and muzzle location come from our Blender art.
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
        var pivot=parts[spinningArt].pivot-pt;
        gun.transform.localPosition=new V(pivot.x,pivot.y,0);gun.name=(gau?"GAU-19 drive ":"Rotary drive ")+side;
        rc.localPosition=V.zero;rc.localRotation=Q.identity;
        ArtOn(rc,fixedArt,V.zero);
        var spin=ArtOn(rc,spinningArt,pivot);
        // Keep the flash on the axis at the lip, never orbiting with a barrel.
        // Both particle emitters and the projectile origin follow the recoil.
        float lip=parts[spinningArt].mesh.bounds.max.z;
        Local(flash,rc,new V(0,0,pivot.z+lip));
        Assert((flash.position-spin.transform.TransformPoint(V.forward*lip)).magnitude<.0001f,"muzzle depth "+id);
        foreach(var effect in flash.GetComponentsInChildren<ParticleSystem>(true)){
            var main=effect.main;main.startSizeMultiplier*=gau?.88f:.62f;
            if(gau&&effect.transform!=flash)effect.GetComponent<ParticleSystemRenderer>().enabled=false;
        }
        if(gau){
            // Retain the native smoke. The short light pulse occupies only
            // the volume ahead of the lip, independent of the camera angle.
            var pulse=New(flash,"LB_GauFlash").transform;
            var draw=Draw(pulse.gameObject,parts["GauFlash"].mesh,new[]{flashMaterial},true);
            draw.enabled=false;
        }
        using(var e=new Edit(gun)){
            e.Vals("info",info,"magazineCapacity",belt,"ammo",belt,"magazines",0,"startLoaded",true,
                "fireRate",gau?1300f:3000f,"spinTransform",spin.transform,"spinRate",gau?0f:3000f,"tracerSize",gau?1.32f:.62f,
                "tracerRatio",gau?5:6,"recoilImpulse",gau?52f:9f,"recoilTravel",gau?.006f:.004f,"recoilRate",1.2f,"recoilReturnRate",10f,
                "volume",gau?.46f:.40f,"pitch",gau?.72f:1.42f,"modifyPitch",true,"startPitchMultiplier",gau?.93f:.77f,"pitchClimbRate",gau?.9f:3.2f);
            if(gau)RotaryEffects(e,rotarySource);
        }
        Assert(go.GetComponentsInChildren<MeshFilter>(true).All(f=>f.sharedMesh&&AssetDatabase.GetAssetPath(f.sharedMesh).StartsWith(folder)),"Gun art source");
        mount.prefab=SaveModel(go,"Aircraft",id);
        Obj.DestroyImmediate(go);
        return Put(mount,"Aircraft",id+"_Mount");
    }
    static void Inboard(){
        var lightInfo=RotaryInfo(false);
        var heavyInfo=RotaryInfo(true);
        var rotary=Ref<WeaponMount>("turret_12.7mm_rotary").prefab.GetComponentInChildren<Gun>(true);
        Assert(rotary,"rotary sound reference");
        var shader=AssetDatabase.LoadAssetAtPath<Shader>(folder+"Finish/GunFlash.shader");
        Assert(shader&&!ShaderUtil.ShaderHasError(shader),"muzzle shader");
        flashMaterial=Put(new Material(shader),"Finish","GauFlash","mat");
        scout=new WeaponMount[2];heavy=new WeaponMount[2];
        for(int i=0;i<2;i++){
            string side=i==0?"L":"R";
            var zone=zones["Pylon"+side];
            var station=At(zone.transform,"Inboard "+side,parts["Scout"+side].pivot);
            var hp=new Hardpoint{transform=station,part=zone,HardpointIndex=2+i};
            scout[i]=BuildRotary(side,lightInfo,null);
            heavy[i]=BuildRotary(side,heavyInfo,rotary);
            // Keep the old option numbers and all other station indices stable.
            wm.hardpointSets[i+2]=new HardpointSet{
                name=(i==0?"Left":"Right")+" inboard",SymmetryName="Rotary guns",SymmetryWithPrev=false,
                precludingHardpointSets=new List<byte>(),weaponOptions=new List<WeaponMount>{null,scout[i],heavy[i]},
                hardpoints=new List<Hardpoint>{hp},dimensions=new V(.341f,.394f,1.37f),massLimit=100f
            };
        }
    }
}
