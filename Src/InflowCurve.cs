using System;

namespace AH16N {
    // Scalar air velocity through the disc, in the game's units. The rotor
    // still calculates each blade's forces, drag and torque on the next step.
    internal static class InflowCurve {
        internal const float End = 32f;
        const float Begin = 24f;
        const float LoadingScale = .20f;
        const float MaxRelief = .18f;

        // The game's hold mode treats collective outside +/- 10 points of
        // neutral as a climb/descent request. Centre that window near the
        // measured trim, once on engagement, so it won't move under the pilot.
        internal static float HoverCenter(float mass){
            if(!(mass>0) || float.IsInfinity(mass))return .48f;
            return Math.Max(.355f,Math.Min(.555f,.00026f*mass+.019f));
        }

        internal static float Airflow(float previous,float nativeNext,float load,
            float speedSquared,float skidHeight,float radius,float dt){
            if(!(dt>0f && dt<=.1f && radius>0f && !float.IsInfinity(radius) && load>0f &&
                load<10000f && speedSquared>=0f && speedSquared<End*End) ||
                float.IsNaN(skidHeight) || float.IsInfinity(skidHeight) ||
                float.IsNaN(previous) || float.IsInfinity(previous))return nativeNext;

            // Ground relief is strongest at skid contact. The slope goes to zero
            // at each end to keep landings and departures smooth on slopes.
            float h=Math.Min(1f,Math.Max(0f,skidHeight)/(1.5f*radius));
            float close=1f-h*h;
            float relief=MaxRelief*close*close/(1f+speedSquared/225f);
            // Use hover induced velocity as the speed scale for through-flow.
            // A lightly loaded disc clears its own wake at a lower airspeed.
            // Limit the transition speed at high transient disc loads.
            float hover=LoadingScale*(float)Math.Sqrt(load);
            float speedScaleSq=Math.Max(1f,Math.Min(20.25f,1.05f*hover*hover));
            float through=(float)Math.Sqrt(1f+speedSquared/speedScaleSq);
            float target=hover*(1f-relief)/through;
            // Keep the native time response. Fade back to the original update
            // in forward flight. No acceleration or attitude correction here.
            float next=previous+(target-previous)*dt;
            if(speedSquared<=Begin*Begin)return next;
            float u=((float)Math.Sqrt(speedSquared)-Begin)/(End-Begin);
            return next+(nativeNext-next)*(u*u*(3f-2f*u));
        }
    }
}
