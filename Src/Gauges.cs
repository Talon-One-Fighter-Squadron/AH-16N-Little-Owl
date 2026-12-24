using System;
using UnityEngine;
using static AH16N.Instrument;
namespace AH16N {
    internal sealed partial class FlightDeck {
        readonly Transform[] hands=new Transform[6];
        readonly float[] reading=new float[6];
        static readonly Vector3 dialAxis=new Vector3(0,.15643447f,-.98768834f);
        MeshRenderer hoverFace;
        Instrument hover;
        struct FacePrint {
            public MeshRenderer renderer;
            public int index;
        }
        FacePrint[] facePrint;
        float lastFlood=-1;
        void ConnectPanel(){
            var parts=new System.Collections.Generic.List<FacePrint>(18);
            foreach(var tr in nodes.Values){
                if(!tr||!tr.TryGetComponent<MeshRenderer>(out var target))continue;
                var mats=target.sharedMaterials;
                for(int i=0;i<mats.Length;i++){
                    if(!mats[i])continue;
                    string name=mats[i].name;
                    if(!panelGlass&&name.StartsWith("AH16N_Acrylic",StringComparison.Ordinal))panelGlass=mats[i];
                    if(!panelMetal&&name.StartsWith("AH16N_Steel",StringComparison.Ordinal))panelMetal=mats[i];
                    bool needle=tr.name.StartsWith("LB_Pointer",StringComparison.Ordinal)&&name.StartsWith("AH16N_DialHand",StringComparison.Ordinal);
                    bool dial=name.StartsWith("AH16N_DialPrint",StringComparison.Ordinal)||needle;
                    if(dial||name.StartsWith("AH16N_DeckInk",StringComparison.Ordinal))
                        parts.Add(new FacePrint{renderer=target,index=i});
                }
            }
            facePrint=parts.ToArray();
        }
        void Backlight(float level){
            if(lastFlood==level||(level>0&&Mathf.Abs(lastFlood-level)<.015f))return;
            lastFlood=level;
            foreach(var face in facePrint){
                if(!face.renderer)continue;
                face.renderer.GetPropertyBlock(block,face.index);
                block.SetFloat("_Flood",level);
                face.renderer.SetPropertyBlock(block,face.index);
            }
            block.Clear();
        }
        bool LinkGauges(){
            ConnectPanel();
            hoverFace=Surface("HoverPage");
            bool ok=hoverFace;
            for(int n=0;n<6;n++){
                hands[n]=Node("Pointer"+n);
                if(!hands[n]){ok=false;continue;}
                reading[n]=n==2?.5f:0;
                hands[n].localRotation=Quaternion.AngleAxis(264*reading[n]-132,dialAxis);
            }
            return ok;
        }
        void AnimateHands(float dt){
            if(dt<=0)return;
            bool electrical=a.Ignition&&(!power||power.GetCharge()>.002f);
            bool mast=shaft&&mastPart&&!mastPart.IsDetached();
            bool gas=engine&&enginePart&&!enginePart.IsDetached();
            var v=a.rb.linearVelocity;
            // Pitot and static gauges remain independent of the electrical bus.
            Indicate(0,(v-a.GetWindVelocity()).magnitude*(1.9438445f/240),6.8f*dt);
            Indicate(1,mast?shaft.GetRPM()/600:0,13f*dt);
            Indicate(2,.5f+v.y/20,3.5f*dt);
            Indicate(3,mast&&electrical?shaft.GetTorque()/11400:0,7.1f*dt);
            Indicate(4,gas?engine.GetRPMRatio()/1.2f:0,10*dt);
            Indicate(5,electrical?a.GetFuelLevel():0,2.5f*dt);
        }
        void Indicate(int n,float target,float response){
            var hand=hands[n];
            if(!hand||float.IsNaN(target)||float.IsInfinity(target))return;
            float value=Mathf.Lerp(reading[n],Mathf.Clamp01(target),1-Mathf.Exp(-response));
            if(Mathf.Abs(value-reading[n])<.00001f)return;
            hand.localRotation=Quaternion.AngleAxis(264*value-132,dialAxis);
            reading[n]=value;
        }
        // Heading-relative ground track. Plateaus outside the scale, with a hollow
        // marker at the rim, so the direction remains valid at cruise and in a bank.
        bool groundDrawn;
        (bool imperial,int x,int y,bool outside,string speed,int height,bool sink) lastGround;
        bool LandingPage(){
            var v=a.rb.linearVelocity;
            var horizontal=Quaternion.AngleAxis(-a.transform.eulerAngles.y,Vector3.up)*v;
            bool imp=PlayerSettings.unitSystem==PlayerSettings.UnitSystem.Imperial;
            float scale=imp?1.9438445f:1f;
            var trend=new Vector2(horizontal.x,horizontal.z)*scale;
            float speed=trend.magnitude;
            float gate=imp?10:5;
            var pt=Vector2.ClampMagnitude(trend/gate,1)*86;
            int tx=150+R(pt.x),ty=147-R(pt.y);
            // Compare the exact values painted on the screen. Keep sampling
            // on every panel tick, including unit changes and alert colors.
            float agl=a.radarAlt;
            int altitude=R(Mathf.Max(agl,0)*(imp?3.28084f:1f));
            bool sink=v.y< -3&&agl<20;
            string label=speed.ToString("0.0");
            var frame=(imp,tx,ty,speed>gate,label,altitude,sink);
            if(groundDrawn&&frame==lastGround)return false;
            lastGround=frame;groundDrawn=true;
            hover.ClearOutsideRows(0,44);
            hover.Rect(0,0,300,44,steel);hover.Mid(150,10,"GROUND TRACK",ice,22);
            hover.Text(9,54,gate.ToString(),white,17);
            hover.Text(9,77,imp?"KT":"M/S",white,17);
            for(int j=1;j<3;j++){
                int r=43*j;
                for(int k=0;k<64;k++){
                    float q=k*.09817477f;
                    hover.Rect(149+R(r*Mathf.Sin(q)),146-R(r*Mathf.Cos(q)),3,3,dim);
                }
            }
            hover.Line(56,147,244,147,dim,2);hover.Line(150,55,150,240,dim,2);
            for(int i=-2;i<=2;i++){
                hover.Rect(149+i*43,142,3,11,ice);hover.Rect(145,146+i*43,11,3,ice);
            }
            var ink=speed>gate?amber:green;
            hover.Line(150,147,tx,ty,ink,3);
            hover.Box(137,133,27,31,white,2);
            hover.Line(137,133,150,124,white,3);hover.Line(150,124,163,133,white,3);
            if(speed>gate)hover.Box(tx-6,ty-6,13,13,ink,3);
            else hover.Rect(tx-5,ty-5,11,11,ink);
            hover.Mid(150,248,"GS "+label+(imp?" KT":" M/S"),ink,24);
            hover.Rect(10,284,280,2,dim);
            hover.Text(10,308,imp?"RALT FT":"RALT M",ice,22);
            hover.Right(289,300,altitude.ToString(),sink?amber:white,35);
            return true;
        }
    }
}
