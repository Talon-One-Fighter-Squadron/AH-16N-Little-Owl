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
        // Test a finite launch segment against the rotor in the Owl's frame.
        // A distant or lower aircraft must not block an unrelated shot.
        internal static bool CrossesDisc(UnityEngine.Transform craft,V from,V direction,float length){
            if(length<=0||(craft.position-from).sqrMagnitude>(length+5f)*(length+5f))return false;
            var p=craft.InverseTransformPoint(from);
            var d=craft.InverseTransformDirection(direction);
            float start=0,end=length;
            const float bottom=1.28f-.22f,top=1.28f+.22f;
            if(System.Math.Abs(d.y)<.000001f){
                if(p.y<bottom||p.y>top)return false;
            }else{
                float a=(bottom-p.y)/d.y,b=(top-p.y)/d.y;
                start=System.Math.Max(0f,System.Math.Min(a,b));
                end=System.Math.Min(length,System.Math.Max(a,b));
                if(start>end)return false;
            }
            float speed=d.x*d.x+d.z*d.z;
            float t=speed<.000001f?start:UnityEngine.Mathf.Clamp(-(p.x*d.x+p.z*d.z)/speed,start,end);
            float x=p.x+t*d.x,z=p.z+t*d.z;
            return x*x+z*z<=4.42f*4.42f;
        }
    }
}
