using System;

namespace AH16N {
    // The stick is a vector. Apply one gain to both axes so pulling diagonally
    // still commands the same pitch/roll direction, even near the outside edge.
    internal struct ControlResponse {
        static float Ease(float u) => u*u*(3f-2f*u);
        static float Gain(float radius,int percent){
            if(percent<=0||radius>=.50f)return 1f;
            return 1f-percent*.01f*(1f-Ease(radius*2f));
        }
        internal static void Cyclic(ref float pitch,ref float roll,int percent){
            float rr=pitch*pitch+roll*roll;
            if(percent<=0||rr>=.25f)return;
            float gain=Gain((float)Math.Sqrt(rr),percent);
            pitch*=gain;roll*=gain;
        }
        internal static float Pedals(float yaw,int percent) => yaw*Gain(Math.Abs(yaw),percent);

        // Time constants in seconds for each of two first-order stages.
        // Use a shared pole for both cyclic axes so diagonals stay coordinated.
        // Stick travel, not airspeed or a target heading, sets the blend.
        const float FineLag=0.049f, CommandLag=0.026f, PedalLag=0.024f;
        const float Direct=0.04f, Knee=0.44f;
        struct Pair {
            float first,second;
            internal float Track(float wanted,float decay,float direct) {
                first=wanted+(first-wanted)*decay;
                second=first+(second-first)*decay;
                if(Math.Abs(wanted-second)<.000002f && Math.Abs(first-wanted)<.000002f)
                    first=second=wanted;
                return second+(wanted-second)*direct;
            }
            internal float Last=>second;
        }
        bool valid;
        Pair longitudinal,lateral,tail;
        static float Decay(float dt,float tau) => tau<=0f?0f:(float)Math.Exp(-dt/tau);
        static float Ease01(float u) => Ease(Math.Min(1f,Math.Max(0f,u)));
        internal void Shape(ref float pitch,ref float roll,ref float yaw,float dt) {
            float radius=(float)Math.Sqrt(pitch*pitch+roll*roll);
            // Count a recent deflection as well. Recentring after a hard bank
            // must use the quick setting until the remaining demand is small.
            float strength=Math.Max(radius,(float)Math.Sqrt(longitudinal.Last*longitudinal.Last+lateral.Last*lateral.Last));
            float blend=Ease01((strength-.075f)/(Knee-.075f));
            float time=FineLag+(CommandLag-FineLag)*blend;
            float pedalTravel=Math.Max(Math.Abs(yaw),Math.Abs(tail.Last));
            float pedalTime=PedalLag*(1f-.4f*Ease01((pedalTravel-.095f)/.42f));
            // Never replay stick history across pauses or changes of aircraft.
            bool restart=!valid||dt<=0f||dt>.1f;
            float disc=restart?0f:Decay(dt,time);
            float pedals=restart?0f:Decay(dt,pedalTime);
            valid=true;
            pitch=longitudinal.Track(pitch,disc,Direct);
            roll=lateral.Track(roll,disc,Direct);
            yaw=tail.Track(yaw,pedals,Direct);
        }

        // Collective has no fixed center. Only blend small, fast changes. A
        // held lever converges to its exact position even if it isn't at 50%.
        bool primed;
        float current;
        internal float Lever(float request,float dt,int milliseconds){
            float distance=Math.Abs(request-current);
            if(!primed||milliseconds<=0||dt<=0f||dt>.10f||distance>=.08f||
                distance<.00001f||request<=0f||request>=1f){
                primed=true;
                return current=request;
            }
            float large=Ease(Math.Max(0f,(distance-.015f)/.065f));
            float memory=(float)Math.Exp(-1000f*dt/milliseconds)*(1f-large);
            return current=request+(current-request)*memory;
        }
    }
}
