using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace AH16N {
    internal sealed partial class RescueCable {
        WaterRide ride;
        // The engine exposes a mean water plane. Use three travelling components
        // for local slope and velocity. Evaluate once per tick, not per float or
        // per substep. Never change the game's pickup or shoreline surface.
        struct WaterRide {
            internal bool active;
            internal float heave,travel;
            float travelSpeed,contact,clock,strength;
            V along,cross,slant,gradient,load,tilt,rate;
            GlobalPosition anchor;
            static float Ease(float x,float a,float b)=>SmoothStep(0,1,InverseLerp(a,b,x));
            static V Planar(V p)=>new V(p.x,0,p.z);
            internal float Surface(V arm)=>heave+Clamp(V.Dot(gradient,arm),-.063f,.063f);
            void Wave(V dir,V d,float k,float phase,float amplitude){
                float angle=k*V.Dot(dir,d)-Sqrt(9.81f*k)*clock+phase;
                heave+=amplitude*Sin(angle);
                gradient+=dir*(amplitude*k*Cos(angle));
            }
            internal void Step(float dt,bool wet,V p,V right,V forward,float passenger,
                float u,float sideMass,float draft){
                if(!active&&wet){
                    active=true;
                    anchor=p.ToGlobalPosition();
                    V wind=LevelInfo.i?Planar(LevelInfo.i.GetWind()):V.zero;
                    float speed=wind.magnitude;
                    // Hold the bearing through this pickup so gusts do not spin
                    // a wave around the basket. Only local offsets enter phase.
                    along=speed>.1f?wind/speed:new V(.8f,0,.6f);
                    V broad=new V(-along.z,0,along.x);
                    cross=along*.6f+broad*.8f;
                    slant=along*.28f-broad*.96f;
                    strength=.89f+.32f*Ease(speed,0,16);
                    clock=Repeat(Time.fixedTime,59f);
                }
                float water=wet?Ease(draft,.012f,.18f):0;
                contact=MoveTowards(contact,water,dt*5.8f);
                heave=0;gradient=load=V.zero;
                clock+=dt;
                float compression=0;
                if(contact>0){
                    V d=p-anchor.ToLocalPosition();
                    float wave=strength*contact*(1-.26f*Clamp01(passenger/100));
                    Wave(along,d,1.03f,.74f,.042f*wave);
                    Wave(cross,d,1.62f,3.12f,.024f*wave);
                    Wave(slant,d,2.35f,5.03f,.012f*wave);
                    if(sideMass!=0){
                        // Same normalized clock as the animated grip, pull over
                        // the side rail and hip contact (.604 of the seat cycle).
                        float hand=Ease(u,.064f,.21f)*(1-Ease(u,.285f,.456f));
                        float seat=Ease(u,.479f,.578f)*(1-Ease(u,.582f,.658f));
                        float rail=Ease(u,.068f,.306f)*(1-Ease(u,.365f,.709f));
                        float scale=contact*Clamp(Abs(sideMass)*.01f,.6f,1.18f);
                        // Immersed legs damp the centre's heave during boarding.
                        // Limit additional travel when loading into a trough.
                        float braced=Ease(u,0,.15f)*(1-Ease(u,.675f,.9f));
                        heave*=1-.54f*braced;
                        compression=Min((.054f*hand+.067f*seat)*scale,.077f);
                        // A positive right-hand normal lowers the right rim.
                        load=scale*(Planar(right).normalized*(Sign(sideMass)*(.144f*rail+.031f*hand))
                             -Planar(forward).normalized*(.025f*rail+.068f*seat));
                    }
                }
                // Effective cable and cradle compliance during contact. Return
                // to the free-hanging constraint before the cabin transfer.
                int steps=Max(1,CeilToInt(dt/.012f));
                float h=dt/steps;
                for(int i=0;i<steps;i++){
                    travelSpeed+=(148f*(compression-travel)-10f*travelSpeed)*h;
                    travel+=travelSpeed*h;
                }
                if(contact<=0&&tilt.sqrMagnitude<1e-7f&&rate.sqrMagnitude<1e-5f&&Abs(travel)+Abs(travelSpeed)<.0001f)
                    this=default;
            }
            internal void Tilt(float dt,V support,ref Q rotation){
                // Damped roll and pitch about the centre of flotation. Let the
                // loaded rail sink, then return through level as the hips settle.
                V target=V.ClampMagnitude(load-gradient+Planar(support)*(.25f*contact),.195f);
                int steps=Max(1,CeilToInt(dt/.012f));
                float h=dt/steps;
                for(int i=0;i<steps;i++){
                    rate+=((target-tilt)*79f-rate*9.7f)*h;
                    tilt+=rate*h;
                }
                V current=rotation*V.up;
                V axis=V.Slerp(current,(V.up+V.ClampMagnitude(tilt,.211f)).normalized,contact);
                rotation=Q.FromToRotation(current,axis)*rotation;
            }
        }
    }
}
