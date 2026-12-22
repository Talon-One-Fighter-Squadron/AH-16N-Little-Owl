using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
namespace AH16N {
    internal sealed partial class RescuePilot {
        // Positions on the davit, tread and door are in aircraft space.
        // Wrist and ankle paths use cubic segments with monotone tangents.
        // Two equal adjacent keys give a planted hold, without overshoot.
        readonly struct Key {
            internal readonly float time;
            internal readonly V p;
            internal Key(float t,float x,float y,float z){time=t;p=new V(x,y,z);}
        }
        static V Speed(Key a,Key b,Key c){
            V ab=(b.p-a.p)/Max(.0001f,b.time-a.time);
            V bc=(c.p-b.p)/Max(.0001f,c.time-b.time);
            float S(float l,float r)=>l*r<=0?0:2*l*r/(l+r);
            return new V(S(ab.x,bc.x),S(ab.y,bc.y),S(ab.z,bc.z));
        }
        static V Path(Key[] k,float t){
            int j=1,n=k.Length-1;
            if(t<=k[0].time)return k[0].p;
            if(t>=k[n].time)return k[n].p;
            while(j<n&&k[j].time<t)j++;
            var a=k[j-1];var b=k[j];
            float span=b.time-a.time,u=(t-a.time)/span;
            V l=j>1?Speed(k[j-2],a,b):V.zero,r=j<n?Speed(a,b,k[j+1]):V.zero;
            return V.LerpUnclamped(a.p,b.p,u*u*(3-2*u))+span*u*(1-u)*((1-u)*l-u*r);
        }
        // Head-up breaststroke. Hands travel together, below the chin.
        // Each wrist follows its shoulder, not the pelvis. The knees fold
        // only after the pull begins, followed by a sweep and a long glide.
        static readonly Key[] scull={
            new Key(0,-.064f,-.079f,.425f),new Key(.14f,.036f,-.105f,.417f),
            new Key(.28f,.231f,-.146f,.304f),new Key(.38f,.232f,-.206f,.128f),
            new Key(.49f,.069f,-.23f,.112f),new Key(.575f,-.086f,-.18f,.179f),
            new Key(.715f,-.111f,-.109f,.347f),new Key(.83f,-.081f,-.073f,.421f),
            new Key(1,-.064f,-.079f,.425f)};
        static readonly Key[] frog={
            new Key(0,.103f,-.21f,-.791f),new Key(.28f,.115f,-.266f,-.757f),
            new Key(.43f,.16f,-.174f,-.636f),new Key(.535f,.214f,-.081f,-.435f),
            new Key(.615f,.335f,-.123f,-.469f),new Key(.71f,.362f,-.226f,-.688f),
            new Key(.835f,.155f,-.255f,-.774f),new Key(.93f,.107f,-.211f,-.791f),
            new Key(1,.103f,-.21f,-.791f)};
        internal Transform LeftWrist=>arms[0]?.Wrist;
        internal Transform RightWrist=>arms[1]?.Wrist;
        internal Transform Pelvis=>hip;
        internal float Swimming {get;private set;}
        static V Mirror(V v,float k)=>new V(v.x*k,v.y,v.z);
        static readonly Key[] weightShift={
            new Key(0,1.79f,-.409f,-.19f),new Key(.09f,1.793f,-.398f,-.189f),
            new Key(.22f,1.749f,-.291f,-.082f),new Key(.34f,1.624f,-.144f,-.03f),
            new Key(.45f,1.497f,-.035f,-.054f),new Key(.565f,1.245f,.006f,-.087f),
            new Key(.635f,1.11f,-.019f,-.023f),new Key(.75f,.869f,-.038f,.015f),
            new Key(.84f,.676f,-.074f,-.015f),new Key(.94f,.407f,-.075f,-.052f),
            new Key(1,.172f,-.167f,-.063f)};
        static readonly Key[] stepLeft={
            new Key(0,1.672f,-.422f,.436f),new Key(.073f,1.672f,-.422f,.436f),
            new Key(.188f,1.635f,-.355f,.141f),new Key(.252f,1.536f,-.193f,-.027f),
            new Key(.32f,1.367f,-.121f,-.114f),new Key(.412f,1.104f,-.277f,-.128f),
            new Key(.662f,1.104f,-.277f,-.128f),new Key(.744f,.758f,-.228f,-.154f),
            new Key(.861f,.409f,-.288f,-.128f),new Key(1,.365f,-.306f,-.125f)};
        static readonly Key[] stepRight={
            new Key(0,1.908f,-.422f,.436f),new Key(.14f,1.908f,-.422f,.436f),
            new Key(.25f,1.801f,-.42f,.256f),new Key(.334f,1.706f,-.418f,.109f),
            new Key(.416f,1.706f,-.418f,.109f),new Key(.493f,1.479f,-.171f,.068f),
            new Key(.562f,1.222f,-.127f,.046f),new Key(.688f,.807f,-.277f,.047f),
            new Key(.811f,.807f,-.277f,.047f),new Key(.914f,.336f,-.241f,.071f),
            new Key(1,.197f,-.317f,.081f)};
        // Palm centres. The rear hand leads onto the handrail. The front
        // hand braces on the bow, then takes the forward door post.
        static readonly Key[] palmLeft={
            new Key(0,1.464f,-.327f,.06f),new Key(.056f,1.46f,-.265f,.024f),
            new Key(.133f,1.50f,-.157f,-.282f),new Key(.165f,1.50f,-.157f,-.282f),
            new Key(.252f,1.288f,.105f,-.294f),new Key(.317f,1.112f,.235f,-.307f),
            new Key(.524f,1.112f,.235f,-.307f),new Key(.615f,.777f,.235f,-.307f),
            new Key(.719f,.777f,.235f,-.307f),new Key(.831f,.466f,.175f,-.261f),
            new Key(1,-.103f,.043f,-.216f)};
        static readonly Key[] palmRight={
            new Key(0,2.116f,-.327f,.06f),new Key(.052f,2.07f,-.265f,.122f),
            new Key(.132f,1.837f,-.138f,.269f),new Key(.224f,1.492f,-.168f,.348f),
            new Key(.333f,1.492f,-.168f,.348f),new Key(.451f,1.09f,.106f,.203f),
            new Key(.549f,.716f,.313f,.355f),new Key(.739f,.716f,.313f,.355f),
            new Key(.858f,.368f,.1f,.167f),new Key(1,-.076f,.009f,.151f)};
    }
}
