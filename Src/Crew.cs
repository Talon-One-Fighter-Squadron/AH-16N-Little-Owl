using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
namespace AH16N {
    // The local game's seated pilots are built for a deeper footwell.
    // Solve the limbs to this cockpit's moving controls without stretching the skeleton.
    internal sealed class Crew {
        readonly Pilot pilot;
        readonly Transform cabin,skull;
        Q lastHead;
        readonly List<Limb> links=new List<Limb>(4);
        internal Crew(Pilot p,Transform aircraft,Transform cyclic,Transform collective,Transform leftPedal,Transform rightPedal){
            pilot=p;cabin=aircraft;
            if(!p)return;
            var rig=p.GetComponentsInChildren<Transform>(true);
            Transform Locate(string item)=>Array.Find(rig,x=>x.name==item);
            skull=Locate("head");
            for(int i=0;i<2;i++){
                string s=i==0?"_L":"_R";float side=i==0?-1:1;
                var foot=Locate("foot"+s);
                Bind(Locate("thigh"+s),Locate("shin"+s),foot,Locate("foot"+s+"_end"),i==0?leftPedal:rightPedal,
                    new V(0,.098f,-.213f),new V(side*.006f,.072f,.202f),new V(.14f*side,1,.27f));
                bool stick=i==1;
                Bind(Locate("upperarm"+s),Locate("forearm"+s),Locate("hand"+s),Locate("hand"+s+"_end"),stick?cyclic:collective,
                    stick?new V(.047f,.427f,-.043f):new V(-.029f,.105f,.201f),
                    stick?new V(-.078f,-.014f,.142f):new V(.050f,-.045f,.131f),
                    new V(.64f*side,-.72f,-1.02f));
            }
        }
        void Bind(Transform a,Transform b,Transform c,Transform end,Transform target,V offset,V aim,V bend){
            if(a&&b&&c&&end&&target)links.Add(new Limb(a,b,c,end,target,offset,aim,bend));
        }
        internal void Pose(){
            if(!pilot||pilot.ejected||!cabin||!pilot.gameObject.activeInHierarchy)return;
            // The animator writes a new head pose after initialization.
            // Compensate for the seat rake once per new pose, including LOD
            // changes where a cached pose may be held across many frames.
            if(skull&&!pilot.dead&&skull.localRotation!=lastHead){
                skull.rotation=Q.AngleAxis(-8f,cabin.right)*skull.rotation;
                lastHead=skull.localRotation;
            }
            foreach(var joint in links)joint.Apply(cabin);
        }
        sealed class Limb {
            readonly Transform a,b,c,end,control;
            readonly V position,direction,pole;
            readonly Q ra,rb,rc;
            readonly float upper,lower;
            public Limb(Transform first,Transform second,Transform third,Transform limit,Transform goal,V p,V axis,V hint){
                a=first;b=second;c=third;end=limit;control=goal;
                position=p;direction=axis;pole=hint;
                ra=a.localRotation;rb=b.localRotation;rc=c.localRotation;
                upper=V.Distance(a.position,b.position);lower=V.Distance(b.position,c.position);
            }
            public void Apply(Transform basis){
                if(!a||!b||!c||!end||!control)return;
                a.localRotation=ra;b.localRotation=rb;c.localRotation=rc;
                var t=control.TransformPoint(position)-a.position;
                if(t.sqrMagnitude<.0001f||t.sqrMagnitude>1.8f)return;
                var axis=t.normalized;
                var bend=V.ProjectOnPlane(basis.TransformDirection(pole),axis).normalized;
                float d=Mathf.Clamp(t.magnitude,Mathf.Abs(upper-lower)+.001f,upper+lower-.003f);
                float x=(upper*upper+d*d-lower*lower)/(2*d);
                var elbow=axis*x+bend*Mathf.Sqrt(Mathf.Max(0,upper*upper-x*x));
                a.rotation=Q.FromToRotation(b.position-a.position,elbow)*a.rotation;
                b.rotation=Q.FromToRotation(c.position-b.position,a.position+d*axis-b.position)*b.rotation;
                c.rotation=Q.FromToRotation(end.position-c.position,control.TransformDirection(direction))*c.rotation;
            }
        }
    }
}
