using UnityEngine;
using NuclearOption.Networking;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
namespace AH16N {
    // A dismounted team has no invisible anchor on the aircraft. Each guard is a
    // registered surface Unit with its own native collision, signature and damage.
    internal sealed partial class Perimeter {
        public readonly Sentry[] soldiers=new Sentry[8];
        internal Transport carrier;
        // Formation ends the transport link. Keep only the transform needed
        // to check the aircraft's swept area while it is still in the lane.
        internal Transform dropFrame;
        public int placed,falling;
        public bool released;
        bool complete;
        public void Register(int i,Sentry unit){
            if(soldiers[i])return;
            soldiers[i]=unit;unit.detail=this;placed++;
        }
        public void Release(){
            complete=true;CheckFormation();
        }
        internal void CheckFormation(){
            if(!complete||released||falling>0)return;
            foreach(var person in soldiers)
                if(person&&!person.lost&&person.unit&&!person.unit.disabled&&!person.holding)return;
            if(carrier)dropFrame=carrier.transform;
            released=true;carrier=null;formedAt=Time.time;
            foreach(var person in soldiers)if(person)person.AllowCapture();
        }
    }
    internal sealed partial class Sentry : MonoBehaviour {
        internal Perimeter detail;
        internal bool lost;
        bool recovering;
        Rider.Move arrival;
        Q restPlane;
        float floorLift;
        internal V impulse;
        V leftAnkle,rightAnkle;
        bool readyFloor;
        internal Container unit;
        internal Rider person;
        internal int seat;
        internal float age;
        internal bool cleared,holding,contributing;
        GlobalPosition landing,end;
        V bearing;
        Q contact,run,guard;
        float distance;
        BoxCollider body;
        internal void Bind(Container c){
            if(unit)return;
            unit=c;
            body=c.GetComponent<BoxCollider>();
            var rig=c.transform.Find("LB_Rider");
            if(rig){person=new Rider(rig,c.transform,false);person.EnableFormation();}
            if(c.rb){
                if(!c.rb.isKinematic){c.rb.linearVelocity=V.zero;c.rb.angularVelocity=V.zero;}
                c.rb.useGravity=false;c.rb.isKinematic=true;
            }
            landing=end=(c.transform.position-.645f*V.up).ToGlobalPosition();
            guard=run=contact=c.transform.rotation;
            age=7;
        }
        internal void Begin(int slot,V from,V destination,Q onRope,Q look,Rider.Move hook,Rider previous=null){
            arrival=hook;readyFloor=false;holding=false;
            seat=slot;
            landing=from.ToGlobalPosition();end=destination.ToGlobalPosition();
            bearing=V.ProjectOnPlane(destination-from,V.up);
            distance=bearing.magnitude;
            run=distance<.05f?look:Q.LookRotation(bearing.normalized,V.up);
            contact=onRope;guard=look;age=0;
            if(previous!=null){
                recovering=true;age=-1.32f;
                float size=Rider.Size(slot);
                person.Place(from+V.up*(.416f*size),onRope,size);
                person.Recover(previous);
            }
            Advance(0);
        }
        internal void AllowCapture(){
            if(lost)return;
            cleared=true;TakePost();
            if(unit&&unit.IsServer&&!unit.disabled&&!contributing){unit.ModifyCaptureStrength(1);contributing=true;}
        }
        public void Lost(){
            if(lost||embarked)return;
            lost=true;
            OnLoss();
            if(unit&&unit.IsServer&&contributing){unit.ModifyCaptureStrength(-1);contributing=false;}
            if(person!=null&&person.Root){
                person.Root.SetParent(null,true);
                person.Root.gameObject.AddComponent<LastPose>().Begin(person,seat,transform,impulse);
            }
            detail?.CheckFormation();
            enabled=false;
        }
        static float Smooth(float t)=>Rider.Blend(t);
        // Fit one plane to the knee pad, the toe of the folded foot and the
        // supporting sole. Solve again at their projected hillside locations.
        void Fit(V at,Q heading,float size){
            int k=(seat&1)==1?-1:1;
            Q basis=heading;floorLift=0;
            V a=new V(k*.182f,0,.099f),b=new V(k*.231f,0,-.25f),c=new V(-k*.17f,0,.365f);
            V Probe(V contact){
                V p=at+basis*(contact*size);
                if(Transport.Surface(p+V.up*.78f,1.56f,out V result))return result;
                return p;
            }
            for(int t=0;t<3;t++){
                V knee=Probe(a),back=Probe(b),front=Probe(c);
                V n=V.Cross(back-knee,front-knee).normalized;
                if(n.y<0)n=-n;
                if(n.y<.78f)break;
                basis=Q.FromToRotation(V.up,n)*heading;
                floorLift=Clamp(V.Dot(knee-at,n)/Max(.78f,n.y),-.11f,.11f);
            }
            restPlane=basis;
            V Up(V point){
                if(!Transport.Support(at+basis*(point*size)+.74f*V.up,1.5f,out _,out V n))return V.up;
                return Q.Inverse(basis)*n;
            }
            leftAnkle=Up(k<0?b:c);rightAnkle=Up(k>0?b:c);
            readyFloor=true;
        }
        static float Step(V ground,Q facing,float x,float step,float size){
            float f=Repeat(step,1);
            float lead=f<.5f?.5f-2*f:Smooth(2*f-1)-.5f;
            V foot=ground+facing*(new V(x,0,lead*.626f+.05f)*size);
            return Transport.Surface(foot+V.up*.51f,1.14f,out V p)?Clamp((p.y-foot.y)/size,-.142f,.14f):0;
        }
        void Advance(float dt){
            if(embarked)return;
            if(!unit||unit.disabled){Lost();return;}
            if(person==null||!person.Root)return;
            if(holding&&onPost){Guard(dt);return;}
            age+=dt;
            float settle=.24f;
            float duration=Max(.34f,distance/2.63f+.24f);
            float progress=Clamp01((age-settle)/duration);
            float accel=Smooth(progress/.24f)*Smooth((1-progress)/.27f);
            // Cubic start and end velocity with constant speed on the middle span.
            float d=progress<.2f?progress*progress*2.5f:progress>.8f?.8f-(1-progress)*(1-progress)*2.5f:progress-.1f;
            d=Clamp01(d/.8f);
            V baseAt=V.Lerp(landing.ToLocalPosition(),end.ToLocalPosition(),d);
            if(!holding&&Transport.Surface(baseAt+V.up*1.7f,3.9f,out V floor))baseAt.y=floor.y;
            float kneel=Smooth((age-settle-duration+.06f)/.68f);
            float pivot=Smooth((age-.08f)/.49f);
            Q rot=Q.Slerp(Q.Slerp(contact,run,pivot),guard,Smooth((progress-.63f)/.45f));
            float walk=d*distance/1.252f;
            if(!holding){
                transform.SetPositionAndRotation(baseAt+V.up*.645f,rot);
                if(body){
                    float height=Lerp(1.68f,1.316f,kneel)*Rider.Size(seat);
                    body.center=new V(0,height*.5f-.645f,.043f);
                    body.size=new V(.514f,height,.526f);
                }
            }
            bool justArrived=!holding&&kneel>.9998f;
            holding=kneel>.9998f;
            if(holding)baseAt=transform.position-V.up*.645f;
            // A step from the bench arrives in a low ready stance. A
            // rappeller releases the line before bringing the rifle forward.
            bool onFoot=arrival.dismount&&!recovering;
            float strike=recovering?0:Sin(Clamp01(age/(onFoot?.341f:.397f))*PI);
            float gettingUp=recovering?1-Smooth((age+.56f)/.59f):0;
            float size=Rider.Size(seat);
            float swing=Sin(walk*PI*2);
            float heightAtRest=(seat&1)==1?.422f:.412f;
            if(!readyFloor&&kneel>0)Fit(end.ToLocalPosition(),guard,size);
            float y=Lerp(.81f,heightAtRest,Max(kneel,gettingUp))-(onFoot?.119f:.164f)*strike-.033f*accel*swing*swing;
            Q slope=readyFloor?Q.Slerp(rot,restPlane,kneel):rot;
            V center=baseAt+V.up*(floorLift*kneel)+size*(slope*new V(.021f*accel*swing,y,0));
            person.Place(center,slope,size);
            var move=arrival;move.idx=seat;move.now=Time.time;move.reach=move.hang=1;
            move.release=recovering||onFoot?1:Smooth(age/.315f);move.landing=strike;move.walk=walk;move.run=accel;
            move.kneel=Max(kneel,gettingUp);
            if(recovering)person.Rise((age+1.32f)/.73f);
            move.patrol=cleared?1:0;move.vertical=Q.Inverse(slope)*V.up;
            move.soleNormalL=leftAnkle;move.soleNormalR=rightAnkle;
            if(accel>.001f){
                move.soleL=accel*Step(baseAt,rot,-.117f,walk+.5f,size);
                move.soleR=accel*Step(baseAt,rot,.117f,walk,size);
            }
            person.Pose(move);
            person.Render();
            Footing(baseAt,rot,kneel,accel,seat);
            if(justArrived){
                // Each launcher can cover the last arrivals from a fitted
                // position. Capture and patrol still wait for the whole team.
                if(detail!=null&&person.HasTube&&rounds>0)TakePost();
                detail?.CheckFormation();
            }
        }
        void LateUpdate()=>Advance(Time.deltaTime);
    }
}
