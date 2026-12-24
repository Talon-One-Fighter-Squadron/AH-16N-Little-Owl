using UnityEngine;
using UnityEngine.Rendering;
using NuclearOption.Effects;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace AH16N {
    // Native Downwash owns the broad dust and water plumes. Track only the
    // short-lived material picked up at the outer edge of the rotor stream.
    [DefaultExecutionOrder(941)]
    internal sealed class SurfaceWash:MonoBehaviour {
        enum Kind { Dust, Grass, Straw, Spray }
        struct Fleck {
            internal GlobalPosition site;
            internal V outward,wind;
            internal float born,life,speed,rise,length,width,alpha,spin;
            internal Kind kind;
        }
        const int Capacity=128,Stride=6;
        const HideFlags Hidden=HideFlags.HideAndDontSave;
        Aircraft air;
        RotorShaft shaft;
        UnitPart mast;
        Downwash native;
        readonly Plane[] planes=new Plane[6];
        Fleck[] pool;
        Mesh mesh;
        MeshRenderer view;
        Texture2D atlas;
        Material paint;
        V[] points;
        Vector2[] uv;
        int next,shown;
        float credit,angle;
        uint state;
        internal static void Attach(Aircraft a){
            if(!a||GameManager.IsHeadless||SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null||
               a.TryGetComponent<SurfaceWash>(out _))return;
            var rotor=a.GetComponentInChildren<RotorShaft>(true);
            if(!rotor)return;
            var effect=a.gameObject.AddComponent<SurfaceWash>();
            effect.air=a;effect.shaft=rotor;effect.mast=rotor.GetComponent<UnitPart>();
            effect.native=a.GetComponentInChildren<Downwash>(true);
            effect.state=unchecked((uint)a.GetInstanceID())|1;
        }
        // Do not perturb random sequences used for damage or mission logic.
        float Pick(float low,float high){
            state^=state<<13;state^=state>>17;state^=state<<5;
            return low+(high-low)*((state>>8)*(1f/16777216));
        }
        static float Ease(float v,float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,v));
        static V Flat(V v)=>new V(v.x,0,v.z);

        void Prepare(){
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(!shader){enabled=false;return;}
            // Four strips. U softens each end and V carries alpha, so all
            // terrain types and live flecks share a single transparent pass.
            atlas=new Texture2D(128,32,TextureFormat.RGBA32,false){
                name="Owl • wash tints",wrapMode=TextureWrapMode.Clamp,hideFlags=Hidden};
            var tints=new[]{new Color(.79f,.69f,.53f),new Color(.45f,.47f,.21f),
                            new Color(.65f,.58f,.32f),new Color(.84f,.94f,.99f)};
            var pixels=new Color32[128*32];
            for(int x=0;x<128;x++){
                var tint=tints[x/32];
                float s=(x%32)/15.5f-1;
                float fade=(1-s*s)*Pick(.73f,1);
                for(int y=0;y<32;y++){
                    tint.a=fade*y/31f;
                    pixels[x+y*128]=tint;
                }
            }
            atlas.SetPixels32(pixels);atlas.Apply(false,true);
            paint=new Material(shader){name=atlas.name,renderQueue=3050,hideFlags=Hidden};
            paint.SetTexture("_BaseMap",atlas);RescueWake.SetTransparent(paint);
            pool=new Fleck[Capacity];
            points=new V[Capacity*Stride];uv=new Vector2[points.Length];
            var normals=new V[points.Length];
            var indices=new int[Capacity*12];
            int n=0;
            for(int i=0;i<points.Length;i++){
                normals[i]=V.up;
                if(i%Stride>=3||i%3==2)continue;
                indices[n++]=i;indices[n++]=i+3;indices[n++]=i+1;
                indices[n++]=i+1;indices[n++]=i+3;indices[n++]=i+4;
            }
            mesh=new Mesh{name="Owl • surface wash",hideFlags=Hidden};
            mesh.MarkDynamic();mesh.vertices=points;mesh.normals=normals;mesh.triangles=indices;
            mesh.bounds=new Bounds(V.zero,new V(48,20,48));
            var root=new GameObject(mesh.name){layer=PhysicsLayers.CockpitAndExternal,hideFlags=Hidden};
            root.AddComponent<MeshFilter>().sharedMesh=mesh;
            view=root.AddComponent<MeshRenderer>();view.enabled=false;view.sharedMaterial=paint;
            view.shadowCastingMode=ShadowCastingMode.Off;view.receiveShadows=false;
            view.lightProbeUsage=LightProbeUsage.Off;view.reflectionProbeUsage=ReflectionProbeUsage.Off;
            view.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
        }

        static bool Terrain(Collider c){
            if(!c||c.gameObject.layer==PhysicsLayers.Ships)return false;
            var material=c.sharedMaterial;
            if(c is TerrainCollider)return true;
            if(!material)return false;
            if(GameAssets.i&&material==GameAssets.i.terrainMaterial)return true;
            var map=TerrainHeightMap.i;
            if(map&&map.terrainPhysicMaterials!=null)
                foreach(var p in map.terrainPhysicMaterials)if(p==material)return true;
            return false;
        }
        void Emit(V hub,V wind,float load){
            // Jitter the azimuth of each packet. One ray per packet follows
            // slopes and shorelines without a probe per piece or per frame.
            angle=Repeat(angle+2.399963f,2*PI);
            float a=angle+Pick(-.27f,.27f);
            V radial=new V(Cos(a),0,Sin(a));
            V from=hub+radial*Pick(2.65f,4.27f);
            bool hit=Physics.Raycast(from,V.down,out var ray,31,
                PhysicsLayers.StaticsMask|PhysicsLayers.ShipsMask,QueryTriggerInteraction.Ignore);
            V water=WaterManager.GetPositionOnWater(from);
            bool wet=!hit||ray.point.y<water.y-.01f;
            V station=wet?water:ray.point;
            float depth=from.y-station.y;
            if(depth<1.7f||depth>(wet?30:18))return;
            if(wet){
                if(!WaterManager.IsUnderWater(water-V.up*.2f))return;
            }else if(ray.normal.y<.78f||!Terrain(ray.collider))return;
            float force=load*(1-Ease(depth,wet?10:6,wet?30:18));
            if(!(force>.055f))return;
            if(!view){Prepare();if(!view)return;}
            bool grass=!wet&&LevelInfo.i&&LevelInfo.i.TryGetTerrainColorAtCoordinate(station.ToGlobalPosition(),out var c)
                &&c.g>.9f*c.r&&c.g>1.09f*c.b;
            V normal=wet?V.up:ray.normal;
            V side=V.Cross(normal,radial).normalized;
            V outflow=V.Cross(side,normal);
            int count=wet?7:grass?6:3;
            for(int j=0;j<count;j++){
                Kind kind=wet?Kind.Spray:grass&&j>0?(Pick(0,1)<.66f?Kind.Grass:Kind.Straw):Kind.Dust;
                bool dust=kind==Kind.Dust;
                float life=dust?Pick(.54f,.96f):wet?Pick(.3f,.75f):Pick(.4f,.86f);
                float width=dust?Pick(.18f,.41f):wet?Pick(.013f,.044f):Pick(.013f,.026f);
                pool[next]=new Fleck{
                    site=(station+side*Pick(-.55f,.55f)+normal*(dust?width*.6f:.05f)).ToGlobalPosition(),
                    kind=kind,born=Time.time,life=life,wind=wind,
                    outward=outflow+side*Pick(-.08f,.35f),
                    speed=Pick(6,13)*(.4f+.6f*force),
                    rise=wet?4.905f*life*life:Pick(1.1f,3.4f)*force,
                    width=width,length=dust?Pick(.58f,1.34f):wet?Pick(.055f,.195f):Pick(.046f,.106f),
                    alpha=force*(dust?Pick(.13f,.26f):Pick(.57f,.97f)),spin=Pick(-18,18)
                };
                next=(next+1)%Capacity;
            }
        }
        void Draw(V origin,V eye){
            float now=Time.time;
            int n=0;
            for(int i=0;i<Capacity;i++){
                ref var bit=ref pool[i];
                if(bit.life<=0)continue;
                float t=(now-bit.born)/bit.life;
                if(t>=1||t<0){bit.life=0;continue;}
                float age=t*bit.life;
                bool dust=bit.kind==Kind.Dust;
                V center=bit.site.ToLocalPosition()-origin
                    +age*(bit.outward*(bit.speed*(1-.44f*t))+bit.wind*(.09f+.34f*t));
                center.y+=bit.rise*t*(dust?1-.69f*t:1-t);
                V axis=bit.outward;
                if(bit.kind==Kind.Spray)axis.y+=bit.rise*(1-2*t)/(bit.life*bit.speed);
                else if(!dust)axis=axis*Cos(bit.spin*age)+V.up*Sin(bit.spin*age);
                float size=dust?.55f+1.25f*t:1;
                V across=V.Cross(eye-center,axis).normalized*(bit.width*size);
                V span=axis*(bit.length*size);
                float fade=bit.alpha*Ease(t,0,.12f)*(1-Ease(t,.28f,1));
                float u=((int)bit.kind*32+.5f)/128f;
                for(int j=0;j<2;j++){
                    V p=center+span*(j*2-1);
                    points[n]=p-across;points[n+1]=p;points[n+2]=p+across;
                    uv[n]=uv[n+2]=new Vector2(u,.5f/32);
                    uv[n+1]=new Vector2(u,(.5f+31*fade)/32);
                    n+=3;u+=31f/128;
                }
            }
            if(shown>n)System.Array.Clear(points,n,shown-n);
            shown=n;view.enabled=n>0;
            if(n==0)return;
            view.transform.position=origin;
            mesh.SetVertices(points,0,points.Length,MeshUpdateFlags.DontRecalculateBounds);
            mesh.SetUVs(0,uv);
        }
        void LateUpdate(){
            try{Tick();}
            catch(System.Exception e){
                enabled=false;
                LittleOwl.Log.LogWarning("Using native downwash alone. "+e.Message);
            }
        }
        void Tick(){
            if(!air||air.disabled||air.displayDetail<=1||air.radarAlt>=28||!air.rb||
               !shaft||!shaft.isActiveAndEnabled||!mast||mast.IsDetached()||
               (native&&!native.isActiveAndEnabled)){Hide();return;}
            var cam=CameraStateManager.i?CameraStateManager.i.mainCamera:null;
            if(!cam||!cam.isActiveAndEnabled||(cam.cullingMask&(1<<PhysicsLayers.CockpitAndExternal))==0){Hide();return;}
            V pivot=shaft.transform.position,eye=cam.transform.position;
            float height=Max(0,air.radarAlt)+2.5f;
            V origin=pivot-V.up*height;
            float range=(eye-origin).sqrMagnitude;
            if(!(range<10000)){Hide();return;}
            V velocity=Flat(air.rb.linearVelocity);
            float load=Ease(shaft.GetRPM(),220,430)*Ease(shaft.GetThrust(),1200,10800)
                      *(1-Ease(range,3600,10000))*(1-Ease(velocity.sqrMagnitude,64,400));
            if(!(load>.01f)&&shown==0)return;
            GeometryUtility.CalculateFrustumPlanes(cam,planes);
            if(!GeometryUtility.TestPlanesAABB(planes,new Bounds(origin,new V(32,11,32)))){Hide();return;}
            int before=next;
            if(Time.deltaTime>0&&load>.01f){
                // Cap each full-thrust hover at 21 probes per simulated
                // second. A packet contains at most seven short-lived flecks.
                credit+=Min(.0667f,Time.deltaTime)*21*Sqrt(load);
                if(credit>=1){
                    V wind=V.ClampMagnitude(Flat(air.GetWindVelocity()),10);
                    V offset=(wind-velocity)*(height/21)-Flat(transform.up)*height;
                    V hub=pivot+V.ClampMagnitude(offset,4);
                    while(credit>=1){credit--;Emit(hub,wind,load);}
                }
            }
            if(view&&(shown>0||next!=before))Draw(origin,eye-origin);
        }
        void Hide(){
            credit=0;
            if(shown==0)return;
            if(view)view.enabled=false;
            System.Array.Clear(pool,0,pool.Length);System.Array.Clear(points,0,shown);shown=0;
        }
        void OnDisable()=>Hide();
        void OnDestroy(){
            if(view)Destroy(view.gameObject);
            if(mesh)Destroy(mesh);
            if(paint)Destroy(paint);
            if(atlas)Destroy(atlas);
        }
    }
}
