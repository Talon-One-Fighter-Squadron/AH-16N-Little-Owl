using V=UnityEngine.Vector3;
namespace AH16N {
    // Inputs in metres. Seat arcs are measured in the aircraft's current
    // frame so a bank, sideslip or backwards flight cannot swap the gunners.
    internal static class AirArc {
        internal const float Radius=2f*1852f;
        internal static bool Inside(V delta){
            float sq=delta.sqrMagnitude;
            return sq>=12*12&&sq<=Radius*Radius;
        }
        internal static bool Side(int seat,V local){
            float outboard=seat==2?-local.x:seat==5?local.x:0;
            if(outboard<=0)return false;
            // Keep both fore and aft centerlines clear. Limit upward motion
            // under the disc, and downward motion beside the bench and skids.
            float beam=outboard*outboard;
            float ahead=local.z*local.z;
            return ahead<=1.96f*beam&&local.y*local.y<=(local.y>0?.033f:.25f)*(beam+ahead);
        }
        internal static bool ClearsRotor(V muzzle,V ray){
            if(ray.y<=0)return true;
            // Stay below the swept area until outboard of the blade tips.
            float t=(1.28f-muzzle.y)/ray.y;
            if(t<=0)return false;
            float x=muzzle.x+t*ray.x,z=muzzle.z+t*ray.z;
            return x*x+z*z>4.42f*4.42f;
        }
        internal static bool Ground(V delta)=>delta.y*delta.y<=(delta.y<0?.0064f:2.5f)*(delta.x*delta.x+delta.z*delta.z);
    }
}
