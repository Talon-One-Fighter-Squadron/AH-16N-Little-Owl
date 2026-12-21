using UnityEngine;
using HarmonyLib;
using static AH16N.Instrument;

namespace AH16N {
    internal sealed partial class FlightDeck {
        static readonly System.Reflection.FieldInfo landInterface=AccessTools.Field(typeof(TargetCam),"landingScreenUI");
        static readonly System.Reflection.FieldInfo overlay=AccessTools.Field(typeof(LandingScreenUI),"displayCanvas");
        LandingScreenUI lastLandingPage;
        void DrawLanding(Camera lens){
            // The local landing canvas paints height in range units, repeats
            // vertical speed and covers the terrain. Use the raw live picture.
            var ui=landInterface?.GetValue(sight) as LandingScreenUI;
            if(ui&&ui!=lastLandingPage&&overlay?.GetValue(ui) is Canvas copy&&copy){
                lastLandingPage=ui;
                copy.enabled=false;
            }
            bool imp=PlayerSettings.unitSystem==PlayerSettings.UnitSystem.Imperial;
            Vector3 v=a.rb.linearVelocity;
            float speed=Mathf.Sqrt(v.x*v.x+v.z*v.z);
            pfd.Mid(229,8,sight.UsingIR()?"IR":"DAY",ice,21);
            pfd.Right(470,8,"GS  "+(speed*(imp?1.9438445f:3.6f)).ToString("0.0")+(imp?" KT":" KPH"),white,20);
            if(!lens||a.radarAlt>35)return;
            // Project each skid shoe independently onto the surface actually
            // under it, including sloped terrain and the game's carrier decks.
            foreach(var panel in panels){
                if(!panel.skid||panel.detached||!panel.part||panel.part.IsDetached())continue;
                float sign=panel.side;
                var front=Shoe(lens,sign,1.023f);
                var rear=Shoe(lens,sign,-.51f);
                if(front.z<.05f||rear.z<.05f)continue;
                if(front.y>357||rear.y<40)continue;
                float x=Mathf.Clamp((front.x+rear.x)*.5f,6,473);
                float y1=Mathf.Clamp(front.y,43,351);
                float y2=Mathf.Clamp(rear.y,47,353);
                bool outside=x<8||x>471;
                if(y2<y1+8){float mid=(y1+y2)*.5f;y1=mid-4;y2=mid+4;}
                for(int k=0;k<2;k++){
                    var c=k==0?black:outside?amber:ice;
                    int t=k==0?5:2;
                    // Brackets open toward the space between the runners.
                    pfd.Line(x,y1,x,y2,c,t);
                    pfd.Line(x,y1,x-sign*8,y1,c,t);
                    pfd.Line(x,y2,x-sign*5,y2,c,t);
                }
            }
        }
        Vector3 Shoe(Camera lens,float side,float z){
            var start=a.transform.TransformPoint(new Vector3(side*.924f,-.78f,z));
            int mask=PhysicsLayers.StaticsMask|PhysicsLayers.ShipsMask|PhysicsLayers.WaterMask;
            if(!Physics.Raycast(start,Vector3.down,out var hit,48f,mask,QueryTriggerInteraction.Ignore))return Vector3.back;
            Vector3 uv=lens.WorldToViewportPoint(hit.point);
            return new Vector3(uv.x*480,38+(1-uv.y)*320,uv.z);
        }
    }
}
