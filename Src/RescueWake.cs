using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using U=UnityEngine.Object;

namespace AH16N {
    // Short independent crests on the water, never attached to the aircraft.
    // Positions remain in the game's global frame after a hand or float moves on.
    internal sealed class RescueWake:System.IDisposable {
        const int Capacity=88, Rows=6, Stride=Rows*3;
        struct Crest {
            internal GlobalPosition site;
            internal V axis,drift;
            internal float born,life,width,bend,alpha,phase,loft;
        }
        struct Source {
            GlobalPosition previous;
            bool primed;
            internal float credit;
            internal V Sample(V point,float dt){
                V delta=primed?point-previous.ToLocalPosition():V.zero;
                previous=point.ToGlobalPosition();primed=true;
                return delta.sqrMagnitude<1?V.ClampMagnitude(delta/dt,6):V.zero;
            }
        }
        readonly System.Random random=new System.Random(6317);
        readonly Crest[] pool=new Crest[Capacity];
        Source port,starboard,body,collar;
        int next,shown;
        bool disposed;
        Aircraft aircraft;
        GameObject root;
        MeshRenderer view;
        Mesh mesh;
        Material foam;
        Texture2D softness;
        V[] points;
        Vector2[] uv;
        float Pick(float a,float b)=>a+(b-a)*(float)random.NextDouble();
        static V Flat(V d)=>new V(d.x,0,d.z);
        static float Ease(float v,float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,v));
        static V Tangent(V normal)=>new V(-normal.z,0,normal.x);

        internal static void SetTransparent(Material foam){
            foam.SetFloat("_Metallic",0);foam.SetFloat("_Smoothness",.04f);
            foam.DisableKeyword("_METALLICSPECGLOSSMAP");
            foam.DisableKeyword("_OCCLUSIONMAP");foam.DisableKeyword("_NORMALMAP");
            foam.SetOverrideTag("RenderType","Transparent");
            foam.SetFloat("_Surface",1);foam.SetFloat("_Blend",0);
            foam.SetFloat("_ZWrite",0);foam.SetFloat("_Cull",(float)CullMode.Off);
            foam.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
            foam.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
            foam.SetFloat("_SrcBlendAlpha",1);
            foam.SetFloat("_DstBlendAlpha",(float)BlendMode.OneMinusSrcAlpha);
            foam.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            foam.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            foreach(var pass in new[]{"ShadowCaster","DepthOnly","DepthNormals","MotionVectors"})foam.SetShaderPassEnabled(pass,false);
        }
        bool Prepare(Transform basket){
            aircraft=basket.GetComponentInParent<Aircraft>();
            var renderer=basket.GetComponentInChildren<MeshRenderer>(true);
            if(!renderer||!renderer.sharedMaterial)return false;
            // The rescue kit's lit shader tracks the sun and moon. The second
            // UV coordinate controls transparency without a separate shader.
            softness=new Texture2D(64,32,TextureFormat.RGBA32,false,true){
                name="Owl • aerated water",wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
            for(int x=0;x<64;x++){
                float fleck=.52f+.48f*Pick(0,1);
                for(int y=0;y<32;y++)softness.SetPixel(x,y,new Color(1,1,1,fleck*y/31f));
            }
            softness.Apply(false,true);
            foam=new Material(renderer.sharedMaterial){name="Owl • broken foam",renderQueue=3051,hideFlags=HideFlags.HideAndDontSave};
            foam.SetTexture("_BaseMap",softness);
            foam.SetColor("_BaseColor",new Color(.81f,.93f,.94f,1));
            SetTransparent(foam);
            points=new V[Capacity*Stride];uv=new Vector2[points.Length];
            var normals=new V[points.Length];
            var indices=new int[Capacity*(Rows-1)*12];
            int cursor=0;
            for(int i=0;i<points.Length;i++){
                normals[i]=V.up;
                if(i%3==2||i%Stride>=Stride-3)continue;
                indices[cursor++]=i;indices[cursor++]=i+3;indices[cursor++]=i+1;
                indices[cursor++]=i+1;indices[cursor++]=i+3;indices[cursor++]=i+4;
            }
            mesh=new Mesh{name="Owl • waterline",hideFlags=HideFlags.HideAndDontSave};
            mesh.MarkDynamic();mesh.vertices=points;mesh.normals=normals;mesh.triangles=indices;
            root=new GameObject(mesh.name){layer=basket.gameObject.layer,hideFlags=HideFlags.HideAndDontSave};
            root.AddComponent<MeshFilter>().sharedMesh=mesh;
            view=root.AddComponent<MeshRenderer>();view.enabled=false;view.sharedMaterial=foam;
            view.renderingLayerMask=renderer.renderingLayerMask;
            view.allowOcclusionWhenDynamic=false;view.shadowCastingMode=ShadowCastingMode.Off;
            view.receiveShadows=false;view.reflectionProbeUsage=ReflectionProbeUsage.Off;
            return true;
        }

        void Mark(V point,V outward,float size,float strength,bool speck,float splash=0){
            V across=Tangent(outward);
            float half=size*(speck?Pick(.012f,.034f):Pick(.061f,.145f));
            float life=splash>0?Pick(.18f,.39f)*Sqrt(splash):speck?Pick(.26f,.63f):Pick(.54f,1.14f);
            pool[next]=new Crest{
                site=point.ToGlobalPosition(),born=Time.time,life=life,
                loft=splash>0?4.905f*life*life:0,
                axis=(across+outward*Pick(-.44f,.44f))*half,
                drift=outward*(Pick(.09f,.32f)+1.6f*splash)+across*Pick(-.069f,.069f),
                width=size*(speck?Pick(.005f,.014f):Pick(.013f,.031f)),
                bend=half*Pick(.1f,.29f),alpha=strength*Pick(.62f,.98f),phase=Pick(0,2*PI)
            };
            next=(next+1)%Capacity;
        }
        V Scatter(V point,V outward,float size,float strength){
            if(strength<.025f)return point;
            point=WaterManager.GetPositionOnWater(point);
            Mark(point,outward,size,strength,false);
            int count=random.Next(1,4);
            for(int i=0;i<count;i++){
                V delta=outward*Pick(-.074f,.068f)+Tangent(outward)*Pick(-.14f,.14f);
                Mark(point+delta*size,outward,size,strength,true);
            }
            return point;
        }
        void Hand(ref Source hand,Transform wrist,V side,float swim,float dt){
            if(!wrist||swim<=0){hand=default;return;}
            V palm=wrist.position;
            if(wrist.childCount>0)palm=V.Lerp(palm,wrist.GetChild(0).position,.54f);
            V speed=hand.Sample(palm,dt);
            float h=palm.y-WaterManager.GetPositionOnWater(palm).y;
            float skim=swim*(1-Ease(Abs(h),.037f,.183f));
            float energy=Clamp01((speed.magnitude+Max(0,-speed.y))*.52f);
            hand.credit+=dt*skim*(3+16*energy);
            if(hand.credit<1)return;
            hand.credit-=1;
            V outward=(side-V.ClampMagnitude(Flat(speed)*.22f,.66f)).normalized;
            Scatter(palm,outward,.7f+.45f*energy,skim*(.44f+.56f*energy));
        }
        void Swim(Transform hip,Transform left,Transform right,float amount,float dt){
            if(!hip||amount<=0){body=port=starboard=default;return;}
            V center=hip.position,speed=Flat(body.Sample(center,dt));
            V axis=Flat(hip.right).normalized,forward=Tangent(axis);
            float depth=WaterManager.GetPositionOnWater(center).y-center.y;
            float swim=Clamp01(amount)*(1-Ease(-depth,.014f,.31f));
            Hand(ref port,left,-axis,swim,dt);
            Hand(ref starboard,right,axis,swim,dt);
            float effort=Clamp01(speed.magnitude/.86f);
            body.credit+=dt*swim*(4+13*effort);
            if(body.credit<1)return;
            body.credit-=1;
            // Two uneven shoulders of a trailing wake, with short flecks
            // closer to the torso. No concentric waves around the swimmer.
            V side=random.Next(2)==0?axis:-axis;
            V origin=center+forward*Pick(.09f,.47f)+side*Pick(.118f,.212f);
            Scatter(origin,(side-forward*Pick(.18f,.63f)).normalized,Pick(.8f,1.18f),swim*(.52f+.43f*effort));
        }
        void Floats(Transform basket,float draft,float dt){
            if(draft<=0){collar=default;return;}
            V speed=collar.Sample(basket.position,dt);
            float contact=Ease(draft,0,.065f)*(1-Ease(draft,.44f,.65f));
            float churn=Clamp01(speed.magnitude*.86f);
            collar.credit+=dt*contact*(6+15*churn);
            if(collar.credit<1)return;
            collar.credit-=1;
            // Four side flotation pads and the two end rails from BasketArt.
            int pad=random.Next(6);
            float sign=(pad&1)==0?-1:1;
            V local=pad<4?new V(.38f*sign,0,(pad<2?-.4f:.4f)+Pick(-.138f,.138f)):
                new V(Pick(-.18f,.18f),0,.759f*sign);
            V outward=Flat((pad<4?basket.right:basket.forward)*sign).normalized;
            V edge=Scatter(basket.TransformPoint(local),outward,Pick(.68f,1.04f),contact*(.52f+.45f*churn));
            // A moving pontoon throws a few beads off its leading edge. The
            // same crest pool and draw call carry these brief ballistic arcs.
            float splash=contact*Clamp01((Max(0,V.Dot(speed,outward))+Abs(speed.y))*.79f);
            if(splash>.16f){
                for(int i=0;i<3;i++)Mark(edge+Tangent(outward)*Pick(-.072f,.072f),outward,.82f,.85f,true,splash);
            }
        }
        void Draw(V origin){
            int count=0;
            float now=Time.time;
            for(int i=0;i<Capacity;i++){
                var bit=pool[i];
                if(bit.life<=0)continue;
                float t=(now-bit.born)/bit.life;
                if(t>=1){pool[i].life=0;continue;}
                float opacity=bit.alpha*Ease(t,0,.142f)*(1-Ease(t,.225f,1));
                V normal=bit.drift.normalized;
                V center=bit.site.ToLocalPosition()-origin+bit.drift*(bit.life*t*(1-.41f*t));
                center.y+=bit.loft*t*(1-t);
                V axis=bit.axis*(.67f+.58f*t);
                for(int j=0;j<Rows;j++){
                    float u=j/(Rows-1f),s=2*u-1,taper=1-s*s;
                    float noise=Sin(bit.phase+j*1.93f+3.8f*t);
                    V mid=center+axis*s+normal*(bit.bend*(taper+.29f*noise))+V.up*.003f;
                    float radius=bit.width*taper*(.92f+.33f*noise);
                    points[count]=mid-normal*radius;
                    points[count+1]=mid+V.up*(radius*.45f);
                    points[count+2]=mid+normal*radius*.78f;
                    uv[count]=uv[count+2]=new Vector2(u,0);
                    uv[count+1]=new Vector2(u,opacity*Min(1,taper*1.55f));
                    count+=3;
                }
            }
            if(count<shown)System.Array.Clear(points,count,shown-count);
            shown=count;view.enabled=count>0;
            if(count==0)return;
            root.transform.position=origin;
            mesh.vertices=points;mesh.uv=uv;mesh.RecalculateBounds();
        }
        internal void Update(Transform basket,float draft,Transform leftWrist,Transform rightWrist,Transform hip,float swimAmount){
            if(disposed||!basket)return;
            var camera=CameraStateManager.i?CameraStateManager.i.mainCamera:null;
            if(!basket.gameObject.activeInHierarchy||(aircraft&&(aircraft.disabled||aircraft.displayDetail<=1))||
               !camera||!camera.isActiveAndEnabled||
               (camera.transform.position-basket.position).sqrMagnitude>10000){
                if(view&&view.enabled)view.enabled=false;
                body=port=starboard=collar=default;
                return;
            }
            if(shown==0&&draft<=0&&(!hip||swimAmount<=0)){
                body=port=starboard=collar=default;
                return;
            }
            if(!root&&!Prepare(basket))return;
            float dt=Min(Time.deltaTime,.0667f);
            if(dt>0){
                Floats(basket,draft,dt);
                Swim(hip,leftWrist,rightWrist,swimAmount,dt);
            }
            Draw(basket.position);
        }
        public void Dispose(){
            if(disposed)return;
            disposed=true;
            if(root){root.SetActive(false);U.Destroy(root);}
            if(mesh)U.Destroy(mesh);
            if(foam)U.Destroy(foam);
            if(softness)U.Destroy(softness);
        }
    }
}
