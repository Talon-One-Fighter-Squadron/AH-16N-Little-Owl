using NuclearOption.Networking;
using UnityEngine;

namespace AH16N {
    internal sealed partial class Transport {
        const float RearmSeconds=2f;
        Rearmer truck;
        float nextSupplyCheck,serviceAt,supplyNoticeUntil;
        string supplyNotice;
        void ResetSupply(){
            truck=null;
            serviceAt=nextSupplyCheck=supplyNoticeUntil=0;
            supplyNotice=null;
        }

        // MountedTroops.ammo is a head count. Only change individual launcher
        // inventories, never the station, casualty state or reload timers.
        bool NeedsRound(Passenger p){
            int i=p.seat;
            if(!Rider.Specialist(i)||p.rounds>=Passenger.FullLoad||p.outside||
                p.health<=0||p.seatTime>0||riders[i]==null||!riders[i].Root)return false;
            return BenchOK(i<3?0:1);
        }
        static MissileDefinition SupplyRound(Passenger p)=>
            Rider.AntiAir(p.seat)?AirWatch.Round():Sentry.AntiTankRound();

        static bool InServiceRange(Rearmer source,FactionHQ hq,GlobalPosition here,out float distanceSq){
            distanceSq=float.MaxValue;
            if(!source||!source.isActiveAndEnabled||source.Naval||source.Capacity<=0||source.Range<=0||
                !(source.attachedUnit is GroundVehicle unit)||!unit||unit.disabled||!unit.isActiveAndEnabled||
                !unit.definition||unit.definition.code!="AMMO"||unit.NetworkHQ!=hq)return false;
            distanceSq=(here-source.GetPosition()).sqrMagnitude;
            return distanceSq<=source.Range*source.Range;
        }
        void ServiceSquad(){
            float now=Time.time;
            if(now<nextSupplyCheck&&!truck)return;
            if(stowing||collecting||roster==null||team.ammo<=0||!deck||!deck.Settled||!CanBoard){
                ResetSupply();
                nextSupplyCheck=now+.25f;
                return;
            }
            var hq=air.NetworkHQ;
            if(!hq||!hq.RearmMissionController){ResetSupply();nextSupplyCheck=now+.5f;return;}
            if(truck&&now<serviceAt){
                if(InServiceRange(truck,hq,air.GlobalPosition(),out _))return;
                truck=null;
            }

            // Look only in this faction's registered suppliers and only for
            // a parked squad with a deficit. Do not reserve stock at touchdown.
            nextSupplyCheck=now+.5f;
            var player=PlayerHelper.GetPlayer(air);
            float budget=player?player.Allocation:float.MaxValue;
            float minimum=float.MaxValue;
            foreach(var p in roster){
                if(!NeedsRound(p))continue;
                var missile=SupplyRound(p);
                if(missile&&missile.mass>0&&missile.value>=0&&missile.value<=budget)
                    minimum=Mathf.Min(minimum,missile.mass);
            }
            var sources=hq.RearmMissionController.Rearmers;
            if(minimum==float.MaxValue||sources==null){truck=null;return;}
            var here=air.GlobalPosition();
            if(!truck||truck.Capacity<minimum||!sources.Contains(truck)||!InServiceRange(truck,hq,here,out _)){
                truck=null;
                float closest=float.MaxValue;
                foreach(var source in sources){
                    if(!InServiceRange(source,hq,here,out float d)||source.Capacity<minimum||d>=closest)continue;
                    truck=source;closest=d;
                }
                if(truck)serviceAt=now+RearmSeconds;
                return;
            }

            var provider=truck;
            truck=null;
            float mass=0,cost=0;
            int loaded=0;
            // When supplies run low, hand out first rounds before spares.
            for(int depth=0;depth<Passenger.FullLoad;depth++){
                foreach(var p in roster){
                    if(p.rounds!=depth||!NeedsRound(p))continue;
                    var missile=SupplyRound(p);
                    if(!missile||missile.mass<=0||missile.value<0||
                        mass+missile.mass>provider.Capacity||cost+missile.value>budget+.000001f)continue;
                    mass+=missile.mass;cost+=missile.value;
                    p.rounds++;loaded++;
                }
            }
            if(loaded==0)return;
            provider.attachedUnit.RpcUpdateRearmerCapacity(provider.Capacity-mass);
            if(player&&cost>0)player.AddAllocation(-Mathf.Min(budget,cost));
            supplyNotice="SQUAD   /   +"+loaded+(loaded==1?" ROUND":" ROUNDS");
            supplyNoticeUntil=now+2.5f;
            LittleOwl.Log.LogInfo("Squad resupply from "+provider.attachedUnit.definition.jsonKey+
                ", loaded "+loaded+", stock used "+mass+", cost "+cost);
        }
    }
}
