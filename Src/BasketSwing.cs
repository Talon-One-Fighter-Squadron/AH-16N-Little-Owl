using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Tilt=UnityEngine.Vector2;

namespace AH16N {
    // Short, restrained pendulum on the stowed hook. Slopes point along
    // the aircraft's right/forward axes. No independent body or joint.
    internal struct BasketSwing {
        const float Limit=.13165f; // tan(7.5 degrees), including rebound
        const float Spring=22f, Damping=4.5f;
        Tilt previous,lean,rate;
        V lastVelocity,lastDown;
        float wakePhase;
        bool primed;

        internal bool Moving=>previous.sqrMagnitude+lean.sqrMagnitude>0;
        internal Tilt Sample(float alpha)=>Tilt.Lerp(previous,lean,alpha);

        internal static Quaternion Rotation(Tilt slope){
            // Shortest arc from straight down to (x,-1,z). The half-angle
            // form keeps tiny movements continuous without adding twist.
            return new Quaternion(-slope.y,0,slope.x,1+Sqrt(1+slope.sqrMagnitude)).normalized;
        }

        internal void Step(float dt,V velocity,Quaternion toLocal,V wind,V gravity){
            // Differentiate in world space so yaw and floating-origin shifts
            // don't manufacture sideways accelerations.
            V delta=velocity-lastVelocity;
            lastVelocity=velocity;
            bool valid=primed && delta.sqrMagnitude<64f;
            primed=true;
            var load=toLocal*(valid?gravity-delta/dt:gravity);
            // In a coordinated turn the effective load can point straight
            // through the floor. Allow the sling to lag the rolling mount.
            // Pure heading changes about the hook must not kick the basket.
            V carry=valid?toLocal*lastDown:V.down;
            lastDown=new Quaternion(-toLocal.x,-toLocal.y,-toLocal.z,toLocal.w)*V.down;
            Tilt lag=carry.y<-.99f?new Tilt(carry.x,carry.z):Tilt.zero;
            lag*=.62f/Sqrt(1f+lag.sqrMagnitude/(.75f*dt*dt));
            var flow=toLocal*(velocity-wind);
            var air=new Tilt(flow.x,flow.z);
            float speed=air.magnitude;
            Tilt target=new Tilt(load.x,load.z)*.020f-air*(.000073f*speed);
            // Vary the air load on the mesh in the fuselage wake. Drive the
            // spring, never the transform. No idle oscillation in a hover.
            if(flow.z>3f){
                wakePhase+=dt*(2.6f+.035f*Min(flow.z,55f));
                if(wakePhase>=20f*PI)wakePhase-=20f*PI;
                float wake=Min(1f,(flow.z-3f)/16f);
                target.x+=wake*(.012f*Sin(wakePhase)+.006f*Sin(1.7f*wakePhase));
                target.y+=wake*.006f*Sin(1.3f*wakePhase);
            }
            // Compress large inputs gradually before reaching the stop.
            target*=Limit/Sqrt(Limit*Limit+target.sqrMagnitude);
            Advance(dt,target.sqrMagnitude<.00000049f?Tilt.zero:target,lag);
        }
        internal void Settle(float dt){
            primed=false;
            if(Moving)Advance(dt,Tilt.zero);
        }
        void Advance(float dt,Tilt target,Tilt lag=default){
            previous=lean;
            lean+=lag;
            // The restraint damps the last motion quickly on skid contact.
            rate+=((target-lean)*(primed?Spring:31f)-rate*(primed?Damping:7f))*dt;
            lean+=rate*dt;
            if(lean.sqrMagnitude>Limit*Limit){
                lean=lean.normalized*Limit;
                rate-=lean*(Max(0,Tilt.Dot(lean,rate))/(Limit*Limit));
            }
            if(target.sqrMagnitude==0 && lean.sqrMagnitude+rate.sqrMagnitude/Spring<.00000004f)
                lean=rate=Tilt.zero;
        }
    }
}
