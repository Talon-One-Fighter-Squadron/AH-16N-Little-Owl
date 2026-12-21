using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

public static partial class LB {
    static void Defences(){
        // Reuse the game's own flare and jammer countermeasures. The editor
        // supplies one launch transform for every socket on the original mesh.
        var rows=File.ReadAllLines(files+"/Baked/Countermeasures.tsv")
            .Select(line=>line.Split('\t')).ToDictionary(f=>f[0]);
        Assert(rows.Count==26,"cassette manifest");
        Transform Place(string code,Transform parent,string name){
            var f=rows[code];
            float C(int i)=>float.Parse(f[i],CultureInfo.InvariantCulture);
            var t=At(parent,name,new V(C(1),C(2),C(3)));
            t.rotation=Q.LookRotation(new V(C(4),C(5),C(6)),V.up);
            return t;
        }
        var flares=root.GetComponent<FlareEjector>();
        using(var e=new Edit(flares)){
            e.Vals("aircraft",ac,"ammo",24,"ejectionGrouping",2,"ejectionInterval",.2f,
                "ejectionVelocity",30f,"ejectionVelocityVariance",.1f);
            e.N("ejectionPoints",24);e.N("flareDoors",2);
            for(int k=0;k<2;k++){
                string hand=k==0?"L":"R";
                var cover=zones["Cover"+hand];
                var mount=Place(hand+"hinge",cover.transform,"Shield hinge "+hand);
                var pivot=At(mount,"Ejector flap "+hand,mount.position);
                pivot.localRotation=Q.identity;
                var art=ArtOn(pivot,"Shutter"+hand).transform;
                art.rotation=Q.identity;
                string door="flareDoors["+k+"].";
                e.Vals(door+"rotator",pivot,door+"openAngle",-58,door+"openSpeed",15f,
                    door+"openTime",.34f,door+"closeSpeed",4.6f);
                for(int i=0;i<12;i++){
                    string code=hand+i.ToString("D2");
                    var point=Place(code,cover.transform,"Socket "+code);
                    var key="ejectionPoints["+(2*i+k)+"].";
                    e.Vals(key+"part",cover,key+"transform",point);
                }
            }
        }
        var jammer=root.GetComponent<RadarJammer>();
        Set(jammer,"aircraft",ac,"powerUsage",50,"capacitance",80,"extraGenPower",0,
            "jammingIntensity",8,"volumeMultiplier",.85f);
    }
}
