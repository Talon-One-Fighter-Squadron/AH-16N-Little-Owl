using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Tilt=UnityEngine.Vector2;

namespace AH16N {
    // Short, restrained pendulum on the stowed hook. Slopes point along
    // the aircraft's right/forward axes. No independent body or joint.
    internal struct BasketSwing {
        const float Limit=.13165f; // tan(7.5 degrees), including rebound
        const float Spring=22f, Damping=4.5f, TwistLimit=.20f; // radians, about 11.5 degrees
        Tilt previous,lean,rate;
        V lastVelocity,lastDown;
        float wakePhase,previousTwist,twist,spin;
        bool primed;

        internal bool Moving=>previous.sqrMagnitude+lean.sqrMagnitude>0||twist!=0||previousTwist!=0||spin!=0;
        internal Tilt Sample(float alpha)=>Tilt.Lerp(previous,lean,alpha);
        internal float SampleTwist(float alpha)=>Lerp(previousTwist,twist,alpha);

        internal static Quaternion Rotation(Tilt slope,float swivel=0){
            // Shortest arc from straight down to (x,-1,z). The half-angle
            // form keeps tiny movements continuous without adding twist.
            var leanQ=new Quaternion(-slope.y,0,slope.x,1+Sqrt(1+slope.sqrMagnitude)).normalized;
            // Twist in the basket frame, about its own suspension axis.
            if(swivel==0)return leanQ;
            return leanQ*new Quaternion(0,Sin(.5f*swivel),0,Cos(.5f*swivel));
        }

        internal void Step(float dt,V velocity,Quaternion toLocal,V wind,V gravity,float yawRate=0){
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
            lag*=.85f/Sqrt(1f+lag.sqrMagnitude/(.75f*dt*dt));
            var flow=toLocal*(velocity-wind);
            var air=new Tilt(flow.x,flow.z);
            float speed=air.magnitude;
            Tilt target=new Tilt(load.x*.036f-air.x*(.00023f*speed),load.z*.020f-air.y*(.000073f*speed));
            // The long sides catch a crossflow. The swivel trails a change
            // of heading, then the restraint unwinds it as the turn stops.
            float turn=-flow.x*Min(.014f,speed*.00086f)-.33f*yawRate;
            // Vary the air load on the mesh in the fuselage wake. Drive the
            // spring, never the transform. No idle oscillation in a hover.
            if(flow.z>3f){
                wakePhase+=dt*(2.6f+.035f*Min(flow.z,55f));
                if(wakePhase>=20f*PI)wakePhase-=20f*PI;
                float wake=Min(1f,(flow.z-3f)/16f);
                float buffet=Sin(wakePhase),eddy=Sin(1.7f*wakePhase);
                target.x+=wake*(.029f*buffet+.014f*eddy);
                turn+=wake*(.021f*buffet-.029f*eddy);
                target.y+=wake*.006f*Sin(1.3f*wakePhase);
            }
            // Reserve lateral room even at high forward speed, then fit
            // the trailing angle into the remaining travel of the snubber.
            const float side=.118f;
            target.x*=side/Sqrt(side*side+target.x*target.x);
            float room=Limit*Limit-target.x*target.x;
            target.y*=Sqrt(room/(room+target.y*target.y));
            turn+=target.x*.48f;
            turn*=TwistLimit/Sqrt(TwistLimit*TwistLimit+turn*turn);
            Advance(dt,target.sqrMagnitude<.00000049f?Tilt.zero:target,lag,Abs(turn)<.0007f?0:turn);
        }
        internal void Settle(float dt){
            primed=false;
            if(Moving)Advance(dt,Tilt.zero);
        }
        void Advance(float dt,Tilt target,Tilt lag=default,float turn=0){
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
            previousTwist=twist;
            spin+=((turn-twist)*(primed?16f:30f)-spin*(primed?4.9f:8f))*dt;
            twist+=spin*dt;
            if(Abs(twist)>TwistLimit){
                twist=Clamp(twist,-TwistLimit,TwistLimit);
                if(spin*twist>0)spin=0;
            }
            if(turn==0&&twist*twist+spin*spin/16f<.00000004f)twist=spin=0;
        }
    }
}
