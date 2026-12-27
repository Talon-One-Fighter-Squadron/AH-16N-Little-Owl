using System;
using HarmonyLib;
using UnityEngine;
using static UnityEngine.Mathf;
using V3=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace AH16N {
    internal sealed partial class FlightDeck {
        // Each skid has a pair of physical spring contacts. The extrusion between
        // them stays straight; only the two sprung legs change their reach.
        sealed class Runner {
            internal UnitPart carrier;
            internal Transform rail,legs,front,back;
            internal V3 rest;
            internal float leading,trailing;
            internal bool live;
            MeshFilter barsFilter;
            Mesh original,flex;
            V3[] neutral,posed,baseNormals,normals;
            float[] weights,gradients;
            float outward;
            internal void Initialize(UnitPart p,Transform shoe,Transform bars,int n){
                carrier=p;rail=shoe;legs=bars;rest=rail.localPosition;
                outward=n==0?-1:1;
                barsFilter=bars.GetComponent<MeshFilter>();
                var contacts=p.GetComponentsInChildren<LandingGear>(true);
                foreach(var pad in contacts){
                    if(pad.name=="Fixed skid "+n)front=pad.transform.Find("bumpstop_L");
                    else if(pad.name=="Fixed skid "+(n+1))back=pad.transform.Find("bumpstop_L");
                    else continue;
                    foreach(var track in pad.GetComponentsInChildren<AudioSource>(true))track.mute=true;
                }
                live=front&&back&&legs&&legs.parent==rail;
            }
            internal bool Intact=>live&&rail&&front&&back&&legs&&carrier&&!carrier.IsDetached();
            internal static bool Touch(Transform point,float travel,out RaycastHit hit){
                return Physics.Raycast(point.position,-point.up,out hit,travel,PhysicsLayers.StaticsMask|PhysicsLayers.ShipsMask,QueryTriggerInteraction.Ignore);
            }
            // Heights are in the rail's own plane. Keep just over a millimetre
            // between the wear strip and the surface to avoid depth fighting.
            const float span=1.533f, pad=.1314f, lift=.085f;
            static bool Surface(V3 point,V3 up,out float rise){
                // Start above the suspension ray so a compressed shoe can still
                // see a rooftop during the interpolated impact frame.
                if(Physics.Raycast(point+up*lift,-up,out var hit,.34f+lift,
                    PhysicsLayers.StaticsMask|PhysicsLayers.ShipsMask,QueryTriggerInteraction.Ignore)){
                    rise=pad+lift-hit.distance;
                    return true;
                }
                rise=-1;
                return false;
            }
            static void Support(V3 from,V3 axis,V3 up,float extra,float relief,float opposite,ref float end){
                if(!Surface(from+axis*extra,up,out float required))return;
                // The heel and curved toe overhang the sprung legs. Solve the
                // minimum correction about the opposite contact, with no
                // second spring or impulse applied to the rigidbody.
                float ratio=extra/span;
                end=Max(end,(required-relief+ratio*opposite)/(1+ratio));
            }
            // Both cross tubes share one 1,525-vertex skin. Keep their end
            // fittings rigid and bend only the unsupported span in between.
            bool PrepareBars(){
                if(!barsFilter||!barsFilter.sharedMesh||!barsFilter.sharedMesh.isReadable)return false;
                original=barsFilter.sharedMesh;
                neutral=original.vertices;baseNormals=original.normals;
                if(neutral.Length!=baseNormals.Length)return false;
                posed=new V3[neutral.Length];normals=new V3[neutral.Length];
                weights=new float[neutral.Length];gradients=new float[neutral.Length];
                for(int i=0;i<neutral.Length;i++){
                    float u=Clamp01((neutral[i].y+.58f)/.48f);
                    weights[i]=u*u*(3-2*u);
                    gradients[i]=6*u*(1-u)/.48f;
                }
                flex=barsFilter.mesh;
                flex.MarkDynamic();
                return true;
            }
            void FlexBars(float mid,Q q,V3 contact){
                if(!flex&&!PrepareBars()){
                    legs.localScale=new V3(1,1-mid/.647f,1);
                    legs.localPosition=V3.up*(-.683f*mid/.647f);
                    return;
                }
                // The inverse rail pose fixes the complete upper bushings
                // in the belly. The saddles remain in rail space. Derive
                // outward flex from each spring's measured compression.
                V3 up=Q.Inverse(q)*V3.up;
                float c=up.y,s=up.z;
                float frontBow=outward*Min(.024f,.30f*Max(0,leading+.1505f-pad));
                float rearBow=outward*Min(.024f,.30f*Max(0,trailing+.171f-pad));
                for(int i=0;i<neutral.Length;i++){
                    V3 p=neutral[i],n=baseNormals[i];
                    float w=weights[i],g=gradients[i];
                    float y=p.y-contact.y,z=p.z-contact.z;
                    float dy=(c-1)*y-s*z-c*mid,dz=s*y+(c-1)*z-s*mid;
                    float bow=p.z>0?frontBow:rearBow;
                    posed[i]=new V3(p.x+4*bow*w*(1-w),p.y+w*dy,p.z+w*dz);
                    // Inverse transpose of that bend. Preserve the authored
                    // tube shading without rebuilding triangles or tangents.
                    float zz=1+(c-1)*w,yy=zz+g*dy,yz=-s*w,zy=s*w+g*dz;
                    float ny=n.y-n.x*4*bow*g*(1-2*w);
                    normals[i]=new V3(n.x*(yy*zz-yz*zy),ny*zz-n.z*zy,n.z*yy-ny*yz).normalized;
                }
                flex.SetVertices(posed);flex.SetNormals(normals);
            }
            internal void Unseat(){
                if(!live)return;
                live=false;
                if(rail){rail.localPosition=rest;rail.localRotation=Q.identity;}
                if(legs){legs.localPosition=V3.zero;legs.localRotation=Q.identity;legs.localScale=V3.one;}
                if(flex){
                    if(barsFilter&&barsFilter.sharedMesh==flex)barsFilter.sharedMesh=original;
                    UnityEngine.Object.Destroy(flex);
                    flex=null;neutral=posed=baseNormals=normals=null;weights=gradients=null;
                }
            }
            internal void Pose(){
                if(!Intact){
                    Unseat();
                    return;
                }
                // Read the current interpolated surface positions. Wheel spin and axle
                // prediction are not appropriate for the fixed skids.
                V3 up=front.up,forward=front.forward;
                V3 nose=front.position,heel=back.position;
                bool nf=Surface(nose,up,out float f),nb=Surface(heel,up,out float b);
                f=Max(pad-.1505f,f);b=Max(pad-.171f,b);
                if(nf||nb){
                    // Measured from the ends of the actual mesh, including the
                    // underside of the curved toe and both flat wear plates.
                    Support(heel,-forward,up,.161f,0,f,ref b);
                    Support(nose,forward,up,.152f,0,b,ref f);
                    Support(nose,forward,up,.679f,.0073f,b,ref f);
                    Support(nose,forward,up,.797f,.019f,b,ref f);
                    f=Min(f,.145f);b=Min(b,.145f);
                }
                if(Abs(f-leading)+Abs(b-trailing)<.00022f)return;
                leading=f;trailing=b;
                float mid=.5f*(f+b);
                var q=Q.AngleAxis(-Atan2(f-b,span)*Rad2Deg,V3.right);
                var contact=new V3(0,-.770f,.2565f);
                rail.localRotation=q;
                rail.localPosition=rest+contact+V3.up*mid-q*contact;
                FlexBars(mid,q,contact);
            }
        }
        readonly Runner[] runners=new Runner[2];
        AudioSource grind,knock;
        AudioClip bump;
        float quietSince,wasFalling,previousClang,footLevel;
        bool onShoe;
        internal int RailsDown {get;private set;}
        float plantedSince;
        internal bool Settled=>RailsDown==2 && Time.time-plantedSince>=.18f;
        void LinkShoes(){
            for(int n=0;n<2;n++){
                string side=n==0?"L":"R";
                var rail=Node("Skid"+side);var bars=Node("Struts"+side);
                if(!rail||!bars)continue;
                var carrier=rail.GetComponentInParent<AeroPart>(true);
                if(!carrier)continue;
                var runner=new Runner();
                runner.Initialize(carrier,rail,bars,n*2);
                if(runner.live)runners[n]=runner;
            }
            quietSince=Time.time;previousClang=Time.time+1;
        }
        static AudioClip AlloyImpact(){
            // Short, damped cross-tube resonances over the initial contact impulse.
            const int rate=24000;
            var wave=new float[8640];
            var dice=new System.Random(1602);
            double low=0;
            for(int i=0;i<wave.Length;i++){
                double t=i/(double)rate;
                double noise=dice.NextDouble()*2-1;
                low+=(noise-low)*.21;
                double partial(double hz,double decay)=>Math.Sin(2*Math.PI*hz*t)*Math.Exp(-t*decay);
                double impulse=.69*noise*Math.Exp(-t*192)+low*.8*Math.Exp(-t*36);
                double body=.37*partial(114,26)+.24*partial(188,27)+.11*partial(459,21)+.083*partial(967,19)+.062*partial(1680,25)+.036*partial(2789,29);
                wave[i]=(float)(.92*Math.Tanh((impulse+body)*1.62)*Math.Min(1,t*2800));
            }
            var clip=AudioClip.Create("AH16N cross tube contact",wave.Length,1,rate,false);
            clip.SetData(wave,0);return clip;
        }
        AudioSource LandingVoice(string title,bool sustain){
            var mount=new GameObject(title);
            mount.transform.SetParent(a.transform,false);
            mount.transform.localPosition=new V3(0,-1.13f,.22f);
            var speaker=mount.AddComponent<AudioSource>();
            speaker.playOnAwake=false;speaker.loop=sustain;speaker.volume=0;
            speaker.spatialBlend=1;speaker.dopplerLevel=.18f;
            speaker.minDistance=5;speaker.maxDistance=70;
            var refTrack=runners[0]?.carrier?.GetComponentInChildren<AudioSource>(true);
            if(refTrack)speaker.outputAudioMixerGroup=refTrack.outputAudioMixerGroup;
            return speaker;
        }
        // The game starts a separate looping source for sparking airframe
        // collisions. Broken parts can still report through their old parent.
        // Leave spark effects and impact physics untouched.
        internal static void InstallScrapeGuard(Harmony patches){
            var hook=AccessTools.DeclaredMethod(typeof(Aircraft),"ThrowSparks",new[]{typeof(V3),typeof(V3)});
            if(hook==null||AccessTools.Field(typeof(Aircraft),"scrapeSource")?.FieldType!=typeof(AudioSource)){
                LittleOwl.Log.LogWarning("Native scrape interface changed. Keeping game collision audio.");
                return;
            }
            patches.Patch(hook,postfix:new HarmonyMethod(typeof(FlightDeck),nameof(CheckStrike)));
        }
        static void CheckStrike(Aircraft __instance,V3 __0,AudioSource ___scrapeSource){
            if(!___scrapeSource||!LittleOwl.IsBird(__instance)||!__instance.LocalSim||
               !__instance.TryGetComponent<FlightDeck>(out var deck))return;
            deck.CheckScrape(___scrapeSource,__0);
        }
        readonly Collider[] contactArea=new Collider[24];
        AudioSource scrape;
        Transform rubbingPart;
        V3 rubbingPoint;
        float lastRub;
        bool Self(Collider c){
            if(!c)return false;
            if(c.attachedRigidbody&&c.attachedRigidbody==a.rb)return true;
            var owner=c.GetComponentInParent<UnitPart>();
            return owner&&owner.parentUnit==a&&!owner.IsDetached();
        }
        // Only queried during a spark, or briefly during its release. Require
        // an attached part AND a separate surface at the reported position.
        // A building edge or ship is valid even far above the radar terrain.
        Transform ContactAt(V3 p){
            if((p-a.transform.position).sqrMagnitude>64f)return null;
            int count=Physics.OverlapSphereNonAlloc(p,.12f,contactArea,Physics.AllLayers,QueryTriggerInteraction.Ignore);
            Transform body=null;
            bool surface=false;
            for(int i=0;i<count;i++){
                var c=contactArea[i];contactArea[i]=null;
                if(!c)continue;
                if(Self(c))body=c.transform;
                else surface=true;
            }
            return surface?body:null;
        }
        static void Silence(AudioSource s){
            if(!s)return;
            s.volume=0;
            s.Stop();
        }
        void CheckScrape(AudioSource source,V3 point){
            var part=isActiveAndEnabled&&a&&a.rb&&!a.disabled?ContactAt(point):null;
            if(!part){
                // Don't cut off a concurrent, genuine scrape on another part.
                if(source==scrape&&rubbingPart&&ContactAt(rubbingPart.TransformPoint(rubbingPoint)))return;
                Silence(source);
                scrape=null;rubbingPart=null;
                return;
            }
            scrape=source;rubbingPart=part;
            rubbingPoint=part.InverseTransformPoint(point);
            lastRub=Time.time;
        }
        void ReleaseScrape(){
            if(!scrape)return;
            if(rubbingPart&&scrape.volume>0){
                if(Time.time-lastRub<.045f)return;
                if(ContactAt(rubbingPart.TransformPoint(rubbingPoint)))return;
                scrape.volume=MoveTowards(scrape.volume,0,Time.unscaledDeltaTime*22f);
                if(scrape.volume>.002f)return;
            }
            Silence(scrape);
            scrape=null;rubbingPart=null;
        }
        void ResetShoes(){
            RailsDown=0;
            if(onShoe)quietSince=Time.time;
            onShoe=false;wasFalling=0;
            if(grind&&(footLevel>0||grind.volume>0||grind.isPlaying))Silence(grind);
            footLevel=0;
            if(knock&&(knock.volume>0||knock.isPlaying))Silence(knock);
            if(scrape)Silence(scrape);
            scrape=null;rubbingPart=null;
        }
        void ShoeFrame(){
            foreach(var runner in runners)runner?.Pose();
            if(!a||!a.rb||!a.LocalSim||a.rb.isKinematic||a.disabled){
                ResetShoes();
                return;
            }
            ReleaseScrape();
            if(!grind){
                grind=LandingVoice("Alloy slide",true);grind.clip=a.scrapeSound;
                var slide=OwlAudio.Get("Slide");
                if(slide)grind.clip=slide;
                knock=LandingVoice("Alloy contact",false);
                knock.clip=OwlAudio.Get("Contact");
            }
            float drift=0,sink=0;bool touched=false,loaded=false;
            int rails=0;
            void Probe(Transform p,float full){
                if(!Runner.Touch(p,full,out var hit))return;
                touched=true;
                loaded|=hit.distance<full-.0005f;
                var v=a.rb.GetPointVelocity(hit.point);
                if(hit.rigidbody)v-=hit.rigidbody.GetPointVelocity(hit.point);
                float normal=V3.Dot(v,hit.normal);
                float slide=(v-normal*hit.normal).magnitude;
                sink=Max(sink,-normal);
                float pressure=InverseLerp(.0005f,.013f,full-hit.distance);
                if(pressure>0&&!Self(hit.collider))drift=Max(drift,slide*Sqrt(pressure));
            }
            foreach(var runner in runners)if(runner!=null&&runner.Intact){
                loaded=false;
                Probe(runner.front,.1505f);Probe(runner.back,.171f);
                if(loaded)rails++;
            }
            float now=Time.time;
            if(rails==2&&RailsDown!=2)plantedSince=now;
            RailsDown=rails;
            if(touched&&!onShoe&&now-quietSince>.17f&&now-previousClang>.52f){
                float speed=Max(wasFalling,sink);
                if(speed>.21f){
                    if(!knock.clip)knock.clip=bump=AlloyImpact();
                    knock.pitch=1.02f-.075f*Clamp01(speed*.25f);
                    knock.volume=.25f+.65f*InverseLerp(.2f,3.4f,speed);
                    knock.Play();previousClang=now;
                }
            }
            if(!touched&&onShoe)quietSince=now;
            onShoe=touched;
            wasFalling=Max(-a.rb.linearVelocity.y,wasFalling-Time.deltaTime*18);
            // End the slide as soon as the last loaded shoe clears the
            // surface. Use a brief real-time fade to avoid an audio click.
            float level=rails>0?.68f*Sqrt(InverseLerp(.32f,8f,drift)):0;
            bool active=footLevel>0;
            float change=rails==0?Time.unscaledDeltaTime*17f:Time.deltaTime*(level>footLevel?7:4.8f);
            footLevel=MoveTowards(footLevel,level,change);
            if(grind.clip&&footLevel>.002f){
                grind.pitch=.78f+.28f*InverseLerp(0,11,drift);grind.volume=footLevel;
                if(!grind.isPlaying)grind.Play();
            }else if(active||grind.isPlaying){
                Silence(grind);footLevel=0;
            }
        }
        void FreeShoes(){
            ResetShoes();
            foreach(var runner in runners)runner?.Unseat();
            if(knock)Destroy(knock.gameObject);
            if(grind)Destroy(grind.gameObject);
            if(bump)Destroy(bump);
        }
    }
}
