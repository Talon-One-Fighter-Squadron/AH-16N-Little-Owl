using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using M=UnityEngine.Matrix4x4;

namespace AH16N {
    internal sealed partial class Rider {
        // Identical idle guards share the solution only within this frame.
        // Never retain a reference to a soldier. Hits and pickup still use each
        // person's own joint state, root and weapon transforms.
        sealed class PostSample {
            public readonly V[] p=new V[16];
            public readonly Q[] r=new Q[16];
            public readonly M[] skin=new M[16];
            public V vertical,left,right,offset;
            public Q collar,rack;
            public V home;
            public int frame=-1;
            public bool launcher,armed;
        }
        static readonly PostSample[] idleSamples=new PostSample[8];
        internal void Posture(in Move m){
            if(!native||fallen!=null||equipped!=m.idx||m.patrol!=1f||m.run!=0f||m.kneel!=1f||
               m.draw!=0f||m.shock!=0f||m.reach!=1f||m.release!=1f||m.hang!=1f){
                Pose(m);return;
            }
            var s=idleSamples[m.idx]??(idleSamples[m.idx]=new PostSample());
            int f=Time.frameCount;
            bool launcher=tube&&tube==javelin;
            bool armed=tube;
            if(s.frame!=f){
                Pose(m);
                s.vertical=m.vertical;s.left=m.soleNormalL;s.right=m.soleNormalR;s.offset=m.offset;
                s.launcher=launcher;s.armed=armed;
                s.collar=Q.Slerp(poseR[1],poseR[2],.43f);
                if(armed)tube.GetLocalPositionAndRotation(out s.home,out s.rack);
                poseP.CopyTo(s.p,0);poseR.CopyTo(s.r,0);joints.CopyTo(s.skin,0);
                s.frame=f;
            }else if(s.launcher==launcher&&s.armed==armed&&m.vertical==s.vertical&&m.soleNormalL==s.left
                &&m.soleNormalR==s.right&&m.offset.Equals(s.offset)){
                bool folding=lastPose.draw!=0;
                seated=-1;lastPose=m;
                s.p.CopyTo(poseP,0);s.r.CopyTo(poseR,0);s.skin.CopyTo(joints,0);
                if(seal)seal.SetLocalPositionAndRotation(poseP[2],s.collar);
                if(armed){
                    if(folding){
                        stingerRig?.Set(0);
                        if(launcher){JavelinArt.SetCover(javelin,0);ReleaseGloves();}
                    }
                    tube.SetLocalPositionAndRotation(s.home,s.rack);
                }
            }else if(s.offset.Equals(m.offset)){
                // Only the boots vary in the lower body. Recompute the upper
                // body on the individual's slope and keep its own sole normals.
                seated=-1;
                for(int leg=7;leg<=13;leg+=6){
                    int boot=leg+2;
                    poseP[leg]=s.p[leg];poseP[leg+1]=s.p[leg+1];
                    poseR[leg]=s.r[leg];poseR[leg+1]=s.r[leg+1];
                    joints[leg]=s.skin[leg];joints[leg+1]=s.skin[leg+1];
                    int k=leg==7?-1:1;
                    bool down=(leg==7)==((m.idx&1)==1);
                    Q turn=down?Q.Euler(66,k*9,0):Q.Euler(0,k*7,0);
                    V normal=leg==7?m.soleNormalL:m.soleNormalR;
                    if(normal.sqrMagnitude>.5f)turn=Q.FromToRotation(V.up,normal)*turn;
                    Bone(boot,s.p[boot],turn);
                }
                AnimatePose(in m,true);
            }else Pose(m);
        }
    }
}
