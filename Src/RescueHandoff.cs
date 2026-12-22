using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace AH16N {
    internal sealed partial class RescuePilot {
        bool HandedOff=>Captured||p.NetworkunitState==Unit.UnitState.Returned;

        internal bool Complete(Aircraft a){
            if(!Valid||!a||a!=owner||!a.IsServer||!a.NetworkHQ||p.NetworkHQ!=a.NetworkHQ)return false;
            try{
                p.Capture(a);
            }catch(System.Exception e){
                // Capture sets its flag before invoking the reward and message
                // callbacks. Never retry a committed capture or grant a second
                // reward. A failure before commitment follows normal cancellation.
                LittleOwl.Log.LogWarning("Pilot rescue interrupted during Capture: "+e);
                if(!p||!p.IsServer||!HandedOff)return false;
                try{
                    p.NetworkunitState=Unit.UnitState.Returned;
                    p.Networkdisabled=true;
                }catch(System.Exception hook){
                    LittleOwl.Log.LogWarning("Pilot removal callback failed: "+hook);
                }finally{
                    try{FinishVisuals();}
                    finally{if(p)Object.Destroy(p.gameObject);}
                }
                return true;
            }
            if(p&&!HandedOff)return false;
            FinishVisuals();
            return true;
        }

        void FinishVisuals(){
            owned=false;
            // Destroy is deferred. Restoring opaque materials first can show
            // the last seated pose in world space even after the Owl departs.
            if(p)foreach(var r in p.GetComponentsInChildren<Renderer>(true))
                if(r)r.forceRenderingOff=true;
            ClearCabinFade();
        }

        // Only override the rescued pilot's own renderers, briefly after the
        // doorway. Native textures remain in the game and are never mutated.
        readonly Dictionary<Renderer,Material[]> cabin=new Dictionary<Renderer,Material[]>();
        readonly Dictionary<Material,Color> fades=new Dictionary<Material,Color>();
        void SetCabinFade(float t){
            if(t<=0)return;
            if(cabin.Count==0){
                foreach(var r in p.GetComponentsInChildren<SkinnedMeshRenderer>(false)){
                    if(!r||!r.enabled)continue;
                    var src=r.sharedMaterials;
                    var dst=(Material[])src.Clone();
                    for(int i=0;i<src.Length;i++){
                        if(!src[i]||!src[i].HasProperty("_BaseColor"))continue;
                        var m=dst[i]=new Material(src[i]){renderQueue=3015,hideFlags=HideFlags.HideAndDontSave};
                        m.SetFloat("_Surface",1);m.SetFloat("_Blend",0);
                        m.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
                        m.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
                        m.SetFloat("_ZWrite",0);
                        m.SetOverrideTag("RenderType","Transparent");
                        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                        foreach(var key in new[]{"ShadowCaster","DepthOnly","DepthNormals","MotionVectors"})m.SetShaderPassEnabled(key,false);
                        fades[m]=m.GetColor("_BaseColor");
                    }
                    cabin[r]=src;r.sharedMaterials=dst;
                }
            }
            foreach(var item in fades){
                if(!item.Key)continue;
                Color c=item.Value;c.a*=1-t;item.Key.SetColor("_BaseColor",c);
            }
        }
        void ClearCabinFade(){
            foreach(var pair in cabin)if(pair.Key)pair.Key.sharedMaterials=pair.Value;
            foreach(var m in fades.Keys)if(m)Object.Destroy(m);
            cabin.Clear();fades.Clear();
        }
    }
}
