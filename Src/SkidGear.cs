using System;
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
            internal void Initialize(UnitPart p,Transform shoe,Transform bars,int n){
                carrier=p;rail=shoe;legs=bars;rest=rail.localPosition;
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
            static float Rise(Transform point,float travel){
                float d=Touch(point,travel,out var hit)?hit.distance:travel;
                return Clamp(.1312f-d,-.042f,.112f);
            }
            internal void Pose(){
                if(!Intact){
                    if(live){
                        live=false;
                        if(rail){rail.localPosition=rest;rail.localRotation=Q.identity;}
                        if(legs){legs.localPosition=V3.zero;legs.localRotation=Q.identity;legs.localScale=V3.one;}
                    }
                    return;
                }
                // Read the current interpolated surface positions. Wheel spin and axle
                // prediction are not appropriate for the fixed skids.
                float f=Rise(front,.1505f),b=Rise(back,.171f);
                if(Abs(f-leading)+Abs(b-trailing)<.00022f)return;
                leading=f;trailing=b;
                float mid=.5f*(f+b);
                var q=Q.AngleAxis(-Atan2(f-b,1.533f)*Rad2Deg,V3.right);
                var contact=new V3(0,-.770f,.2565f);
                rail.localRotation=q;
                rail.localPosition=rest+contact+V3.up*mid-q*contact;
                // Keep the cross tube feet engaged with both saddles and the
                // upper ends buried in their sockets. No accumulated rotations.
                legs.localScale=new V3(1,1-mid/.704f,1);
                legs.localPosition=V3.up*(-.734f*mid/.704f+mid);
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
        void ShoeFrame(){
            foreach(var runner in runners)runner?.Pose();
            if(!a||!a.rb||!a.LocalSim||a.rb.isKinematic||a.disabled){
                RailsDown=0;
                if(grind&&grind.isPlaying)grind.Stop();
                return;
            }
            if(!grind){
                grind=LandingVoice("Alloy slide",true);grind.clip=a.scrapeSound;
                knock=LandingVoice("Alloy contact",false);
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
                drift=Max(drift,slide*Sqrt(pressure));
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
                    if(!bump)bump=AlloyImpact();
                    knock.clip=bump;
                    knock.pitch=1.02f-.075f*Clamp01(speed*.25f);
                    knock.volume=.25f+.65f*InverseLerp(.2f,3.4f,speed);
                    knock.Play();previousClang=now;
                }
            }
            if(!touched&&onShoe)quietSince=now;
            onShoe=touched;
            wasFalling=Max(-a.rb.linearVelocity.y,wasFalling-Time.deltaTime*18);
            float level=touched?.68f*Sqrt(InverseLerp(.32f,8f,drift)):0;
            footLevel=MoveTowards(footLevel,level,Time.deltaTime*(level>footLevel?7:4.8f));
            if(grind.clip&&footLevel>.002f){
                grind.pitch=.78f+.28f*InverseLerp(0,11,drift);grind.volume=footLevel;
                if(!grind.isPlaying)grind.Play();
            }else if(grind.isPlaying)grind.Stop();
        }
        void FreeShoes(){
            if(knock)Destroy(knock.gameObject);
            if(grind)Destroy(grind.gameObject);
            if(bump)Destroy(bump);
        }
    }
}
