using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N {
    internal sealed partial class Transport {
        static float Pulse(float t,float a,float b,float c,float d)=>
            B((t-a)/(b-a))*(1-B((t-c)/(d-c)));
        static int SideOf(int i)=>i<3||i==7?-1:1;
        static Q RimFacing(int i)=>i<6?Rider.Facing(i):Q.Euler(0,SideOf(i)*90,0);
        static Rider.Move RimMove(int i)=>new Rider.Move{idx=i,now=Time.time,
            stow=i<6?0:1,leanForward=i<6?0:7};
        // The inside rider faces the door before crossing the sill. Foot
        // targets stay in aircraft space so a swaying hover moves the entire
        // stance together and reverse travel works when climbing back aboard.
        void Cabin(Rider person,int i,float u){
            u=Clamp01(u);
            int side=SideOf(i);
            V start=Rider.Seat(i),edge=EdgeSeat(i);
            float pivot=B((u-.052f)/.538f);
            float step=B((u-.13f)/.469f),over=B((u-.522f)/.478f);
            float dip=Pulse(u,0,.196f,.43f,.96f);
            // Follow the doorway in either direction, keeping the head under the header.
            float tuck=i==6?Pulse(u,.006f,.15f,.563f,.883f):Pulse(u,.003f,.198f,.625f,.896f);
            V doorway=i==6?new V(.691f,-.046f,.728f):new V(-.72f,.001f,-.138f);
            V local=V.Lerp(V.Lerp(start,doorway,step),edge,over);
            local.y+=.049f*dip+.062f*Sin(PI*over)-.036f*tuck;
            if(i==6){
                local.z+=.412f*Pulse(u,.09f,.457f,.72f,.979f);
                local.x-=.115f*Pulse(u,.006f,.18f,.264f,.447f);
            }
            else local.y-=.016f*Pulse(u,.17f,.28f,.425f,.53f);
            Q orientation=Q.Slerp(Rider.Facing(i),RimFacing(i),pivot);
            person.Place(transform.TransformPoint(local),transform.rotation*orientation,Rider.Size(i));
            var move=RimMove(i);
            move.leanForward=7*B(u)+16*dip+(i==6?24:19)*tuck;
            move.twistBody=side*(i==6?21:7)*Pulse(u,.014f,.224f,.351f,.677f);
            move.watchSide=side*(i==6?24:12)*Pulse(u,0,.135f,.246f,.532f);
            move.lookDown=13*Pulse(u,.08f,.356f,.562f,1);
            move.leanSide=-side*6*Sin(step*PI)+side*5*Sin(over*PI);
            move.stow=B(u/.329f);
            if(i==6){
                move.cabinCarry=Pulse(u,.016f,.208f,.512f,.77f);
                move.seatTuck=1-B((u-.065f)/.205f);
            }
            float size=Rider.Size(i);
            for(int k=-1;k<=1;k+=2){
                bool lead=k==side;
                // Each sole rises on the cabin side, crosses the board
                // above the tread and drops only beyond the outer rail.
                // Use the same curve in reverse for a seated pickup.
                float h=u-(lead?0:i==6?.045f:.075f);
                float foot=B((h-.034f)/.411f);
                float lift=B((h-.012f)/.291f)*(1-B((h-.736f)/.188f));
                V seated=i==6?new V(k*.101f,-.296f,.357f):new V(k*.117f,-.269f,.388f);
                V footStart=start+Rider.Facing(i)*((i==6?Rider.FrontFoot(k):seated)*size);
                V end=edge+RimFacing(i)*(seated*size);
                // Step onto the board before swinging out. A direct sweep
                // to the edge would lock both knees while the hips turn.
                float pass=B((h-.112f)/.394f),away=B((h-.55f)/.319f);
                V stepPoint=new V(side*(lead?1.116f:1.034f),-.143f,i==6?1.157f-k*.076f:-.108f+k*.102f);
                V boot=V.Lerp(V.Lerp(footStart,stepPoint,pass),end,away);
                if(i==6)boot.z+=(lead?.143f:.044f)*Pulse(h,.076f,.224f,.262f,.435f);
                boot.y=Lerp(boot.y,-.143f+.023f*Sin(PI*pass)+.035f*Sin(PI*away),lift);
                Q shoe=Q.Inverse(orientation)*Q.Slerp(Rider.Facing(i),RimFacing(i),foot)*Q.Euler(6-10*lift,k*9,0);
                if(k<0)move.foldL=lift;else move.foldR=lift;
                var anchor=person.Root.InverseTransformPoint(transform.TransformPoint(boot));
                var palm=i==6?new V(.665f,-.302f,1.188f-k*.062f):new V(-.86f,-.19f,-.108f+k*.129f);
                float pressure=lead?Pulse(u,.055f,.306f,.581f,.792f):Pulse(u,.21f,.432f,.704f,.96f);
                // The sill is beyond full arm reach during the turn. Guide the
                // near hand toward it and keep the other close to the sling.
                pressure*=lead?.58f:.31f;
                Hold(ref move,k,person.Root.InverseTransformPoint(transform.TransformPoint(palm)),pressure,anchor,shoe,1);
            }
            person.Pose(move);person.Render();
        }
        static void Hold(ref Rider.Move move,int k,V palm,float pressure,V boot,Q shoe,float amount){
            if(k<0){
                move.palmL=palm;move.pressureL=pressure;
                move.leftPlant=boot;move.leftRotation=shoe;move.anchorL=amount;
            }else{
                move.palmR=palm;move.pressureR=pressure;
                move.rightPlant=boot;move.rightRotation=shoe;move.anchorR=amount;
            }
        }
        // Load one palm and lift the pelvis before changing places. The
        // leading hand catches the line first, then the other palm releases.
        void Bench(int i,float u,Q side,out V local,out Q turn,out float shift,out Rider.Move move){
            int sign=SideOf(i);
            V rim=EdgeSeat(i);
            float across=Clamp((-.024f-rim.z)*-sign/.57f,-1,1);
            float travel=B((u-.164f)/.50f);
            float weight=Pulse(u,.023f,.27f,.424f,.728f);
            shift=B((u-.502f)/.498f);
            V lifted=new V(sign*1.174f,-.166f,-.024f);
            local=V.Lerp(rim,lifted,travel);
            local.x+=sign*.043f*weight;
            local.y+=.094f*weight+.065f*Sin(PI*shift);
            float pivot=B((u-.061f)/.598f);
            turn=Q.Slerp(transform.rotation*RimFacing(i),side,pivot)*
                 Q.Euler(0,across*19*Pulse(u,.056f,.247f,.382f,.703f),0);
            move=RimMove(i);
            move.leanForward=move.leanForward*(1-pivot)+13*weight;
            move.leanSide=-across*7*weight;
            move.twistBody=across*16*Pulse(u,0,.16f,.331f,.635f);
            move.tubeSwing=Pulse(u,.117f,.372f,.775f,.987f);
            move.watchSide=across*21*Pulse(u,0,.119f,.238f,.54f);
            move.lookDown=11*Pulse(u,.041f,.20f,.38f,.715f);
            move.reach=B((u-.287f)/.443f);
            move.hang=B((u-.512f)/.488f);
            move.stow=Max(move.stow,B(u/.285f));
        }
        void BraceBench(Rider person,float u,ref Rider.Move move){
            int i=move.idx,sign=SideOf(i);
            V edge=EdgeSeat(i);
            float across=Clamp((-.024f-edge.z)*-sign/.57f,-1,1);
            for(int k=-1;k<=1;k+=2){
                bool lead=k*across>0||Abs(across)<.14f&&k<0;
                float progress=B((u-(lead?.118f:.266f))/.363f);
                float pull=Pulse(u,lead?.092f:.21f,lead?.337f:.446f,.518f,.804f);
                V contact=V.Lerp(edge,new V(sign*1.142f,-.194f,-.024f),lead?.62f:.12f);
                contact+=RimFacing(i)*new V(k*.195f,-.064f,.037f);
                float grip=k<0?Pulse(u,.014f,.184f,.252f,.501f):Pulse(u,.135f,.277f,.404f,.607f);
                V boot=new V(k*(.141f+.046f*pull)-across*.111f*(1-progress),-.435f+.117f*pull,.289f-.164f*pull);
                Q shoe=Q.Euler(15+22*pull,k*7+across*19*pull,-k*7*pull);
                Hold(ref move,k,person.Root.InverseTransformPoint(transform.TransformPoint(contact)),grip,
                    boot,shoe,pull);
            }
        }
        // Enter from the outside. The near arm and lead boot take the load,
        // then the hips pivot over the bench and the far leg clears the rail.
        internal void Climb(int i,Rider person,V ground,Q inward,float t){
            float size=Rider.Size(i);
            int sign=SideOf(i);
            V start=ground+V.up*(.827f*size);
            V edge=EdgeSeat(i),seat=transform.TransformPoint(edge);
            V across=transform.right*sign;
            float push=B((t-.154f)/.607f),turn=B((t-.363f)/.594f);
            V hip=V.Lerp(start,seat,push)+across*(.121f*Sin(PI*push));
            hip.y+=-.137f*Pulse(t,0,.191f,.216f,.411f)+.119f*Pulse(t,.234f,.54f,.607f,.94f);
            // Front and rear end seats turn in opposite directions so
            // the outboard shoulder clears the end of the bench.
            Q mid=(i==0||i==3)?transform.rotation*Q.Euler(0,180,0):transform.rotation;
            Q yaw=Q.Slerp(inward,mid,Min(1,2*turn));
            yaw=Q.Slerp(yaw,transform.rotation*RimFacing(i),Max(0,2*turn-1));
            person.Place(hip,yaw,size);
            var move=RimMove(i);
            move.dismount=true;
            move.tubeClear=.42f*Pulse(t,.345f,.514f,.652f,.867f);
            move.stepOff=1-B((t-.101f)/.89f);
            move.release=1-B((t-.074f)/.769f);
            move.hang=move.release;
            move.stow=Max(move.stow,Pulse(t,0,.323f,.66f,.96f));
            move.leanForward=move.leanForward*turn+10*Pulse(t,0,.167f,.324f,.572f);
            move.twistBody=sign*19*Pulse(t,.086f,.32f,.57f,.885f);
            move.watchSide=sign*24*Pulse(t,.28f,.471f,.56f,.81f);
            move.lookDown=8*Pulse(t,0,.193f,.325f,.62f);
            for(int k=-1;k<=1;k+=2){
                bool lead=k==sign;
                V hand=seat+transform.forward*(k*sign*.222f)+across*.126f-V.up*.071f;
                float grip=lead?Pulse(t,.06f,.224f,.409f,.713f):Pulse(t,.231f,.389f,.622f,.904f);
                V startFoot=ground+inward*(new V(k*.127f,.11f,.048f)*size);
                V rail=transform.TransformPoint(new V(sign*1.032f,-1.063f,edge.z+k*sign*.166f));
                float step=B((t-(lead?.087f:.249f))/(lead?.316f:.37f));
                float swing=B((t-(lead?.428f:.546f))/(lead?.424f:.43f));
                V boot=V.Lerp(startFoot,rail,step)+V.up*(.105f*Sin(step*PI));
                V clear=seat+across*(.296f*size)+transform.forward*(-sign*k*.147f)-V.up*(size*.425f);
                boot=V.Lerp(boot,clear,swing)+V.up*(.14f*Sin(PI*swing));
                Hold(ref move,k,person.Root.InverseTransformPoint(hand),grip,
                    person.Root.InverseTransformPoint(boot),Q.Euler(12*step+16*Sin(PI*swing),k*8,0),Pulse(t,0,.1f,.68f,.985f));
            }
            person.Pose(move);person.Render();
        }
        static float SeatingDuration(int i)=>i>=6?1.53f:.235f;
        bool Seating(int i,Rider person){
            var p=roster[i];
            if(p.seatTime<=0)return false;
            p.seatTime=Max(0,p.seatTime-Min(Time.deltaTime,.095f));
            if(i>=6)Cabin(person,i,p.seatTime/SeatingDuration(i));
            else{person.Sit(i,transform,Time.time);person.Render();}
            return true;
        }
    }
}
