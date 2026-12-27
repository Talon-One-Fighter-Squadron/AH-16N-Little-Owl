using System.Collections.Generic;
using NuclearOption.Networking;
using UnityEngine;
namespace AH16N {
    internal sealed partial class Sentry {
        // Aiming is advisory. A squad can still cover the same threat when
        // there is no clear alternative. Only a real launch holds the backup.
        static readonly Dictionary<Unit,Sentry> assignments=new Dictionary<Unit,Sentry>(32);
        struct Shot { internal FactionHQ team;internal Missile round; }
        static readonly Dictionary<Unit,Shot> flights=new Dictionary<Unit,Shot>(32);
        Unit assignment;
        internal static void ClearCoordination(){assignments.Clear();flights.Clear();}
        internal void ForgetAssignment(){
            if(ReferenceEquals(assignment,null))return;
            if(assignments.TryGetValue(assignment,out var who)&&ReferenceEquals(who,this))assignments.Remove(assignment);
            assignment=null;
        }
        internal static bool Covered(Sentry self,Unit target){
            if(!assignments.TryGetValue(target,out var who))return false;
            if(!who||who.lost||!who.unit||who.unit.disabled||who.victim!=target){
                assignments.Remove(target);return false;
            }
            return who!=self&&who.unit.NetworkHQ==self.unit.NetworkHQ;
        }
        void Coordinate(){
            if(AA)return;
            ForgetAssignment();
            if(!victim||Covered(this,victim))return;
            assignment=victim;assignments[victim]=this;
        }
        internal static void RegisterFlight(Unit owner,Unit target,Missile round){
            if(owner&&target&&round)flights[target]=new Shot{team=owner.NetworkHQ,round=round};
        }
        internal static bool Inbound(Sentry self,Unit target){
            if(!flights.TryGetValue(target,out var shot))return false;
            if(!shot.round||shot.round.disabled||!shot.round.gameObject.activeInHierarchy){
                flights.Remove(target);return false;
            }
            return shot.team&&shot.team==self.unit.NetworkHQ;
        }
        internal static void EndFlight(Unit target,Missile missile){
            if(flights.TryGetValue(target,out var shot)&&ReferenceEquals(shot.round,missile))flights.Remove(target);
        }
    }
}
