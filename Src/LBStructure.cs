using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using Blueprinter;
using Obj=UnityEngine.Object;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

public static partial class LB {
    // Only write serialized configuration. Never modify a stock reference.
    sealed class Edit:IDisposable {
        readonly SerializedObject so;
        public Edit(Obj o){Assert(o && !EditorUtility.IsPersistent(o) || (o&&AssetDatabase.GetAssetPath(o).StartsWith(folder)),"attempted to edit external object "+o);so=new SerializedObject(o);}
        public SerializedProperty P(string name) {
            var p=so.FindProperty(Regex.Replace(name,@"\[(\d+)\]",".Array.data[$1]"));
            if(p==null)throw new Exception(so.targetObject.name+" / "+so.targetObject.GetType().Name+" missing "+name);return p;
        }
        public void N(string name,int n){var p=P(name);p.arraySize=n;}
        public void A(string name,params Obj[] elements){
            N(name,elements.Length);for(int i=0;i<elements.Length;i++)P(name).GetArrayElementAtIndex(i).objectReferenceValue=elements[i];
        }
        public void Vals(params object[] kv){
            for(int i=0;i<kv.Length;i+=2){
                var p=P((string)kv[i]);var v=kv[i+1];
                switch(p.propertyType) {
                    case SerializedPropertyType.Integer: case SerializedPropertyType.Enum:p.intValue=Convert.ToInt32(v);break;
                    case SerializedPropertyType.Float:p.floatValue=Convert.ToSingle(v);break;
                    case SerializedPropertyType.Vector3:p.vector3Value=(V)v;break;
                    case SerializedPropertyType.Vector2:p.vector2Value=(Vector2)v;break;
                    case SerializedPropertyType.Boolean:p.boolValue=(bool)v;break;
                    case SerializedPropertyType.String:p.stringValue=(string)v;break;
                    case SerializedPropertyType.ObjectReference:p.objectReferenceValue=(Obj)v;break;
                    default:throw new Exception("Unsupported field "+p.propertyPath+" "+p.propertyType);
                }
            }
        }
        public void Dispose(){so.ApplyModifiedPropertiesWithoutUndo();so.Dispose();}
    }
    static void Set(Obj o,params object[] p){using(var e=new Edit(o))e.Vals(p);}
    static readonly Dictionary<string,Transform> origin=new Dictionary<string,Transform>();
    static readonly Dictionary<string,AeroPart> zones=new Dictionary<string,AeroPart>();
    static readonly Dictionary<string,MeshRenderer> draws=new Dictionary<string,MeshRenderer>();
    static readonly HashSet<Transform> keep=new HashSet<Transform>();
    static Aircraft ac;
    static AircraftDefinition def;
    static AircraftParameters cfg;
    static Transform root,cock,nose,engine,tail,mast,fin,fan,head,ball;
    public static void FrameTest(){StartProject();ReadMeshes();def=Ref<AircraftDefinition>("AttackHelo1");PrefabNodes();Structure();Debug.Log("LB_STRUCTURE_OK");}
    static RotorShaft shaft;
    static WeaponManager wm;
    static Transform T(string id){if(!origin.TryGetValue(id,out var t)||!t)throw new Exception("Unknown reference transform "+id);return t;}
    static Transform Use(string id,Transform parent,V position,string name=null,bool children=false){
        var t=T(id);SetWorld(t,parent,position);if(name!=null)t.name=name;
        keep.Add(t);if(children)foreach(var c in t.GetComponentsInChildren<Transform>(true))keep.Add(c);
        return t;
    }
    static void Strip<T>(GameObject t) where T:Component {foreach(var a in t.GetComponents<T>())Obj.DestroyImmediate(a);}
    static void StripVisual(Transform t) {
        Strip<LODGroup>(t.gameObject);Strip<MeshRenderer>(t.gameObject);Strip<MeshCollider>(t.gameObject);Strip<MeshFilter>(t.gameObject);
    }
    static void SkinCollision(Transform tr,string id){
        int count=0;
        while(parts.TryGetValue("Hull_"+id+"_"+count,out var skin)){
            var mesh=skin.mesh;
            Assert(mesh&&mesh.triangles.Length<=255*3,"convex skin "+id);
            // Blender emits neutral coordinates. Bake once into the actual AeroPart's axes.
            // The collider lives directly on the part for impact, armor and projectile lookup.
            mesh.vertices=mesh.vertices.Select(v=>tr.InverseTransformPoint(v+skin.pivot)).ToArray();
            mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
            var mc=tr.gameObject.AddComponent<MeshCollider>();mc.convex=true;mc.sharedMesh=mesh;
            if(id.StartsWith("Tip",StringComparison.Ordinal)||id.StartsWith("Bench",StringComparison.Ordinal))mc.enabled=false;
            ++count;
        }
        Assert(count>0,"no Blender contact surface "+id);
    }
    static Transform Section(string name,Transform parent,V location){
        var t=At(parent,name,location);
        // Start with the game's serialized physical defaults, then replace every reference.
        var part=t.gameObject.AddComponent<AeroPart>();
        EditorUtility.CopySerialized(T("wing_L").GetComponent<AeroPart>(),part);
        return t;
    }
    static void Tie(string name,string other,V anchor,float force,float torque,string via=null){
        var p=zones[name];
        using(var ed=new Edit(p)){
            int j=ed.P("joints").arraySize;
            ed.N("joints",j+1);
            string b="joints["+j+"].";
            ed.Vals(b+"connectedPart",zones[other],b+"tensor",via!=null?zones[via]:null,
                b+"anchor",At(p.transform,"Attachment to "+other,anchor),b+"solverIterations",12,
                b+"breakForce",force,b+"breakTorque",torque);
        }
    }
    static void PrefabNodes() {
        var model=Obj.Instantiate(Ref<AircraftDefinition>("AttackHelo1").unitPrefab);
        root=model.transform;root.SetPositionAndRotation(V.zero,Q.identity);root.name=key;
        ac=model.GetComponent<Aircraft>();Set(ac,"definition",def);
        keep.Clear();origin.Clear();draws.Clear();zones.Clear();keep.Add(root);
        foreach(var tr in model.GetComponentsInChildren<Transform>(true)){
            if(!origin.ContainsKey(tr.name))origin[tr.name]=tr;
        }
        // Retain component relationships used by the helicopter simulation, the pilot rigs,
        // motor effects and audio. All structural, flight and cockpit meshes are replaced.
        cock=Use("cockpit_R",root,new V(0,.02f,1.08f),"Flight deck");
        var caution=Use("cockpit_R_interior",cock,cock.position,"Master warnings");
        ac.cockpitWarningLights=caution.GetComponent<CockpitWarningLights>();
        // BootHandler uses this component to find its pilot audio channel before first throttle.
        Use("TacScreenAudioSource",cock,new V(0,.147f,1.221f));
        nose=Use("nose",cock,new V(0,-.639f,1.84f),"Optical turret");
        engine=Use("engine_L",root,new V(0,.25f,-1.13f),"engine_L");
        mast=Use("rotorhub",root,new V(0,1.566f,0));
        tail=Use("tail_F",root,new V(0,.594f,-2.749f),"Tailcone");
        fin=Use("tailfin",tail,new V(0,.42f,-5.05f),"Empennage");
        fan=Use("tailrotor",fin,new V(-.205f,.42f,-5.077f),"tailrotor");
        shaft=mast.GetComponent<RotorShaft>();wm=cock.GetComponent<WeaponManager>();
        head=Use("rotorhub_visible",mast,mast.position,"Rotating head");
        Use("hinge1",head,V.zero,"Hinge 1",true);
        Use("tailRotorBlades",fan,new V(-.365f,.379f,-5.077f),"Tail rotor");
        Use("tailRotorThrustVector",fan,fan.position,"Tail thrust").rotation=Q.Euler(0,-90,0);
        Use("thrustDirection",mast,mast.position,"Downwash axis").rotation=Q.Euler(-90,0,0);
        Use("contactSparks",root,new V(0,-.81f,0),null,true);
        var wash=Use("downwash",root,V.zero,null,true);
        wash.localScale=V.one*.58f;
        Set(wash.GetComponent<Downwash>(),"downwashSources[0].maxThrust",16200,"downwashSpeed",21,"downwashRange",34);
        // Turbine heat sits on the rolled lip. Smoke and flame are independent damage effects.
        HeatShimmer();
        Use("IRSource_exhaustL",engine,new V(0,-.132f,-1.908f),"Exhaust");
        Use("engineFailEffect_L",engine,new V(0,.21f,-1.482f),"Core fire");
        // Match the bucket rake, keeping both sets of feet on their pedals.
        Use("pilot",cock,new V(-.314f,-.107f,.678f),null,true).rotation=Q.Euler(8,0,0);
        Use("gunner",cock,new V(.314f,-.107f,.678f),"Observer",true).rotation=Q.Euler(8,0,0);
        foreach(var s in new[]{"L","R"}){
            int k=s=="L"?-1:1;
            var plank=Use("wing_"+s,root,new V(k*.917f,-.359f,.052f),"Pylon"+s);
            var skid=Use("shoulder_"+s,root,new V(k*.688f,-.638f,.149f),"Skid"+s);
            var end=Use("elevator_"+s,fin,new V(k*.425f,1.656f,-5.246f),"Stabilizer"+s);
            Strip<ControlSurface>(end.gameObject);
        }
        foreach(var tr in root.GetComponentsInChildren<Transform>(true))if(tr.name=="EjectionSeat")Obj.DestroyImmediate(tr.gameObject);
        var gear=Use("attackHelo1_gear",T("shoulder_L"),V.zero,"Skid template",true);
        foreach(var t in new[]{root,cock,nose,mast,engine,fin,tail,fan,head,T("tailRotorBlades"),T("shoulder_L"),T("shoulder_R"),T("wing_L"),T("wing_R"),T("elevator_L"),T("elevator_R")})
            StripVisual(t);
        Strip<SetGlobalParticles>(model);
        var all=model.GetComponentsInChildren<Transform>(true);
        foreach(var tr in all)if(tr&&!keep.Contains(tr))Obj.DestroyImmediate(tr.gameObject);
        foreach(var tr in model.GetComponentsInChildren<Transform>(true)){
            Strip<LODGroup>(tr.gameObject);
            if(tr.GetComponent<MeshFilter>()&&!tr.GetComponentInParent<Pilot>()&&!tr.GetComponentInParent<SwashRotor>()&&!tr.GetComponentInParent<LandingGear>())StripVisual(tr);
        }
        ac.pilots=new[]{T("pilot").GetComponent<Pilot>(),T("gunner").GetComponent<Pilot>()};
        foreach(var p in ac.pilots)Set(p,"unitPart",cock.GetComponent<AeroPart>(),"ejectionSeat",false,"pilotType",1,"exitDirection",p==ac.pilots[0]?0:1);
        using(var e=new Edit(ac)){
            e.N("canopies",0);e.N("cockpitRenderers",0);e.N("exteriorRenderers",0);e.N("groundEquipment",0);
            e.A("dopplerSounds",engine.GetComponent<AudioSource>(),mast.GetComponent<AudioSource>());
            // Neutral helmetCamPoint on the seated pilot. Keep the optical origin
            // rigidly mounted to the cockpit, independent of pilot animations.
            var eyes=At(cock,"AH-16N pilot eye",new V(-.314f,.601f,.684f));
            e.Vals("flightAssist",false,"cockpitViewPoint",eyes);
        }
    }
    static AeroPart Zone(string name,Transform tr,Transform parent,V com,float mass,float drag,float force,float torque,float impact,float structure,float lift=0) {
        SkinCollision(tr,name);
        // Each cell overlaps the next in frontal projection. Count the exposed
        // area once. Native stores and the fixed gear add their own drag.
        var part=tr.GetComponent<AeroPart>();var host=parent?parent.GetComponent<AeroPart>():null;
        var center=At(tr,"Mass centre",com);
        var art=(parts.ContainsKey(name)?ArtOn(tr,name):null);
        if(art)draws[name]=art;
        zones[name]=part;
        using(var ed=new Edit(part)){
            ed.Vals("parentUnit",ac,"mass",mass,"centerOfMass",center,"hitPoints",100,"criticalPart",!parent,
                "impactDamage.threshold",impact,"impactDamage.multiplier",1f,"structuralThreshold",structure,
                "damageMaterial.threshold",48f,"dragArea",drag*.595f,"wingArea",lift,"airfoil",lift>0?0:-1,
                "streamlining",0,"liftNormal",null,"connectedAnchor",null,"centerOfLift",V.zero,"buoyancy",1.6f,
                "armorProperties.pierceArmor",name=="Engine"?44:24,"armorProperties.blastArmor",name=="Cabin"?46:35,
                "armorProperties.pierceTolerance",3,"armorProperties.blastTolerance",4);
            if(name.StartsWith("Bow"))
                ed.Vals("armorProperties.pierceArmor",6,"armorProperties.blastArmor",14,"armorProperties.pierceTolerance",1);
            if(name.StartsWith("Cover")||name=="Cowl"||name=="Heel")
                ed.Vals("armorProperties.pierceArmor",14,"armorProperties.blastArmor",19,"armorProperties.pierceTolerance",2);
            ed.N("joints",parent?1:0);ed.N("damageEffects",0);ed.N("disintegrateObjects",0);
            ed.N("damageMaterial.renderers",0);
            // Leave dust and sparks to the game. These are individual physical parts
            // and shouldn't additionally spray large generic fuselage fragments.
            if(name.StartsWith("Skid")||name.StartsWith("Pylon")||name.StartsWith("Tailplane"))
                ed.N("disintegrationEffects",0);
            if(parent)ed.Vals("joints[0].connectedPart",host,"joints[0].anchor",null,"joints[0].tensor",null,
               "joints[0].solverIterations",12,"joints[0].breakForce",force,"joints[0].breakTorque",torque);
            if(art)ed.A("damageMaterial.renderers",art);
        }
        return part;
    }
    static void Structure(){
        var cabin=Zone("Cabin",root,null,new V(0,-.042f,.173f),342,.129f,0,0,22,0,.26f);
        var keel=Section("Keel",root,new V(0,-.611f,.413f));
        Zone("Keel",keel,root,new V(0,-.59f,.448f),34,.028f,20700,18500,13,-9);
        Zone("Nose",cock,root,new V(0,.013f,1.01f),165,.069f,64400,62400,15,-12);
        // Use the aircraft's native mutually exclusive renderer sets. The moving
        // needles, pages and controls are shared across both views.
        var interior=ArtOn(cock,"PilotPanel");
        interior.enabled=false;
        var shell=draws["Nose"];
        var exterior=shell.GetComponentsInChildren<MeshRenderer>(true);
        using(var view=new Edit(ac)){
            view.A("cockpitRenderers",interior);
            view.A("exteriorRenderers",exterior);
        }
        using(var zone=new Edit(zones["Nose"])){
            zone.A("damageMaterial.renderers",shell,interior);
        }
        Tie("Nose","Keel",new V(0,-.461f,1.224f),12800,9900);
        Zone("Gimbal",nose,cock,new V(0,-.714f,1.84f),14,.016f,6200,4150,7,0);
        ball=ArtOn(draws["Gimbal"].transform,"OpticalBall").transform;
        Zone("Engine",engine,root,new V(0,.251f,-.907f),135,.039f,56700,51400,18,-27);
        var cowl=Section("Cowl",root,new V(0,1.121f,-.541f));
        Zone("Cowl",cowl,root,cowl.position,14,.014f,9800,8200,9,-4);
        Zone("Mast",mast,root,new V(0,1.39f,0),92,.021f,64900,53800,9,-24);
        var saddle=Section("Saddle",root,new V(0,.651f,-1.278f));
        Zone("Saddle",saddle,root,new V(0,.68f,-1.437f),19,.016f,17300,13900,12,-16);
        Tie("Saddle","Engine",new V(0,.382f,-1.35f),8700,9400);
        Tie("Cowl","Saddle",new V(0,.932f,-1.084f),3600,3300);
        SetWorld(tail,saddle,new V(0,.573f,-2.57f));
        // Moving the origin of the tube must not change the tail gearbox station.
        fin.position=new V(0,.42f,-5.05f);
        Zone("Boom",tail,saddle,new V(0,.522f,-3.829f),22,.02f,16100,14200,10,-12);
        Zone("Fin",fin,tail,new V(0,.851f,-5.025f),9,.014f,7550,6790,8,-10,.315f);
        var norm=At(fin,"Fin lift",fin.position);norm.rotation=Q.Euler(0,0,90);
        Set(zones["Fin"],"liftNormal",norm);
        var heel=Section("Heel",fin,new V(0,-.099f,-4.818f));
        Zone("Heel",heel,fin,heel.position,3,.005f,3190,2810,6,-5,.125f);
        var norm2=At(heel,"Ventral fin lift",heel.position);norm2.rotation=Q.Euler(0,0,90);
        Set(zones["Heel"],"liftNormal",norm2);
        Zone("TailDrive",fan,fin,fan.position,9,.012f,6700,6100,5,-4);
        for(int i=0;i<2;i++){
            int k=i==0?-1:1;var side=i==0?"L":"R";var skid=T("shoulder_"+side);
            var post=Section("Post"+side,root,new V(k*.689f,.14f,.682f));
            Zone("Post"+side,post,root,post.position,10,.0105f,8100,6100,9,-6);
            Tie("Post"+side,"Keel",new V(k*.646f,-.329f,.908f),6200,4700);
            var arch=Section("Bow"+side,cock,new V(k*.479f,.173f,1.548f));
            Zone("Bow"+side,arch,cock,arch.position,12,.011f,4700,4650,6,-3);
            Tie("Bow"+side,"Cabin",new V(k*.391f,.867f,.394f),3300,2690);
            ArtOn(arch,"Canopy"+side);
            var cover=Section("Cover"+side,engine,new V(k*.456f,.026f,-1.072f));
            Zone("Cover"+side,cover,engine,cover.position,13,.009f,6400,5420,8,-6);
            Tie("Cover"+side,"Saddle",new V(k*.31f,.583f,-.975f),3650,3110);
            // A firmer touchdown can load just one leg. Raise the joint
            // limits together without changing the skid's damage thresholds.
            const float skidJointStrength=1.15f;
            Zone("Skid"+side,skid,root,new V(k*.783f,-.955f,.271f),23,.032f,
                 23730*skidJointStrength,18480*skidJointStrength,17,-18);
            ArtOn(draws["Skid"+side].transform,"Struts"+side);
            var p=T("wing_"+side);
            Zone("Pylon"+side,p,root,new V(k*1.037f,-.351f,.052f),31,.018f,29500,21100,8,-11,.044f);
            var stab=T("elevator_"+side);
            Zone("Tailplane"+(-k),stab,fin,new V(k*.529f,1.656f,-5.263f),3.5f,.008f,2550,1830,6,0,.21f);
        }
        ArrayAndOptics();
        var tank=root.GetComponent<FuelTank>();
        Set(tank,"fuelCapacity",206f,"fuelMass",206f,"leakThreshold",64,"fireIntensity",.53f,"maxLeakRate",11f,"part",cabin);
        Defences();
        var rg=root.GetComponent<Rigidbody>();rg.mass=zones.Values.Sum(p=>p.mass);
        rg.centerOfMass=new V(0,.02f,0);
        Debug.Log($"LB_FRAME {zones.Count} parts, {rg.mass} kg");
    }
}
