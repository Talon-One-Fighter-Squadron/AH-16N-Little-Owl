using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using Obj=UnityEngine.Object;

public static partial class LB {
    static void Propulsion(){
        var turbine=engine.GetComponent<TurbineEngine>();
        var tx=root.GetComponent<Transmission>();var battery=root.GetComponent<PowerSupply>();
        using(var e=new Edit(tx)){e.A("powerSources",engine.gameObject);e.Vals("governorSmoothing",0.185f);}
        using(var e=new Edit(battery)){
            e.A("powerSources",engine.gameObject);
            e.Vals("maxCharge",245,"maxPower",55,"chargePerRPM",.003f);
        }
        using(var e=new Edit(turbine)){
            e.A("criticalParts",zones["Engine"]);
            e.Vals("maxPower",510000f,"spoolUpTime",2.65f,"startupTime",10.5f,
                "maxFuelConsumption",.045f,"IRMin",.56f,"IRMax",1.39f,"pitch",.55f,"volume",.39f,
                "criticalDamageThreshold",45,"failureMessage","ENGINE FAILURE","failureMessageAudio",null);
        }
        // Local Z is radial, Y is the mast axis. Preserve the native blade integrator,
        // collision probes, aeroelastic pitch/flap and progressive span failure.
        var hubArt=parts["Head"]; Draw(head.gameObject,hubArt.mesh,hubArt.mats);
        var blades=new SwashRotor[6];const float rootRadius=.356f,span=3.794f;
        for(int k=0;k<blades.Length;k++){
            var hinge=k==0?T("hinge1"):Obj.Instantiate(T("hinge1"),head);
            var yaw=Q.Euler(0,-101-k*60,0);
            Local(hinge,head,yaw*V.forward*rootRadius,yaw);
            hinge.name="Hinge "+(k+1);
            var blade=hinge.GetComponentInChildren<SwashRotor>(true);
            blades[k]=blade;blade.name="Blade "+(k+1);Local(blade.transform,hinge,V.zero);
            var col=blade.GetComponent<BoxCollider>();col.center=new V(0,-.008f,1.903f);col.size=new V(.173f,.043f,3.762f);
            var tip=blade.transform.Find("rotorTip");
            Local(tip,blade.transform,new V(0,0,span),Q.Euler(0,90,0));
            using(var ed=new Edit(blade)){
                ed.Vals("aircraft",ac,"hinge",hinge,"tip",tip,"stiffnessMultiplier",1,"armorProperties.pierceArmor",14,
                    "armorProperties.blastArmor",31,"armorProperties.pierceTolerance",2,"armorProperties.blastTolerance",2);
                var parent=blade.transform;
                for(int s=0;s<5;s++){
                    string path="segments["+s+"].";var tr=parent.Find("segment"+(s+1));
                    Local(tr,parent,new V(0,0,s==0?0:span/5));
                    var art=parts["Segment"+(s+1)];var fast=parts["Sweep"+(s+1)];
                    var r=Draw(tr.gameObject,art.mesh,art.mats);
                    ed.Vals(path+"transform",tr,path+"meshFilter",tr.GetComponent<MeshFilter>(),path+"meshRenderer",r,
                        path+"slowMaterial",art.mats[0],path+"slowMesh",art.mesh,path+"fastMaterial",fast.mats[0],path+"fastMesh",fast.mesh);
                    parent=tr;
                }
            }
        }
        // Keep blade pitch in the usable part of the stock lift curve when the pilot
        // adds collective and cyclic at the same time. Retain shaft load and stall.
        using(var e=new Edit(shaft)){
            e.A("rotors",blades);
            e.Vals("aircraft",ac,"hubRotator",head,"unitPart",zones["Mast"],"bladeLength",span,"bladeMass",20.5f,
                "hubRadius",rootRadius,"flapSpringUp",7800f,"flapSpringDown",7850f,"flapDamp",3850f,
                "nominalRPM",492,"torqueLimit",12240,"shaftFriction",543f,"nominalPower",423000f,
                "liftNumber",0.0101f,"dragBase",0.00081f,"dragExponent",0.064f,"washout",3.35f,"stallAngle",14.45f,
                "cyclicTravel",8.9f,"collectiveTravel",8.14f,"collectiveMin",0,"phaseLag",-38f,
                "frameSamples",4,"radialSamples",3,"maxInputRate",4.32f,"VRSStrength",17,"VRSThreshold",4.5f,
                "volume",.7f,"pitch",.94f,"detachOnEject",false);
        }
        var trTail=T("tailRotorBlades");trTail.rotation=Q.AngleAxis(8.5f,V.forward)*Q.Euler(0,-90,0);
        var ta=parts["TailRotor"];var tb=parts["TailSweep"];
        var tailRenderer=Draw(trTail.gameObject,ta.mesh,ta.mats);
        var tailRotor=fan.GetComponent<DuctedFan>();
        using(var e=new Edit(tailRotor)){
            e.A("criticalParts",zones["TailDrive"],zones["Fin"],zones["Boom"],zones["Saddle"]);
            e.Vals("unitPart",zones["TailDrive"],"transmission",tx,"rotorShaft",shaft,"rotator",trTail,
                "thrustVector",T("tailRotorThrustVector"),"meshFilter",trTail.GetComponent<MeshFilter>(),"meshRenderer",tailRenderer,
                "slowMesh",ta.mesh,"slowMaterial",ta.mats[0],"fastMesh",tb.mesh,"fastMaterial",tb.mats[0],
                "yawCoef",2080f,"spoolRate",590,"maxRPM",3000,"gearing",6.18f,"nominalPower",83000,
                "area",2.281f,"bladeDrag",.35f,"rpmThreshold",1220f,"criticalDamageThreshold",42);
        }
        var filter=cock.GetComponent<HeloControlsFilter>();
        // Increase commanded bank rate while relaxing automatic roll correction.
        // The slower swash input ramp softens reversals and the pilot can
        // still trade speed for lift. Power, inertia and stall limits stay intact.
        Set(filter,"tailRotorDist",5.077f,"heloFlyByWire.maxAngularVel",new V(1.045f,1.27f,1.615f),
            "heloFlyByWire.directControlFactor",new V(0.595f,0.598f,0.59f),
            "heloFlyByWire.pFactor",new V(2.94f,1.74f,2.55f),
            "heloFlyByWire.dFactor",new V(0.052f,0.605f,0.047f),"autoHover.hoverBaseThrottle",0.345f,
            "autoHover.maxSpeed",17f,"heloFlyByWire.gLimit",3.15f,
            "heloFlyByWire.yawWeathervaneStrength",0.33f,
            "heloFlyByWire.yawWeathervaneMinSpeed",29,"heloFlyByWire.yawWeathervaneMaxSpeed",54);
        Set(cock.GetComponent<AutopilotHelo>(),"hoverController.hoverThrottle",0.345f);
    }
    static void Skids() {
        // Four spring/damper contacts on the actual cross-tube footprints.
        // Gear folding is suppressed in the companion solely for these four named skids.
        var template=T("attackHelo1_gear");
        foreach(var comp in template.GetComponents<Component>())if(comp&&comp.GetType().Name=="RigBuilder")Obj.DestroyImmediate(comp);
        Strip<Animator>(template.gameObject);
        foreach(var child in template.Cast<Transform>().ToArray()){
            if(child.name=="hub_L"||child.name=="bumpstop_L")continue;
            Obj.DestroyImmediate(child.gameObject);
        }
        foreach(var item in template.GetComponentsInChildren<Transform>(true)){
            StripVisual(item);
            if(item!=template)foreach(var c in item.GetComponents<Collider>())Obj.DestroyImmediate(c);
        }
        foreach(var tr in template.GetComponentsInChildren<Transform>(true))
            if(tr&&tr.name.IndexOf("chock",StringComparison.OrdinalIgnoreCase)>=0)Obj.DestroyImmediate(tr.gameObject);
        for(int j=0;j<4;j++){
            string side=j<2?"L":"R";var skid=zones["Skid"+side];
            float x=(j<2?-1:1)*.924f;float z=j%2==0?1.023f:-.51f;
            string id="Keel "+side+(j%2==0?" forward":" aft");
            var pivot=At(skid.transform,id,new V(x,-.97f-shoeExtension,z));
            var gear=Obj.Instantiate(template,pivot);gear.name="Fixed skid "+j;
            Local(gear,pivot,V.zero);
            var cast=gear.Find("bumpstop_L");var axle=gear.Find("hub_L");
            // Start the native suspension line inside the welded shoe. A line
            // starting above it hits its own damage hull even in free flight.
            // Stiffer rear legs support the bench load. The wear strips follow
            // these two contact points per rail, including dynamic squat.
            Local(cast,gear,new V(0,-.13f,0));Local(axle,gear,new V(0,-.26f,0));
            var wheel=axle.GetComponentInChildren<ParticleSystem>(true);Assert(wheel,"Skid contact particle source");
            Local(wheel.transform,axle,V.zero);
            var col=gear.GetComponent<BoxCollider>();col.center=new V((j<2?1:-1)*.007f,-.198f,0);col.size=new V(.036f,.038f,.176f);
            // The stock gear must keep its two live audio references for the
            // contact solver. Wheel loops must never play through a skid.
            foreach(var sound in gear.GetComponentsInChildren<AudioSource>(true))sound.mute=true;
            var g=gear.GetComponent<LandingGear>();
            using(var e=new Edit(g)){
                e.N("gearDoors",0);e.N("movingParts",0);e.N("joints",0);
                e.Vals("attachedPart",skid,"aircraft",ac,"bumpStop",cast.gameObject,"castPoint",cast,"gearHinge",pivot,
                    "axle",axle,"unsprung",axle.gameObject,"gearCollider",col,"extendedDrag",.010f,
                    // Allow the last 6 mm of landing compliance up to the
                    // animated rail limit, still within both contact travels.
                    "suspensionTravel",j%2==0?.1505f:.171f,"maxCompression",.145f,
                    "springRate",j%2==0?124000:175000,"dampingRate",j%2==0?5770:7540,
                    "wheelRadius",.042f,"frictionCoef",.73f,"rollingResistance",.38f,"braked",true,"steering",false,
                    "mass",2.5f,"foldDegrees",.5f,"foldSpeed",15,"foldSound",null,"foldVolume",0f,
                    "hingeBaseAngles",V.zero,"hingeFoldMotion",V.zero,"dust",wheel);
                e.A("wheels",wheel.transform);
            }
        }
        Obj.DestroyImmediate(template.gameObject);
    }
    static void Instruments(){
        // Native flight instruments and sight are driven by the player's actual cockpit and camera.
        var target=nose.GetComponent<TargetCam>();
        var fo=At(nose,"Day and thermal",new V(.027f,-.788f,1.955f));
        var rear=At(nose,"Rear view",new V(0,-.841f,-1.852f));rear.rotation=Q.Euler(0,180,0);
        var down=At(nadir,"Landing view",nadir.position+V.down*.004f);down.rotation=Q.Euler(90,0,0);
        ArtOn(cock,"Tactical");
        // Never bind the generic off-screen camera sheet to a physical MFD,
        // including the frames before the cabin has power and sight failures.
        var tac=New(cock,"Sight interface").AddComponent<MeshRenderer>();
        tac.enabled=false;tac.sharedMaterial=Ref<Material>("tacScreenDisplay","Material","mat");
        var pfd=ArtOn(cock,"PFD");var sys=ArtOn(cock,"PowerPage");var comm=ArtOn(root,"RadioLED");
        ArtOn(cock,"HoverPage");
        for(int j=0;j<6;j++)ArtOn(cock,"Pointer"+j);
        Set(target,"currentMount",fo,"camMountForward",fo,"camMountRear",rear,"camMountLanding",down,"landingCamFoV",85f,"targetScreenRenderer",tac,"attachedPart",zones["Gimbal"]);
        Set(nose.GetComponent<LaserDesignator>(),"maxTargets",2,"range",9800f);
        using(var e=new Edit(cock.GetComponent<Cockpit>())){
            e.A("engineSources",engine.gameObject);e.N("joysticks",2);e.N("throttles",2);e.Vals("tacScreenRender",tac);
            for(int j=0;j<2;j++){
                var suffix=j==0?"L":"R";
                var stick=ArtOn(root,"Cyclic"+suffix);var pow=ArtOn(root,"Collective"+suffix);
                ArtOn(cock,"Pedal"+suffix+"A");ArtOn(cock,"Pedal"+suffix+"B");
                e.Vals($"joysticks[{j}].transform",stick.transform,$"joysticks[{j}].range",10,
                    $"throttles[{j}].transform",pow.transform,$"throttles[{j}].rotation",true,
                    $"throttles[{j}].motion",false,$"throttles[{j}].range",-13);
            }
        }
        var warning=ArtOn(cock,"Annunciator_WARN");var caution=ArtOn(cock,"Annunciator_CAUT");
        using(var e=new Edit(ac.cockpitWarningLights)){
            e.A("lightRenderers",warning);e.Vals("terrainWarningRenderer",caution,"aircraft",ac);
        }
        warning.sharedMaterial=mats["Port"];caution.sharedMaterial=mats["Lamp"];
        foreach(var k in new[]{"LOW_RPM","FIRE","CHIP","FUEL_LOW"})ArtOn(cock,"Annunciator_"+k);
        // Keep the game's required component, with no exterior emitters or light objects.
        using(var e=new Edit(root.GetComponent<NavLights>()))e.N("navLights",0);
    }
    public static void SystemsTest(){
        FrameTest();Propulsion();Skids();Instruments();Debug.Log("LB_SYSTEMS_OK");
    }
}
