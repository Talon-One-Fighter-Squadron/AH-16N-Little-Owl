using System;
using System.Collections.Generic;
using UnityEngine;

namespace AH16N {
    internal sealed partial class FlightDeck {
        // A skid impact is absorbed first by the contact points, then by the cross tubes.
        // The cabin itself often never touches the surface in a vertical crash.
        sealed class Panel {
            internal AeroPart part;
            internal bool detached,skid,wing,folded,hadJoint,requested;
            internal bool watchJoint,affectsCanopy;
            internal float speedLimit;
            internal int stage;
            internal float side,limitUntil;
            internal MeshRenderer[] skins;
            internal Collider[] hulls;
            internal List<(Collider x,Collider y,Panel other)> overlaps;
            internal float releaseTime;
            internal bool cleared;
            internal Mesh[] undamaged;
            internal Matrix4x4 reference;
            internal string key;
            internal float energy;
            internal Vector3 hit,direction;
            internal MeshRenderer pane;
        }
        Panel[] panels;
        Panel cabin,nose;
        MeshRenderer[] canopy;
        float fallTime,impactTime,dropRate,glassStress,side=1;
        Vector3 approach;
        bool recording;
        readonly List<Mesh> fractures=new List<Mesh>();
        // Tune the Owl's own parts once at assembly. The cabin is critical:
        // depleting it ends flight even when the single turbine is intact.
        // Keep the native penetration, crash, blast and fire damage paths.
        static void Reinforce(AeroPart part,string key){
            float protection,tolerance;
            switch(key){
                case "Cabin":
                    protection=94.5f;tolerance=5.6f;break;
                case "Keel":
                    protection=84f;tolerance=10f;break;
                case "Nose":
                    protection=51f;tolerance=4.25f;break;
                case "CoverL": case "CoverR": case "Cowl":
                    protection=30f;tolerance=3f;break;
                case "Engine":
                    protection=85f;tolerance=6.75f;break;
                case "Mast":
                    protection=62f;tolerance=8.75f;break;
                case "Saddle":
                    protection=65f;tolerance=13f;break;
                case "Boom": case "TailDrive":
                    protection=53f;tolerance=10f;break;
                case "Fin":
                    // The tail drive also fails if the fin loses enough HP.
                    protection=50f;tolerance=10.6f;break;
                default:return;
            }
            var plate=part.GetArmorProperties();
            if(plate==null)return;
            plate.pierceArmor=protection;
            plate.pierceTolerance=tolerance;
        }
        void LinkStructure(){
            // Protect seated crew without changing the door opening, pilot hit
            // volumes, or the game's treatment of dismounted pilots.
            if(a.pilots!=null)foreach(var seat in a.pilots){
                var armor=seat?seat.GetArmorProperties():null;
                if(armor==null)continue;
                AirframeArmor.Register(a,seat);
                armor.pierceArmor=Mathf.Max(armor.pierceArmor,35f);
                armor.pierceTolerance=Mathf.Max(armor.pierceTolerance,1.45f);
            }
            var sections=a.GetComponentsInChildren<AeroPart>(true);
            panels=new Panel[sections.Length];
            for(int i=0;i<sections.Length;i++){
                var p=sections[i];string label=p.name;
                var piece=panels[i]=new Panel{part=p,side=label.EndsWith("L",StringComparison.Ordinal)?-1:1,
                    skid=label.StartsWith("Skid",StringComparison.Ordinal),
                    wing=label.StartsWith("Pylon",StringComparison.Ordinal)};
                string mesh=piece.skid||piece.wing?label:
                    p.transform==a.transform?"Cabin":label=="Flight deck"?"Nose":label=="Tailcone"?"Boom":
                    label=="engine_L"?"Engine":label=="Optical turret"?"Gimbal":label=="Empennage"?"Fin":
                    label=="rotorhub"?"Mast":label=="tailrotor"?"TailDrive":
                    label=="StabilizerL"?"Tailplane1":label=="StabilizerR"?"Tailplane-1":label;
                var skin=mesh==null?null:Node(mesh);
                if(skin)piece.skins=skin.GetComponentsInChildren<MeshRenderer>(true);
                piece.hulls=p.GetComponents<Collider>();
                piece.key=mesh;
                Reinforce(p,mesh);
                switch(mesh){
                    case "Cabin":
                        AirframeArmor.Register(a,p,true);break;
                    case "Keel":case "Nose":case "CoverL":case "CoverR":case "Cowl":
                    case "Engine":case "Mast":case "Saddle":case "BowL":case "BowR":
                    case "PostL":case "PostR":case "Gimbal":
                        AirframeArmor.Register(a,p);break;
                }
                // These labels never change, even when the associated part breaks away.
                piece.watchJoint=piece.skid||piece.wing||mesh=="Boom"||mesh=="Mast";
                piece.affectsCanopy=mesh=="BowL"||mesh=="BowR";
                piece.reference=a.transform.worldToLocalMatrix*p.transform.localToWorldMatrix;
                if(mesh=="BowL"||mesh=="BowR")piece.pane=Surface("Canopy"+mesh[3]);
                Watch(piece);
                if(p.transform==a.transform)cabin=piece;
                if(label=="Flight deck")nose=piece;
            }
            if(nose!=null)nose.affectsCanopy=true;
            var panes=new List<MeshRenderer>();
            foreach(var key in new[]{"CanopyL","CanopyR"}){
                var glass=Node(key);
                if(glass)panes.AddRange(glass.GetComponentsInChildren<MeshRenderer>(true));
            }
            canopy=panes.ToArray();
            MateSkins();
            // The game reconstructs its joints on each return to detailed physics.
            a.onSetPhysicsLod+=SecureMounts;
            SecureMounts();
        }
        void SecureMounts(){
            if(!a||a.simplePhysics||!a.LocalSim||panels==null)return;
            foreach(var p in panels){
                switch(p.key){
                    case "Saddle": case "Boom": case "Fin": case "Heel":
                    case "TailDrive": case "Tailplane1": case "Tailplane-1":
                    // The radar is fixed to the shaft. The rotating rotor head
                    // and both sets of blades retain their own motion.
                    case "Radome": break;
                    default: continue;
                }
                if(!p.part||p.detached||p.part.IsDetached()||!p.part.rb||p.part.rb==a.rb)continue;
                var links=p.part.Joints;
                // Only the primary structural connection. Don't add a second
                // load path, or reconnect a failed fastener or a damaged part.
                if(links==null||links.Length==0||links[0]==null)continue;
                var link=links[0];
                var original=link.joint as FixedJoint;
                if(!original||!original.connectedBody||original.breakForce<=0||original.breakTorque<=0)continue;
                link.joint=RigidMount.Fit(original);
                Destroy(original);
            }
        }
        int matingPasses;
        bool newDebris;
        void MateSkins(){
            // The closed volume behind a convex sheet extends into its internal
            // frames. Suppress only contact pairs within this one attached airframe.
            // No change to raycasts, incoming hits, weapons, terrain or other units.
            for(int i=1;i<panels.Length;i++){
                if(panels[i].detached)continue;
                for(int j=0;j<i;j++){
                    if(panels[j].detached)continue;
                    foreach(var x in panels[i].hulls)foreach(var y in panels[j].hulls)
                        if(x&&y&&x.enabled&&y.enabled&&x.gameObject.activeInHierarchy&&y.gameObject.activeInHierarchy)
                            Physics.IgnoreCollision(x,y,true);
                }
            }
        }
        static bool StillTouching(Collider x,Collider y){
            if(!x||!y||!x.enabled||!y.enabled||!Physics.GetIgnoreCollision(x,y))return false;
            if(x.bounds.Intersects(y.bounds)&&Physics.ComputePenetration(x,x.transform.position,x.transform.rotation,
                y,y.transform.position,y.transform.rotation,out _,out float depth)&&depth>.002f)return true;
            Physics.IgnoreCollision(x,y,false);
            return false;
        }
        void ReleaseSkins(){
            newDebris=false;
            float now=Time.fixedTime;
            foreach(var p in panels){
                if(!p.detached||p.cleared||!p.part)continue;
                if(now-p.releaseTime<.14f){newDebris=true;continue;}
                p.cleared=true;
                // MateSkins runs only on assembly. A pair released once stays released.
                // Keep the original contact test and deadline for pairs still overlapping.
                var pending=p.overlaps;
                bool retry=now-p.releaseTime<2;
                if(pending==null){
                    foreach(var q in panels){
                        if(p==q||!q.part)continue;
                        foreach(var x in p.hulls)foreach(var y in q.hulls){
                            if(!StillTouching(x,y)||!retry)continue;
                            if(pending==null)pending=p.overlaps=new List<(Collider,Collider,Panel)>();
                            pending.Add((x,y,q));
                        }
                    }
                }else{
                    int keep=0;
                    for(int i=0;i<pending.Count;i++){
                        var pair=pending[i];
                        if(pair.other.part&&StillTouching(pair.x,pair.y)&&retry)pending[keep++]=pair;
                    }
                    pending.RemoveRange(keep,pending.Count-keep);
                }
                if(pending!=null&&pending.Count>0){p.cleared=false;newDebris=true;}
                else p.overlaps=null;
            }
        }
        void Fracture(float stress){
            if(canopy==null||stress<=glassStress+.005f)return;
            glassStress=Mathf.Clamp01(stress);
            foreach(var r in canopy)if(r){
                r.GetPropertyBlock(block);
                block.SetFloat("_Stress",glassStress);block.SetFloat("_Side",side);
                r.SetPropertyBlock(block);
            }
        }
        void Buckle(Panel panel){
            panel.folded=true;
            if(panel.skid)runners[panel.side<0?0:1]?.Unseat();
            foreach(var skin in panel.skins){
                if(!skin)continue;
                var f=skin.GetComponent<MeshFilter>();
                if(!f||!f.sharedMesh||!f.sharedMesh.isReadable)continue;
                var mesh=f.mesh;
                fractures.Add(mesh);
                var v=mesh.vertices;
                for(int n=0;n<v.Length;n++){
                    var p=v[n];
                    if(panel.skid){
                        // Splay the collapsed cross tubes. Both attachments retain their original root.
                        float bend=Mathf.SmoothStep(0,1,(-p.y-.04f)/.64f);
                        float toe=Mathf.SmoothStep(0,1,(p.z-.49f)/.95f);
                        p.y-=.117f*(1-bend);
                        p.y+=bend*(-.029f+.122f*toe);
                        p.x+=panel.side*.084f*Mathf.Sin(bend*Mathf.PI);
                        p.x+=panel.side*bend*(.068f-.084f*toe);
                        p.z+=.081f*bend;
                    }else{
                        // Keep the hanger and its native store together. Fold the torn inboard end.
                        float bend=Mathf.Clamp01((.63f-Mathf.Abs(p.x))/.55f);
                        p.y-=bend*bend*(.125f-.34f*p.z);
                        p.z-=.086f*bend*bend;
                    }
                    v[n]=p;
                }
                mesh.vertices=v;mesh.RecalculateBounds();QueueRelight(skin,mesh);
            }
        }
        void Scar(Panel panel,int stage){
            panel.stage=stage;
            if(panel.skins==null)return;
            if((panel.skid||panel.wing)&&!panel.folded&&panel.detached)Buckle(panel);
            else if(!panel.skid&&!panel.wing)Crumple(panel);
            float t=stage*.25f;
            foreach(var skin in panel.skins)if(skin){
                if(!skin.name.StartsWith("LB_",StringComparison.Ordinal))continue;
                skin.GetSharedMaterials(damageMaterials);
                for(int i=0;i<damageMaterials.Count;i++){
                    var mat=damageMaterials[i];
                    if(!mat||!mat.HasProperty("_BaseColor")||!mat.HasProperty("_Smoothness"))continue;
                    var hue=mat.GetColor("_BaseColor");
                    hue.r*=1-.29f*t;hue.g*=1-.39f*t;hue.b*=1-.46f*t;
                    skin.GetPropertyBlock(block,i);block.SetColor("_BaseColor",hue);
                    block.SetFloat("_Smoothness",mat.GetFloat("_Smoothness")*(1-.66f*t));
                    skin.SetPropertyBlock(block,i);
                }
                damageMaterials.Clear();
            }
        }
        // Only transmit the unabsorbed vertical impact once. The game's own authority
        // applies the damage and handles all downstream state, debris, and reporting.
        void Crush(Panel panel,float amount){
            if(panel==null||!panel.part||panel.part.hitPoints<=0||amount<=0)return;
            panel.part.TakeDamage(0,0,1,0,amount,default);
        }
        void Strike(float rate){
            impactTime=Time.fixedTime;
            float u=Mathf.InverseLerp(5.5f,18.5f,rate);
            if(u<=0)return;
            if(glassStress<.005f)side=a.transform.right.y<0?1:-1;
            Fracture(u*.94f);
            if(!a.IsServer||!a.LocalSim)return;
            // Route the pad load through the floor only when the gear faces the surface.
            if(rate>=13f&&TryGetComponent<Transport>(out var cabinTeam))
                cabinTeam.Crash(approach,rate);
            if(a.transform.up.y>.42f){
                var n=a.transform.InverseTransformDirection(Vector3.up);
                float y=Mathf.Clamp(-a.transform.forward.y*3,-.59f,1.07f);
                float x=Mathf.Clamp(-a.transform.right.y*4,-.37f,.37f);
                foreach(var p in panels){
                    if(p.key=="Keel"){
                        Hit(p,new Vector3(x,-.74f,y),n,rate);
                        Crush(p,98*u*u);
                    }
                    if(p.key=="PostL"||p.key=="PostR"){
                        Hit(p,new Vector3(.625f*p.side,-.358f,.89f),n,rate*.73f);
                        Crush(p,59*u*u);
                    }
                }
            }
            ScheduleBulkheadLoad(rate);
            Crush(cabin,116*u*u);
            Crush(nose,71*u*u);
            // More headroom for an upright skid landing. Fade it out for
            // side impacts and by the start of bulkhead failure at 13 m/s.
            float upright=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.7f,.94f,a.transform.up.y));
            float landing=1f-Mathf.SmoothStep(0,1,Mathf.InverseLerp(8f,13f,rate));
            float skidRate=rate/(1f+.15f*upright*landing);
            float skidLoad=Mathf.InverseLerp(5.5f,18.5f,skidRate);
            foreach(var piece in panels)if(piece.skid&&a.transform.up.y>.28f){
                float ratio=Mathf.Clamp(1-piece.side*a.transform.right.y*2,.55f,1.52f);
                Crush(piece,135*skidLoad*ratio);
            }
        }
        float lossTime=-1;
        bool releasedView;
        void ReleaseWreck(){
            if(!a.disabled){
                lossTime=-1;releasedView=false;
                return;
            }
            if(lossTime<0)lossTime=Time.time;
            if(releasedView||Time.time-lossTime<5f)return;
            releasedView=true;
            var cam=CameraStateManager.i;
            // An intact pilot can survive loss of the cabin. The death-camera path
            // then never runs. Remove only this wreck from the active follow camera
            // before the game reclaims the aircraft and all its children.
            if(!cam||cam.followingUnit!=a||!cam.mainCamera)return;
            bool player=GameManager.IsLocalAircraft(a);
            cam.SetFollowingUnit(null);
            if(player&&a.Player&&!a.HasEjected()&&a.pilots!=null&&a.pilots.Length>0&&a.pilots[0]&&!a.pilots[0].dead)
                a.Player.ShowMap(0);
        }
        void SettleWreck(Vector3 velocity){
            if(!a.disabled||!a.IsServer||cabin?.part==null||cabin.part.hitPoints>0||a.radarAlt>1.25f)return;
            if(a.Ignition)a.NetworkIgnition=false;
            if(velocity.sqrMagnitude>2.25f||lossTime<0||Time.time-lossTime<1.2f)return;
            foreach(var p in panels){
                var part=p.part;
                if(!part||part.IsDetached()||!part.rb||part.rb.isKinematic)continue;
                // Crumpled skid and belly structures absorb small residual oscillations.
                // Keep the assembly dynamic. No transforms or pose constraints.
                if(part.rb.angularDamping<9f)part.rb.angularDamping=9f;
                if(part.rb.linearDamping<3.8f)part.rb.linearDamping=3.8f;
            }
        }
        void FixedUpdate(){
            if(!a||!a.rb||panels==null)return;
            RotorContacts();
            if(!a.LocalSim||a.rb.isKinematic||a.simplePhysics)return;
            if(matingPasses<2){MateSkins();matingPasses++;}
            if(newDebris)ReleaseSkins();
            Vector3 vel=a.rb.linearVelocity;
            float now=Time.fixedTime;
            // Measure the approach across physics ticks. Deceleration must occur near
            // terrain, and within the time needed to compress the gear.
            // Radar altitude refreshes more slowly than the contact solver. Keep
            // the last descending velocity for one altimeter sample before impact.
            float window=Mathf.Min(12f,1.45f+.14f*Mathf.Max(-vel.y,recording?dropRate:0f));
            if(a.radarAlt<window&&vel.y< -5.5f&&(!recording||-vel.y>dropRate)){
                fallTime=now;approach=vel;dropRate=-vel.y;recording=true;
            }
            if(recording){
                if(now-fallTime>.225f||a.radarAlt>window+.16f)recording=false;
                else if(dropRate+vel.y>dropRate*.63f&&now-impactTime>.72f){
                    recording=false;
                    Strike(dropRate);
                }
            }
            TransferLoad(now);
            EvaluatePanels(true);
            if(a.disabled)SettleWreck(vel);
        }
        void EvaluatePanels(bool fixedStep){
            if(panels==null)return;
            float now=Time.fixedTime;
            foreach(var piece in panels){
                var part=piece.part;
                if(!part)continue;
                bool detached=part.IsDetached();
                if(!detached&&piece.watchJoint&&part.rb&&part.rb!=a.rb&&a.LocalSim&&!a.simplePhysics&&!part.rb.isKinematic){
                    var joints=part.Joints;
                    if(joints!=null&&joints.Length==1){
                        if(joints[0].joint)piece.hadJoint=true;
                        // A rigid joint can fail well before the built-in separation check's
                        // distance and angle thresholds. Notify the simulation on the first tick.
                        else if(piece.hadJoint&&!piece.requested){
                            piece.requested=true;
                            a.BreakPart(part.id,part.rb.linearVelocity,part.transform.position-a.transform.position);
                            detached=part.IsDetached();
                        }
                    }
                    // At impact keep the solver's spring from imparting more kinetic
                    // energy per unit mass to the skids than they have on approach.
                    if(recording&&piece.skid){
                        if(piece.speedLimit==0)piece.speedLimit=part.rb.maxLinearVelocity;
                        part.rb.maxLinearVelocity=Mathf.Min(piece.speedLimit,approach.magnitude+2.5f);
                    }else if(piece.speedLimit>0){
                        part.rb.maxLinearVelocity=piece.speedLimit;piece.speedLimit=0;
                    }
                }
                bool released=detached&&!piece.detached;
                if(released){
                    piece.detached=true;piece.releaseTime=now;newDebris=true;
                    if(part.rb&&piece.speedLimit>0)part.rb.maxLinearVelocity=piece.speedLimit;
                    if(a.LocalSim&&a.radarAlt<2f&&now-fallTime<.42f&&dropRate>5.5f&&(piece.skid||piece.wing))
                        piece.limitUntil=now+.057f;
                }
                // Avoid turning stored suspension force for 1.4 tonnes into ballistic
                // rebound of one very light skid. Free physics resumes after separation.
                if(piece.limitUntil>0&&now<=piece.limitUntil&&part.rb&&part.rb!=a.rb&&!part.rb.isKinematic){
                    var rb=part.rb;
                    var drift=approach;
                    drift.y=0;
                    var rebound=rb.linearVelocity;
                    float cap=.74f+.166f*dropRate;
                    if(rebound.y>cap)rebound.y=cap;
                    if(rebound.y< -dropRate)rebound.y=-dropRate;
                    var flat=rebound;flat.y=0;
                    float bound=drift.magnitude+1.15f*cap;
                    if(flat.sqrMagnitude>bound*bound)rebound=Vector3.ClampMagnitude(flat,bound)+Vector3.up*rebound.y;
                    if((rb.linearVelocity-rebound).sqrMagnitude>.0001f)rb.linearVelocity=rebound;
                    if(rb.angularVelocity.sqrMagnitude>100f)rb.angularVelocity=Vector3.ClampMagnitude(rb.angularVelocity,10);
                }
                if(!fixedStep||released){
                    int stage=detached?4:Mathf.Clamp((int)((108f-part.hitPoints)/25f),0,4);
                    if(stage>piece.stage||released)Scar(piece,stage);
                    if(piece.affectsCanopy)Fracture(detached?1:1-part.hitPoints*.01f);
                }
            }
        }
    }
}
