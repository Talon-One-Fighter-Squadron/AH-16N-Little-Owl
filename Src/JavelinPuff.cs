using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using U=UnityEngine.Object;

namespace AH16N {
    // One short-lived batch of soft cards, local to a launch. No particle
    // simulation on idle soldiers or on the far side of the map.
    internal sealed class JavelinPuff:MonoBehaviour {
        static readonly JavelinPuff[] pool=new JavelinPuff[5];
        static int next;
        static Texture2D mist;
        static Material smoke,flare,hot;
        static Mesh jet;
        static Texture2D heat;
        const int Count=17;
        Mesh cloud,flash;
        MeshRenderer dust,lightCard;
        MaterialPropertyBlock fade;
        readonly V[] vertices=new V[Count*4],sparks=new V[4*4];
        readonly V[] wind=new V[Count];
        GlobalPosition anchor;
        V line,direction;
        float born;
        Transform eye;
        static readonly int Tint=Shader.PropertyToID("_BaseColor");
        static Material Card(Shader shade,bool warm){
            var mat=new Material(shade){name=warm?"Owl starter flash":"Owl discharge mist",hideFlags=HideFlags.HideAndDontSave};
            RescueWake.SetTransparent(mat);
            mat.SetTexture("_BaseMap",mist);
            mat.SetColor(Tint,warm?new Color(1,.49f,.09f,.95f):new Color(.77f,.76f,.735f,.56f));
            mat.renderQueue=warm?3033:3032;
            if(warm){
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor",new Color(13.8f,2.18f,.19f));
            }
            return mat;
        }
        internal static void Prepare(){
            if(smoke&&flare)return;
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(!shader)return;
            mist=new Texture2D(96,96,TextureFormat.RGBA32,true,true){
                name="Owl drifting smoke",hideFlags=HideFlags.HideAndDontSave,wrapMode=TextureWrapMode.Clamp};
            for(int y=0;y<96;y++)for(int x=0;x<96;x++){
                float u=(x-47.5f)/47.5f,v=(y-47.5f)/47.5f;
                float f=PerlinNoise(u*3+8,v*3+5)*.58f+PerlinNoise(u*7+7,v*7+18)*.29f+PerlinNoise(u*19+32,v*19+21)*.13f;
                float r=Clamp01(1-u*u-v*v);
                float a=Clamp01(r*r*(f*2.1f-.37f)-(1-r)*.055f);
                float c=.68f+.35f*f;
                mist.SetPixel(x,y,new Color(c,c,c,a));
            }
            mist.Apply(true,true);
            smoke=Card(shader,false);flare=Card(shader,true);
            MakeJet(shader);
        }
        // The native trail is retained. Give the first frames of powered
        // flight a compact luminous core, even between particle emissions.
        static void MakeJet(Shader shader){
            heat=new Texture2D(96,64,TextureFormat.RGBA32,true,true){
                name="Owl warm gas",wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
            for(int y=0;y<64;y++)for(int x=0;x<96;x++){
                float f=x/95f,r=Abs(y-31.5f)/31.5f;
                float width=.42f+.4f*Sin(PI*f)+.09f*Sin(4*PI*f);
                float a=Pow(Clamp01(1-r/width),1.7f)*Pow(1-f,1.45f);
                heat.SetPixel(x,y,new Color(1,.22f+.57f*a,.024f+.29f*a*a,a));
            }
            heat.Apply(false,true);
            hot=Card(shader,true);hot.name="Owl plume";
            hot.SetTexture("_BaseMap",heat);hot.SetTexture("_EmissionMap",heat);
            hot.SetColor("_EmissionColor",new Color(8.4f,2.15f,.87f));
            jet=new Mesh{name="Owl core",hideFlags=HideFlags.HideAndDontSave};
            var v=new V[16];var uv=new Vector2[16];var tri=new int[24];
            for(int i=0;i<4;i++){
                int a=i*4,j=i*6;
                V side=Quaternion.AngleAxis(45*i,V.forward)*V.right*.118f;
                v[a]=-side;v[a+1]=side;v[a+2]=side-.61f*V.forward;v[a+3]=-side-.61f*V.forward;
                uv[a]=Vector2.zero;uv[a+1]=Vector2.up;uv[a+2]=Vector2.one;uv[a+3]=Vector2.right;
                tri[j]=a;tri[j+1]=a+1;tri[j+2]=a+2;tri[j+3]=a;tri[j+4]=a+2;tri[j+5]=a+3;
            }
            jet.vertices=v;jet.uv=uv;jet.triangles=tri;jet.RecalculateNormals();
        }
        internal static Transform Core(Transform parent){
            if(!hot||!jet)return null;
            var o=new GameObject("Owl exhaust core"){layer=parent.gameObject.layer};
            o.SetActive(false);o.transform.SetParent(parent,false);
            o.transform.localPosition=V.forward*(JavelinRoundArt.Tail+.003f);
            o.AddComponent<MeshFilter>().sharedMesh=jet;
            var r=o.AddComponent<MeshRenderer>();r.sharedMaterial=hot;
            r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            return o.transform;
        }
        internal static void Release(){
            for(int i=0;i<pool.Length;i++){
                if(pool[i])U.Destroy(pool[i].gameObject);
                pool[i]=null;
            }
            if(smoke)U.Destroy(smoke);
            if(flare)U.Destroy(flare);
            if(mist)U.Destroy(mist);
            if(hot)U.Destroy(hot);if(heat)U.Destroy(heat);if(jet)U.Destroy(jet);
            hot=null;heat=null;jet=null;
            smoke=flare=null;mist=null;
        }
        internal static void Emit(V rear,V origin,V forward){
            var camera=CameraStateManager.i?.mainCamera;
            if(!camera||!smoke)return;
            int slot=next;next=(next+1)%pool.Length;
            var burst=pool[slot];
            if(!burst){
                var go=new GameObject("Owl • ejection"){hideFlags=HideFlags.DontSave};
                burst=pool[slot]=go.AddComponent<JavelinPuff>();
                burst.Make();
            }
            burst.eye=camera.transform;
            burst.direction=forward;burst.line=origin-rear;
            burst.anchor=rear.ToGlobalPosition();burst.born=Time.time;
            burst.gameObject.SetActive(true);
            burst.lightCard.enabled=true;burst.LateUpdate();
        }
        void Make(){
            fade=new MaterialPropertyBlock();
            var rng=new System.Random(2931+next);
            float R()=>(float)rng.NextDouble()*2-1;
            for(int i=0;i<Count;i++)wind[i]=new V(.45f*R(),.33f*R()+.28f,.44f*R());
            MeshRenderer Batch(string label,Material material,V[] points,out Mesh mesh){
                var child=new GameObject(label);
                child.transform.SetParent(transform,false);
                mesh=new Mesh{name=label,hideFlags=HideFlags.HideAndDontSave};
                mesh.MarkDynamic();
                var uv=new Vector2[points.Length];var normals=new V[points.Length];var tri=new int[points.Length/4*6];
                for(int i=0;i<points.Length;i+=4){
                    int k=i/4*6;
                    uv[i]=Vector2.zero;uv[i+1]=Vector2.up;uv[i+2]=Vector2.one;uv[i+3]=Vector2.right;
                    for(int n=0;n<4;n++)normals[i+n]=V.up;
                    tri[k]=i;tri[k+1]=i+1;tri[k+2]=i+2;tri[k+3]=i;tri[k+4]=i+2;tri[k+5]=i+3;
                }
                mesh.vertices=points;mesh.uv=uv;mesh.normals=normals;mesh.triangles=tri;
                mesh.bounds=new Bounds(V.zero,V.one*21);
                child.AddComponent<MeshFilter>().sharedMesh=mesh;
                var r=child.AddComponent<MeshRenderer>();
                r.sharedMaterial=material;r.receiveShadows=false;r.shadowCastingMode=ShadowCastingMode.Off;
                r.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
                return r;
            }
            dust=Batch("Mist",smoke,vertices,out cloud);
            lightCard=Batch("Igniter",flare,sparks,out flash);
        }
        static void Quad(V[] v,int i,V p,V x,V y){
            i*=4;v[i]=p-x-y;v[i+1]=p-x+y;v[i+2]=p+x+y;v[i+3]=p+x-y;
        }
        void LateUpdate(){
            float t=Time.time-born;
            if(t>1.46f||!eye){gameObject.SetActive(false);return;}
            transform.position=anchor.ToLocalPosition();
            V x=eye.right,y=eye.up;
            if(t<.078f){
                float k=1-SmoothStep(0,1,t/.078f);
                V radial=V.Cross(direction,V.up);
                if(radial.sqrMagnitude<.01f)radial=V.Cross(direction,V.right);
                radial.Normalize();
                V vertical=V.Cross(direction,radial);
                V middle=-direction*(.26f+t*1.45f);
                // Crossed core avoids an edge-on flash in the chase, orbit
                // and spectator views. The softer halo follows the camera.
                Quad(sparks,0,middle,direction*(.265f*k),vertical*(.14f*k));
                Quad(sparks,1,middle,direction*(.265f*k),radial*(.14f*k));
                Quad(sparks,2,-direction*.112f,radial*(.116f*k),vertical*(.116f*k));
                Quad(sparks,3,middle,x*(.22f*k),y*(.22f*k));
                flash.SetVertices(sparks,0,sparks.Length,MeshUpdateFlags.DontRecalculateBounds);
            }else lightCard.enabled=false;
            float release=1-Exp(-t*7),lift=t*t*.24f;
            for(int i=0;i<Count;i++){
                bool rear=i<9;
                float f=rear?i/8f:(i-9)/7f;
                float age=Max(0,t-(rear?0:.048f+.29f*f));
                float size=rear?.12f+release*(.22f+f*.34f)+.45f*t:
                    age>0?.07f+age*(.42f-.19f*f):0;
                V p=rear?-direction*(.09f+f*1.48f*release):line+direction*(.11f+f*5.33f);
                p+=wind[i]*(rear?release*.42f+t:age*.58f)+V.up*lift;
                float a=i*1.9f+t*wind[i].x;
                V dx=x*Cos(a)+y*Sin(a),dy=y*Cos(a)-x*Sin(a);
                Quad(vertices,i,p,dx*size,dy*(size*.87f));
            }
            cloud.SetVertices(vertices,0,vertices.Length,MeshUpdateFlags.DontRecalculateBounds);
            fade.SetColor(Tint,new Color(.78f,.76f,.73f,.46f*Pow(1-t/1.46f,2)));
            dust.SetPropertyBlock(fade);
        }
        void OnDestroy(){if(cloud)U.Destroy(cloud);if(flash)U.Destroy(flash);}
    }
}
