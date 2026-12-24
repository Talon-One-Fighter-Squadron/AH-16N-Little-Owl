using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
namespace AH16N {
    internal sealed partial class Rider {
        readonly Transform tubeKit;
        Transform tube,stinger;
        StingerArt.Fold stingerRig;
        int equipped=-1;
        public static bool AntiAir(int seat)=>seat==2||seat==5;
        public static bool Specialist(int seat)=>seat==0||seat==3||AntiAir(seat);
        public bool HasTube=>tube&&tube.gameObject.activeSelf;
        public V TubeEnd=>tube.TransformPoint(0,0,AntiAir(equipped)?StingerArt.Muzzle:.595f);
        public V TubeRear=>tube.TransformPoint(0,0,AntiAir(equipped)?StingerArt.Rear:-.595f);
        public Q TubeLook=>tube.rotation;
        // End seats mirror the rack so the hardware is always on a free shoulder.
        static int Side(int idx)=>idx==0||idx==5?1:-1;
        void Equip(int idx){
            equipped=idx;
            bool aa=AntiAir(idx);
            if(aa&&!stinger)stinger=StingerArt.Create(Root,Side(idx)<0,out stingerRig);
            tube=aa?stinger:Specialist(idx)?tubeKit:null;
            if(tubeKit)tubeKit.gameObject.SetActive(tube==tubeKit);
            if(stinger)stinger.gameObject.SetActive(aa);
            if(tube)tube.localScale=new V(Side(idx),1,1);
        }
        // Twist above the belt, keeping the hips and boots fixed on the bench.
        // The eyes acquire first, then the shoulders follow to clear the cabin.
        static Q TrackSky(in Move m,Q upright,Q rest,float breath,ref V basePos){
            V line=Q.Inverse(upright)*m.sight;
            float yaw=Clamp(Atan2(line.x,line.z)*Rad2Deg,-76f,76f);
            float up=Atan2(line.y,Sqrt(line.x*line.x+line.z*line.z))*Rad2Deg;
            float seat=1-m.release;
            float forward=Lerp(7-.49f*up,36.5f-.09f*up,seat);
            Q target=upright*Q.AngleAxis(forward-5+.29f*breath-1.7f*m.shock,V.right)
                *Q.Euler(5,.85f*yaw,-Side(m.idx)*6f);
            float turn=Blend((m.draw-.105f)/.788f);
            Q chest=Q.Slerp(rest,target,turn);
            basePos=V.Lerp(basePos,chest*basePos,turn*seat);
            return chest;
        }
        void Carry(in Move m,ref V gun,ref Q gunRot){
            if(equipped!=m.idx)Equip(m.idx);
            if(!tube)return;
            stingerRig?.Set(m.draw);
            int s=Side(m.idx);
            Q back=poseR[1];
            V centre=poseP[1];
            float seated=1-Blend(m.dismount?m.release:m.hang);
            float rock=Sin(m.walk*PI*2)*m.run;
            float forward=.027f*rock-.026f*m.kneel;
            // Stow the two forward tubes below the pilot's side sightline.
            // Blend back to the shoulder harness on the existing exit curve.
            float door=(m.idx==0||m.idx==3)?seated:0f;
            V home=centre+back*new V(s*(.232f+.117f*seated+.085f*m.tubeClear),
                .189f+.049f*seated+.012f*rock-.19f*door,-.19f+.062f*seated+forward+.165f*m.tubeSwing);
            // Rotate toward the outside first. Both caps clear the helmet and
            // the shooter's rifle remains slung on the front of the vest.
            Q rack=back*Q.AngleAxis(s*(6+rock*3-4*m.kneel+7*m.tubeClear),V.forward)
                *Q.Euler(-89+11*m.kneel-39*m.tubeSwing,0,1);
            bool aa=AntiAir(m.idx);
            if(aa)home+=back*new V(s*.022f*(1-seated),.116f*m.kneel,0);
            if(m.draw<.0001f){
                tube.SetLocalPositionAndRotation(home,rack);
                return;
            }
            Q aim=m.sight.sqrMagnitude>.25f?Q.LookRotation(m.sight,m.vertical.sqrMagnitude>.5f?m.vertical:V.up):Q.identity;
            float knock=Max(0,m.shock);
            if(aa)RaiseStinger(m.draw,knock,s,home,rack,aim,seated);
            else{
                float amount=Blend((m.draw-.19f)/.79f);
                V at=poseP[s>0?10:4]+aim*new V(.047f*s,.123f,.114f);
                float sweep=Sin(PI*amount);
                V pos=V.Lerp(home,at,amount)+new V(.178f*s,.099f,.054f)*sweep;
                pos+=aim*new V(.004f*s,.008f,-.024f)*knock;
                Q rot=Q.Slerp(rack,aim*Q.Euler(-2.32f*knock,0,-2*s),amount);
                tube.SetLocalPositionAndRotation(pos,rot);
            }
            float sling=Blend(m.draw/.42f);
            V low=centre+back*new V(-.028f*s,.151f,.233f);
            gun=V.Lerp(gun,low,sling);
            gunRot=Q.Slerp(gunRot,back*Q.Euler(15,3,-s*121),sling);
        }
        void RaiseStinger(float draw,float shock,int s,V home,Q rack,Q aim,float seated){
            // Bring the launcher around the free shoulder, then settle the
            // sight beside the visor. Reversing draw retraces the same arc.
            float lift=Blend((draw-.254f)/.707f);
            float pivot=Blend((draw-.402f)/.537f);
            V eye=StingerArt.Eyepiece;eye.x*=s;
            V at=poseP[2]+aim*(new V(.079f*s,.051f,.182f)-eye);
            V clear=poseR[1]*new V(s>0?.165f:-.198f,.18f,.044f);
            float arc=Sin(PI*lift);
            V pos=V.Lerp(home,at,lift)+clear*arc;
            Q rot=Q.Slerp(rack,aim*Q.Euler(-1.65f*shock,0,0),pivot);
            pos+=aim*new V(.002f*s,.006f,-.017f)*(shock*lift);
            // Clear the door rim through the turn, then rest the cushion
            // above the shoulder. Only offset the tube, never steer its axis.
            float rim=-.283f+.018f*arc-StingerArt.Rear*(rot*V.forward).z;
            pos.z+=seated*Max(0,rim-pos.z);
            V up=rot*V.up;
            float gap=V.Dot(up,pos-poseP[s>0?10:4]);
            pos+=up*(Max(0,.102f-gap)*Blend((draw-.557f)/.119f));
            pos.z+=seated*Max(0,rim-pos.z);
            tube.SetLocalPositionAndRotation(pos,rot);
        }
        void ShoulderGrip(in Move m,int arm,ref V grip,ref V handDir,ref V elbow){
            if(m.draw<=.0001f||!HasTube)return;
            int s=Side(m.idx);
            bool same=arm==s;
            if(AntiAir(m.idx)){
                // Release the rifle one hand at a time. The support hand
                // meets the foregrip once it has swung around the vest.
                float bindHand=same?Blend((m.draw-.028f)/.266f):Blend((m.draw-.462f)/.47f);
                if(bindHand<=0)return;
                V mount=same?StingerArt.FiringHand:StingerArt.SupportHand;
                // Cup the inside rear edge of the foregrip with the off hand.
                if(!same)mount+=new V(-.018f,0,-.027f);
                mount.x*=s;
                Q rot=tube.localRotation;
                V anchor=tube.localPosition+rot*mount;
                V arc=poseR[1]*new V(arm*.091f,.071f,.108f)*Sin(PI*bindHand);
                V palm=rot*(same?new V(-arm*.043f,.009f,.087f):new V(-arm*.079f,.006f,.10f));
                grip=V.Lerp(grip,anchor,bindHand)+arc;
                handDir=V.Lerp(handDir,palm,bindHand);
                Q turn=same?Q.Slerp(poseR[1],rot,.73f*Blend((m.draw-.135f)/.30f)):poseR[1];
                elbow=V.Lerp(elbow,turn*new V(arm*(same?.81f:.52f),-.92f,-.24f),bindHand);
                return;
            }
            float reach=Blend((m.draw-(same?.058f:.338f))/(same?.345f:.566f));
            V at=tube.localPosition+tube.localRotation*new V(s*(same?.049f:-.119f),-.172f,.211f);
            float lift=Sin(PI*reach);
            V wrist=at+new V(arm*.12f,.08f,.123f)*lift;
            grip=V.Lerp(grip,wrist,reach);
            handDir=V.Lerp(handDir,new V(-arm*.038f,.041f,.078f),reach);
            elbow=V.Lerp(elbow,new V(arm*.534f,-1,-.09f),reach);
        }
    }
}
