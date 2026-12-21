using System.Collections.Generic;
using UnityEngine;
using NuclearOption.Networking;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
namespace AH16N {
    public sealed partial class LittleOwl {
        // Observe only. Vanilla still owns shock, damage, kills and scoring.
        static void BlastMotion(V __0,float __1)=>LastPose.Blast(__0,__1);
        static void FragMotion(float __0,V __1)=>LastPose.Blast(__1,__0);
    }
    internal sealed partial class LastPose {
        struct Pulse {internal V point;internal float time,energy;internal int scene;}
        static readonly Pulse[] recent=new Pulse[12];
        static int write;
        static readonly List<LastPose> bodies=new List<LastPose>();
        int blastCount;
        float blastSpeed,lastAt;
        void OnEnable(){bodies.Add(this);}
        void OnDisable(){bodies.Remove(this);}
        internal static void Blast(V point,float energy){
            if(energy<=.001f||!Application.isPlaying)return;
            var prior=recent[(write+recent.Length-1)%recent.Length];
            if(prior.energy==energy&&Time.time-prior.time<.035f&&(prior.point-point).sqrMagnitude<.0001f)return;
            var e=new Pulse{point=point,time=Time.time,energy=energy,
                scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle};
            recent[write]=e;write=(write+1)%recent.Length;
            for(int j=bodies.Count-1;j>=0;j--){
                var body=bodies[j];if(body&&body.rider!=null)body.React(e);
            }
        }
        // Some hits retire the Unit one physics tick after the visual effect.
        void CatchRecent(){
            int scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            foreach(var pulse in recent)
                if(pulse.energy>0&&pulse.scene==scene&&Time.time-pulse.time>=0&&Time.time-pulse.time<.085f)React(pulse);
        }
        void React(Pulse pulse){
            V origin=basePosition.ToLocalPosition();
            V middle=origin+frame*((pos[0]+pos[1]+pos[2])*(scale/3f));
            V offset=middle-pulse.point;
            float dist=offset.magnitude;
            // Short, bounded visual kick. Secondary impacts can wake a settled
            // pose. Nearby bursts have diminishing effect on an airborne body.
            float intensity=Clamp(Sqrt(pulse.energy),.015f,12);
            float range=1.16f+intensity*4.17f;
            if(dist>=range)return;
            V from=pulse.point+V.up*.28f;
            if(dist>2&&Physics.Linecast(from,middle+V.up*.115f,out var hit,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore)&&hit.distance>.32f)return;
            float falloff=1-dist/range;
            float kick=Min(7.31f,.91f+intensity*2.11f)*falloff*falloff;
            if(kick<.115f)return;
            if(blastCount>0&&Time.time-lastAt<.32f)kick*=.48f;
            blastCount++;lastAt=Time.time;
            V away=Q.Inverse(frame)*offset;
            V side=V.ProjectOnPlane(away,V.up);
            if(side.sqrMagnitude<.001f)side=V.right;
            away=(side.normalized+V.up*Clamp(.69f+away.normalized.y,.09f,1.34f)).normalized;
            V rotation=V.Cross(V.up,away)*(.54f*kick);
            for(int j=0;j<used;j++){
                V velocity=(pos[j]-prev[j])/interval;
                float lift=j==0||j==1?.956f:j==2||j==16?1.12f:j>=25?.81f:1.03f;
                V delta=away*(kick*lift)+V.Cross(rotation,pos[j]-pos[1]);
                if(j==3||j==19||j==20)delta+=.14f*kick*V.up;
                V next=V.ClampMagnitude(velocity+delta/scale,airborne?Max(velocity.magnitude,9.6f):7.6f);
                prev[j]=pos[j]-next*interval;
            }
            blastSpeed=kick;awakeFor=2.58f;
        }
        void FollowFloor(ref V origin){
            // Re-centre without changing world positions. Keep the floor under
            // a rolling or sliding body current when the terrain changes slope.
            V p=V.ProjectOnPlane(pos[0],V.up);
            if(p.sqrMagnitude<.4356f)return;
            V newBase=origin+frame*(p*scale);
            if(!Transport.Surface(newBase+V.up*1.72f,3.86f,out V floor))return;
            V delta=Q.Inverse(frame)*(floor-origin)/scale;
            for(int i=0;i<used;i++){pos[i]-=delta;prev[i]-=delta;}
            basePosition=floor.ToGlobalPosition();origin=floor;
            MeasureFloor(floor);rider.Place(floor,frame,scale);
        }
    }
}
