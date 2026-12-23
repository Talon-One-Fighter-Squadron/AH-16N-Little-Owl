using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
namespace AH16N {
    internal sealed partial class RescuePilot {
        // One foot on the skid, a hand on the cabin pillar, then a bent
        // knee at the threshold. Mirror the contacts for the other door.
        static readonly Key[] groundBody={
            new Key(0,1.34f,-.365f,-.025f),new Key(.16f,1.25f,-.399f,-.024f),
            new Key(.262f,1.118f,-.37f,-.025f),new Key(.375f,1.046f,-.295f,-.045f),
            new Key(.485f,.987f,-.231f,-.079f),new Key(.621f,.811f,-.097f,-.069f),
            new Key(.745f,.593f,-.026f,-.043f),new Key(.86f,.443f,-.045f,-.025f),
            new Key(1,.178f,-.159f,-.046f)};
        static readonly Key[] plankBody={
            new Key(0,1.34f,-.365f,.82f),new Key(.137f,1.249f,-.419f,.802f),
            new Key(.23f,1.155f,-.335f,.774f),new Key(.315f,1.111f,-.265f,.661f),
            new Key(.427f,1.124f,-.079f,.397f),new Key(.53f,1.106f,.056f,.17f),
            new Key(.623f,.997f,.039f,.074f),new Key(.748f,.784f,.006f,.038f),
            new Key(.858f,.57f,-.049f,.066f),new Key(1,.195f,-.148f,.07f)};
        static readonly Key[] footA={
            new Key(0,1.34f,-1.11f,-.128f),new Key(.061f,1.346f,-1.11f,-.128f),
            new Key(.14f,1.158f,-.928f,-.221f),new Key(.228f,.924f,-1.028f,-.242f),
            new Key(.572f,.924f,-1.028f,-.242f),new Key(.676f,.876f,-.399f,-.16f),
            new Key(.764f,.665f,-.178f,-.142f),new Key(.861f,.465f,-.254f,-.144f),
            new Key(1,.278f,-.259f,-.144f)};
        static readonly Key[] footB={
            new Key(0,1.34f,-1.11f,.08f),new Key(.248f,1.34f,-1.11f,.08f),
            new Key(.347f,1.028f,-.786f,.125f),new Key(.454f,.81f,-.206f,.082f),
            new Key(.545f,.561f,-.256f,.06f),new Key(.754f,.561f,-.256f,.06f),
            new Key(.872f,.37f,-.188f,.058f),new Key(1,.09f,-.254f,.072f)};
        static readonly Key[] plankA={
            new Key(0,1.34f,-1.11f,.712f),new Key(.15f,1.34f,-1.11f,.675f),
            new Key(.265f,1.244f,-.699f,.522f),new Key(.374f,1.162f,-.129f,.289f),
            new Key(.456f,1.046f,-.193f,.018f),new Key(.559f,1.046f,-.193f,.018f),
            new Key(.690f,.552f,-.204f,-.102f),new Key(.831f,.322f,-.25f,-.116f),
            new Key(1,.235f,-.256f,-.067f)};
        static readonly Key[] plankB={
            new Key(0,1.34f,-1.11f,.919f),new Key(.116f,1.057f,-.955f,.901f),
            new Key(.191f,.924f,-1.027f,.835f),new Key(.33f,.924f,-1.027f,.835f),
            new Key(.454f,.984f,-.529f,.581f),new Key(.535f,.888f,-.105f,.29f),
            new Key(.649f,.791f,-.157f,.126f),new Key(.77f,.791f,-.157f,.126f),
            new Key(.858f,.565f,-.126f,.106f),new Key(1,.205f,-.254f,.134f)};
        internal void BoardOnFoot(float u){
            float f=Clamp01((Time.time-lastTick)/Max(.0001f,Time.fixedDeltaTime));
            V here=V.Lerp(last.floor.ToLocalPosition(),walk.floor.ToLocalPosition(),f);
            V normal=V.Slerp(last.up,walk.up,f);
            Q face=Q.Slerp(last.face,walk.face,f);
            float phase=Lerp(last.phase,walk.phase,f),stride=Lerp(last.gait,walk.gait,f)*(1-Ease(u,0,.084f));
            float blend=Ease(Lerp(last.time,walk.time,f),0,.485f);
            var tr=owner.transform;
            bool plank=entryZ>.39f;
            // The route records the measured front of the mounted equipment
            // plus walking clearance. Keep the planted boot fixed on the
            // forward skid while the pelvis starts to turn over the pylon.
            float extra=plank?Max(0,entryZ-.82f):0,loaded=Ease(extra,0,.2f);
            V Local(V pos){
                pos.x*=side;
                pos.y-=.030f*Ease(-pos.y,.10f,.92f);
                return tr.TransformPoint(pos);
            }
            V gait=here+V.up*(.865f+.032f*stride*Cos(phase*2));
            float start=Ease(u,0,.10f);
            V body=Path(plank?plankBody:groundBody,u);
            body.z+=extra*(1-Ease(u,.279f,.699f))+.109f*loaded*Ease(u,.12f,.31f)*(1-Ease(u,.39f,.555f));
            V pos=V.Lerp(gait,Local(body),start);
            pos=V.Lerp(here+fromHip,pos,blend);
            float turn=plank?Sin(PI*Ease(u,.085f,.635f)):0;
            Q home=Q.Slerp(face,tr.rotation*Q.Euler(0,side*(-90-49*turn),0),start);
            float lean=Ease(u,.041f,.289f)*(1-Ease(u,.837f,1));
            float dip=Ease(u,.31f,.546f)*(1-Ease(u,.785f,1));
            Q attitude=home*Q.Euler(6+lean*16+dip*12+turn*6,stride*Sin(phase)*3,Sin(phase)*stride*-3+side*5*Sin(u*4*PI)*lean);
            p.transform.SetPositionAndRotation(pos,home);
            RestoreBones();
            hip.SetPositionAndRotation(pos,Q.Slerp(fromRotation,attitude,blend));
            chest.localRotation=Q.Slerp(chest.localRotation,Q.Euler(5+lean*6+dip*8,stride*Sin(phase)*5-side*8*Sin(u*PI*2),0),blend);
            neck.localRotation=Q.Slerp(neck.localRotation,Q.Euler(-7-lean*12,side*turn*8,0),blend);
            for(int i=0;i<2;i++){
                float k=i==0?-1:1,theta=phase+i*PI,t=Repeat(theta/(2*PI),1);
                bool aft=k*side<0;
                float lift=Sin(PI*Clamp01((t-.5f)*2));
                float z=t<.5f?.3275f-1.31f*t:Lerp(-.3275f,.3275f,Ease(t,.5f,1));
                V travel=face*new V(.106f*k,0,z*stride);
                V foot=here+travel+V.up*(.115f+.155f*lift*stride-V.Dot(travel,normal)/Max(.68f,normal.y));
                V hand=gait+face*new V(.233f*k,.036f+.048f*stride*Abs(Cos(theta)),.114f-.86f*z*stride);
                V ankle=Path(plank?(aft?plankA:plankB):(aft?footA:footB),u);
                V knee=home*new V(k*.254f,.55f,1),toe=home*new V(0,-.21f,1);
                if(plank){
                    if(aft){
                        // Lift in front of the pod, then place the boot on
                        // the upper face. Lead the hips through the doorway.
                        ankle.x-=.298f*Ease(u,.175f,.33f)*(1-Ease(u,.40f,.493f));
                        ankle.y+=.041f*loaded*Ease(u,.40f,.456f)*(1-Ease(u,.559f,.69f));
                        ankle.z+=extra*(1-Ease(u,.33f,.566f))+.29f*loaded*Ease(u,.159f,.334f)*(1-Ease(u,.36f,.494f));
                    }else{
                        // Keep full forward clearance until the boot leaves
                        // the skid, then swing up past the inboard barrels.
                        ankle.z+=extra*(1-Ease(u,.456f,.65f))+.223f*loaded*Ease(u,.33f,.463f)*(1-Ease(u,.51f,.62f));
                    }
                    float open=loaded*Ease(u,.063f,.176f)*(1-Ease(u,aft?.312f:.45f,aft?.47f:.58f));
                    knee=V.Lerp(knee,tr.rotation*new V(-side,.75f,.21f+k*side*.24f),open);
                    float pivot=loaded*Ease(u,.05f,.18f)*(1-Ease(u,aft?.345f:.493f,aft?.5f:.635f));
                    toe=V.Slerp(toe,tr.rotation*Q.Euler(0,-65*side,0)*new V(0,-.21f,1),pivot);
                }
                foot=V.Lerp(foot,Local(ankle),start);
                V support=tr.TransformPoint(new V(.729f*side,.318f,.407f));
                V aftHold=tr.TransformPoint(new V(.684f*side,.179f,-.473f));
                V palm=aft?aftHold:support;
                if(plank){
                    V latch=tr.TransformPoint(new V((aft?1.259f:.783f)*side,aft?-.303f:.283f,aft?.148f:.685f));
                    palm=V.Lerp(latch,palm,Ease(u,aft?.334f:.423f,aft?.564f:.582f));
                }
                float grasp=Ease(u,aft?.113f:.024f,aft?.316f:.208f);
                float release=Ease(u,aft?.51f:.571f,aft?.716f:.764f);
                V direction=home*V.Slerp(new V(-.27f*k,-.91f,.3f),new V(.13f*k,-.23f,1),grasp);
                hand=V.Lerp(hand,palm-direction.normalized*.089f,grasp);
                hand=V.Lerp(hand,pos+home*new V(k*.216f,.184f,.558f),release);
                legs[i].Guide(foot,knee,toe,blend);
                arms[i].Reach(hand,home,new V(k*.7f,-.53f,-.36f),direction,blend,k);
            }
            SetCabinFade(Ease(u,.83f,.995f));
        }
    }
}
