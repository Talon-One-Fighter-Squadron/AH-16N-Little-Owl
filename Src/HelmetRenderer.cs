using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using V=UnityEngine.Vector3;

namespace AH16N {
    internal sealed partial class FlightDeck {
        // Per-camera visibility, with exact restoration. Physics, external views
        // and the weapons cameras keep their own objects and culling settings.
        struct Cover {
            public Renderer item;
            public UnitPart parent;
            public GameObject go;
            public Transform surface,owner;
            public bool relayer;
            public int layer;
            public ShadowCastingMode mode;
            public bool forced;
        }
        readonly List<Cover> bodyItems=new List<Cover>(215),altered=new List<Cover>(215);
        readonly List<Renderer> scratch=new List<Renderer>(210);
        readonly HashSet<Renderer> seen=new HashSet<Renderer>();
        UniversalAdditionalCameraData eyeData;
        CameraOverrideOption oldColour,oldDepth;
        Camera inProgress;
        void EnableEyeSampling(){
            eyeData=eye.GetUniversalAdditionalCameraData();
            oldColour=eyeData.requiresColorOption;oldDepth=eyeData.requiresDepthOption;
            eyeData.requiresColorOption=CameraOverrideOption.On;
            eyeData.requiresDepthOption=CameraOverrideOption.On;
        }
        void RestoreEyeSampling(){
            if(!eyeData)return;
            eyeData.requiresColorOption=oldColour;
            eyeData.requiresDepthOption=oldDepth;
            eyeData=null;
        }
        void RememberSurfaces(){
            bodyItems.Clear();seen.Clear();
            foreach(var part in a.partLookup){
                if(!part||part.IsDetached())continue;
                part.GetComponentsInChildren(true,scratch);
                foreach(var r in scratch){
                    if(!r||(!(r is MeshRenderer)&&!(r is SkinnedMeshRenderer))||r==visorScreen||r==mountGlass||!seen.Add(r))continue;
                    var go=r.gameObject;
                    int layer=go.layer;
                    if(layer!=0&&layer!=3&&layer!=14&&layer!=15)continue;
                    string label=r.name;
                    if(label=="Sight interface"||label=="LB_GauFlash")continue;
                    var owner=r.GetComponentInParent<UnitPart>();
                    if(!owner||owner.parentUnit!=a)continue;
                    // A component keeps its GameObject and Transform. Its
                    // actual hierarchy and attachment are checked every pass.
                    bodyItems.Add(new Cover{item=r,parent=owner,go=go,surface=r.transform,owner=owner.transform});
                }
            }
            scratch.Clear();skinTime=Time.unscaledTime+.65f;
        }
        void RestoreFrame(){
            if(visorScreen)visorScreen.enabled=false;
            for(int i=altered.Count-1;i>=0;i--){
                var part=altered[i];var r=part.item;
                if(!r)continue;
                if(part.relayer)part.go.layer=part.layer;
                else if(part.forced)r.forceRenderingOff=false;
                else r.shadowCastingMode=part.mode;
            }
            altered.Clear();inProgress=null;
        }
        int IRSlot(Camera cam){
            for(int i=0;i<6;i++)if(lenses[i].camera==cam)return i;
            return -1;
        }
        void BeginHelmet(ScriptableRenderContext context,Camera cam){
            if(!visorLive||!cam)return;
            try{
                var manager=CameraStateManager.i;
                bool main=cam==eye;
                bool feed=IRSlot(cam)>=0;
                bool cabin=manager&&cam==manager.cockpitCamRender;
                if((!main&&!feed&&!cabin)||!CanSee(manager))return;
                if(inProgress||altered.Count!=0)RestoreFrame();
                inProgress=cam;
                for(int i=0;i<bodyItems.Count;i++){
                    var part=bodyItems[i];var r=part.item;
                    if(!r||!r.enabled)continue;
                    if(cabin){
                        part.layer=part.go.layer;
                        if(part.layer!=0&&part.layer!=15)continue;
                    }
                    if(r.forceRenderingOff||!part.parent||part.parent.IsDetached()||
                        !part.go.activeInHierarchy||!part.surface.IsChildOf(part.owner))continue;
                    // The cabin is rendered intact by the native near camera.
                    // Stock stores on the default layer join it for this pass only.
                    if(cabin){
                        part.relayer=true;
                        altered.Add(part);part.go.layer=14;
                        continue;
                    }
                    part.mode=r.shadowCastingMode;
                    if(part.mode==ShadowCastingMode.ShadowsOnly)continue;
                    part.forced=part.mode==ShadowCastingMode.Off||feed;
                    altered.Add(part);
                    if(part.forced)r.forceRenderingOff=true;
                    else r.shadowCastingMode=ShadowCastingMode.ShadowsOnly;
                }
                if(cabin)Project(cam);
                if(main&&visorScreen){
                    SetProjection(cam);
                    visorScreen.enabled=true;
                }
            }catch(Exception ex){AbortHelmet(ex);}
        }
        void EndHelmet(ScriptableRenderContext context,Camera cam){
            if(!visorLive||!cam)return;
            try{
                if(cam==inProgress)RestoreFrame();
                var ix=IRSlot(cam);
                if(ix<0)return;
                viewProjection[ix]=cam.projectionMatrix*cam.worldToCameraMatrix;
                lenses[ix].sampled=Time.unscaledTime;
            }catch(Exception ex){AbortHelmet(ex);}
        }
        float nvGain=.69f,nvOutput=.60f;
        void SetProjection(Camera cam){
            Vector4 w0=Vector4.zero,w1=Vector4.zero;
            float now=Time.unscaledTime;
            for(int k=0;k<6;k++){
                var l=lenses[k];
                bool usable=l.usable;
                float v=usable?Mathf.Clamp01(1.5f-(now-l.sampled)*4.5f):0;
                apertureAxes[k].w=usable?1:0;
                if(k<4)w0[k]=v;else w1[k-4]=v;
            }
            float day=LevelInfo.i?Mathf.InverseLerp(.012f,.43f,LevelInfo.i.GetAmbientLight()):1;
            // Let the game's goggles supply their own exposure, monochrome
            // colour response and bloom. Avoid two gain stages in series.
            float gain=goggles?nvGain:Mathf.Pow(2,Mathf.Lerp(1.42f,.32f,day));
            float on=OpticalMix;
            visorPass.SetMatrixArray("_IRVP",viewProjection);
            visorPass.SetVectorArray("_Boresight",apertureAxes);
            visorPass.SetVector("_IR",new Vector4(gain,on,goggles?nvOutput:Mathf.Lerp(.79f,1,day),day));
            w1.z=goggles?1:0;
            visorPass.SetVector("_Valid0",w0);visorPass.SetVector("_Valid1",w1);
            float left=SkidLine(cam,leftShoe,-1,"_SkidL");
            float right=SkidLine(cam,rightShoe,1,"_SkidR");
            visorPass.SetVector("_Cue",new Vector4(left,right,0,0));
        }
        float SkidLine(Camera cam,AeroPart foot,int side,string key){
            if(!Attached(foot)||a.radarAlt>40)return 0;
            int mask=PhysicsLayers.StaticsMask|PhysicsLayers.ShipsMask|PhysicsLayers.WaterMask;
            V Ground(float z){
                V start=a.transform.TransformPoint(new V(.924f*side,-.76f,z));
                if(Physics.Raycast(start,V.down,out var r,48,mask,QueryTriggerInteraction.Ignore))
                    return cam.WorldToViewportPoint(r.point);
                return V.back;
            }
            V fore=Ground(1.023f),aft=Ground(-.51f);
            if(fore.z<=.04f||aft.z<=.04f)return 0;
            visorPass.SetVector(key,new Vector4(fore.x,fore.y,aft.x,aft.y));
            return Mathf.Clamp01((40-a.radarAlt)*.077f);
        }
    }
}
