using System;
using System.IO;
using System.Linq;
using System.Globalization;
using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

public static partial class LB {
    // The radome is mounted on the non-rotating mast. Radome, rotating
    // head, rotor drive and optical turret have independent damage paths.
    static Transform nadir;
    static void ArrayAndOptics(){
        var hub=new V(0,1.767f,0);
        var cap=Section("Radome",mast,hub);
        var part=Zone("Radome",cap,mast,hub,9,.0085f,5100,3400,7,-22);
        Set(part,"armorProperties.pierceArmor",5,"armorProperties.blastArmor",9,
            "armorProperties.pierceTolerance",1,"armorProperties.blastTolerance",2,
            "joints[0].anchor",At(cap,"Array mount",new V(0,1.632f,0)));
        using(var ed=new Edit(part))ed.N("disintegrationEffects",0);
        var beam=At(cap,"Array scan",hub);
        var sensor=cap.gameObject.AddComponent<Radar>();
        using(var e=new Edit(sensor)){
            e.N("rotators",0);
            e.Vals("attachedUnit",ac,"scanner",beam,"part",part,"checkInterval",2.25f,
                "alertCheckInterval",2.25f,"visualRange",0,"magnification",0,"maxSpeed",0,
                "shared",false,"activated",false,"jamTolerance",.45f,"radarCone",60f,
                "powerDraw",1.2f,"RadarParameters.maxRange",8000f,
                "RadarParameters.maxSignal",4f,"RadarParameters.minSignal",.5f,
                "RadarParameters.clutterFactor",.24f,"RadarParameters.dopplerFactor",.1f);
        }
        Set(ac,"radar",sensor);
        var blend=UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>(folder+"Finish/Visor.shader");
        if(blend)foreach(var msg in UnityEditor.ShaderUtil.GetShaderMessages(blend))Debug.Log("VISOR_SHADER "+msg.line+" "+msg.message);
        Assert(blend&&!UnityEditor.ShaderUtil.ShaderHasError(blend),"visor program");
        var visor=New(cock,"LB_Visor").AddComponent<MeshRenderer>();
        visor.enabled=false;visor.sharedMaterial=Put(new Material(blend),"Finish","Helmet fusion","mat");
        nadir=null;
        var names=new System.Collections.Generic.HashSet<string>();
        foreach(var line in File.ReadAllLines(files+"/Baked/Sensors.tsv")){
            var f=line.Split('\t');
            Assert(f.Length==8 && names.Add(f[0]) && zones.ContainsKey(f[1]),"invalid sensor axis "+line);
            float F(int i)=>float.Parse(f[i],CultureInfo.InvariantCulture);
            var place=new V(F(2),F(3),F(4));
            var axis=new V(F(5),F(6),F(7));
            var mount=At(zones[f[1]].transform,"DAS "+f[0],place);
            mount.rotation=Q.LookRotation(axis,f[0]=="Below"?V.forward:V.up);
            if(f[0]=="Below")nadir=mount;
        }
        Assert(nadir&&names.SetEquals(new[]{"Fore","L1","L2","R1","R2","Below"}),"six mounted apertures required");
    }
}
