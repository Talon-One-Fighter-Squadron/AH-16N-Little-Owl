using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Q=UnityEngine.Quaternion;
using V=UnityEngine.Vector3;
using M=UnityEngine.Matrix4x4;
using static UnityEngine.Mathf;

namespace AH16N {
    // The Ibis passengers are baked together. Start on the resident mesh, then
    // switch to a shared in-memory slice once the matching skin weights and
    // indices have been validated. All 16 joints stay under the same shader.
    internal sealed partial class Rider {
        public Transform Root {get;private set;}
        readonly Transform seal;
        // Rider construction runs on the main thread. SetPropertyBlock copies its values.
        static MaterialPropertyBlock woven;
        static readonly List<MeshRenderer> collarParts=new List<MeshRenderer>(2);
        readonly Transform[] bones=new Transform[16];
        readonly M[] joints=new M[16];
        readonly MaterialPropertyBlock props=new MaterialPropertyBlock();
        readonly Material shader;
        readonly Mesh native;
        readonly MeshRenderer uniform;
        readonly SkinnedMeshRenderer preview;
        static readonly int skin=Shader.PropertyToID("_Joints");
        static readonly int[] uniforms={
            Shader.PropertyToID("_BaseMap"),Shader.PropertyToID("_BumpMap"),
            Shader.PropertyToID("_MetallicGlossMap"),Shader.PropertyToID("_OcclusionMap")
        };
        static UnityEngine.Object utilityPrefab;
        static MeshFilter uniformFilter;
        static MeshRenderer uniformSource;
        static readonly List<Material> clothMaterials=new List<Material>(3);
        static readonly V[] bind={
            new V(0,.608f,-.063f),new V(0,.709f,-.066f),new V(0,1.216f,-.018f),new V(0,.525f,.291f),
            new V(-.205f,1.108f,-.023f),new V(-.25f,.859f,.052f),new V(-.202f,.746f,.267f),
            new V(-.114f,.609f,-.056f),new V(-.174f,.601f,.291f),new V(-.151f,.197f,.235f),
            new V(.173f,1.083f,-.057f),new V(.19f,.834f,-.02f),new V(.106f,.74f,.213f),
            new V(.108f,.609f,-.056f),new V(.135f,.601f,.287f),new V(.115f,.197f,.233f)
        };
        static readonly M basis=M.TRS(new V(.268f,0,-.16f),Q.Euler(0,180,0),V.one);
        static readonly float[] lengths=new float[bind.Length];
        static readonly M[] inverse=Bind();
        static M[] Bind(){
            var from=new M[16];
            for(int i=0;i<16;i++){
                int limb=i<4?-1:(i-4)%6;
                V axis=limb==2?(i==6?new V(.029f,-.067f,.092f):new V(-.034f,-.029f,.086f)):
                    limb==0||limb==1||limb==3||limb==4?bind[i+1]-bind[i]:V.down;
                if(limb==0||limb==1||limb==3||limb==4)lengths[i]=axis.magnitude;
                Q q=Q.FromToRotation(V.down,axis);
                from[i]=M.TRS(bind[i],q,V.one).inverse*basis;
            }
            return from;
        }
        static Mesh ApplyUniform(MaterialPropertyBlock p,MeshFilter filter,MeshRenderer renderer){
            if(!filter||!renderer)return null;
            var m=filter.sharedMesh;
            if(!m||m.vertexCount!=53874||m.subMeshCount!=3||m.GetIndexCount(2)!=170064)return null;
            renderer.GetSharedMaterials(clothMaterials);
            var fabric=clothMaterials.Count>=3?clothMaterials[2]:null;
            clothMaterials.Clear();
            if(!fabric)return null;
            foreach(int id in uniforms){
                if(!fabric.HasProperty(id))return null;
                var map=fabric.GetTexture(id);if(!map)return null;
                p.SetTexture(id,map);
            }
            return m;
        }
        static Mesh LiveIbis(MaterialPropertyBlock p){
            if(!Encyclopedia.Lookup.TryGetValue("UtilityHelo1",out var entry)||!entry.unitPrefab)return null;
            // Reuse the stock mount lookup, but recheck its current mesh and
            // textures on every new rider in case the model has changed.
            if(utilityPrefab==entry.unitPrefab){
                var cached=ApplyUniform(p,uniformFilter,uniformSource);
                if(cached)return cached;
            }
            var w=entry.unitPrefab.GetComponentInChildren<WeaponManager>(true);
            if(!w)return null;
            foreach(var group in w.hardpointSets)foreach(var mount in group.weaponOptions){
                if(!mount||mount.jsonKey!="Troopsx8_UtilityHelo1_F"||!mount.prefab)continue;
                var filter=mount.prefab.GetComponentInChildren<MeshFilter>(true);
                if(!filter)continue;
                var source=filter.GetComponent<MeshRenderer>();
                var m=ApplyUniform(p,filter,source);
                if(!m)continue;
                utilityPrefab=entry.unitPrefab;uniformFilter=filter;uniformSource=source;
                return m;
            }
            return null;
        }
        public Rider(Transform prefab,Transform parent,bool clone){
            Root=clone?UnityEngine.Object.Instantiate(prefab,parent,false):prefab;
            Root.name="Owl passenger";
            seal=Root.Find("LB_NeckSeal");tubeKit=Root.Find("LB_TubeKit");
            // Keep the fabric matte under deck floodlights. This override stays
            // local to the neck gaiter, separate from the game uniform and seats.
            if(seal){
                seal.localScale=new V(.987f,.972f,.993f);
                if(woven==null){
                    woven=new MaterialPropertyBlock();
                    woven.SetColor("_BaseColor",new Color(.178f,.195f,.167f,1f));
                    woven.SetFloat("_Smoothness",.095f);
                    woven.SetFloat("_Metallic",0f);
                    woven.SetColor("_EmissionColor",Color.black);
                }
                seal.GetComponentsInChildren(true,collarParts);
                foreach(var cloth in collarParts){FitCollar(cloth);cloth.SetPropertyBlock(woven);}
                collarParts.Clear();
            }
            for(int i=0;i<16;i++)bones[i]=Root.GetChild(i);
            uniform=Root.Find("Uniform").GetComponent<MeshRenderer>();
            shader=uniform.sharedMaterial;
            preview=Root.GetComponent<SkinnedMeshRenderer>();
            if(shader&&shader.shader.isSupported&&SystemInfo.graphicsShaderLevel>=45)native=LiveIbis(props);
            preview.enabled=!native;
            if(native){
                // A real child renderer participates in depth, shadows, cockpit
                // culling and floating-origin updates with the rest of the airframe.
                FitUniform();
                uniform.localBounds=poseBounds;
                uniform.allowOcclusionWhenDynamic=false;
                uniform.motionVectorGenerationMode=MotionVectorGenerationMode.Camera;
                uniform.shadowCastingMode=ShadowCastingMode.On;uniform.receiveShadows=true;
                props.SetColor("_BaseColor",new Color(.77f,.821f,.821f,1));
                uniform.enabled=true;
            }
            Root.gameObject.SetActive(true);
        }
        public bool Uniform=>native;
        Texture2D nearPalette,farPalette,midPalette;
        public void Render(){
            if(!native||!Root||!Root.gameObject.activeInHierarchy)return;
            if(pendingUniform!=null)RefreshUniform();
            if(formation!=null){formation.Put(poseSlot,joints);return;}
            props.SetMatrixArray(skin,joints);
            uniform.SetPropertyBlock(props);
            if(middle){props.SetTexture(binding,midPalette);middle.SetPropertyBlock(props);}
            if(coarse){
                props.SetTexture(binding,farPalette);
                coarse.SetPropertyBlock(props);
                props.SetTexture(binding,nearPalette);
            }
        }
        public void Place(V center,Q yaw,float scale=1){
            Root.SetPositionAndRotation(center,yaw);
            V size=V.one*scale;
            if(!Root.localScale.Equals(size))Root.localScale=size;
        }
        internal Move lastPose;
        V[] fallen;Q[] turned;
        float blendUp;
        internal void Recover(Rider other){
            seated=-1;
            fallen=new V[16];turned=new Q[16];
            Q diff=Q.Inverse(Root.rotation)*other.Root.rotation;
            for(int i=0;i<16;i++){
                fallen[i]=Root.InverseTransformPoint(other.Root.TransformPoint(other.poseP[i]));
                turned[i]=diff*other.poseR[i];
            }
            blendUp=0;
        }
        internal void Rise(float t){
            blendUp=Blend(t);
            if(t>=1){fallen=null;turned=null;}
        }
        readonly V[] poseP=new V[16];
        readonly Q[] poseR=new Q[16];
        void Bone(int i,V p,Q r){
            if(fallen!=null){
                p=V.Lerp(fallen[i],p,blendUp);
                r=Q.Slerp(turned[i],r,blendUp);
            }
            poseP[i]=p;poseR[i]=r;
            if(native)joints[i]=M.TRS(p,r,V.one)*inverse[i];
            else bones[i].SetLocalPositionAndRotation(p,r);
        }
        static V Dir(int i)=>bind[i]-bind[0];
        static readonly float[] az={-6,1,5,7,1,-4,0,0};
        static readonly float[] lean={2,-5,4,1,3,-3,1,-3};
        static readonly float[] look={23,-6,-15,-20,5,26,3,-5};
        public static Q Facing(int i){
            return Q.Euler(0,(i==6?16:i==3||i==4||i==5?90:-90)+az[i],0);
        }
        public static V Seat(int i) {
            if(i==6)return new V(.356f,-.076f,.675f);
            if(i==7)return new V(-.005f,.012f,-.07f);
            return new V((i<3?-1:1)*(1.076f+(i%3==1?.049f:0)),-.194f,.031f+.577f*(1-i%3));
        }
        public static float Size(int i)=>i>=6?.919f:1f;
        public static V FrontFoot(int k)=>new V(k*.077f-.157f,-.296f,.33f+.018f*k);
        void Chain(int i,V a,V goal,V pole,Q end){
            float r=native?lengths[i]:i==4||i==10?.302f:.431f;
            float s=native?lengths[i+1]:i==4||i==10?.27f:.404f;
            V f=goal-a;float d=Clamp(f.magnitude,Abs(r-s)+.001f,r+s-.0003f);f.Normalize();
            V outwards=V.ProjectOnPlane(pole,f).normalized;
            float k=(d*d+r*r-s*s)/(2*d);
            V b=a+k*f+outwards*Sqrt(Max(0,r*r-k*k)),c=a+f*d;
            Bone(i,a,Q.FromToRotation(V.down,b-a));Bone(i+1,b,Q.FromToRotation(V.down,c-b));Bone(i+2,c,end);
        }
        public static float Blend(float t){
            t=Clamp01(t);return t*t*t*(t*(t*6-15)+10);
        }
        public struct Move {
            public int idx;
            public float now,reach,hang,release,brake,landing,run,walk,kneel,patrol;
            public V hi,lo,boots,vertical,soleNormalL,soleNormalR;
            public float soleL,soleR,draw,shock;
            public bool planted,dismount,frontSeat;
            public float cabinCarry,tubeSwing,tubeClear,seatTuck;
            public float stepOff;
            public V leftPlant,rightPlant;
            public Q leftRotation,rightRotation;
            public V offset;
            public V sight;
            // Optional local contacts for weight transfers on the bench.
            public V palmL,palmR;
            public float pressureL,pressureR,anchorL,anchorR,foldL,foldR;
            public float leanForward,leanSide,twistBody,watchSide,lookDown,stow;
        }
        // A resting passenger's legs are entirely seat-relative. The upper
        // body, gaze, weapon, sling and aircraft transform still update every
        // frame. Invalidate the seated pose on all other animation paths.
        int seated=-1;
        public void Sit(int idx,Transform air,float now){
            SitArmed(idx,air,now,V.zero,0,0);
        }
        public void SitArmed(int idx,Transform air,float now,V worldDirection,float draw,float shock){
            Place(air.TransformPoint(Seat(idx)),air.rotation*Facing(idx),Size(idx));
            var move=new Move{idx=idx,now=now,frontSeat=idx==6,seatTuck=idx==6?1f:0f};
            if(draw>0&&AntiAir(idx)){
                move.sight=Q.Inverse(Root.rotation)*worldDirection;
                move.vertical=V.up;
                move.draw=Clamp01(draw);
                move.shock=Clamp01(shock);
            }
            AnimatePose(in move,seated==idx&&fallen==null&&native);
            seated=fallen==null?idx:-1;
        }
        // Endpoints are offsets from the pelvis, including during the transition
        // from the moving line to the decelerating run and outside knee plant.
        public void Pose(Move m){
            seated=-1;
            AnimatePose(in m,false);
        }
        void AnimatePose(in Move m,bool fixedLegs){
            lastPose=m;
            int idx=m.idx;
            float now=m.now,seed=idx*2.438f;
            float rest=AtRest(in m);
            Rest stance=idx<6?rests[idx]:default;
            float glance=0,follow=0,shift=0;
            if(rest>0){
                float clock=now*(.137f+.011f*(idx%3))+idx*.38197f;
                glance=Look(clock);
                follow=Look(clock-.035f);
                shift=Sin(seed+now*(.86f+.04f*idx));
            }
            float breath=Sin(now*1.75f+seed);
            float gaze=Sin(now*.83f+seed)*3+Sin(now*.41f+seed*2)*6;
            float pitch=lean[idx]+.43f*breath;
            float stride=m.walk*PI*2;
            float leanIn=Sin(m.hang*PI)*m.reach*(1-m.release);
            float hold=m.hang*(1-m.release);
            float ready=m.release;
            pitch=Lerp(pitch,13,leanIn);
            pitch=Lerp(pitch,-12-7*m.brake+2*Sin(3*now+seed),hold);
            pitch=Lerp(pitch,6+10*m.run+16*m.landing+3*m.kneel,ready);
            if(m.dismount)pitch+=12*Sin(PI*m.stepOff);
            float twist=Sin(stride)*m.run*6+m.kneel*(-11+4*Sin(.81f*now+seed));
            twist+=m.patrol*7.5f*Sin(now*.88f+seed)*Sin(.337f*now+seed);
            bool tracking=AntiAir(idx)&&m.draw>0&&m.sight.sqrMagnitude>.25f;
            if(!tracking){
                twist=Lerp(twist,-4f*Side(idx),m.draw);pitch+=m.draw*1.5f-2.24f*m.shock;
            }
            pitch+=rest*(stance.pitch+1.5f*shift+brace.z*7.5f-4*brace.y);
            twist+=rest*(stance.yaw+4.2f*follow);
            Q chest=Q.Euler(pitch+m.leanForward,twist+m.twistBody,
                m.leanSide+1.25f*Sin(now*.9f+seed)+2*Sin(stride)*m.run+rest*(stance.side-7.8f*brace.x+.66f*shift));
            Q upright=m.vertical.sqrMagnitude>.1f?Q.Slerp(Q.identity,Q.FromToRotation(V.up,m.vertical),.81f):Q.identity;
            chest=upright*chest;
            V basePos=Dir(1);
            if(tracking)chest=TrackSky(in m,upright,chest,breath,ref basePos);
            Bone(0,V.zero,Q.identity);Bone(1,basePos,chest);
            V Upper(int i)=>basePos+chest*(Dir(i)-Dir(1));
            float scan=m.dismount?ready:m.reach;
            float watch=Lerp(look[idx]+gaze,4*Sin(now*1.3f+seed),scan);
            watch+=rest*(14.5f*glance-.68f*gaze);
            watch=Lerp(watch,gaze*1.4f+4*Sin(now*.4f+seed),m.kneel);
            Q head=Q.Euler(m.lookDown+Lerp(5+1.3f*breath,21,scan)-16*m.release+4*m.landing+
                rest*(3.6f*shift-2.4f*glance-2.3f*brace.z),
                watch+m.watchSide,1.5f*Sin(seed+now*.53f)+rest*(brace.x*4-1.2f*glance));
            Q skull=chest*head;
            if(m.draw>.001f&&m.sight.sqrMagnitude>.25f){
                float focus=tracking?Blend(m.draw/.68f):Blend(m.draw);
                skull=Q.Slerp(skull,Q.LookRotation(m.sight,m.vertical.sqrMagnitude>.5f?m.vertical:V.up)*Q.Euler(3,0,-Side(idx)*7),focus);
            }
            Bone(2,Upper(2)+chest*new V(0,-.022f*rest,.007f*rest),skull);
            if(seal)seal.SetLocalPositionAndRotation(poseP[2],Q.Slerp(poseR[1],poseR[2],.43f));
            float bank=Sin(seed)*9;
            V gun=new V(-.006f,.016f,idx>=6?.297f:.351f);
            Q gunRot=Q.Euler(0,0,bank);
            if(rest>0){
                gun+=rest*(stance.stock+new V(.008f*follow+.01f*brace.x,.003f*breath+.005f*brace.y,.006f*shift+.01f*brace.z));
                V tilt=stance.angles;
                tilt.x+=1.4f*breath+2*brace.z;
                tilt.y+=3*follow;tilt.z+=1.5f*shift-3*brace.x;
                gunRot=Q.Slerp(gunRot,Q.Euler(tilt),rest);
            }
            float sling=Max(m.stow,Blend(m.reach*1.5f));
            // Swing the sling away from the hand line, then bring the stock
            // into the shoulder as the rider reaches the outside of the circle.
            // As both hands go to the line, settle the sling below the
            // jaw and carry the receiver outside the raised forearm.
            float onLine=m.reach*(1-ready);
            gun=V.Lerp(gun,new V(.204f+.036f*onLine,.222f-.071f*onLine,.074f+.014f*onLine),sling);
            if(m.cabinCarry>0)gun+=new V(-.16f,0,.18f)*m.cabinCarry;
            gunRot=Q.Slerp(gunRot,Q.Euler(-13,34,-159+7*onLine),sling);
            V readyAt=Upper(10)+chest*new V(-.069f,.029f,.382f);
            readyAt+=new V(0,-.124f*(1-m.kneel)+.012f*m.run*Sin(stride),-.027f);
            gun=V.Lerp(gun,readyAt,ready);
            float aim=Lerp(117+4*Sin(stride),89+2*Sin(now*.63f+seed),m.kneel);
            gunRot=Q.Slerp(gunRot,upright*Q.Euler(aim,twist*.3f+4*Sin(now*.7f+seed),1),ready);
            if(!native)gun+=V.up*.262f*(1-Max(ready,sling));
            // Solve against this frame's shoulder before computing both wrists.
            if(tracking||(!AntiAir(idx)&&m.draw>.0001f)){
                int anchor=Side(idx)>0?10:4;
                poseP[anchor]=Upper(anchor);
            }
            Carry(in m,ref gun,ref gunRot);
            Bone(3,gun,gunRot);
            for(int j=0;j<2;j++){
                int a=4+6*j,l=a+3,k=j==0?-1:1;
                if(!fixedLegs){
                    V hip=Dir(l);
                    float toe=.308f+.048f*Sin(seed+k*.773f);
                    V foot=new V(k*.157f,-.435f+.012f*Sin(seed+1.25f*k),toe);
                    if(idx<6)foot+=new V(k*stance.spread,0,k*stance.lead)*rest;
                    if(idx==6)foot=m.frontSeat?FrontFoot(k):new V(k*.101f,-.296f,.357f);
                    if(idx==7)foot=new V(k*.117f,-.269f,.388f);
                    Q ankle=Q.Euler(idx>=6?6:14+9*Sin(k*2f+seed),k*9,0);
                    foot=V.Lerp(foot,new V(k*.113f,-.438f,.352f),leanIn);
                    foot=V.Lerp(foot,m.boots+new V(k*(.054f+.066f*m.brake),.012f*k*(1-m.brake),-.016f-.077f*m.brake),m.hang);
                    ankle=Q.Slerp(ankle,Q.Euler(8-19*m.brake,k*10,k*6),m.hang);
                    float cycle=Repeat(m.walk+(j==0?.5f:0),1);
                    float swing=cycle<.5f?0:Sin((cycle-.5f)*PI*2);
                    float slide=cycle<.5f?.5f-2*cycle:Blend(2*cycle-1)-.5f;
                    // The sole moves rearward at running speed during stance.
                    V planted=new V(k*(.117f+.048f*m.landing),-.708f+.185f*m.landing+.146f*m.run*swing,.626f*slide*m.run+.042f);
                    bool down=(j==0)==((idx&1)==1);
                    float height=(idx&1)==1?.422f:.412f;
                    V crouch=down?new V(k*.19f,(j==0?.227f:.222f)-height,-.255f):new V(k*.17f,.102f-height,.354f);
                    if(m.patrol>0){
                        planted=new V(k*.117f,-.604f,.042f)-m.offset;
                        crouch-=m.offset;
                    }
                    planted.y+=(j==0?m.soleL:m.soleR)*(1-swing);
                    planted=V.Lerp(planted,crouch,m.kneel);
                    // Swing the leading boot out first, then draw the other
                    // beneath the hips. Keep both hands on the rifle.
                    float extension=ready;
                    if(m.dismount&&m.stepOff<1){
                        bool lead=(idx&1)==j;
                        extension=Blend((m.stepOff-(lead?.20f:.34f))/(lead?.59f:.66f));
                        float strideOut=Sin(PI*extension);
                        planted+=new V(0,lead?.025f*strideOut:.092f*strideOut,(lead?.195f:.072f)*strideOut);
                    }
                    foot=V.Lerp(foot,planted,extension);
                    Q shoe=Q.Euler(32*swing*m.run,k*7,0);
                    if(down)shoe=Q.Slerp(shoe,Q.Euler(66,k*9,0),m.kneel);
                    V shoeUp=j==0?m.soleNormalL:m.soleNormalR;
                    if(shoeUp.sqrMagnitude>.5f)shoe=Q.Slerp(Q.identity,Q.FromToRotation(V.up,shoeUp),m.kneel)*shoe;
                    ankle=Q.Slerp(ankle,shoe,extension);
                    float anchor=m.planted?1:j==0?m.anchorL:m.anchorR;
                    if(anchor>0){
                        foot=V.Lerp(foot,j==0?m.leftPlant:m.rightPlant,anchor);
                        ankle=Q.Slerp(ankle,j==0?m.leftRotation:m.rightRotation,anchor);
                    }
                    V pole=new V(k*(.13f+m.kneel*.09f),.12f+.53f*(j==0?m.foldL:m.foldR),1);
                    // Let the right shin pass inside the extinguisher lip.
                    // Retain the same boot contact on the floor.
                    if(j==1)pole.x-=.073f*m.seatTuck;
                    if(down)pole=V.Lerp(pole,new V(k*.16f,-1,.63f),Blend(m.kneel));
                    Chain(l,hip,foot,pole,ankle);
                }
                V arm=Upper(a);
                V grip=gun+gunRot*new V(k*.026f,.074f+k*.056f,.04f);
                if(j==0)grip+=gunRot*V.up*(rest*stance.grasp);
                V low=gun+gunRot*(j==0?new V(-.032f,.038f,.054f):new V(.023f,-.113f,.078f));
                grip=V.Lerp(grip,low,ready);
                float clamp=Blend(Clamp01(m.reach*1.19f-(j==0?0:.19f)))*(1-Blend(Clamp01(ready*1.6f-(j==0?.6f:0))));
                grip=V.Lerp(grip,j==0?m.hi:m.lo,clamp);
                V handDir=V.Lerp(new V(-k*.063f,-.054f,.065f),new V(-k*.061f,.011f,.101f),ready);
                if(rest>0)handDir=V.Lerp(handDir,gunRot*handDir,rest);
                handDir=V.Lerp(handDir,new V(-k*.061f,.056f,.059f),clamp);
                V elbow=new V(k*(.54f+clamp*.44f),-.91f,-.44f);
                elbow.x+=rest*(k*.011f*stance.angles.y-.008f*stance.angles.z);
                float press=j==0?m.pressureL:m.pressureR;
                if(press>0){
                    grip=V.Lerp(grip,j==0?m.palmL:m.palmR,press);
                    handDir=V.Lerp(handDir,new V(-k*.018f,-.079f,.063f),press);
                    elbow=V.Lerp(elbow,new V(k*.84f,-.42f,-.77f),press);
                }
                ShoulderGrip(in m,k,ref grip,ref handDir,ref elbow);
                V wrist=grip-handDir;
                if(native&&javelin&&tube==javelin&&m.draw>.001f){
                    // A small roll forward of the shoulder keeps the wrist
                    // seated at the cuff on the shorter, asymmetric arm.
                    V delta=wrist-arm;
                    float gap=delta.magnitude-(lengths[a]+lengths[a+1]-.004f);
                    if(gap>0)arm+=delta.normalized*(Min(.068f,gap)*Blend((m.draw-.37f)/.48f));
                }
                Chain(a,arm,wrist,elbow,Q.FromToRotation(V.down,handDir));
                if(javelin)FitGlove(in m,a+2,k);
            }
        }
    }
}
