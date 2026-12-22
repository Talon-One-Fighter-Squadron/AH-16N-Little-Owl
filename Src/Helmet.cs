using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static AH16N.Instrument;
using U=UnityEngine.Object;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace AH16N {
    internal sealed partial class FlightDeck {
        // The cameras have fixed boresights. Their locations are supplied by
        // Blender for the actual part mesh and stay with that part on impact.
        sealed class Aperture {
            internal Transform mount;
            internal UnitPart owner;
            internal Camera camera;
            internal RenderTexture frame;
            internal float sampled=-100;
            internal bool usable=>mount&&owner&&owner.hitPoints>0&&!owner.IsDetached();
        }
        static readonly string[] station={"Fore","L1","R1","L2","R2","Below"};
        static readonly int[] images={Shader.PropertyToID("_A"),Shader.PropertyToID("_B"),Shader.PropertyToID("_C"),
            Shader.PropertyToID("_D"),Shader.PropertyToID("_E"),Shader.PropertyToID("_F")};
        readonly Aperture[] lenses=new Aperture[6];
        readonly Matrix4x4[] viewProjection=new Matrix4x4[6];
        readonly Vector4[] apertureAxes=new Vector4[6];
        MeshRenderer mountGlass,visorScreen;
        Camera eye;
        Mesh visorMesh;
        Material visorPass;
        Instrument ribbon;
        bool visorRequested,visorLive,badVisor,hooked;
        float ramp,lastStrip,skinTime;
        int stripMode;
        string stripAltitude;
        float OpticalMix=>Mathf.SmoothStep(0,1,ramp);
        int cycle;
        AeroPart leftShoe,rightShoe;
        static readonly System.Reflection.FieldInfo tube=HarmonyLib.AccessTools.Field(typeof(NightVision),"postProcessing");
        bool goggles;
        static bool UsingGoggles(){
            var device=NightVision.i;
            return device&&tube?.GetValue(device) is Volume v&&v&&v.isActiveAndEnabled&&v.weight>.01f;
        }
        void FindHelmet(){
            mountGlass=Surface("Visor");
            portShoe=new TraceRail(Surface("SkidL"));
            starboardShoe=new TraceRail(Surface("SkidR"));
            foreach(var t in a.GetComponentsInChildren<Transform>(true)){
                string label=t.name;
                if(label=="SkidL")leftShoe=t.GetComponent<AeroPart>();
                if(label=="SkidR")rightShoe=t.GetComponent<AeroPart>();
                if(!label.StartsWith("DAS ",StringComparison.Ordinal))continue;
                int k=Array.IndexOf(station,label.Substring(4));
                if(k>=0){
                    lenses[k]=new Aperture{mount=t,owner=t.GetComponentInParent<UnitPart>()};
                    apertureAxes[k]=a.transform.InverseTransformDirection(t.forward);
                }
            }
            badVisor=!mountGlass||!mountGlass.sharedMaterial||!mountGlass.sharedMaterial.shader.isSupported||mountGlass.sharedMaterial.passCount<3||Array.Exists(lenses,b=>b==null);
            if(badVisor)LittleOwl.Log.LogWarning("Check the AH-16N blueprint and plugin versions. No helmet camera rig was found.");
        }
        bool CanSee(CameraStateManager state){
            return a&&a.rb&&a.Player!=null&&a.LocalSim&&GameManager.IsLocalAircraft(a)&&a.Ignition&&!a.disabled&&!a.HasEjected()
                &&(!power||power.GetCharge()>.002f)&&state&&state.mainCamera&&state.followingUnit==a
                &&CameraStateManager.cameraMode==CameraMode.cockpit;
        }
        void PressHelmet(){
            if(badVisor||!GameManager.flightControlsEnabled||!CanSee(CameraStateManager.i)||Time.timeScale<.01f)return;
            visorRequested=!visorRequested;
        }
        void HandleHelmet(){
            if(badVisor)return;
            try{
                if(!visorRequested&&!visorLive&&(!a.LocalSim||a.Player==null))return;
                var state=CameraStateManager.i;
                if(!CanSee(state)){
                    if(visorLive||visorRequested)StopHelmet();
                    return;
                }
                if(GameManager.flightControlsEnabled&&LittleOwl.visorAction>=0&&
                    GameManager.playerInput!=null&&GameManager.playerInput.GetButtonDown(LittleOwl.visorAction))PressHelmet();
                if(!visorRequested&&!visorLive)return;
                if(!visorLive)StartHelmet(state);
                if(!visorLive)return;
                if(eye!=state.mainCamera){StopHelmet();return;}
                ramp=Mathf.MoveTowards(ramp,visorRequested?1f:0f,Mathf.Min(.06f,Time.unscaledDeltaTime)*(visorRequested?6.25f:8f));
                if(!visorRequested&&ramp<=0f){StopHelmet();return;}
                goggles=UsingGoggles();
                if(Time.unscaledTime>=skinTime)RememberSurfaces();
                RefreshLens();
            }catch(Exception ex){AbortHelmet(ex);}
        }
        void StartHelmet(CameraStateManager state){
            eye=state.mainCamera;
            if(!visorPass){
                visorPass=new Material(mountGlass.sharedMaterial){name="AH-16N pilot visor",hideFlags=HideFlags.DontSave};
                var go=new GameObject("Cockpit IR composite"){hideFlags=HideFlags.DontSave,layer=0};
                go.transform.SetParent(a.transform,false);
                visorMesh=new Mesh{name="AH16N lens triangle",hideFlags=HideFlags.DontSave};
                visorMesh.vertices=new[]{V.zero,V.right,V.up};
                visorMesh.triangles=new[]{0,1,2};
                visorMesh.bounds=new Bounds(V.zero,V.one*10);
                go.AddComponent<MeshFilter>().sharedMesh=visorMesh;
                visorScreen=go.AddComponent<MeshRenderer>();visorScreen.enabled=false;
                visorScreen.shadowCastingMode=ShadowCastingMode.Off;visorScreen.receiveShadows=false;
                visorScreen.allowOcclusionWhenDynamic=false;visorScreen.sharedMaterial=visorPass;
                ribbon=new Instrument(null,548,82);visorPass.SetTexture("_Rail",ribbon.Texture);
                for(int j=0;j<6;j++)CreateLens(j);
            }
            for(int j=0;j<6;j++){
                var l=lenses[j];
                l.sampled=-100;
                if(l.camera)l.camera.depth=eye.depth-16-j;
                viewProjection[j]=Matrix4x4.zero;
            }
            EnableEyeSampling();
            RememberSurfaces();
            if(!hooked){
                RenderPipelineManager.beginCameraRendering+=BeginHelmet;
                RenderPipelineManager.endCameraRendering+=EndHelmet;
                hooked=true;
            }
            ramp=0;lastStrip=0;stripMode=-1;cycle=5;
            visorLive=true;
        }
        void CreateLens(int j){
            var l=lenses[j];
            if(!l.usable){visorPass.SetTexture(images[j],Texture2D.blackTexture);return;}
            var go=new GameObject("LB IR "+station[j]){hideFlags=HideFlags.DontSave};
            // The camera is owned by the flight deck. It cannot be orphaned on a released part.
            go.transform.SetParent(a.transform,false);
            var c=l.camera=go.AddComponent<Camera>();c.enabled=false;
            int size=j==5?512:384;
            l.frame=new RenderTexture(size,size,16,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB){
                name="AH16N IR "+station[j],wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear,
                antiAliasing=1,useMipMap=false,autoGenerateMips=false,hideFlags=HideFlags.DontSave};
            if(!l.frame.Create())throw new InvalidOperationException("No camera texture");
            c.targetTexture=l.frame;c.fieldOfView=j==5?134:128;
            c.nearClipPlane=.037f;c.farClipPlane=680;c.aspect=1;
            c.allowHDR=false;c.allowMSAA=false;c.useOcclusionCulling=false;
            c.backgroundColor=eye.backgroundColor;c.clearFlags=CameraClearFlags.SolidColor;
            c.cullingMask=eye.cullingMask&~((1<<5)|(1<<7)|(1<<8)|(1<<9)|(1<<10)|(1<<12)|(1<<19));
            var data=c.GetUniversalAdditionalCameraData();
            data.renderPostProcessing=false;data.renderShadows=false;data.volumeLayerMask=0;
            data.requiresColorTexture=false;data.requiresDepthTexture=false;
            visorPass.SetTexture(images[j],l.frame);
        }
        void RefreshLens(){
            // Refresh the camera that best balances staleness with head direction.
            // Six renders per frame would unnecessarily multiply submission cost.
            float best=-1,now=Time.unscaledTime;
            int pick=-1,active=0,usableMask=0;
            var forward=eye.transform.forward;
            for(int ix=0;ix<6;ix++){
                int i=(cycle+ix)%6;var l=lenses[i];
                if(!l.usable)continue;
                usableMask|=1<<i;
                if(!l.camera)continue;
                active++;
                float heading=Mathf.Clamp01((V.Dot(l.mount.forward,forward)+.7f)/1.7f);
                float score=(.35f+heading)*(now-l.sampled);
                if(score>best){best=score;pick=i;}
            }
            if(active==0){StopHelmet();return;}
            for(int i=0;i<6;i++){
                var c=lenses[i].camera;
                if(i!=pick&&c&&c.enabled)c.enabled=false;
            }
            var target=lenses[pick];cycle=(pick+1)%6;
            target.camera.transform.SetPositionAndRotation(target.mount.position,target.mount.rotation);
            if(!target.camera.enabled)target.camera.enabled=true;
            if(now>lastStrip){
                lastStrip=now+.063f;
                bool imp=PlayerSettings.unitSystem==PlayerSettings.UnitSystem.Imperial;
                float z=Mathf.Max(0,a.radarAlt)*(imp?3.28084f:1);
                string altitude=z.ToString(z<10?"0.0":"0")+(imp?" FT":" M");
                // The IR feeds remain live. Reuse only identical legend pixels.
                int mode=usableMask|(goggles?64:0)|(active==6?128:0);
                if(mode==stripMode&&altitude==stripAltitude)return;
                ribbon.Rect(0,0,548,82,new Color32(3,10,14,181));
                ribbon.Rect(0,0,6,82,active==6?ice:amber);
                ribbon.Text(26,9,goggles?"DAS  NV":"DAS  IR",white,31);
                for(int i=0;i<6;i++)ribbon.Rect(27+27*i,56,21,7,(usableMask&(1<<i))!=0?ice:amber);
                ribbon.Mid(259,23,"AGL",ice,28);
                ribbon.Right(526,19,altitude,white,37);
                ribbon.Flush();
                stripMode=mode;stripAltitude=altitude;
            }
        }
        void AbortHelmet(Exception e){
            if(!badVisor)LittleOwl.Log.LogWarning("Helmet view unavailable, restoring normal sight. "+e);
            badVisor=true;StopHelmet();
        }
        void StopHelmet(){
            visorRequested=visorLive=false;
            if(hooked){
                RenderPipelineManager.beginCameraRendering-=BeginHelmet;
                RenderPipelineManager.endCameraRendering-=EndHelmet;
                hooked=false;
            }
            RestoreFrame();RestoreEyeSampling();
            if(visorScreen)visorScreen.enabled=false;
            foreach(var l in lenses)if(l!=null&&l.camera)l.camera.enabled=false;
            eye=null;
        }
        void ReleaseHelmet(){
            StopHelmet();
            foreach(var l in lenses)if(l!=null){
                if(l.camera){l.camera.targetTexture=null;U.Destroy(l.camera.gameObject);}
                if(l.frame){l.frame.Release();U.Destroy(l.frame);}
            }
            ribbon?.Dispose();
            if(visorScreen)U.Destroy(visorScreen.gameObject);
            if(visorMesh)U.Destroy(visorMesh);
            if(visorPass)U.Destroy(visorPass);
        }
    }
}
