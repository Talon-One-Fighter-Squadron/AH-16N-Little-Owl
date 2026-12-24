using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEngine;
using UnityEditor;
using Obj=UnityEngine.Object;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

public static partial class LB {
    const string squadID="AH16N_Squad", memberID="AH16N_Dismount";
    static WeaponMount squad,rescue;
    static WeaponMount RescueCabin(){
        // A reusable station with stock controls. The plugin supplies the
        // winch, so the game's separate cargo-hook rope must stay off.
        var info=Obj.Instantiate(Ref<WeaponInfo>("CargoHook_info"));
        info.weaponName="Rescue basket";info.shortName="HOIST";info.sling=false;
        info.description="Hover beside a friendly downed pilot. Press Fire to lower the basket on a 24 m cable. Fire again to recall it empty. The winch automatically lifts the pilot to the cabin.";
        info.fireInterval=.25f;info.weaponPrefab=null;
        info=Put(info,"Aircraft","AH16N_HoistInfo");
        var mount=Obj.Instantiate(Ref<WeaponMount>("CargoHook"));
        mount.jsonKey="AH16N_Rescue";mount.mountName=info.weaponName;mount.description=info.description;
        mount.info=info;mount.slingloadHook=false;mount.ammo=1;mount.mass=mount.emptyMass=54;
        mount.drag=mount.emptyDrag=.079f;mount.RCS=mount.emptyRCS=.009f;mount.emptyCost=.018f;
        var go=New(null,mount.jsonKey);
        Set(go.AddComponent<Weapon>(),"info",info,"ammo",1);
        mount.prefab=SaveModel(go,"Aircraft",mount.jsonKey);
        Obj.DestroyImmediate(go);
        return Put(mount,"Aircraft",mount.jsonKey+"_Mount");
    }
    static UnitDefinition guard;
    static Material crewMaterial;
    static readonly string[] joints={"Hip","Torso","Head","Kit","ArmL","ForeL","HandL","ThighL","ShinL","BootL","ArmR","ForeR","HandR","ThighR","ShinR","BootR"};
    // Build a complete, original alternative rig for installs where a newer Ibis
    // has changed geometry. Our normal renderer references the resident mesh.
    static void BakeRider(){
        var skin=new Mesh();
        var positions=new List<V>();var normals=new List<V>();var coords=new List<Vector2>();
        var indices=new List<int>();var weights=new List<BoneWeight>();var inv=new List<Matrix4x4>();
        var hip=parts["ManHip"].pivot;
        for(int i=0;i<joints.Length;i++){
            var p=parts["Man"+joints[i]];var m=p.mesh;V d=p.pivot-hip;
            int count=positions.Count;
            indices.AddRange(m.triangles.Select(k=>k+count));
            positions.AddRange(m.vertices.Select(v=>v+d));
            normals.AddRange(m.normals);coords.AddRange(m.uv);
            weights.AddRange(Enumerable.Repeat(new BoneWeight{boneIndex0=i,weight0=1},m.vertexCount));
            inv.Add(Matrix4x4.Translate(-d));
        }
        skin.SetVertices(positions);skin.SetNormals(normals);skin.SetUVs(0,coords);skin.SetTriangles(indices,0);
        skin.boneWeights=weights.ToArray();skin.bindposes=inv.ToArray();
        skin.RecalculateBounds();skin.RecalculateTangents();
        fallback=Put(skin,"Geometry","Owl rider");
        var map=new Texture2D(256,256,TextureFormat.RGBA32,false,true){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
        byte[] raw=File.ReadAllBytes(files+"/Baked/SeatRig.weights");
        Assert(raw.Length==256*256*4&&Enumerable.Range(0,65536).Count(i=>raw[4*i+1]>0)==6354,"rider skin weights");
        map.LoadRawTextureData(raw);map.Apply(false,false);
        var shader=AssetDatabase.LoadAssetAtPath<Shader>(folder+"Finish/Infantry.shader");
        Assert(shader&&!ShaderUtil.ShaderHasError(shader),"Infantry shader");
        var mat=new Material(shader);mat.SetTexture("_Bind",Put(map,"Geometry","Ibis binding"));
        crewMaterial=Put(mat,"Finish","Troop animation","mat");
    }
    static Mesh fallback;
    static void Rider(Transform t){
        var r=New(t,"LB_Rider").transform;
        var bones=new List<Transform>();
        foreach(var joint in joints){
            var b=New(r,joint).transform;
            b.localPosition=parts["Man"+joint].pivot-parts["ManHip"].pivot;
            bones.Add(b);
        }
        var sm=r.gameObject.AddComponent<SkinnedMeshRenderer>();
        sm.sharedMesh=fallback;sm.sharedMaterial=mats["FieldKit"];
        sm.bones=bones.ToArray();sm.rootBone=r;sm.localBounds=new Bounds(V.zero,new V(2.15f,2.5f,2.15f));
        sm.allowOcclusionWhenDynamic=false;
        // The material is referenced here so Blueprinter will retain its variants.
        var proxy=New(r,"Uniform").AddComponent<MeshRenderer>();proxy.sharedMaterial=crewMaterial;proxy.enabled=false;
        ArtOn(r,"NeckSeal",V.zero,true);
        ArtOn(r,"TubeKit",V.zero,true).gameObject.SetActive(false);
        r.gameObject.SetActive(false);
    }
    static UnitDefinition GroundTeam(){
        // A small stationary surface unit. It owns its own hit part, HQ, credit,
        // detection and disabled state. The carrier has no influence once dismounted.
        var source=Ref<UnitDefinition>("MunitionsPallet2");
        var item=Obj.Instantiate(source);item.jsonKey=memberID;
        item.unitName="Light Infantry";item.code="INF";item.bogeyName="Infantry";
        item.description="Dismounted passenger. Holds the landing zone with the squad.";
        item.WorkshopTag="";item.captureStrength=0;item.captureDefense=0;
        item.height=1.3f;item.width=.51f;item.length=.57f;item.value=.075f;item.mass=90;item.manpower=1;
        item.armorTier=0;item.damageTolerance=.16f;item.radarSize=.012f;item.visibleRange=1170;
        var squadIcon=Ref<WeaponInfo>("Troopsx8_info").weaponIcon;
        if(squadIcon)item.mapIcon=squadIcon;
        item.mapIconSize=.56f;item.iconSize=.74f;item.mapOrient=false;
        item.spawnOffset=new V(0,.647f,0);item.IsObstacle=false;item.CanSlingLoad=false;
        item.ShowInEncyclopedia=false;Set(item,"disabled",true);item.unitPrefab=null;
        item=Put(item,"Cargo",memberID);
        var go=Obj.Instantiate(source.unitPrefab);go.name=memberID;
        StripVisual(go.transform);Strip<Rearmer>(go);
        foreach(var child in go.transform.Cast<Transform>().ToArray()){
            if(!child.GetComponent<CollisionTriggerZone>()){Obj.DestroyImmediate(child.gameObject);continue;}
            Set(go.GetComponent<Container>(),"collisionTriggerZone",child.GetComponent<CollisionTriggerZone>());
        }
        Set(go.GetComponent<Container>(),"definition",item,"parachuteSystem",null);
        var body=go.GetComponent<Rigidbody>();
        body.mass=90;body.centerOfMass=V.zero;
        var box=go.GetComponent<BoxCollider>();box.center=V.zero;box.size=new V(.49f,1.29f,.49f);
        body.ResetInertiaTensor();
        var trigger=go.GetComponentInChildren<SphereCollider>(true);
        if(trigger&&trigger.isTrigger){trigger.center=V.zero;trigger.radius=.91f;}
        var up=go.GetComponent<UnitPart>();up.mass=90;
        using(var e=new Edit(up)){
            e.N("damageMaterial.renderers",0);e.N("damageEffects",0);
            e.N("disintegrationEffects",0);e.N("disintegrateObjects",0);
            e.Vals("armorProperties.pierceArmor",0,"armorProperties.blastArmor",0,"armorProperties.fireArmor",0,
                "armorProperties.pierceTolerance",.24f,"armorProperties.blastTolerance",.37f,"armorProperties.fireTolerance",.35f,
                "impactDamage.threshold",5,"impactDamage.multiplier",2.5f,"hitPoints",100,"criticalPart",true);
        }
        // Use the native visual detector. It uses the game's visibility and
        // occlusion requests, and stops when the rider is disabled.
        var eyes=At(go.transform,"Lookout",new V(0,.497f,.052f));
        var sight=go.AddComponent<TargetDetector>();
        Set(sight,"attachedUnit",go.GetComponent<Container>(),"scanner",eyes,"part",up,
            "checkInterval",1.86f,"alertCheckInterval",1.16f,"visualRange",1280f,
            "magnification",1f,"maxSpeed",68f,"shared",false);
        using(var settings=new Edit(sight))settings.N("rotators",0);
        var shade=AssetDatabase.LoadAssetAtPath<Shader>(folder+"Finish/Contact.shader");
        if(shade)foreach(var issue in ShaderUtil.GetShaderMessages(shade))Debug.Log("GROUND_SHADER "+issue.line+" "+issue.message);
        Assert(shade&&!ShaderUtil.ShaderHasError(shade),"contact shading");
        var sm=New(go.transform,"LB_Footing").AddComponent<MeshRenderer>();
        sm.sharedMaterial=Put(new Material(shade),"Finish","Contact","mat");
        sm.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;sm.enabled=false;
        // Container.UnitDisabled expects a renderer on this transform.
        var handle=go.AddComponent<MeshRenderer>();handle.sharedMaterial=crewMaterial;handle.enabled=false;
        Rider(go.transform);
        item.unitPrefab=SaveModel(go,"Cargo",memberID);EditorUtility.SetDirty(item);
        Obj.DestroyImmediate(go);return item;
    }
    static void Transport(){
        BakeRider();guard=GroundTeam();rescue=RescueCabin();
        var info=Obj.Instantiate(Ref<WeaponInfo>("Troopsx8_info"));
        info.weaponName="Infantry Squad";info.shortName="SQUAD";
        info.description="Press Fire while parked to dismount or hover steadily to fast-rope within 24 m of firm ground. Land near survivors to recover them. Two AT gunners and two FIM-92 gunners carry two rounds each. AA gunners engage aircraft out to 2 nm from their own side in flight or from formation on the ground.";
        info.weaponPrefab=null;
        info=Put(info,"Aircraft","AH16N_TeamInfo");
        var mount=Obj.Instantiate(Ref<WeaponMount>("Troopsx8_UtilityHelo1_F"));
        mount.info=info;mount.jsonKey=squadID;mount.mountName="Infantry Squad";mount.description=info.description;
        mount.ammo=8;mount.emptyMass=15;mount.mass=735;mount.emptyCost=.02f;mount.drag=.256f;mount.emptyDrag=.039f;
        // The bench hardware stays in place after the drop. MountedTroops
        // modifies mass only, so both loadout figures use the same signature.
        mount.RCS=mount.emptyRCS=.014f;
        var go=New(null,squadID);
        Set(go.AddComponent<MountedTroops>(),"info",info,"captureStrength",8,"ammo",8);
        Rider(go.transform);
        mount.prefab=SaveModel(go,"Aircraft",squadID);Obj.DestroyImmediate(go);
        squad=Put(mount,"Aircraft",squadID+"_Mount");
        var hp=new Hardpoint{transform=At(root,"LB passengers",new V(0,-.043f,.043f)),part=zones["Cabin"],HardpointIndex=6};
        wm.hardpointSets[6]=new HardpointSet{
            name="Cabin",SymmetryName="Cabin",SymmetryWithPrev=false,
            precludingHardpointSets=new List<byte>(),weaponOptions=new List<WeaponMount>{null,squad,rescue},
            hardpoints=new List<Hardpoint>{hp},dimensions=V.zero,massLimit=740
        };
        for(int i=0;i<6;i++)wm.hardpointSets[i].precludingHardpointSets.Add(6);
        ArtOn(root,"MissionRack");ArtOn(root,"JumpSeat").gameObject.SetActive(false);
        foreach(string s in new[]{"L","R"}){
            var plank=zones["Pylon"+s].transform;
            ArtOn(plank,"Bench"+s).gameObject.SetActive(false);
            SkinCollision(plank,"Bench"+s);
            var guide=ArtOn(root,"Anchor"+s).transform;
            At(guide,"Line guide",new V(s=="L"?-1.775f:1.775f,.759f,-.024f));
            guide.gameObject.SetActive(false);
        }
    }
}
