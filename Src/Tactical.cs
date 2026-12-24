using System;
using UnityEngine;
using UnityEngine.UI;
using NuclearOption.Networking;
using static AH16N.Instrument;

namespace AH16N {
    internal sealed partial class FlightDeck {
        // Only sample the game's actual detector lists at the scan event.
        // Preserve the return's position when the aircraft or target moves.
        struct Return { public GlobalPosition location; public Unit origin; public bool airborne,active; public float stamp; }
        readonly Return[] contacts=new Return[72];
        int plotted;
        TargetDetector passive;
        void ConnectSensors(){
            passive=a.GetComponent<TargetDetector>();
            if(array)array.onDetectTarget+=ReceiveRadar;
            if(passive&&passive!=array)passive.onDetectTarget+=ReceiveOptical;
        }
        void DisconnectSensors(){
            if(array)array.onDetectTarget-=ReceiveRadar;
            if(passive&&passive!=array)passive.onDetectTarget-=ReceiveOptical;
        }
        bool Emitting=>array&&array.isActiveAndEnabled&&array.activated&&a.radar==array;
        void ReceiveRadar(Unit u){ if(Emitting)ReturnAt(u,true); }
        void ReceiveOptical(Unit u){ if(!Emitting)ReturnAt(u,false); }
        void ReturnAt(Unit u,bool active){
            if(!initialized||!a||!GameManager.IsLocalAircraft(a)||!u||u==a||u.disabled||u.NetworkHQ==a.NetworkHQ)return;
            int ix=-1,oldest=0;
            for(int i=0;i<plotted;i++){
                if(contacts[i].origin==u){ix=i;break;}
                if(contacts[i].stamp<contacts[oldest].stamp)oldest=i;
            }
            if(ix<0)ix=plotted<contacts.Length?plotted++:oldest;
            contacts[ix]=new Return{origin=u,active=active,stamp=Time.time,
                location=GlobalPositionExtensions.GlobalPosition(u),airborne=u is Aircraft||u is Missile};
        }
        // The engine still owns TargetCam and LandingCam. Even a consumer of
        // its raw relay should see the same two panels as the pilot.
        void RebuildRelay(Transform canvas){
            var old=new System.Collections.Generic.List<Transform>();
            foreach(Transform element in canvas){
                if(element.name=="TargetCam"||element.name=="LandingCam")continue;
                old.Add(element);
            }
            // Its boot controller changes individual CanvasGroups after the
            // first turbine start. Isolate the auxiliary legacy graphics under
            // one independent group so that they can never bleed into the feed.
            var buffer=new GameObject("Internal telemetry",typeof(RectTransform),typeof(CanvasGroup));
            buffer.layer=canvas.gameObject.layer;
            var region=buffer.GetComponent<RectTransform>();region.SetParent(canvas,false);
            region.anchorMin=Vector2.zero;region.anchorMax=Vector2.one;
            region.offsetMin=region.offsetMax=Vector2.zero;
            foreach(var node in old)node.SetParent(region,false);
            var group=buffer.GetComponent<CanvasGroup>();group.alpha=0;group.interactable=false;group.blocksRaycasts=false;
            region.anchoredPosition=new Vector2(-16384,0);
            RawImage Make(string title,float start){
                var go=new GameObject(title,typeof(RectTransform),typeof(CanvasRenderer),typeof(RawImage));
                go.layer=canvas.gameObject.layer;
                var t=go.GetComponent<RectTransform>();t.SetParent(canvas,false);
                t.anchorMin=new Vector2(start,.098f);t.anchorMax=new Vector2(start+.49f,.902f);
                t.offsetMin=t.offsetMax=Vector2.zero;
                var image=go.GetComponent<RawImage>();image.raycastTarget=false;image.enabled=false;return image;
            }
            var matte=Make("Display surround",0);
            matte.rectTransform.anchorMin=Vector2.zero;matte.rectTransform.anchorMax=Vector2.one;
            matte.color=Color.black;matte.enabled=true;
            relayPrimary=Make("AH-16N primary",.005f);relayAux=Make("AH-16N contacts",.505f);
            canvas.Find("TargetCam")?.SetAsLastSibling();canvas.Find("LandingCam")?.SetAsLastSibling();
        }
        void UpdateRelay(){
            if(!relayPrimary||!relayAux)return;
            bool live=(targetWindow&&targetWindow.isActiveAndEnabled)||(landWindow&&landWindow.isActiveAndEnabled);
            relayPrimary.texture=pfd.Texture;relayAux.texture=aux.Texture;
            if(relayPrimary.enabled==live)relayPrimary.enabled=!live;
            if(relayAux.enabled==live)relayAux.enabled=!live;
        }
        PlotCommands plot;
        void Arc(int cx,int cy,float radius,int start,int end,Color32 color,int thickness=2){
            float a=start*Mathf.Deg2Rad;
            float x=cx+radius*Mathf.Sin(a),y=cy-radius*Mathf.Cos(a);
            for(int t=start+6;t<=end;t+=6){
                a=t*Mathf.Deg2Rad;
                float x1=cx+radius*Mathf.Sin(a),y1=cy-radius*Mathf.Cos(a);
                plot.Line(x,y,x1,y1,color,thickness);x=x1;y=y1;
            }
        }
        void Navigation(){
            bool live=Emitting;
            bool imp=PlayerSettings.unitSystem==PlayerSettings.UnitSystem.Imperial;
            // Range legend refers to the plot, not a fixed detection cutoff.
            float range=live?(imp?11112:10000):(imp?3704:4000);
            string scale=live?(imp?"6 NM":"10 KM"):(imp?"2 NM":"4 KM");
            const int x=139,y=169,r=116;
            // The static layer depends only on radar state and units. North,
            // tracked returns, aircraft status and stores are always drawn live.
            int plate=(imp?4:0)+(live?2:array?1:0);
            if(plot.Begin(plate)){
                var label=live?green:array?amber:red;
                plot.Rect(195,6,2,37,steel);
                plot.Mid(237,5,live?"AESA":array?"OFF":"FAIL",label,18);
                plot.Mid(237,28,scale,ice,16);
                // Keep range references legible through the display mip chain.
                // Reserve full ice for the active antenna's field of regard.
                var rim=RGB(76,150,161);
                var sector=RGB(91,180,194);
                Arc(x,y,r,0,360,rim);
                Arc(x,y,r*.5f,0,360,dim);
                for(int angle=0;angle<360;angle+=30){
                    float q=angle*Mathf.Deg2Rad;
                    float u=Mathf.Sin(q),v=-Mathf.Cos(q);
                    bool cardinal=angle%90==0;
                    int inner=r-(cardinal?10:6);
                    plot.Line(x+inner*u,y+inner*v,x+r*u,y+r*v,rim,cardinal?3:2);
                }
                if(live){
                    for(int s=-1;s<=1;s+=2)plot.Line(x+s*12,y-7,x+s*.866025f*r,y-r*.5f,sector,2);
                    Arc(x,y,r,-60,60,ice,3);
                }
                plot.EndGrid(plate);
            }
            float yaw=a.transform.eulerAngles.y*Mathf.Deg2Rad;
            Vector3 forward=new Vector3(Mathf.Sin(yaw),0,Mathf.Cos(yaw));
            Vector3 right=new Vector3(forward.z,0,-forward.x);
            int nx=x-R(forward.x*(r-22)),ny=y-R(forward.z*(r-22));
            plot.Rect(nx-8,ny-10,17,20,black);
            plot.Mid(nx,ny-8,"N",white,16);
            plot.Line(x-9,y+8,x,y-9,white,3);plot.Line(x,y-9,x+9,y+8,white,3);
            plot.Line(x-9,y+8,x,y+4,white,2);plot.Line(x,y+4,x+9,y+8,white,2);
            var ownPosition=a.transform.position;
            float now=Time.time;
            for(int i=0;i<plotted;i++){
                var data=contacts[i];
                if(data.active!=live||now-data.stamp>(live?3.7f:3f))continue;
                var delta=GlobalPositionExtensions.ToLocalPosition(data.location)-ownPosition;
                float dx=Vector3.Dot(delta,right)*r/range,dy=-Vector3.Dot(delta,forward)*r/range;
                if(dx*dx+dy*dy>(r-1)*(r-1))continue;
                int u=x+R(dx),v=y+R(dy);
                if(data.airborne){
                    plot.Line(u-7,v+4,u,v-6,amber,3);plot.Line(u,v-6,u+7,v+4,amber,3);
                    plot.Line(u-7,v+4,u+7,v+4,amber,3);
                }else plot.Box(u-4,v-4,10,10,amber,2);
            }
            if(!live)plot.Text(9,266,"EO",ice,17);
            plot.Rect(280,10,2,275,steel);
            AircraftFace();
        }
        // Coordinates in mm relative to the rotor axis, from the Blender loft.
        // Live station marks below the beam match the order in DrawStores.
        void AircraftFace(){
            const int cx=381;
            const float sx=.046f;
            int X(int x)=>cx+R(sx*x);
            int Y(int h)=>190-R(.046f*h);
            void Link(int x0,int y0,int x1,int y1,Color32 c,int t=2)=>plot.Line(X(x0),Y(y0),X(x1),Y(y1),c,t);
            DrawHeat(null);
            plot.Mid(cx,7,"AH-16N",ice,20);
            var metal=!mastPart||mastPart.IsDetached()?red:white;
            var cap=!array?red:ice;
            plot.Rect(X(-222),Y(3052),21,5,cap);
            Link(0,2960,0,2430,metal,4);
            Link(-1820,2750,1820,2750,metal,3);
            for(int s=-1;s<=1;s+=2){
                int a=s;
                Link(0,2510,a*247,2460,white);Link(a*247,2460,a*319,2220,white);
                Link(0,2255,a*337,2207,white);Link(a*337,2207,a*583,2002,white);
                Link(a*583,2002,a*733,1655,white);Link(a*733,1655,a*751,1070,white);
                Link(a*751,1070,a*688,792,white);Link(a*688,792,a*487,555,white);
                Link(a*487,555,0,475,white);Link(0,1510,a*735,1510,dim);
                Link(a*148,1510,a*148,724,dim);Link(a*148,724,a*373,538,dim);
                Link(a*459,652,a*921,48,white,3);Link(a*817,48,a*1024,48,white,3);
                Link(a*727,919,a*1583,919,ice,3);
                if(Extra(s<0?0:1)){
                    if(VerticalPair(s<0?0:1))Link(a*1432,919,a*1432,1217,ice,3);
                    else Link(a*1530,919,a*1530,738,ice,3);
                }
                Link(a*280,2760,a*144,2520,metal);
            }
            Link(0,2255,0,1510,dim);
            plot.Box(cx-5,Y(529),12,13,sight?ice:red,2);
            var f=dispenser;int count=f?f.ammo:0;
            var cm=a.countermeasureManager?.GetActiveCountermeasure();
            bool jamming=a.GetECMIntensity()>.01f;
            plot.Rect(295,201,172,2,steel);
            if(cm==f)plot.Rect(293,214,4,26,green);
            else if(cm is RadarJammer)plot.Rect(293,254,4,26,green);
            plot.Text(307,216,"FLR",white,19);plot.Right(463,212,count.ToString("00"),count<5?amber:green,25);
            plot.Text(307,256,"ECM",white,19);
            plot.Right(463,252,jamming?"TX":R((power?power.GetCharge():0)*100)+"%",jamming?amber:ice,25);
        }
    }
}
