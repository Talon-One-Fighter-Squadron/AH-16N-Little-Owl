using System;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace AH16N {
    // Render after the game has posed the grips, blade joints and fan. No
    // separate animation clock. The center of each exposure stays on its blade.
    [DefaultExecutionOrder(940)]
    internal sealed partial class RotorVisual:MonoBehaviour {
        static readonly int Tint=Shader.PropertyToID("_BaseColor");
        sealed class Surface {
            internal MeshFilter filter;
            internal MeshRenderer renderer;
            internal Mesh solid,fast;
            internal Material paint,streak;
            internal Transform joint;
            internal Surface(object section){
                var t=section.GetType();
                object Get(string name)=>AccessTools.Field(t,name)?.GetValue(section);
                filter=Get("meshFilter") as MeshFilter;
                renderer=Get("meshRenderer") as MeshRenderer;
                solid=Get("slowMesh") as Mesh;fast=Get("fastMesh") as Mesh;
                paint=Get("slowMaterial") as Material;streak=Get("fastMaterial") as Material;
                if(!filter||!renderer||!solid||!fast||!paint||!streak)throw new MissingMemberException("Missing rotor surface");
                joint=filter.transform;
            }
            internal void Show(Mesh shape,Material finish){
                if(filter.sharedMesh!=shape)filter.sharedMesh=shape;
                if(renderer.sharedMaterial!=finish)renderer.sharedMaterial=finish;
            }
            internal void Restore(bool high){
                if(renderer&&filter)Show(high?fast:solid,high?streak:paint);
            }
        }
        // Keep the airfoil and its existing paint visible edge-on. The
        // broad sweep supplies most of the area at speed, especially at the tip.
        sealed class Finish {
            internal Material spar,wash;
            float lastAlpha=-1f,lastMix=-1f,lastLight=-1f;
            internal Finish(Surface s,Texture2D exposure){
                spar=new Material(s.paint){name="Owl • moving blade",renderQueue=3009};
                spar.SetFloat("_Surface",1);spar.SetFloat("_Blend",0);
                spar.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
                spar.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
                spar.SetFloat("_SrcBlendAlpha",1);
                spar.SetFloat("_DstBlendAlpha",(float)BlendMode.OneMinusSrcAlpha);
                spar.SetFloat("_ZWrite",0);
                spar.SetOverrideTag("RenderType","Transparent");
                spar.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                spar.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                foreach(var pass in new[]{"ShadowCaster","DepthOnly","DepthNormals","MotionVectors"})spar.SetShaderPassEnabled(pass,false);
                wash=new Material(s.streak){name="Owl • blade exposure"};
                wash.SetTexture("_BaseMap",exposure);
            }
            internal void Set(float mix,float light,float core){
                // The private materials are shared by the segments of this
                // rotor. Skip identical writes without quantizing the fade.
                float alpha=Lerp(1,core,mix);
                if(alpha!=lastAlpha){
                    spar.SetColor(Tint,new Color(1,1,1,alpha));
                    lastAlpha=alpha;
                }
                if(mix!=lastMix||light!=lastLight){
                    wash.SetColor(Tint,new Color(.145f*light,.156f*light,.172f*light,mix));
                    lastMix=mix;lastLight=light;
                }
            }
            internal void Release(){Destroy(spar);Destroy(wash);}
        }
        Aircraft craft;
        RotorShaft shaft;
        SwashRotor[] blades;
        DuctedFan fan;
        TailAssembly tail;
        Surface[,] main;
        Surface vanes;
        Finish bladePaint,fanPaint;
        Ribbon[] arms;
        Ribbon aft;
        Texture2D film;
        MeshRenderer axle;
        Mesh axleMesh;
        bool applied,initialized;

        internal static void Attach(Aircraft craft,RotorShaft shaft,SwashRotor[] blades,DuctedFan motor,TailAssembly tail){
            if(!craft||!shaft||!tail.FanDisk||!tail.Vanes[0]||GameManager.IsHeadless||
               SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null||craft.GetComponent<RotorVisual>())return;
            var driver=craft.gameObject.AddComponent<RotorVisual>();
            driver.craft=craft;driver.shaft=shaft;driver.blades=blades;
            driver.fan=motor;driver.tail=tail;
        }
        void Prepare(){
            var field=AccessTools.Field(typeof(SwashRotor),"segments");
            main=new Surface[6,5];
            for(int i=0;i<6;i++){
                var row=field?.GetValue(blades[i]) as Array;
                if(row==null||row.Length!=5)throw new MissingMemberException("Unexpected rotor layout");
                for(int j=0;j<5;j++)main[i,j]=new Surface(row.GetValue(j));
            }
            vanes=new Surface(fan);
            film=Density();
            bladePaint=new Finish(main[0,0],film);
            fanPaint=new Finish(vanes,film);
            arms=new Ribbon[6];
            for(int i=0;i<6;i++)arms[i]=new Ribbon(blades[i].transform,main[i,0].renderer,bladePaint.wash,false);
            aft=new Ribbon(tail.FanDisk,vanes.renderer,fanPaint.wash,true);
            // The original vane mesh includes the solid axle. Preserve the
            // stationary silhouette at its center while the blades fade.
            if(vanes.solid.isReadable){
                var pts=vanes.solid.vertices;var tri=vanes.solid.triangles;
                int n=0;
                bool Center(int k)=>pts[k].x*pts[k].x+pts[k].y*pts[k].y<.060f*.060f;
                for(int k=0;k<tri.Length;k+=3)if(Center(tri[k])&&Center(tri[k+1])&&Center(tri[k+2])){
                    tri[n++]=tri[k];tri[n++]=tri[k+1];tri[n++]=tri[k+2];
                }
                if(n>0){
                    axleMesh=Instantiate(vanes.solid);axleMesh.name="Owl • tail spindle";
                    axleMesh.SetTriangles(tri,0,n,0);
                    axle=Mount(tail.FanDisk,vanes.renderer,axleMesh,vanes.paint);
                }
            }
            initialized=true;
        }
        // Mathf.Max(0, NaN) still returns NaN. A failed shaft sample must
        // never reach material colours, sweep geometry or the cached arc.
        static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);
        static float VisualSpeed(float value)=>Finite(value)&&value>0f?value:0f;
        void LateUpdate(){
            try{
                if(!craft||!shaft||!fan||!tail.FanDisk||!tail.drive||!blades[0]||craft.displayDetail<=1f){
                    Restore();return;
                }
                float scale=Time.timeScale;
                float rpm=shaft.isActiveAndEnabled?VisualSpeed(shaft.GetRPM()*scale):0f;
                float rear=fan.isActiveAndEnabled?VisualSpeed(fan.GetRPM()*scale):0f;
                if(rpm<=65f&&rear<=350f){Restore();return;}
                if(!initialized){
                    Prepare();
                }
                applied=true;
                float light=LevelInfo.i?Lerp(.33f,1f,Clamp01(LevelInfo.i.GetAmbientLight()*2)):1f;
                float amount=SmoothStep(0,1,InverseLerp(65,305,rpm));
                bladePaint.Set(amount,light,Lerp(.29f,.095f,InverseLerp(280,505,rpm)));
                for(int i=0;i<6;i++){
                    var b=blades[i];
                    int count=0;
                    if(b)for(int j=0;j<5;j++){
                        var s=main[i,j];
                        // Detached segments revert to their actual paint and mesh
                        // in RotorSegment.Detach. Never reclaim them in flight.
                        if(!s.joint||!s.joint.IsChildOf(b.transform)||!s.renderer||!s.filter)break;
                        s.Show(s.solid,amount>0?bladePaint.spar:s.paint);
                        count++;
                    }
                    var arm=arms[i];
                    if(count==0||amount<=0||!b.hinge||!b.hinge.parent||!main[i,0].renderer.enabled){
                        arm.Hide();continue;
                    }
                    float reach=Min(count*.7588f,b.GetLength());
                    arm.Lift(b.transform,b.hinge.parent,reach,rpm);
                }
                vanes.solid=tail.VaneShape;vanes.fast=tail.VaneSweep;
                float mix=SmoothStep(0,1,InverseLerp(350,1470,rear));
                fanPaint.Set(mix,light,Lerp(.2f,.061f,InverseLerp(1220,2900,rear)));
                vanes.Show(vanes.solid,mix>0?fanPaint.spar:vanes.paint);
                bool turning=mix>0&&vanes.renderer.enabled;
                if(axle)axle.enabled=turning;
                if(turning)aft.Fan(tail.Vanes,rear);
                else aft.Hide();
            }catch(Exception ex){
                LittleOwl.Log.LogWarning("Using native rotor rendering. "+ex.Message);
                enabled=false;
            }
        }
        void Restore(){
            if(!applied)return;
            applied=false;
            bool high=shaft&&shaft.isActiveAndEnabled&&VisualSpeed(shaft.GetRPMRatio()*Time.timeScale)>.6f;
            for(int i=0;i<6;i++){
                arms[i].Hide();
                if(!blades[i])continue;
                for(int j=0;j<5;j++){
                    var s=main[i,j];
                    if(s.joint&&s.joint.IsChildOf(blades[i].transform))s.Restore(high);
                }
            }
            aft.Hide();if(axle)axle.enabled=false;
            vanes.solid=tail.VaneShape;vanes.fast=tail.VaneSweep;
            vanes.Restore(fan&&fan.isActiveAndEnabled&&VisualSpeed(fan.GetRPM()*Time.timeScale)>=1220f);
        }
        void OnDisable()=>Restore();
        void OnDestroy(){
            Restore();
            if(arms!=null)foreach(var arm in arms)arm?.Release();
            aft?.Release();
            if(axle)Destroy(axle.gameObject);
            if(axleMesh)Destroy(axleMesh);
            bladePaint?.Release();fanPaint?.Release();
            if(film)Destroy(film);
        }
    }
}
