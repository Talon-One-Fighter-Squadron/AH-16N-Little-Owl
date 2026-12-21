using UnityEngine;
using UnityEditor;
using V=UnityEngine.Vector3;
public static partial class LB {
    static void HeatShimmer(){
        var nozzle=At(engine,"LB_Turbine heat",new V(0,-.132f,-1.953f));
        keep.Add(nozzle);
        nozzle.rotation=Quaternion.LookRotation(new V(0,-.06f,-1));
        var unit=nozzle.gameObject.AddComponent<ParticleSystem>();
        unit.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var m=unit.main;
        m.playOnAwake=false;m.loop=true;m.prewarm=false;m.duration=1;
        m.startSpeed=new ParticleSystem.MinMaxCurve(3.8f,5.65f);
        m.startLifetime=new ParticleSystem.MinMaxCurve(.166f,.23f);
        m.startSize=new ParticleSystem.MinMaxCurve(.31f,.416f);
        m.startRotation=new ParticleSystem.MinMaxCurve(0,Mathf.PI*2);
        m.maxParticles=24;m.gravityModifier=0;m.simulationSpace=ParticleSystemSimulationSpace.Local;
        var emission=unit.emission;emission.enabled=true;emission.rateOverTime=54;
        var shape=unit.shape;shape.enabled=true;shape.shapeType=ParticleSystemShapeType.Cone;
        shape.angle=6.8f;shape.radius=.079f;shape.radiusThickness=1;
        var size=unit.sizeOverLifetime;size.enabled=true;
        size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.72f,1,1.49f));
        var color=unit.colorOverLifetime;color.enabled=true;
        var g=new Gradient();
        g.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
            new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(.78f,.176f),new GradientAlphaKey(.29f,.59f),new GradientAlphaKey(0,1)});
        color.color=new ParticleSystem.MinMaxGradient(g);
        var mr=unit.GetComponent<ParticleSystemRenderer>();
        mr.renderMode=ParticleSystemRenderMode.Billboard;
        mr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;mr.receiveShadows=false;
        var shader=AssetDatabase.LoadAssetAtPath<Shader>(folder+"Finish/JetHeat.shader");
        Assert(shader,"Exhaust shader not found");
        mr.sharedMaterial=Put(new Material(shader),"Finish","Heat","mat");
        using(var e=new Edit(engine.GetComponent<TurbineEngine>()))e.A("heatHazeParticles",unit);
    }
}
