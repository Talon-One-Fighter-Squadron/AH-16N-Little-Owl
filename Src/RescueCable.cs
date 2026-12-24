using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
namespace AH16N {
    // Unilateral constraint at the centre of the suspended load. Each step
    // accounts for motion of the fairlead, slack, paying out and winching in.
    // GlobalPosition keeps a swinging load independent of world origin shifts.
    internal sealed class RescueCable : System.IDisposable {
        internal const float Limit=24, Hook=1.31f, Tare=28, Dock=.048f;
        const float centre=.238f;
        readonly Transform head,box;
        readonly Aircraft aircraft;
        readonly FlightDeck deck;
        BasketSwing swing;
        Vector2 shownTilt;
        float payoutTime;
        readonly LineRenderer wire;
        readonly V[] wirePoints=new V[17];
        readonly Material finish;
        GlobalPosition cg,lastTop;
        V velocity,normal=V.up;
        Q rotation;
        float reel,flat;
        internal float Paid { get; private set; }
        internal bool Down {get; private set;}
        internal bool Wet {get; private set;}
        internal float Gap {get; private set;}
        internal float Tension {get; private set;}
        internal float Rest {get; private set;}
        internal V Velocity=>velocity;
        internal Q Orientation=>rotation;
        internal V Base=>cg.ToLocalPosition()-rotation*V.up*centre;
        internal static bool Surface(V p,float range,out V floor,out V up,out bool wet){
            var sea=WaterManager.GetPositionOnWater(p);
            bool hit=Physics.Raycast(p,V.down,out var h,range,PhysicsLayers.StaticsMask|PhysicsLayers.ShipsMask,QueryTriggerInteraction.Ignore);
            wet=!hit||h.point.y<sea.y-.01f;
            floor=wet?sea:h.point;up=wet?V.up:h.normal;
            return floor.y<=p.y+.3f && floor.y>=p.y-range && (!wet||WaterManager.IsUnderWater(floor-V.up*.2f));
        }
        internal RescueCable(Aircraft a,Transform arm,Transform cradle){
            aircraft=a;head=arm;box=cradle;
            deck=a.GetComponent<FlightDeck>();
            var g=new GameObject("Winch cable"){layer=14};g.transform.SetParent(head,false);
            wire=g.AddComponent<LineRenderer>();wire.useWorldSpace=true;
            wire.widthMultiplier=.016f;wire.numCornerVertices=2;wire.numCapVertices=2;
            wire.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;
            finish=new Material(head.GetComponentInChildren<MeshRenderer>(true).sharedMaterial);
            if(finish.HasProperty("_BaseColor"))finish.SetColor("_BaseColor",new Color(.22f,.211f,.191f));
            finish.SetTexture("_BaseMap",Texture2D.whiteTexture);
            finish.DisableKeyword("_METALLICSPECGLOSSMAP");
            finish.DisableKeyword("_NORMALMAP");
            finish.DisableKeyword("_OCCLUSIONMAP");
            if(finish.HasProperty("_OcclusionMap"))finish.SetTexture("_OcclusionMap",Texture2D.whiteTexture);
            finish.SetFloat("_Metallic",.4f);finish.SetFloat("_Smoothness",.34f);
            wire.sharedMaterial=finish;wire.positionCount=wirePoints.Length;
            Park();
        }
        internal void Park(bool releasing=false){
            swing=default;
            if(releasing)payoutTime=Time.time;
            else shownTilt=Vector2.zero;
            Paid=Dock;reel=0;Tension=0;Down=Wet=false;Rest=0;Buoyancy=Draft=flat=0;normal=V.up;
            rotation=head.rotation;
            var b=head.position-head.up*(Hook+Paid);
            cg=(b+head.up*centre).ToGlobalPosition();lastTop=head.position.ToGlobalPosition();
            velocity=aircraft.rb?aircraft.rb.GetPointVelocity(head.position):V.zero;
            if(!releasing)box.SetPositionAndRotation(b,rotation);
            wire.enabled=false;
        }
        internal void StepDocked(float dt){
            if((deck&&deck.RailsDown>0)||aircraft.radarAlt<.08f){
                swing.Settle(dt);
                return;
            }
            var v=aircraft.rb.GetPointVelocity(head.position);
            swing.Step(dt,v,Q.Inverse(head.rotation),aircraft.GetWindVelocity(),Physics.gravity);
        }
        internal void StopDocked(){
            swing=default;
        }
        internal void DrawDocked(){
            if(!swing.Moving&&shownTilt.sqrMagnitude==0)return;
            Vector2 next=swing.Sample((Time.time-Time.fixedTime)/Time.fixedDeltaTime);
            if(next.sqrMagnitude>0&&(next-shownTilt).sqrMagnitude<1e-9f)return;
            shownTilt=next;
            // Both parts share the aircraft parent. Keep the hook tip seated
            // in the snubber, including between physics steps.
            var mount=head.localRotation;
            var tilt=mount*BasketSwing.Rotation(next);
            var socket=head.localPosition-mount*V.up*Dock;
            box.SetLocalPositionAndRotation(socket-tilt*V.up*Hook,tilt);
        }
        // Six independent volumes at the centres of the Blender flotation
        // packs. Fraction submerged follows the rounded ends of the section.
        // The open mesh drains freely. Treat the sealed rails separately.
        static readonly V[] pads={
            new V(-.320f,.346f,-.394f),new V(.320f,.346f,-.394f),
            new V(-.320f,.346f,.394f),new V(.320f,.346f,.394f),
            new V(0,.352f,-.698f),new V(0,.352f,.698f)};
        readonly float[] levels=new float[6];
        readonly V[] offsets=new V[6];
        internal float Buoyancy {get; private set;}
        internal float Draft {get; private set;}
        void SampleSea(V p){
            for(int i=0;i<pads.Length;i++){
                offsets[i]=rotation*(pads[i]-V.up*centre);
                levels[i]=WaterManager.GetPositionOnWater(p+offsets[i]).y;
            }
        }
        V Hydro(V p,float level,float passenger,float mass,out V buoyUp){
            float depth=level-p.y+centre;
            float displaced=7.65f*InverseLerp(.01f,.34f,depth);
            V moment=V.zero;
            for(int i=0;i<6;i++){
                // Seawater density x width x height x length x corner factor.
                float volume=.115f*.147f*(i<4?.302f:.438f)*.825f;
                float fill=InverseLerp(-.0735f,.0735f,levels[i]-p.y-offsets[i].y);
                float supported=1025f*volume*Mathf.Lerp(fill,fill*fill*(3-2*fill),.52f);
                displaced+=supported;
                moment+=offsets[i]*supported;
            }
            // A seated survivor is partially immersed; residual weight stays
            // on the hoist even with the entire collar under the waterline.
            displaced+=passenger*.82f*InverseLerp(.065f,.95f,depth);
            buoyUp=(V.up-V.ClampMagnitude(V.ProjectOnPlane(moment,V.up)*.028f,.24f)).normalized;
            Buoyancy=displaced*Abs(Physics.gravity.y);
            float wet=SmoothStep(0,1,InverseLerp(.002f,.34f,depth));
            V drag=new V(velocity.x*1.92f,velocity.y*(6.7f+1.65f*Abs(velocity.y)),velocity.z*2.2f);
            return V.up*(Buoyancy/mass)-drag*wet;
        }
        internal void Step(float dt,bool retract,float passenger){
            if(dt<=0||!aircraft.rb)return;
            V top=head.position,start=lastTop.ToLocalPosition(),p=cg.ToLocalPosition();
            V vTop=(top-start)/dt;
            lastTop=top.ToGlobalPosition();
            if((top-start).sqrMagnitude>225){Park();return;}
            float mass=Tare+passenger;
            V ray=new V(p.x,Max(top.y+.2f,p.y+.65f),p.z);
            bool below=Surface(ray,Limit+Hook+5,out V floor,out V up,out bool sea);
            Wet=below&&sea;
            Buoyancy=Draft=0;
            bool touching=Wet&&p.y-centre<floor.y+.22f;
            if(touching)SampleSea(p);
            // The operator pays out to the waterline plus a small slack
            // allowance. The line and buoyancy determine the actual depth.
            float deck=below?floor.y+(sea?-.389f:.013f):-100000;
            float goal=Limit;
            if(below){
                // Support the shallow draft in hover. As the survivor loads the
                // basket, take up the slack to keep the collars above the wash.
                float allowance=sea?-.087f-.158f*SmoothStep(0,1,InverseLerp(20,94,passenger)):.047f;
                goal=Clamp(top.y-deck-Hook+allowance,Dock,Limit);
            }
            if(retract)goal=Dock;
            float error=goal-Paid;
            float speed=(retract?passenger>5?2.27f:3.17f:3.45f);
            float target=Sign(error)*Min(Min(speed,Sqrt(2f*4.3f*Abs(error))),Abs(error)*5.8f);
            reel=MoveTowards(reel,target,dt*5.4f);
            float change=Clamp(reel*dt,Min(error,0),Max(error,0));
            if(Abs(error)<.003f){change=error;reel=0;}
            V impulse=V.zero;
            int sub=Max(2,CeilToInt(dt/.005f));
            float h=dt/sub;
            for(int j=0;j<sub;j++){
                V eye=V.Lerp(start,top,(j+1f)/sub);
                Paid=Clamp(Paid+change/sub,Dock,Limit);
                float reach=Paid+Hook-centre;
                V q=p-eye;
                float range=q.magnitude;
                V dir=range>.001f?q/range:V.down;
                // More inertia with a survivor. Aerodynamic drag and cable
                // damping both oppose motion rather than pulling to a pose.
                V side=V.ProjectOnPlane(velocity-vTop,dir);
                float lockIn=1-SmoothStep(0,1,InverseLerp(.07f,1.35f,Paid));
                V accel=Physics.gravity-velocity*(.22f*velocity.magnitude/mass)-side*(.44f+4.5f*lockIn);
                accel+=V.ProjectOnPlane(-head.up*reach-q,dir)*(16*lockIn);
                if(touching)accel+=Hydro(p,floor.y,passenger,mass,out up);
                velocity+=accel*h;
                p+=velocity*h;
                if(!sea&&p.y<deck+centre){
                    p.y=deck+centre;
                    velocity.y=Max(0,velocity.y);
                    float drag=Exp(-9*h);
                    velocity.x*=drag;velocity.z*=drag;
                }
                // The guide on the davit catches inward swing as the upper
                // bow passes the rescue step. Leave the free span unrestricted.
                if(Paid<1.95f){
                    V outward=head.right;
                    float room=.092f+SmoothStep(0,1,InverseLerp(1.26f,1.95f,Paid))*reach;
                    float intrusion=-V.Dot(p-eye,outward)-room;
                    if(intrusion>0){
                        p+=outward*intrusion;
                        float closing=Max(0,-V.Dot(velocity-vTop,outward));
                        velocity+=outward*closing;
                        impulse-=outward*(closing*mass);
                    }
                }
                q=p-eye;range=q.magnitude;
                if(range>reach){
                    dir=q/range;
                    float excess=range-reach;
                    // The hoist cannot push. Apply equal and opposite impulses
                    // only when the paid-out length has actually gone taut.
                    float dv=Max(0,V.Dot(velocity-vTop,dir)-change/dt);
                    p-=dir*excess;
                    velocity-=dir*dv;
                    impulse+=dir*(dv*mass);
                }
            }
            cg=p.ToGlobalPosition();
            V cable=V.ClampMagnitude(impulse/dt,mass*3.4f*9.81f);
            Tension=cable.magnitude;
            float moving=SmoothStep(0,1,InverseLerp(Dock,.57f,Paid));
            var rb=aircraft.rb;
            // The mount already includes the empty litter. Transfer its
            // weight to the side frame rather than charging for it twice.
            V support=V.Lerp(rb.worldCenterOfMass,top,.38f);
            rb.AddForceAtPosition(cable*moving,support,ForceMode.Force);
            rb.AddForce(-Physics.gravity*(Tare*moving+passenger*(moving-1)),ForceMode.Force);
            V desired=V.Slerp(V.up,(top-p).normalized,.8f);
            Draft=Wet?Max(0,floor.y-p.y+centre):0;
            Gap=Wet?Max(0,p.y-centre-floor.y+.292f-.158f*SmoothStep(0,1,InverseLerp(20,94,passenger))):below?p.y-centre-deck:999;
            flat=MoveTowards(flat,Clamp01(1-Gap/.37f),dt*6);
            desired=V.Slerp(desired,up,flat);
            normal=V.Slerp(normal,desired,1-Exp(-dt*8.5f));
            V fwd=V.ProjectOnPlane(head.forward,normal);
            if(fwd.sqrMagnitude>.01f)
                rotation=Q.Slerp(rotation,Q.LookRotation(fwd,normal),1-Exp(-dt*3.5f));
            rotation=Q.Slerp(head.rotation,rotation,moving);
            Down=below&&Gap<.086f&&up.y>.79f&&Abs(velocity.y)<.8f;
            Rest=Down?Min(Rest+dt,10):0;
        }
        internal void Draw(){
            V a=head.position,b=Base;
            var q=rotation;
            if(Paid<.56f){
                float k=SmoothStep(0,1,InverseLerp(Dock,.56f,Paid));
                var guide=head.rotation;
                if(shownTilt.sqrMagnitude>0){
                    // Only carry the last rendered tilt through the first
                    // fraction of payout. An immediate recall must also settle.
                    float t=(Time.time-payoutTime)/.4f;
                    if(t>=1)shownTilt=Vector2.zero;
                    else guide*=BasketSwing.Rotation(shownTilt*SmoothStep(1,0,t));
                }
                b=V.Lerp(a-head.up*Paid-guide*V.up*Hook,b,k);q=Q.Slerp(guide,q,k);
            }
            box.SetPositionAndRotation(b,q);
            bool show=Paid>Dock+.001f;
            wire.enabled=show;
            if(!show)return;
            V tip=b+q*V.up*Hook;
            var span=tip-a;
            float slack=Max(0,Paid-span.magnitude);
            // Free spans bow with speed. Slack is visible after touchdown.
            float bow=Min(.48f,.45f*Sqrt(slack*Paid));
            V cross=V.ProjectOnPlane(-velocity,span);
            V curve=V.ClampMagnitude(cross*.004f,.16f)*Clamp01(Paid/8)+
                    (V.down*.36f+head.right*.89f)*bow;
            for(int i=0;i<wirePoints.Length;i++){
                float t=(float)i/(wirePoints.Length-1);
                wirePoints[i]=a+span*t+curve*(4*t*(1-t));
            }
            wire.SetPositions(wirePoints);
        }
        public void Dispose(){
            if(wire)Object.Destroy(wire.gameObject);
            if(finish)Object.Destroy(finish);
        }
    }
}
