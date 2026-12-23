using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace AH16N {
    // Plan once on the actual landing surface. The small control polygon lives
    // in aircraft coordinates, mirrored so the requested door is always +X.
    // Only checked, ground-projected samples are handed to the walking pilot.
    internal sealed class GroundRoute {
        readonly GlobalPosition anchor;
        readonly float[] mark;
        readonly V[] path;
        internal float EntryZ {get;}
        internal float Length=>mark[mark.Length-1];
        internal V[] Points {
            get{
                V delta=anchor.ToLocalPosition()-path[0];
                if(delta.sqrMagnitude>.000001f)for(int i=0;i<path.Length;i++)path[i]+=delta;
                return path;
            }
        }
        internal V At(float metres){
            V[] points=Points;
            if(metres<=0)return points[0];
            if(metres>=Length)return points[points.Length-1];
            int lo=0,hi=mark.Length-1;
            while(hi-lo>1){
                int m=(lo+hi)/2;
                if(metres>mark[m])lo=m;else hi=m;
            }
            return V.Lerp(points[lo],points[hi],InverseLerp(mark[lo],mark[hi],metres));
        }
        GroundRoute(List<V> samples,float entry){
            EntryZ=entry;path=samples.ToArray();anchor=path[0].ToGlobalPosition();
            mark=new float[path.Length];
            for(int i=1;i<path.Length;i++)mark[i]=mark[i-1]+V.Distance(path[i-1],path[i]);
        }
        internal static GroundRoute Plan(Aircraft a,V pilotPosition,int side,bool hasBasket){
            // With the davit installed the basket occupies the starboard step.
            if(!a||(side!=1&&side!=-1)||(hasBasket&&side==1)||a.transform.up.y<.93f)return null;
            if(!Floor(pilotPosition+V.up*.65f,2.1f,out V start)||!Open(start))return null;
            var solver=new Planner(a,side,start);
            solver.Measure(a,hasBasket);
            return solver.Route();
        }

        static int Scenery=>PhysicsLayers.StaticsMask|PhysicsLayers.ShipsMask;
        static bool Floor(V top,float depth,out V point){
            bool hit=Physics.Raycast(top,V.down,out var h,depth,Scenery,QueryTriggerInteraction.Ignore);
            point=h.point;
            return hit&&h.normal.y>.875f&&point.y>WaterManager.GetPositionOnWater(point).y+.055f;
        }
        static bool Open(V point)=>!Physics.CheckCapsule(point+V.up*.345f,point+V.up*1.48f,.247f,
            Scenery,QueryTriggerInteraction.Ignore);

        sealed class Planner {
            const float Door=1.34f,SkidY=-1.26f;
            readonly Transform frame;
            readonly int side;
            readonly V start,from;
            readonly List<Rect> keepOut=new List<Rect>(20);
            readonly List<V> route=new List<V>(9),samples=new List<V>(92);
            float same=1.98f,opposite=1.98f,nose=3.04f,entry=-.025f;
            internal Planner(Aircraft air,int sign,V ground){
                frame=air.transform;side=sign;start=ground;
                V p=frame.InverseTransformPoint(ground);
                from=new V(side*p.x,0,p.z);
                // Skid and nose limits are x=.978, z=2.148 in the baked mesh.
                // Reserve a full shoulder width under the boom, and a wider
                // lane around the tail rotor at z=-5.077 on either side.
                keepOut.Add(Rect.MinMaxRect(-1.248f,-1.68f,1.248f,2.44f));
                keepOut.Add(Rect.MinMaxRect(-.915f,-4.03f,.915f,-1.63f));
                keepOut.Add(Rect.MinMaxRect(-1.54f,-6.16f,1.54f,-4.0f));
            }
            void Equipment(float x,float z,float halfWidth,float halfLength){
                float outer=Abs(x)+halfWidth;
                if(outer<.645f||outer>3.35f||Abs(z)>2.6f||halfLength>2.6f)return;
                var hazard=Rect.MinMaxRect(x-halfWidth-.27f,z-halfLength-.275f,x+halfWidth+.27f,z+halfLength+.275f);
                keepOut.Add(hazard);
                if(x>0){
                    same=Max(same,hazard.xMax+.47f);
                    // Leave enough space for the pilot to turn in at the
                    // forward door when a bench, gun or store fills the rear.
                    if(hazard.yMax>entry)entry=Max(.82f,hazard.yMax+.068f);
                }else opposite=Max(opposite,.47f-hazard.xMin);
                nose=Max(nose,hazard.yMax+.58f);
            }
            void MeasureKit(Transform mount,List<MeshRenderer> renderers){
                if(!mount||!mount.gameObject.activeInHierarchy)return;
                mount.GetComponentsInChildren(false,renderers);
                var toLocal=frame.worldToLocalMatrix;
                foreach(var r in renderers){
                    if(!r||!r.enabled)continue;
                    // Use local bounds to avoid inflating a rack's footprint
                    // whenever the aircraft parks diagonally on the runway.
                    var m=toLocal*r.transform.localToWorldMatrix;
                    var b=r.localBounds;
                    V c=m.MultiplyPoint3x4(b.center),e=b.extents;
                    if(c.y<SkidY-.1f||c.y>.65f)continue;
                    float x=Abs(m.m00)*e.x+Abs(m.m01)*e.y+Abs(m.m02)*e.z;
                    float z=Abs(m.m20)*e.x+Abs(m.m21)*e.y+Abs(m.m22)*e.z;
                    Equipment(side*c.x,c.z,x,z);
                }
            }
            internal void Measure(Aircraft air,bool basket){
                // The wing bodies may no longer be children of the fuselage.
                // Query the actual parts and any separately spawned stores.
                if(basket)Equipment(1.79f*side,.015f,.393f,.766f);
                var wm=air.weaponManager?air.weaponManager:air.GetComponentInChildren<WeaponManager>(true);
                if(!wm||wm.hardpointSets==null)return;
                var renderers=new List<MeshRenderer>(32);
                for(int j=0;j<Min(6,wm.hardpointSets.Length);j++){
                    var set=wm.hardpointSets[j];
                    if(set==null||set.hardpoints==null||set.hardpoints.Count==0)continue;
                    var hp=set.hardpoints[0];
                    if(hp==null)continue;
                    if(j<2&&hp.part)MeasureKit(hp.part.transform,renderers);
                    var item=hp.GetSpawnedPrefab();
                    if(item&&(!hp.part||!item.transform.IsChildOf(hp.part.transform)))
                        MeasureKit(item.transform,renderers);
                }
            }
            internal GroundRoute Route(){
                if(!Clear(from)||entry>1.82f)return null;
                // Try the short approach first. Widen the turn for a post or
                // parked obstacle, or tighten it when close to a roof edge.
                if(from.x>0&&Try(0,true))return new GroundRoute(samples,entry);
                if(Try(0,false)||Try(.85f,false)||Try(-.245f,false))return new GroundRoute(samples,entry);
                return null;
            }
            bool Clear(V p){
                for(int i=0;i<keepOut.Count;i++){
                    var box=keepOut[i];
                    if(p.x>=box.xMin&&p.x<=box.xMax&&p.z>=box.yMin&&p.z<=box.yMax)return false;
                }
                return true;
            }
            void Via(float x,float z){
                var p=new V(x,0,z);
                if((p-route[route.Count-1]).sqrMagnitude>.0004f)route.Add(p);
            }
            bool Try(float extra,bool direct){
                route.Clear();route.Add(from);
                float lane=same+extra,far=opposite+extra,front=nose+extra;
                if(!direct){
                    if(from.x<=0){
                        if(from.z<front){
                            if(from.z<2.44f&&from.x> -far)Via(-far,from.z);
                            if(from.z<2.44f)Via(-far,front);
                        }
                        // A crossing is legal only in front of the chin turret.
                        Via(lane,front);
                    }else if(from.x<lane&&Abs(from.z-entry)>.44f){
                        Via(lane,from.z);
                    }
                    Via(lane,entry);
                }else if(from.x>Door+.6f&&Abs(from.z-entry)>.4f){
                    Via(Door+.53f,entry);
                }
                route.Add(new V(Door,0,entry));
                samples.Clear();samples.Add(start);
                V prev=from;
                // Trim each corner to a tangent quadratic, then test the
                // actual curve. Never smooth a checked path through a wall.
                for(int i=1;i<route.Count-1;i++){
                    V pivot=route[i],back=route[i-1]-pivot,ahead=route[i+1]-pivot;
                    float radius=Min(.86f,Min(back.magnitude,ahead.magnitude)*.425f);
                    V a=pivot+back.normalized*radius,b=pivot+ahead.normalized*radius;
                    if(!Trace(ref prev,a))return false;
                    for(int j=1;j<=6;j++){
                        float u=j/6f;
                        if(!Trace(ref prev,V.Lerp(V.Lerp(a,pivot,u),V.Lerp(pivot,b,u),u)))return false;
                    }
                }
                return Trace(ref prev,route[route.Count-1])&&
                    Abs(frame.InverseTransformPoint(samples[samples.Count-1]).y-SkidY)<.28f;
            }
            bool Trace(ref V previous,V end){
                int steps=Max(1,CeilToInt((end-previous).magnitude/.265f));
                V last=samples[samples.Count-1];
                for(int i=1;i<=steps;i++){
                    V p=V.Lerp(previous,end,i/(float)steps);
                    if(!Clear(p)||(previous.x<0&&p.x>=0&&p.z<2.44f))return false;
                    V target=frame.TransformPoint(new V(side*p.x,SkidY,p.z));
                    target.y=last.y+.465f;
                    if(!Floor(target,.94f,out V floor)||!Open(floor))return false;
                    V step=floor-last;step.y=0;
                    if(Abs(floor.y-last.y)>.06f+.53f*step.magnitude)return false;
                    // Both feet need support, including along a quay or roof.
                    if(step.sqrMagnitude>.0001f){
                        V rim=V.Cross(step.normalized,V.up)*.174f;
                        for(int sign=-1;sign<=1;sign+=2){
                            if(!Floor(floor+rim*sign+V.up*.165f,.33f,out _))return false;
                        }
                    }
                    samples.Add(floor);last=floor;
                }
                previous=end;
                return true;
            }
        }
    }
}
