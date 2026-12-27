using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Blueprinter;
using Obj=UnityEngine.Object;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
public static partial class LB {
    static UnitDefinition smallFuel,smallAmmo;
    static WeaponMount rocket,machinegun,atgm,unitCargo,agm3,agm4;
    static GameObject SaveModel(GameObject go,string group,string id){
        string path=folder+group+"/"+id+".prefab";
        var saved=PrefabUtility.SaveAsPrefabAsset(go,path,out bool good);
        Assert(good&&saved,"cannot save "+id);
        return saved;
    }
    static UnitDefinition Supply(bool fuel) {
        string id=fuel?"LB_Fuel180":"LB_Ammo194";float mass=fuel?180:194;
        var source=Ref<UnitDefinition>(fuel?"fuelContainer1":"MunitionsPallet2");
        var item=Obj.Instantiate(source);item.jsonKey=id;
        item.unitName=fuel?"Fuel cell • 180 kg":"Ammunition • 194 kg";
        item.code=fuel?"FUEL":"AMMO";item.WorkshopTag="";
        item.description=fuel?"One sealed, portable fuel cell for forward resupply. Fits one Little Owl side pod.":"A compact pallet of three sealed ammunition cases for forward resupply. Fits one Little Owl side pod.";
        item.height=.338f;item.width=.439f;item.length=1.395f;item.value=fuel?.006f:.018f;
        item.mass=mass;item.spawnOffset=new V(0,.17f,0);item.impactTolerance=105f;item.CanSlingLoad=false;
        item.unitPrefab=null;
        item=Put(item,"Cargo",id);
        var go=Obj.Instantiate(source.unitPrefab);go.name=id;
        StripVisual(go.transform);
        var art=parts[fuel?"SupplyFuel":"SupplyAmmo"];
        var vis=Draw(go,art.mesh,art.mats);
        foreach(var child in go.transform.Cast<Transform>().ToArray()){
            if(!child.GetComponent<CollisionTriggerZone>()){Obj.DestroyImmediate(child.gameObject);continue;}
            Set(go.GetComponent<Container>(),"collisionTriggerZone",child.GetComponent<CollisionTriggerZone>());
        }
        Set(go.GetComponent<Container>(),"definition",item);
        if(!fuel)Set(go.GetComponent<Rearmer>(),"Capacity",194,"Range",45f);
        if(fuel)Set(go.GetComponent<Refueler>(),"range",40f);
        var body=go.GetComponent<Rigidbody>();
        body.mass=mass;
        body.centerOfMass=new V(0,-.026f,0);
        var box=go.GetComponent<BoxCollider>();box.center=V.zero;box.size=new V(.433f,.335f,1.389f);
        body.ResetInertiaTensor();
        var ring=go.GetComponentInChildren<SphereCollider>(true);
        if(ring&&ring.isTrigger){ring.center=V.zero;ring.radius=2.2f;}
        var up=go.GetComponent<UnitPart>();up.mass=mass;
        using(var e=new Edit(up)){
            e.A("damageMaterial.renderers",vis);e.A("disintegrateObjects",go);
            // Avoid inheriting large transport container consequences, particularly
            // the one-tonne explosion on the stock 1500 kg munitions pallet.
            GameObject Fx(string key)=>Ref<GameObject>(key,"GameObject","prefab");
            e.N("damageEffects",2);
            e.Vals("damageEffects[0].prefab",Fx(fuel?"fire_small":"fire_ammo"),
                "damageEffects[0].threshold",fuel?12f:24f,
                "damageEffects[1].prefab",Fx(fuel?"fire_med":"explosion_1kg"),
                "damageEffects[1].threshold",0);
            e.A("disintegrationEffects",Fx("fragments_small"));
            e.Vals("impactDamage.threshold",29f,"impactDamage.multiplier",.30f);
        }
        item.unitPrefab=SaveModel(go,"Cargo",id);EditorUtility.SetDirty(item);
        Obj.DestroyImmediate(go);return item;
    }
    static void Payload(){
        smallFuel=Supply(true);smallAmmo=Supply(false);
        rocket=Ref<WeaponMount>("RocketPod1_single");
        machinegun=Ref<WeaponMount>("gun_12.7mm_pod");
        atgm=Ref<WeaponMount>("ATGM1_quad");
        unitCargo=Ref<WeaponMount>("UnitCargo");
        agm3=Ref<WeaponMount>("AGM1_triple");
        agm4=Ref<WeaponMount>("AGM1_quad");
        Assert(agm3.ammo==3&&agm4.ammo==4&&agm4.mass==200,"AGM-48 external racks");
        var fromIbis=Ref<AircraftDefinition>("UtilityHelo1").unitPrefab.GetComponentInChildren<WeaponManager>(true);
        var twins=Ref<WeaponMount>("AGM1_double_compact");
        var scanner=Ref<WeaponMount>("AGM_scanner1_double_compact");
        var options=new List<WeaponMount>{null,rocket,atgm,twins,Ref<WeaponMount>("IRMS1_double"),scanner,unitCargo,agm3,agm4};
        for(int i=1;i<=5;i++)Assert(fromIbis.hardpointSets[0].weaponOptions.Contains(options[i]),options[i].name+" not an Ibis mount");
        // Keep the original four indices so key groups, existing choices, cargo
        // and the two inboard rotary weapons remain independent of the tip stations.
        wm.hardpointSets=new HardpointSet[7];
        var adapters=new Dictionary<string,MeshRenderer>();
        for(int i=0;i<2;i++){
            int k=i==0?-1:1;
            var side=i==0?"L":"R";var zone=zones["Pylon"+side];var plank=zone.transform;
            var home=new V(k*1.432f,-.492f,.052f);
            var inner=parts["Shoe"+side].pivot;var outer=parts["Tip"+side].pivot;
            Assert(Math.Abs(inner.x-k*1.129f)<.001f&&Math.Abs(outer.x-k*1.530f)<.001f,"pylon seats");
            ArtOn(plank,"Shoe"+side);
            var extension=ArtOn(plank,"Tip"+side);
            extension.gameObject.SetActive(false);
            SkinCollision(plank,"Tip"+side);
            At(plank,"Inner stop",inner);
            At(plank,"Outer stop",outer);
            for(int j=0;j<2;j++){
                bool second=j==1;
                int index=second?4+i:i;
                var station=At(plank,second?"LB rail "+side:"LB station "+side,home);
                if(!second){
                    var bin=ArtOn(station,"Cargo"+side);bin.enabled=false;
                    ArtOn(bin.transform,"CargoDoor"+side).enabled=false;
                    adapters[index+"Cargo"]=bin;
                }
                foreach(string kit in new[]{"HangerRocket","HangerIR","HangerTriple","HangerQuad","HangerTwin","HangerEye"}){
                    if(second&&(kit=="HangerQuad"||kit=="HangerTriple"))continue;
                    var r=ArtOn(station,(kit=="HangerEye"?"HangerTwin":kit)+side,home);
                    r.name=(second?"LB_Tip":"LB_")+kit+side;
                    r.enabled=false;adapters[index+kit]=r;
                }
                station.position=second?outer:inner;
                var hp=new Hardpoint{transform=station,part=zone,HardpointIndex=index};
                wm.hardpointSets[index]=new HardpointSet{
                    name=(i==0?"Left":"Right")+(second?" aux":" pylon"),
                    SymmetryName=second?"Aux pylons":"Side pylons",SymmetryWithPrev=false,
                    precludingHardpointSets=new List<byte>(),
                    weaponOptions=options.Where(x=>!second||x!=unitCargo&&x!=atgm&&x!=agm3&&x!=agm4).ToList(),
                    hardpoints=new List<Hardpoint>{hp},
                    dimensions=second?V.zero:new V(.463f,.353f,1.467f),massLimit=second?130:200
                };
            }
        }
        Inboard();Transport();
        using(var e=new Edit(wm)){
            for(int i=0;i<7;i++){
                string pre="hardpointSets["+i+"].hardpoints[0].";
                foreach(var list in new[]{"bayDoors","BuiltInWeapons","BuiltInTurrets"})e.N(pre+list,0);
                if(i==2||i==3||i==6){e.N(pre+"pylonOptions",0);continue;}
                e.N(pre+"pylonOptions",i<2?7:4);
                int slot=0;
                if(i<2){
                    e.Vals(pre+"pylonOptions[0].cargo",true,pre+"pylonOptions[0].mount",null,
                          pre+"pylonOptions[0].renderer",adapters[i+"Cargo"]);
                    slot++;
                }
                foreach(var kit in new[]{("HangerRocket",rocket),("HangerIR",Ref<WeaponMount>("IRMS1_double")),("HangerTriple",agm3),("HangerQuad",agm4),("HangerTwin",twins),("HangerEye",scanner)}){
                    if(i>=4&&(kit.Item2==agm3||kit.Item2==agm4))continue;
                    var p=pre+"pylonOptions["+(slot++)+"].";
                    e.Vals(p+"cargo",false,p+"mount",kit.Item2,p+"renderer",adapters[i+kit.Item1]);
                }
            }
        }
    }
    static void Load(Edit e,string path,WeaponMount one,WeaponMount two,UnitDefinition left=null,UnitDefinition right=null,bool guns=true,WeaponMount extraL=null,WeaponMount extraR=null,bool transport=false,bool gau=false,bool hoist=false){
        var p=path+"._mounts";
        var pair=gau?heavy:scout;
        var equipment=new[]{one,two,guns?pair[0]:null,guns?pair[1]:null,extraL,extraR,transport?squad:hoist?rescue:null};
        e.N(p,equipment.Length);
        for(int j=0;j<equipment.Length;j++){
            var q=p+"["+j+"]";
            e.Vals(q+".WeaponMount",equipment[j]);
            UnitDefinition supply=j==0?left:j==1?right:null;
            e.A(q+".CargoLoad.Units",supply?new Obj[]{supply}:Array.Empty<Obj>());
        }
    }
    static void Configure(){
        var attack=Ref<AircraftDefinition>("AttackHelo1");
        var parameters=Obj.Instantiate(attack.aircraftParameters);
        parameters.aircraftName=title;parameters.rankRequired=0;
        parameters.maxSpeed=105f;parameters.aircraftGLimit=3.5f;
        parameters.cruiseThrottle=.71f;parameters.cornerSpeed=43;parameters.turningRadius=316;
        parameters.approachSpeed=39;parameters.shortLandingSpeed=19;parameters.landingSpeed=19;
        parameters.DefaultFuelLevel=.71f;parameters.groundTurningRadius=5;
        parameters.verticalLanding=true;parameters.lowFuelThreshold=.16f;
        for(int i=0;i<parameters.airfoils.Length;i++){
            var airfoil=parameters.airfoils[i];airfoil.name="AH16N section "+i;parameters.airfoils[i]=airfoil;
        }
        cfg=Put(parameters,"Aircraft","LittleOwl_Parameters");
        // Independent livery assets are required for both factions.
        var b=cfg.liveries[0].faction;var p=cfg.liveries[2].faction;
        cfg.liveries=new List<AircraftParameters.Livery>();
        var labels=new[]{"BDF • Temperate","PALA • Red Mesa","Graphite • BDF","Graphite • PALA"};
        var ids=new[]{"LB_Temperate","LB_RedMesa","LB_Graphite_BDF","LB_Graphite_PALA"};
        for(int j=0;j<labels.Length;j++){
            var palette=j==0?new[]{0x495139,0x79786d,0x363a33,0x616450,0x96988a}:
                j==1?new[]{0xa99279,0x89634c,0xbda990,0x655448,0x443d39}:
                new[]{0x313230,0x2b2d2d,0x353737,0x393a3a,0x212222};
            var data=ScriptableObject.CreateInstance<LiveryData>();data.Texture=Tex(j==0?"OwlTemperate":j==1?"OwlMesa":"Skin");
            data.Glossiness=.05f;
            data.Colors=palette.Select((c,i)=>new LiveryData.TextureColor{Color=new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255),Count=5-i}).ToArray();
            Assert(data.Texture.width==4096&&data.Texture.height==4096,"skin atlas "+j);
            data=Put(data,"Fleet",ids[j]);
            string guid=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(data));
            cfg.liveries.Add(new AircraftParameters.Livery{name=labels[j],
                faction=j%2==0?b:p,assetReference=new AssetReferenceLiveryData(guid)});
        }
        EditorUtility.SetDirty(cfg);
        var d=Obj.Instantiate(attack);d.jsonKey=key;d.WorkshopTag=title;d.unitName=title;d.code="AH-16N";
        d.description="A compact two-seat scout and light assault helicopter. A short-range mast AESA and six helmet apertures supplement the chin sight. Each bench carries a rotary gun and two stations. Fit up to four AGM-48s underneath and two on the vertical tip rail. Supply pods open outboard. Under Cabin, choose Infantry Squad for insertion and extraction or Rescue basket to recover downed pilots. Raise the throttle to start the turbine and avionics.";
        d.mapIcon=Planform("Owl");
        d.aircraftParameters=cfg;d.unitPrefab=null;d.restRotation=V.zero;
        d.length=7.51f;d.width=8.3f;d.height=3.14f+shoeExtension;d.manpower=2;d.mass=1052;d.value=15f;
        d.damageTolerance=.88f;d.visibleRange=1830;d.impactTolerance=33;
        // Clean scout. The stock hardpoint code adds each mounted store once
        // per physical position. The stock clean Chicane and Ibis are .020 and .030.
        d.radarSize=.015f;
        d.spawnOffset=new V(0,1.265f+shoeExtension,0);
        d.aircraftInfo=new AircraftInfo{emptyWeight=1052,maxWeight=2000,maxSpeed=378,stallSpeed=0,maneuverability=4.4f};
        Set(d,"typeIdentity.radar",.18f);
        def=Put(d,"Aircraft",key);
    }
    static void Loadouts(){
        using(var s=new Edit(cfg)){
            Load(s,"DefaultPlayerLoadout",rocket,rocket);
            var presets=new[]{("Light scout",(WeaponMount)null,(WeaponMount)null),("Armed reconnaissance",Ref<WeaponMount>("AGM_scanner1_double_compact"),rocket),
                ("Light assault",rocket,rocket),("Anti-armor",atgm,atgm),("Resupply",unitCargo,unitCargo),("Rocket salvo",rocket,rocket),("Clean",null,null),
                ("Escort",rocket,rocket),("Heavy assault",atgm,atgm),("Armed delivery",unitCargo,unitCargo),
                ("Strike",agm4,agm4),("Transport",null,null),("Heavy scout",null,null),("Rescue",null,null)};
            s.N("StandardLoadouts",presets.Length);
            for(int i=0;i<presets.Length;i++){
                var path="StandardLoadouts["+i+"]";var a=presets[i];
                s.Vals(path+".Name",a.Item1,path+".disabled",false,path+".FuelRatio",.71f);
                bool delivery=i==4||i==9;
                WeaponMount aux=i==7?Ref<WeaponMount>("IRMS1_double"):i==5||i==8||i==9?rocket:i==10?Ref<WeaponMount>("AGM1_double_compact"):null;
                Load(s,path+".loadout",a.Item2,a.Item3,delivery?smallFuel:null,delivery?smallAmmo:null,i!=4&&i!=6&&i!=11&&i!=13,aux,aux,i==11,i==12,i==13);
            }
        }
        var index=OpReferenceIndex.Load();var op=ScriptableObject.CreateInstance<OpAddAircraftToHangars>();
        op.aircraftJsonKey=key;
        // Restrict pads to the helicopter positions identified in the installed 0.35 game.
        // Other positions on the same base can have solid roofs.
        var pads=new Dictionary<string,string[]>{
            {"Helipad",new[]{"Helipad"}},
            {"AssaultCarrier1",new[]{"hangar_M","hangar_F"}},
            {"FleetCarrier1",new[]{"hangar_F","hangar_R1"}},
            {"SmallCarrier1",new[]{"hangar"}},
            {"Destroyer1",new[]{"Hull_hangarFloor"}},
            {"Frigate1",new[]{"frigate1_hangar"}}
        };
        foreach(var item in index.HangarUnits) {
            if(!pads.TryGetValue(item.jsonKey,out var allowed))continue;
            var list=item.hangarNames.Intersect(allowed).ToList();
            if(list.Count>0)op.hangars.Add(new OpAddAircraftToHangars.HangarTarget{hangarUnitJsonKey=item.jsonKey,hangarNames=list});
        }
        Assert(op.hangars.Count==pads.Count,"Check stock helicopter pad names before packing");
        Put(op,"Operations","Little Owl basing");
    }
    static void Verify(){
        var g=def.unitPrefab;
        Assert(def.mapIcon&&def.mapIcon.name=="Owl","selection and map silhouette");
        Assert(g&&g.GetComponent<Aircraft>()&&g.GetComponent<Aircraft>().definition==def,"aircraft link");
        Assert(g.GetComponentsInChildren<TurbineEngine>(true).Length==1,"turbine count");
        Assert(g.GetComponentsInChildren<SwashRotor>(true).Length==6,"rotor count");
        Assert(g.GetComponentsInChildren<FlareEjector>(true).Length==1&&g.GetComponentsInChildren<RadarJammer>(true).Length==1,"defensive systems");
        Assert(g.GetComponentsInChildren<Transform>(true).Count(t=>t.name.StartsWith("Socket "))==24,"two flare cassettes");
        Assert(g.GetComponentsInChildren<Radar>(true).Length==1,"scout array");
        Assert(g.GetComponentsInChildren<Transform>(true).Count(t=>t.name.StartsWith("DAS "))==6,"aperture axes");
        Assert(g.GetComponentsInChildren<LandingGear>(true).Length==4,"skid contacts");
        Assert(g.GetComponentsInChildren<AeroPart>(true).Length==25,"damage sections");
        Assert(g.GetComponentsInChildren<AeroPart>(true).Sum(p=>p.mass)==1052,"empty mass");
        var hulls=g.GetComponentsInChildren<AeroPart>(true).SelectMany(p=>p.GetComponents<MeshCollider>()).ToArray();
        Assert(hulls.Length==47&&hulls.All(m=>m.convex&&m.sharedMesh&&m.sharedMesh.name.StartsWith("LB_Hull_")),"airframe collision hulls");
        Assert(hulls.Count(c=>c.enabled&&c.sharedMesh.name.StartsWith("LB_Hull_Cabin"))==5,"two door headers");
        Assert(hulls.Count(c=>c.enabled)==43&&hulls.Count(c=>!c.enabled&&c.sharedMesh.name.StartsWith("LB_Hull_Tip"))==2&&hulls.Count(c=>!c.enabled&&c.sharedMesh.name.StartsWith("LB_Hull_Bench"))==2,"four removable contact surfaces");
        foreach(var a in g.GetComponentsInChildren<AeroPart>(true)){
            Assert(a.mass>0&&a.GetComponent<Collider>(),"collider and mass "+a.name);
            using(var ed=new SerializedObject(a))Assert(ed.FindProperty("impactDamage.threshold").floatValue>0,"impact threshold "+a.name);
        }
        foreach(var t in g.GetComponentsInChildren<Transform>(true)){
            Assert(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)==0,"missing script "+t);
            var mf=t.GetComponent<MeshFilter>();
            if(mf&&!t.GetComponentInParent<Pilot>()){
                Assert(mf.sharedMesh,"missing geometry "+t);
                Assert(AssetDatabase.GetAssetPath(mf.sharedMesh).StartsWith(folder),"unexpected exterior geometry "+mf.sharedMesh.name);
            }
        }
        Assert(cfg.DefaultPlayerLoadout.mounts.Count==7,"default loadout");
        var groups=g.GetComponentInChildren<WeaponManager>(true).hardpointSets;
        Assert(groups.Length==7&&groups.All(h=>h.hardpoints.Count==1&&h.hardpoints[0].part&&h.hardpoints[0].transform),"six weapon positions plus crew fit");
        Assert(groups.Select(h=>h.hardpoints[0].HardpointIndex).Distinct().Count()==7,"station index collision");
        Assert(groups[4].weaponOptions.Count==5&&groups[5].weaponOptions.Count==5,"optional rail stores");
        Assert(groups.All(h=>!h.weaponOptions.Contains(machinegun)),"no external machine gun pods");
        for(int side=0;side<2;side++){
            var group=groups[side+2];
            Assert(group.weaponOptions.SequenceEqual(new WeaponMount[]{null,scout[side],heavy[side]}),"inboard selector order");
            Assert(heavy[side].mass<=group.massLimit&&heavy[side].ammo==heavyBelt&&heavy[side].info!=scout[side].info,"rotary load");
            Assert(groups.Count(h=>h.weaponOptions.Contains(heavy[side]))==1&&group.precludingHardpointSets.Contains(6),"rotary station isolation");
        }
        Assert(groups[6].weaponOptions[1]==squad&&squad.ammo==8&&guard&&guard.unitPrefab,"eight-person transport");
        Assert(groups[6].weaponOptions[2]==rescue&&rescue.prefab.GetComponent<Weapon>()&&rescue.mass<groups[6].massLimit,"rescue basket");
        foreach(var h in groups.Skip(4).Take(2))Assert(!h.weaponOptions.Any(t=>t&&t.info&&t.info.missile&&t.ammo>2&&t!=rocket),"maximum of two guided missiles on tip");
        Assert(smallFuel.unitPrefab&&smallAmmo.unitPrefab,"supplies");
        Debug.Log("LB_VALIDATED "+g.GetComponentsInChildren<MeshFilter>(true).Length+" render meshes, "+cfg.StandardLoadouts.Length+" presets");
    }
    public static void Prepare(){
        StartProject();ReadMeshes();Configure();PrefabNodes();Structure();Propulsion();Skids();Instruments();Schematic();Payload();Loadouts();
        DistantView();
        def.unitPrefab=SaveModel(root.gameObject,"Aircraft",key);
        EditorUtility.SetDirty(def);EditorUtility.SetDirty(cfg);AssetDatabase.SaveAssets();
        Obj.DestroyImmediate(root.gameObject);
        Verify();ModInfo.Save(mod,title,version);Debug.Log("LB_READY");
    }
    public static void Package(){
        StartProject();ModBuilder.Build(mod,title,version,files+"/Mods");
        Assert(Directory.GetFiles(files+"/Mods","*.nobp").Length==1,"missing package");Debug.Log("LB_PACKAGED");
    }
    public static void Build(){Prepare();Package();}
}
