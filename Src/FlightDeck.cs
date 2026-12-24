using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using HarmonyLib;
using static AH16N.Instrument;

namespace AH16N {
    [DefaultExecutionOrder(950)]
    internal sealed partial class FlightDeck:MonoBehaviour {
        Aircraft a;
        internal ControlResponse response;
        internal GauAssist gunAssist;
        internal bool inAutoHover;
        RotorShaft shaft;TurbineEngine engine;PowerSupply power;
        UnitPart mastPart,enginePart;
        MeshRenderer pfdFace,systemFace,radioFace;
        Instrument pfd,sys,radio;
        readonly Transform[] pedals=new Transform[4];
        readonly MeshRenderer[] lights=new MeshRenderer[4];
        readonly bool[] lit=new bool[4];
        static readonly string[] legends={"LOW_RPM","FUEL_LOW","FIRE","CHIP"};
        Transform gimbal,ball;
        Crew leftSeat,rightSeat;
        TargetCam sight;
        Radar array;
        FuelTank tank;
        readonly MaterialPropertyBlock block=new MaterialPropertyBlock();
        bool ready,wasOn,initialized;
        float next,boot,pedal,az,el;
        readonly Dictionary<string,Transform> nodes=new Dictionary<string,Transform>();
        Transform Node(string label)=>nodes.TryGetValue("LB_"+label,out var t)?t:null;
        MeshRenderer Surface(string label)=>Node(label)?.GetComponent<MeshRenderer>();
        internal void Attach(Aircraft plane){
            a=plane;
            foreach(var t in plane.GetComponentsInChildren<Transform>(true)){
                string label=t.name;
                if(label.StartsWith("LB_",StringComparison.Ordinal))nodes[label]=t;
                else if(label=="AH-16N pilot eye" && LittleOwl.EyeOffset!=null)
                    t.localPosition+=Vector3.up*(.01f*LittleOwl.EyeOffset.Value);
            }
            shaft=plane.GetComponentInChildren<RotorShaft>(true);
            engine=plane.GetComponentInChildren<TurbineEngine>(true);
            mastPart=shaft?shaft.GetComponent<UnitPart>():null;
            enginePart=engine?engine.GetComponent<UnitPart>():null;
            power=plane.GetComponent<PowerSupply>();tank=plane.GetComponent<FuelTank>();
            sight=plane.GetComponentInChildren<TargetCam>(true);
            array=plane.GetComponentInChildren<Radar>(true);
            gimbal=Node("Gimbal");ball=Node("OpticalBall");
            int n=0;
            foreach(string p in new[]{"LA","LB","RA","RB"})pedals[n++]=Node("Pedal"+p);
            if(plane.pilots!=null&&plane.pilots.Length==2){
                leftSeat=new Crew(plane.pilots[0],plane.transform,Node("CyclicL"),Node("CollectiveL"),pedals[1],pedals[0]);
                rightSeat=new Crew(plane.pilots[1],plane.transform,Node("CyclicR"),Node("CollectiveR"),pedals[3],pedals[2]);
            }
            for(int i=0;i<lights.Length;i++){lights[i]=Surface("Annunciator_"+legends[i]);Lamp(i,false,true);}
            pfdFace=Surface("PFD");auxFace=Surface("Tactical");systemFace=Surface("PowerPage");radioFace=Surface("RadioLED");
            ready=LinkGauges()&&auxFace&&pfdFace&&systemFace&&radioFace&&shaft&&engine;
            if(!ready)LittleOwl.Log.LogWarning("Flight deck hierarchy incomplete. Check for old AH-16N bundles.");
            LinkStructure();LinkRotors();FitCassettes();ConnectSensors();FindHelmet();LinkEdges();LinkShoes();nodes.Clear();
        }
        void OnDestroy(){if(a)a.onSetPhysicsLod-=SecureMounts;ReleasePanelGlass();FreeShoes();ReleaseEdges();ReleaseHelmet();DisconnectSensors();tailDisc?.Dispose();if(tornAlloy)Destroy(tornAlloy);foreach(var mesh in fractures)if(mesh)Destroy(mesh);pfd?.Dispose();sys?.Dispose();hover?.Dispose();radio?.Dispose();aux?.Dispose();}
        void Lamp(int i,bool active,bool force=false){
            if(!lights[i]||(!force&&lit[i]==active))return;
            lit[i]=active;
            Color hue=i==2?new Color(1,.065f,.01f):new Color(1,.40f,.022f);
            block.Clear();block.SetColor("_BaseColor",active?hue:new Color(.076f,.058f,.05f));
            block.SetColor("_EmissionColor",active?hue*2.2f:Color.black);
            lights[i].SetPropertyBlock(block);
        }
        static readonly System.Reflection.FieldInfo fire=AccessTools.Field(typeof(FuelTank),"onFire");
        static readonly System.Reflection.FieldInfo optic=AccessTools.Field(typeof(TargetCam),"cam");
        void ControlMotion(float dt){
            var c=a.GetInputs();if(c==null)return;
            pedal=Mathf.Lerp(pedal,Mathf.Clamp(c.yaw,-1,1),1-Mathf.Exp(-dt*16));
            for(int i=0;i<4;i++)if(pedals[i])
                pedals[i].localRotation=Quaternion.AngleAxis((i%2==0?1:-1)*pedal*12f,Vector3.right);
            leftSeat?.Pose();rightSeat?.Pose();
            if(!gimbal||!ball)return;
            var goal=Vector3.forward;
            if(sight&&optic?.GetValue(sight) is Camera lens&&lens&&lens.isActiveAndEnabled)
                goal=a.transform.InverseTransformDirection(lens.transform.forward);
            float yaw=Mathf.Clamp(Mathf.Atan2(goal.x,goal.z)*Mathf.Rad2Deg,-142,142);
            float pitch=Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(goal.y,-1,1))*Mathf.Rad2Deg,-19,92);
            az=Mathf.MoveTowards(az,yaw,dt*132);
            el=Mathf.MoveTowards(el,pitch,dt*107);
            gimbal.localRotation=Quaternion.AngleAxis(az,Vector3.up);
            ball.localRotation=Quaternion.AngleAxis(el,Vector3.right);
        }
        void OnDisable(){
            ResetShoes();
            if(hooked||visorLive)StopHelmet();
        }
        void LateUpdate(){
            if(!ready||!a||!a.rb){FinishLighting();ResetShoes();if(visorLive)StopHelmet();return;}
            ShoeFrame();HandleHelmet();
            float dt=Mathf.Min(.1f,Time.deltaTime);
            ReleaseWreck();
            if(dispenser&&!a.disabled)LiveCassettes(dispenser);
            EvaluatePanels(false);FinishLighting();ControlMotion(dt);AnimateHands(dt);
            if(!a.LocalSim||a.Player==null||!GameManager.IsLocalAircraft(a)||Time.time<next)return;
            next=Time.time+.038f;
            if(!initialized){
                initialized=true;
                DentBuffer.Prepare();
                // The native cockpit component has now connected its rendering
                // and camera events. Only the local panel draws these textures.
                auxFace.sharedMaterial=pfdFace.sharedMaterial;
                pfd=new Instrument(pfdFace,480,396);aux=new Instrument(auxFace,480,396);
                sys=new Instrument(systemFace,300,354);hover=new Instrument(hoverFace,300,354);
                radio=new Instrument(radioFace,320,132);
                FitPanelGlass();
            }
            bool on=a.Ignition&&!a.disabled&&(!power||power.GetCharge()>.002f);
            if(on&&!wasOn)boot=Time.time;
            if(!on){
                Backlight(0);
                if(wasOn){
                    foreach(var page in new[]{pfd,aux,sys,radio,hover}){page.Clear();page.Flush();}
                    radioMode=-1;groundDrawn=false;
                    for(int i=0;i<4;i++)Lamp(i,false);
                }
                wasOn=false;return;
            }
            wasOn=true;
            Instrument.brightness=LevelInfo.i?Mathf.Lerp(.58f,1f,Mathf.InverseLerp(.024f,.32f,LevelInfo.i.GetAmbientLight())):1;
            float t=Time.time-boot;
            Backlight(Mathf.InverseLerp(.95f,.58f,Instrument.brightness)*Mathf.SmoothStep(0,1,t*2.4f));
            bool test=t<1.15f;
            bool mastOff=!shaft||!mastPart||mastPart.IsDetached();
            bool engineOff=!engine||!enginePart||enginePart.IsDetached();
            float rotor=mastOff?0:Mathf.Max(0,shaft.GetRPM());
            float fuel=Mathf.Clamp01(a.GetFuelLevel());
            Lamp(0,test||rotor<431);
            Lamp(1,test||fuel<.16f);
            Lamp(2,test||(tank&&(fire?.GetValue(tank) as bool?==true)));
            Lamp(3,test||mastOff||engineOff||mastPart.hitPoints<55f||enginePart.hitPoints<45f);
            bool full=t<1.6f||Time.time>=refreshSlow||pendingBoot||lastMode!=a.gearDeployed;
            lastMode=a.gearDeployed;pendingBoot=t<1.6f;
            bool redrawPrimary=true,redrawAux=true,redrawGround=true;
            if(full)refreshSlow=Time.time+.115f;
            if(t<1.6f){
                groundDrawn=false;
                plot?.Invalidate();
                pfd.Clear();aux.Clear();sys.Clear();hover.Clear();
                Boot(pfd,"PRIMARY",t);Boot(aux,"NAVIGATION",t);
                Boot(sys,"SYSTEMS",t);Boot(hover,"GROUND TRACK",t);
            }else{
                redrawPrimary=DisplayPair(out redrawAux);
                if(full){Systems(rotor,fuel,engineOff);redrawGround=LandingPage();}
            }
            if(redrawPrimary)pfd.Flush();else pfd.BindSurface();
            if(redrawAux)aux.Flush();else aux.BindSurface();
            UpdateRelay();
            if(full){
                sys.Flush();
                // Brightness is a property on the renderer. The radio texture
                // itself only changes when one of these two indicators does.
                int mode=(a.gearDeployed?1:0)|(a.flightAssist?2:0);
                if(mode!=radioMode){
                    radio.ClearOutsideRows(0,35);
                    radio.Rect(0,0,320,35,steel);
                    radio.Text(10,8,"INTERCOM",ice,19);radio.Right(310,8,"AH-16N",white,19);
                    radio.Mid(160,49,a.gearDeployed?"LANDING":"FLIGHT",a.gearDeployed?amber:green,32);
                    radio.Mid(160,98,a.flightAssist?"ASSIST ON":"MANUAL",white,20);
                    radio.Flush();radioMode=mode;
                }else radio.BindSurface();
                if(redrawGround)hover.Flush();else hover.BindSurface();
            }
        }
        bool pendingBoot,lastMode;
        int radioMode=-1;
        float refreshSlow;
        static void Boot(Instrument face,string page,float t){
            int x=face.width/2,y=face.height/2;
            face.Mid(x,y-113,"AH-16N",ice,34);
            face.Mid(x,y-69,"LITTLE OWL",white,21);
            face.Rect(x-64,y-35,128,2,steel);
            face.Mid(x,y-19,page,white,23);
            face.Mid(x,y+25,"SELF TEST",amber,19);
            face.Rect(32,y+74,face.width-64,6,steel);
            face.Rect(32,y+74,(int)((face.width-64)*Mathf.Clamp01(t/1.55f)),6,green);
        }
        static int R(float v)=>float.IsNaN(v)||float.IsInfinity(v)?0:Mathf.RoundToInt(Mathf.Clamp(v,-9999,9999));
        void Flight(Instrument page){
            bool imp=PlayerSettings.unitSystem==PlayerSettings.UnitSystem.Imperial;
            var e=a.transform.eulerAngles;
            var v=a.rb.linearVelocity;
            var climb=v.y;
            int heading=(R(e.y)+360)%360;
            int speed=R(new Vector2(v.x,v.z).magnitude*(imp?1.9438445f:3.6f));
            int alt=R(Mathf.Max(0,a.radarAlt)*(imp?3.28084f:1f));
            float pitch=-Mathf.DeltaAngle(0,e.x),bank=Mathf.DeltaAngle(0,e.z);
            page.ClearOutsideRows(84,332);
            page.Horizon(pitch,bank);
            page.Rect(159,9,2,64,dim);page.Rect(319,9,2,64,dim);
            page.Mid(79,6,imp?"GS KT":"GS KPH",ice,19);
            page.Mid(240,6,"HDG",ice,19);
            page.Mid(401,6,imp?"RALT FT":"RALT M",ice,19);
            page.Mid(79,31,Digits(speed),white,42);
            page.Mid(240,31,HeadingText(heading),green,42);
            page.Mid(401,31,Digits(alt),white,42);
            for(int i=-20;i<=20;i+=5){
                if(i==0)continue;
                int x=240+i*10;
                page.Rect(x-1,87,3,i%10==0?11:6,white);
                if(i%10==0)page.Mid(x,102,HeadingText((heading+i+360)%360),white,17);
            }
            page.Line(227,93,240,106,amber,4);page.Line(240,106,253,93,amber,4);
            page.Rect(4,301,80,26,black);page.Rect(341,301,135,26,black);
            page.Text(9,305,"P "+R(pitch).ToString("+0;-0;0"),white,18);
            page.Right(471,305,"BANK "+R(Mathf.Abs(bank))+(Mathf.Abs(bank)<.5f?"":bank>0?"L":"R"),white,18);
            page.Rect(0,335,480,61,steel);
            bool right=page==aux;
            if(!right)page.Text(13,356,imp?"VS FPM":"VS M/S",ice,18);
            string rate=imp?R(climb*196.85f).ToString("+0;-0;0"):climb.ToString("+0.0;-0.0;0.0");
            if(right){
                page.Mid(266,340,imp?"VS FPM":"VS M/S",ice,17);
                page.Mid(266,362,rate,climb< -7?amber:white,24);
                page.Rect(195,344,2,43,dim);page.Rect(337,344,2,43,dim);
                page.Mid(409,354,a.gearDeployed?"LAND":"FLIGHT",a.gearDeployed?amber:green,22);
                DrawHeat(page);
                return;
            }
            page.Right(264,349,rate,climb< -7?amber:white,27);
            page.Right(466,350,a.gearDeployed?"LAND":"FLIGHT",a.gearDeployed?amber:green,25);
        }
        void Systems(float rpm,float fuel,bool engineOff){
            float kw=engineOff?0:Mathf.Max(0,engine.GetPower()*.001f);
            float torque=shaft?Mathf.Max(0,shaft.GetTorque()):0;
            sys.ClearOutsideRows(0,44);
            sys.Rect(0,0,300,44,steel);sys.Mid(150,10,"SYSTEMS",ice,24);
            Row(57,"PWR KW",kw/423,R(kw),kw>423?amber:green);
            Row(117,"TQ %",torque/9500,R(torque/95),torque>9500?amber:green);
            float charge=power?power.GetCharge():0;
            Row(177,"BAT %",charge,R(charge*100),green);
            Row(237,"FUEL KG",fuel,a.GetFuelQuantity().ToString("0.0",System.Globalization.CultureInfo.InvariantCulture),fuel<.16f?amber:green);
            sys.Text(11,308,"ROTOR",ice,22);
            sys.Right(290,304,R(rpm)+" RPM",rpm<431?amber:white,26);
        }
        void Row(int y,string label,float u,int number,Color32 col)=>Row(y,label,u,Digits(number),col);
        void Row(int y,string label,float u,string number,Color32 col){
            sys.Text(11,y+5,label,white,23);sys.Right(290,y,number,col,32);
            sys.Rect(11,y+39,279,7,steel);
            sys.Rect(11,y+39,R(279*Mathf.Clamp01(u)),7,col);
            for(int i=1;i<5;i++)sys.Rect(11+56*i,y+39,2,7,black);
        }
    }
}
