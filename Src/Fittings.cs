using UnityEngine;

namespace AH16N {
    // Local material overrides only. The same paint assets also serve the
    // cabin and flight controls. Cache each override when fitting the kit.
    internal static class Fittings {
        static readonly int Tint=Shader.PropertyToID("_BaseColor"),Satin=Shader.PropertyToID("_Smoothness"),
            Metal=Shader.PropertyToID("_Metallic"),Albedo=Shader.PropertyToID("_BaseMap");
        internal static void Coat(Transform part,bool rope,bool barrel=false){
            if(!part||GameManager.IsHeadless)return;
            var block=new MaterialPropertyBlock();
            foreach(var skin in part.GetComponentsInChildren<MeshRenderer>(true)){
                if(!skin.name.StartsWith("LB_",System.StringComparison.Ordinal))continue;
                var mats=skin.sharedMaterials;
                var band=barrel?MuzzleFinish.Fit(skin):null;
                for(int i=0;i<mats.Length;i++){
                    var m=mats[i];
                    if(!m||!m.HasProperty(Tint))continue;
                    float gloss,metal;
                    Color c;
                    switch(m.name){
                        case "AH16N_Gunmetal":
                            c=rope?new Color(.223f,.235f,.217f):new Color(.214f,.227f,.236f);
                            gloss=rope?.29f:.43f;metal=rope?.32f:.56f;break;
                        case "AH16N_Parker":
                            c=rope?new Color(.169f,.181f,.166f):new Color(.161f,.166f,.168f);
                            gloss=.26f;metal=.24f;break;
                        case "AH16N_Titanium":
                            c=barrel?new Color(.287f,.277f,.255f):new Color(.344f,.351f,.349f);
                            gloss=barrel?.41f:.49f;metal=.65f;break;
                        case "AH16N_Burnt":
                            c=new Color(.156f,.133f,.119f);gloss=.21f;metal=.37f;break;
                        case "AH16N_Duck":
                        case "AH16N_Nylon":
                            if(!rope)continue;
                            c=new Color(.203f,.215f,.174f);gloss=.115f;metal=0;break;
                        default:continue;
                    }
                    skin.GetPropertyBlock(block,i);
                    block.SetColor(Tint,c);
                    block.SetFloat(Satin,gloss);block.SetFloat(Metal,metal);
                    if(band&&m.HasProperty(Albedo))block.SetTexture(Albedo,band);
                    skin.SetPropertyBlock(block,i);
                }
            }
        }
    }

    // A small heat tint along the spinning cluster. Use the existing lit pass
    // so the bell, lip and oxide bands keep their own specular response.
    internal sealed class MuzzleFinish:MonoBehaviour {
        MeshFilter filter;
        Mesh source,copy;
        Texture2D finish;
        internal static Texture2D Fit(MeshRenderer skin){
            if(!skin.TryGetComponent<MeshFilter>(out var f)||!f.sharedMesh||!f.sharedMesh.isReadable)return null;
            if(skin.TryGetComponent<MuzzleFinish>(out var current))return current.finish;
            var m=f.sharedMesh;
            float span=m.bounds.size.z;
            if(span<.70f||span>1.15f)return null;
            var coat=skin.gameObject.AddComponent<MuzzleFinish>();
            coat.filter=f;coat.source=m;
            var v=m.vertices;var uv=new Vector2[v.Length];
            float lip=m.bounds.max.z;
            for(int i=0;i<v.Length;i++){
                float d=lip-v[i].z;
                uv[i]=new Vector2(Mathf.Clamp01(d/span),.5f+3f*(v[i].x+.45f*v[i].y));
            }
            coat.copy=Instantiate(m);
            coat.copy.name=m.name;
            coat.copy.uv=uv;
            f.sharedMesh=coat.copy;
            const int w=128,h=16;
            var tex=coat.finish=new Texture2D(w,h,TextureFormat.RGBA32,true){name="Owl • tempered muzzle",wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
            var pixels=new Color32[w*h];
            for(int j=0;j<h;j++)for(int i=0;i<w;i++){
                float d=i*span/(w-1);
                float grain=Mathf.Sin(i*57.71f+j*13.14f)*.025f;
                float soot=.68f+.29f*Mathf.SmoothStep(0,1,d/.105f)+grain;
                float blue=Mathf.Exp(-Mathf.Pow((d-.139f)/.048f,2));
                float amber=Mathf.Exp(-Mathf.Pow((d-.207f)/.052f,2));
                pixels[j*w+i]=new Color(soot-.15f*blue,soot-.075f*blue-.061f*amber,soot-.142f*amber,1);
            }
            tex.SetPixels32(pixels);tex.Apply(true,true);
            return tex;
        }
        void OnDestroy(){
            if(filter&&filter.sharedMesh==copy)filter.sharedMesh=source;
            if(copy)Destroy(copy);
            if(finish)Destroy(finish);
        }
    }
}
