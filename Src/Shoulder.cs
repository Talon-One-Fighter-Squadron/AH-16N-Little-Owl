using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
namespace AH16N {
    internal sealed partial class Rider {
        readonly Transform tube;
        public static bool Specialist(int seat)=>seat==0||seat==2||seat==3||seat==5;
        public bool HasTube=>tube&&tube.gameObject.activeSelf;
        public V TubeEnd=>tube.TransformPoint(0,0,.595f);
        public Q TubeLook=>tube.rotation;
        // End seats mirror the rack so the hardware is always on a free shoulder.
        static int Side(int idx)=>idx==0||idx==5?1:-1;
        void Carry(Move m,ref V gun,ref Q gunRot){
            if(!tube)return;
            bool has=Specialist(m.idx);
            if(tube.gameObject.activeSelf!=has)tube.gameObject.SetActive(has);
            if(!has)return;
            int s=Side(m.idx);
            var scale=new V(s,1,1);
            if(!tube.localScale.Equals(scale))tube.localScale=scale;
            Q back=poseR[1];
            V centre=poseP[1];
            float seated=1-Blend(m.dismount?m.release:m.hang);
            float amount=Blend((m.draw-.19f)/.79f);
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
            V shoulder=poseP[s>0?10:4];
            V at=shoulder+new V(.047f*s,.123f,.114f);
            Q aim=m.sight.sqrMagnitude>.25f?Q.LookRotation(m.sight,m.vertical.sqrMagnitude>.5f?m.vertical:V.up):Q.identity;
            at=shoulder+aim*(at-shoulder);
            float sweep=Sin(PI*amount);
            float knock=Max(0,m.shock);
            V pos=V.Lerp(home,at,amount)+new V(.178f*s,.099f,.054f)*sweep;
            pos+=aim*new V(.004f*s,.008f,-.024f)*knock;
            Q rot=Q.Slerp(rack,aim*Q.Euler(-2.32f*knock,0,-2*s),amount);
            tube.SetLocalPositionAndRotation(pos,rot);
            if(m.draw<.0001f)return;
            float sling=Blend(m.draw/.42f);
            V low=centre+back*new V(-.028f*s,.151f,.233f);
            gun=V.Lerp(gun,low,sling);
            gunRot=Q.Slerp(gunRot,back*Q.Euler(15,3,-s*121),sling);
        }
        void ShoulderGrip(Move m,int arm,ref V grip,ref V handDir,ref V elbow){
            if(!HasTube||m.draw<=.0001f)return;
            int s=Side(m.idx);
            bool same=arm==s;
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
