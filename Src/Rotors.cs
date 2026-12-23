using System;
using System.Reflection;
using UnityEngine;
using HarmonyLib;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace AH16N {
    // The collision layer matches SwashRotor. BulletSim finds IDamageable on the
    // exact collider object. Pass damage to the game's existing tail drive index.
    internal sealed class TailVane:MonoBehaviour,IDamageable {
        internal TailAssembly hub;
        internal int index;
        internal float reach=.852f;
        internal V axis;
        internal float shift;
        internal Q align;
        internal BoxCollider outline;
        internal void SetLength(float r){
            reach=r;
            outline.size=new V(.109f,Mathf.Max(.012f,r-.104f),.024f);
            transform.localPosition=axis*((r+.104f)*.5f)+V.forward*shift;
            outline.enabled=r>.127f;
        }
        public void TakeDamage(float pierce,float blast,float affected,float fire,float impact,PersistentID source){
            if(hub==null||!hub.drive||!hub.aircraft||!hub.aircraft.IsServer||hub.drive.IsDetached())return;
            // Blast from one explosion already reaches the transmission. Do not
            // count a second full blast on each moving vane.
            if(pierce>hub.armor.pierceArmor)hub.BulletHit(this,pierce,source);
            if(impact>0)hub.Strike(this,Mathf.Max(.113f,reach-Mathf.Clamp(impact*.0056f,.062f,.55f)),impact,source);
        }
        public void ApplyDamage(float pierce,float blast,float fire,float impact){}
        public void TakeShockwave(V pos,float pressure,float power){}
        public void Break(V velocity,V offset){}
        public ArmorProperties GetArmorProperties()=>hub.armor;
        public Unit GetUnit()=>hub.aircraft;
        public Transform GetTransform()=>transform;
        public float GetMass()=>.74f*Mathf.Clamp01(reach/.852f);
    }

    internal sealed class TipFragment:MonoBehaviour {
        internal AeroPart origin;
    }
    internal sealed class TailAssembly:IDisposable {
        internal Aircraft aircraft;
        internal AeroPart drive;
        internal readonly ArmorProperties armor=new ArmorProperties{pierceArmor=9,blastArmor=20,pierceTolerance=2,blastTolerance=3,fireTolerance=2,overpressureLimit=12};
        static readonly FieldInfo slow=AccessTools.Field(typeof(DuctedFan),"slowMesh"),fast=AccessTools.Field(typeof(DuctedFan),"fastMesh"),
            rpmField=AccessTools.Field(typeof(DuctedFan),"rpm"),thrustField=AccessTools.Field(typeof(DuctedFan),"currentThrust");
        readonly TailVane[] leaves=new TailVane[4];
        readonly Collider[] others=new Collider[48];
        readonly Pose[] obstaclePoses=new Pose[48];
        DuctedFan fan;
        Transform disk;
        Mesh intact,blurred,damaged,blur;
        // Visuals read the same cut lengths and damaged geometry as the drive.
        internal TailVane[] Vanes=>leaves;
        internal Mesh VaneShape=>damaged?damaged:intact;
        internal Mesh VaneSweep=>blur?blur:blurred;
        internal Transform FanDisk=>disk;
        V previous;
        bool tracking,disabled;
        float lastHealth=100f;
        readonly int mask=~((int)PhysicsLayers.IgnoreCollisionsMask|(int)PhysicsLayers.ExclusionZonesMask|(int)PhysicsLayers.MusicAreaMask);
        internal TailAssembly(Aircraft craft,DuctedFan motor,int layer){
            aircraft=craft;fan=motor;drive=motor.GetComponent<AeroPart>();
            disk=drive.transform.Find("Tail rotor");
            intact=slow.GetValue(fan) as Mesh;blurred=fast.GetValue(fan) as Mesh;
            if(!disk||!intact||!blurred){LittleOwl.Log.LogWarning("Tail assembly missing. Verify matching AH-16N files.");return;}
            int k=0;
            foreach(int angle in new[]{54,95,234,275}){
                var o=new GameObject("AH16N tail blade "+(k+1)){layer=layer};
                o.transform.SetParent(disk,false);
                var v=leaves[k]=o.AddComponent<TailVane>();
                v.hub=this;v.index=k;v.shift=((k%2)-.5f)*.054f;
                float a=angle*Mathf.Deg2Rad;
                v.axis=new V(-Mathf.Cos(a),Mathf.Sin(a),0);
                v.align=Q.LookRotation(V.forward,v.axis);
                v.transform.localRotation=v.align;
                v.outline=o.AddComponent<BoxCollider>();
                v.SetLength(.852f);k++;
            }
            fan.OnEngineDisable+=Failed;
        }
        static readonly object noThrust=0f;
        void Failed(){disabled=true;if(fan)thrustField.SetValue(fan,noThrust);}
        public void Dispose(){
            if(fan)fan.OnEngineDisable-=Failed;
            foreach(var leaf in leaves)if(leaf){leaf.hub=null;UnityEngine.Object.Destroy(leaf.gameObject);}
            if(damaged)UnityEngine.Object.Destroy(damaged);
            if(blur)UnityEngine.Object.Destroy(blur);
        }
        // Use the drive's native penetration response for gunfire. A bullet
        // through a vane must not deliver the same damage as a solid collision.
        internal void BulletHit(TailVane blade,float pierce,PersistentID owner){
            if(blade.reach<=.127f)return;
            float before=drive.hitPoints;
            drive.TakeDamage(pierce,0,1,0,0,owner);
            if(!drive||drive.IsDetached())return;
            float lost=before-drive.hitPoints;
            lastHealth=drive.hitPoints;
            if(lost<=0||!blade)return;
            float reach=Mathf.Max(.113f,blade.reach-Mathf.Min(.55f,lost*.006f));
            if(blade.reach-reach>.053f)Fragment(blade,reach);
            Shorten(blade,reach);
        }
        internal void Strike(TailVane blade,float reach,float energy,PersistentID owner){
            if(!aircraft||!aircraft.IsServer||!drive||drive.IsDetached()||blade.reach<=.127f||energy<=0)return;
            if(blade.reach-reach>.053f)Fragment(blade,reach);
            Shorten(blade,reach);
            drive.TakeDamage(0,0,1,0,energy,owner);
            lastHealth=drive.hitPoints;
        }
        static readonly FieldInfo vanePaint=AccessTools.Field(typeof(DuctedFan),"slowMaterial");
        void Fragment(TailVane v,float r){
            if(!intact||!intact.isReadable||!drive||!drive.rb||
                !aircraft.rb||(Camera.main&&(Camera.main.transform.position-disk.position).sqrMagnitude>175*175))return;
            // Clip the existing blade faces on the chord at the strike. No stock aircraft art.
            var source=damaged?damaged:intact;
            var xyz=source.vertices;var indices=source.triangles;
            var tri=new System.Collections.Generic.List<int>();
            V mid=v.axis*((r+v.reach)*.5f)+V.forward*v.shift;
            V across=v.align*V.right;
            for(int j=0;j<indices.Length;j+=3){
                var pt=(xyz[indices[j]]+xyz[indices[j+1]]+xyz[indices[j+2]])*.333333f;
                if(V.Dot(pt,v.axis)<.16f||Mathf.Abs(V.Dot(pt,across))>.082f||Mathf.Abs(pt.z-v.shift)>.028f)continue;
                for(int k=0;k<3;k++)tri.Add(indices[j+k]);
            }
            if(tri.Count<6)return;
            for(int j=0;j<xyz.Length;j++){
                var p=xyz[j];float u=V.Dot(v.axis,p);
                if(u<.099f||Mathf.Abs(V.Dot(p,across))>.086f||Mathf.Abs(p.z-v.shift)>.041f){xyz[j]=V.zero;continue;}
                float split=r+.012f*Mathf.Sin(118f*V.Dot(p,across)+.37f);
                xyz[j]=Q.Inverse(v.align)*(p+v.axis*(Mathf.Clamp(u,split,v.reach)-u)-mid);
            }
            var frag=new Mesh{name="Vane tip"};
            frag.vertices=xyz;frag.uv=source.uv;frag.SetTriangles(tri,0);frag.RecalculateNormals();frag.RecalculateBounds();
            var obj=new GameObject("AH-16N · separated tip");
            obj.transform.SetPositionAndRotation(disk.TransformPoint(mid),v.transform.rotation);
            obj.AddComponent<MeshFilter>().sharedMesh=frag;
            obj.AddComponent<MeshRenderer>().sharedMaterial=(Material)vanePaint.GetValue(fan);
            obj.AddComponent<TipFragment>().origin=drive;
            var col=obj.AddComponent<BoxCollider>();col.size=new V(.1f,v.reach-r,.02f);
            // Small fragments can strike scenery, without feeding further hits back
            // to the blade that generated them or the vehicle's collision volumes.
            col.excludeLayers=(1<<drive.gameObject.layer)|(1<<v.gameObject.layer);
            var rb=obj.AddComponent<Rigidbody>();rb.mass=.67f*(v.reach-r);
            rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            rb.linearDamping=.71f;rb.angularDamping=.24f;rb.maxAngularVelocity=23f;
            rb.linearVelocity=drive.rb.GetPointVelocity(obj.transform.position)-obj.transform.right*Mathf.Min(22f,fan.GetRPM()*.009f)+disk.forward*2.4f;
            rb.angularVelocity=obj.transform.forward*16+obj.transform.up*4;
            UnityEngine.Object.Destroy(obj,6f);UnityEngine.Object.Destroy(frag,6.1f);
        }
        void Shorten(TailVane v,float r){
            if(r>=v.reach-.003f)return;
            v.SetLength(Mathf.Max(.11f,r));
            if(!intact.isReadable||!blurred.isReadable)return;
            if(!damaged){
                damaged=UnityEngine.Object.Instantiate(intact);damaged.name="AH16N • damaged vanes";
                blur=UnityEngine.Object.Instantiate(blurred);blur.name="AH16N • shortened sweep";
                slow.SetValue(fan,damaged);fast.SetValue(fan,blur);
            }
            var pts=intact.vertices;
            for(int i=0;i<pts.Length;i++){
                V p=pts[i];float r0=Mathf.Sqrt(p.x*p.x+p.y*p.y);if(r0<.153f)continue;
                foreach(var l in leaves){
                    float u=V.Dot(l.axis,p);
                    if(u<.937f*r0||u<=l.reach||l.reach>.851f)continue;
                    float j=Mathf.Sin(V.Dot(p,new V(-l.axis.y,l.axis.x,0))*119f+.364f)*.011f;
                    p-=l.axis*(u-l.reach+j);
                    p.z+=(u-l.reach)*.035f*Mathf.Sin(39f*V.Dot(p,new V(-l.axis.y,l.axis.x,0)));
                    pts[i]=p;break;
                }
            }
            damaged.vertices=pts;damaged.RecalculateBounds();
            pts=blurred.vertices;var uv=blurred.uv;
            for(int i=0;i<pts.Length;i++){
                V p=pts[i];
                if(p.sqrMagnitude<.01f)continue;
                var direction=Q.AngleAxis(84f*(uv[i].x-.5f),V.forward)*p.normalized;
                foreach(var l in leaves)if(V.Dot(l.axis,direction)>.99f){
                    pts[i]=p.normalized*l.reach;break;
                }
            }
            blur.vertices=pts;blur.RecalculateBounds();
            var mf=disk.GetComponent<MeshFilter>();
            if(mf)mf.sharedMesh=(mf.sharedMesh==blurred||mf.sharedMesh==blur)?blur:damaged;
        }
        bool Own(Collider c){
            if(!c||c.isTrigger||!c.enabled)return true;
            var body=c.attachedRigidbody;
            if(body==aircraft.rb||body==drive.rb)return true;
            if(c.TryGetComponent<TipFragment>(out var scrap)&&scrap.origin==drive)return true;
            var part=c.GetComponentInParent<UnitPart>();
            if(part&&part.parentUnit==aircraft&&!part.IsDetached())return true;
            return c.transform.IsChildOf(aircraft.transform);
        }
        // A 3,000 rpm fan can turn almost once per physics tick. Test the swept
        // blade, never a solid disk. The angular subdivision is finer than its chord.
        internal void Tick(){
            if(!fan||!drive)return;
            if(leaves[0]&&!aircraft.IsServer&&drive.hitPoints<lastHealth-.1f){
                float q=lastHealth-drive.hitPoints;
                int k=Mathf.Abs(Mathf.RoundToInt(lastHealth*.19f))%4;
                Shorten(leaves[k],Mathf.Max(.125f,.852f-.006f*q));lastHealth=drive.hitPoints;
            }
            if(disabled||drive.IsDetached()||drive.hitPoints<42f){
                // An impact can immediately zero shaft speed before the next
                // physics step without clearing the last fan thrust reading.
                thrustField.SetValue(fan,noThrust);
                if(fan.GetRPM()>0){
                    // The disabled stock fan's RPM can otherwise coast indefinitely at
                    // zero pedal. Give the failed drive a finite bearing run-down.
                    float r=Mathf.MoveTowards(fan.GetRPM(),0,(275f+fan.GetRPM()*1.57f)*Time.fixedDeltaTime);
                    rpmField.SetValue(fan,r);
                }
                tracking=false;return;
            }
            if(!disk||!leaves[0]||!aircraft.IsServer||!aircraft.LocalSim||aircraft.simplePhysics||aircraft.rb.isKinematic){tracking=false;return;}
            float rpm=fan.GetRPM();
            V center=disk.position;
            if(!tracking||(center-previous).sqrMagnitude>4){tracking=true;previous=center;}
            V start=previous;previous=center;
            float advance=rpm*6*Time.fixedDeltaTime;
            if(rpm<35f&&(center-start).sqrMagnitude<.0016f)return;
            float travel=(center-start).magnitude;
            var water=Datum.WaterPlane();
            bool wet=water.GetDistanceToPoint(center)<.933f+travel;
            var orientation=disk.rotation;
            int n=Physics.OverlapBoxNonAlloc((center+start)*.5f,new V(.89f,.89f,.075f)+V.one*(travel*.5f),others,orientation,mask,QueryTriggerInteraction.Ignore);
            int count=0;
            for(int k=0;k<n;k++)if(!Own(others[k]))others[count++]=others[k];
            if(count==0&&!wet)return;
            // No simulation step occurs inside the sweep, which exits on the first strike.
            for(int k=0;k<count;k++){
                var tr=others[k].transform;
                tr.GetPositionAndRotation(out obstaclePoses[k].position,out obstaclePoses[k].rotation);
            }
            int steps=Mathf.Clamp(Mathf.CeilToInt(advance/5.2f+travel/.048f),1,112);
            for(int i=1;i<=steps;i++){
                float t=i/(float)steps;
                V origin=V.LerpUnclamped(start,center,t);Q pose=orientation*Q.AngleAxis(advance*(t-1),V.forward);
                V forward=pose*V.forward;
                foreach(var v in leaves){
                    if(!v||v.reach<.127f)continue;
                    V axis=pose*v.axis;
                    V root=origin+forward*v.shift;
                    float hit=float.PositiveInfinity;V normal=V.zero;
                    bool waterHit=false;
                    if(wet&&water.Raycast(new Ray(root,axis),out float wetAt)&&wetAt>0&&wetAt<v.reach){
                        hit=wetAt;normal=V.up;waterHit=true;
                    }
                    if(count==0&&!waterHit)continue;
                    V boxCenter=root+axis*((v.reach+.104f)*.5f);
                    Q boxRotation=pose*v.align;
                    for(int k=0;k<count;k++){
                        var other=others[k];
                        if(!Physics.ComputePenetration(v.outline,boxCenter,boxRotation,other,obstaclePoses[k].position,obstaclePoses[k].rotation,out V direction,out float depth))continue;
                        float distance=v.reach-.027f;
                        V chord=pose*(v.align*V.right);
                        for(int m=-1;m<=1;m++){
                            if(other.Raycast(new Ray(root+chord*(m*.048f),axis),out var ray,v.reach))
                                distance=Mathf.Min(distance,ray.distance);
                        }
                        if(distance<hit){hit=distance;normal=direction;waterHit=false;}
                    }
                    if(hit>v.reach)continue;
                    float speed=Mathf.Max(.11f,hit)*rpm*.10472f+travel/Time.fixedDeltaTime;
                    if(speed<4.25f)continue;
                    float remaining=Mathf.Clamp(hit-.039f,.11f,Mathf.Max(.11f,v.reach-.07f));
                    float closing=travel/Time.fixedDeltaTime;
                    // A glancing tip loss should jam the rear transmission, leaving
                    // the housing attached. A direct collision can shear the housing.
                    float severity=Mathf.Clamp(speed*.253f+31f*(v.reach-remaining)+closing*.54f,4f,106f);
                    if(hit<.5f&&rpm>1200)severity=Mathf.Max(severity,67f);
                    if(waterHit)severity*=.72f;
                    var particles=ParticleEffectManager.i;
                    if(particles&&GameAssets.i){
                        var effect=particles.GetPrefabEffect(waterHit?GameAssets.i.rotorStrike_water:GameAssets.i.rotorStrike_solid);
                        effect?.Play(root+axis*hit,Q.LookRotation(normal.sqrMagnitude>.0001f?normal:V.up));
                    }
                    Strike(v,remaining,severity,default);return;
                }
            }
        }
    }

    internal sealed partial class FlightDeck {
        TailAssembly tailDisc;
        SwashRotor[] blades;
        BoxCollider[] bladeBoxes;
        void LinkRotors(){
            blades=a.GetComponentsInChildren<SwashRotor>(true);
            bladeBoxes=Array.ConvertAll(blades,b=>b.GetComponent<BoxCollider>());
            var fan=a.GetComponentInChildren<DuctedFan>(true);
            if(fan&&blades.Length==6){
                tailDisc=new TailAssembly(a,fan,blades[0].gameObject.layer);
                RotorVisual.Attach(a,shaft,blades,fan,tailDisc);
            }
        }
        // A frame-end radial line can step across a pole between physics ticks.
        // Fill those gaps using each blade's measured pitch, flapping and chord.
        // Give the native collision solver priority whenever it found a strike.
        struct SweepPose {
            internal V center,arm;
            internal Q rotation;
            internal float length;
        }
        readonly SweepPose[] previousBlade=new SweepPose[6],currentBlade=new SweepPose[6];
        readonly Collider[] nearHead=new Collider[80];
        readonly UnityEngine.Pose[] headObstacles=new UnityEngine.Pose[80];
        static readonly FieldInfo bladeIndex=AccessTools.Field(typeof(SwashRotor),"damageableIndex");
        static readonly FieldInfo shaftReady=AccessTools.Field(typeof(RotorShaft),"unfolded");
        Transform rotatingHead;
        bool havePose;
        float delayUntil;
        bool OtherObject(Collider c){
            if(!c||!c.enabled||c.isTrigger)return false;
            var body=c.attachedRigidbody;
            if(body==a.rb||body==mastPart.rb)return false;
            if(c.transform.IsChildOf(a.transform)||c.TryGetComponent<TipFragment>(out _))return false;
            var part=c.GetComponentInParent<UnitPart>();
            if(part&&part.parentUnit==a)return false;
            return true;
        }
        void CheckMainSweep(){
            if(!shaft||!mastPart||mastPart.IsDetached()||blades==null||blades.Length!=6||!blades[0]||!a.IsServer||!a.LocalSim||
                a.simplePhysics||a.rb.isKinematic||a.disabled||shaft.GetRPM()<74f||bladeIndex==null||shaftReady==null){
                havePose=false;return;
            }
            if(!rotatingHead)rotatingHead=blades[0].hinge.parent;
            if(!rotatingHead){havePose=false;return;}
            if(!havePose&&!(bool)shaftReady.GetValue(shaft))return;
            V center=rotatingHead.position;
            V travel=havePose?center-previousBlade[0].center:V.zero;
            bool valid=havePose&&travel.sqrMagnitude<8f&&Time.fixedTime>=delayUntil;
            for(int k=0;k<6;k++){
                if(!blades[k]||!bladeBoxes[k]){havePose=false;return;}
                var tr=blades[k].transform;
                tr.GetPositionAndRotation(out V position,out Q rotation);
                var cur=new SweepPose {center=center,arm=position-center,rotation=rotation,length=currentBlade[k].length};
                if(cur.length<previousBlade[k].length-.001f)valid=false;
                currentBlade[k]=cur;
            }
            if(valid)CheckGap(center,travel);
            Array.Copy(currentBlade,previousBlade,6);havePose=true;
        }
        void CheckGap(V center,V travel){
            float move=travel.magnitude;
            int layerMask=~((int)PhysicsLayers.IgnoreCollisionsMask|(int)PhysicsLayers.ExclusionZonesMask|(int)PhysicsLayers.MusicAreaMask);
            V bounds=new V(4.23f,1.16f,4.23f)+V.one*(move*.5f);
            int n=Physics.OverlapBoxNonAlloc(center-travel*.5f,bounds,nearHead,shaft.transform.rotation,layerMask,QueryTriggerInteraction.Ignore);
            int count=0;
            for(int k=0;k<n;k++)if(OtherObject(nearHead[k]))nearHead[count++]=nearHead[k];
            if(count==0)return;
            float stepAngle=Q.Angle(previousBlade[0].rotation,currentBlade[0].rotation);
            if(stepAngle>122f)return;
            for(int k=0;k<count;k++){
                var tr=nearHead[k].transform;
                tr.GetPositionAndRotation(out headObstacles[k].position,out headObstacles[k].rotation);
            }
            int steps=Mathf.Clamp(Mathf.CeilToInt((stepAngle*.073f+move)/.112f),1,94);
            for(int j=1;j<=steps;j++){
                float t=j/(float)steps;
                V hub=center+(t-1)*travel;
                for(int i=0;i<6;i++){
                    var now=currentBlade[i];var old=previousBlade[i];
                    if(now.length<.39f)continue;
                    Q rot=Q.SlerpUnclamped(old.rotation,now.rotation,t);
                    V origin=hub+V.SlerpUnclamped(old.arm,now.arm,t);
                    for(int k=0;k<count;k++){
                        var other=nearHead[k];
                        if(!Physics.ComputePenetration(bladeBoxes[i],origin,rot,other,headObstacles[k].position,headObstacles[k].rotation,out V normal,out float depth)||depth<.0003f)continue;
                        V radial=rot*V.forward,across=rot*V.right,up=rot*V.up;
                        float distance=now.length;
                        for(int m=-2;m<=2;m++){
                            var ray=new Ray(origin+across*(.041f*m)-up*.008f,radial);
                            if(other.Raycast(ray,out var h,now.length))distance=Mathf.Min(distance,h.distance);
                        }
                        // Grazes shorten the tip. A deep contact removes more span and
                        // loads the actual transmission, using the stock damage channel.
                        float keep=Mathf.Clamp(distance-.035f,.38f,now.length-.024f);
                        var index=(DamageableIndex)bladeIndex.GetValue(blades[i]);
                        a.Damage(index,new DamageInfo(0f,0f,0f,keep/3.794f));
                        float severity=Mathf.Clamp01(.27f+(now.length-keep)*1.2f);
                        shaft.RotorStrike(now.length*1000f*severity);
                        delayUntil=Time.fixedTime+.046f;
                        if(ParticleEffectManager.i&&GameAssets.i){
                            var sparks=ParticleEffectManager.i.GetPrefabEffect(GameAssets.i.rotorStrike_solid);
                            sparks?.Play(origin+radial*distance,Q.LookRotation(normal.sqrMagnitude>.00001f?normal:V.up));
                        }
                        return;
                    }
                }
            }
        }
        void RotorContacts(){
            if(blades!=null)for(int i=0;i<blades.Length;i++){
                var b=blades[i];var box=bladeBoxes[i];if(!b||!box)continue;
                float span=b.GetLength();
                // CheckMainSweep uses this same span later in the same physics tick.
                if(blades.Length==6)currentBlade[i].length=span;
                if(span<=0||span>3.793f)continue;
                // Match the query volume to the remaining span after a hit.
                float len=Mathf.Max(.021f,span-.019f);
                if(Mathf.Abs(box.size.z-len)>.001f){
                    box.size=new V(.173f,.043f,len);box.center=new V(0,-.008f,.019f+.5f*len);
                }
            }
            CheckMainSweep();
            tailDisc?.Tick();
        }
    }
}
