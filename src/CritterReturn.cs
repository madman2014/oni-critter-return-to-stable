using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Reflection;
using HarmonyLib;
using Klei.AI;
using UnityEngine;

namespace CritterReturn
{
    public sealed class Mod : KMod.UserMod2
    {
        public override void OnLoad(Harmony harmony)
        {
            base.OnLoad(harmony);
            MethodInfo target=AccessTools.Method(typeof(IdleStates),"MoveToNewCell",new Type[]{typeof(IdleStates.Instance)});
            if(target==null){Debug.LogWarning("[CritterReturn] Idle movement hook unavailable; disabled");return;}
            FullBuffPolicy.Install(harmony,target);
            Debug.Log("[CritterReturn] v0.1.3 stable service return and full-buff exit hook installed");
        }
    }

    internal static class ReturnPolicy
    {
        // Bounded opportunistic search; no new chore, serialized field, or effect.
        internal const int MaxDistance=96, MaxPathChecks=36;
        private const float RetrySeconds=8f, VisitTimeout=60f;
        private const int MaxIncoming=4;
        private sealed class Visit
        {
            internal WeakReference Navigator;
            internal float Expiry;
        }
        private sealed class VisitSet
        {
            internal readonly List<Visit> Active=new List<Visit>(MaxIncoming);
        }
        private static readonly ConditionalWeakTable<Room,VisitSet> visits=new ConditionalWeakTable<Room,VisitSet>();
        private static bool HasVisitSlot(Room room,RoomProber prober)
        {
            VisitSet set;
            if(!visits.TryGetValue(room,out set))return true;
            float now=Time.time;
            for(int i=set.Active.Count-1;i>=0;i--)
            {
                Visit v=set.Active[i];
                Navigator nav=v.Navigator.Target as Navigator;
                if(nav==null || !nav.IsMoving() || now>=v.Expiry || v.Expiry-now>VisitTimeout)
                {set.Active.RemoveAt(i);continue;}
                int cell=Grid.PosToCell(nav.gameObject);
                if(Grid.IsValidCell(cell) && prober.GetCavityForCell(cell)==room.cavity)
                    set.Active.RemoveAt(i);
            }
            return set.Active.Count<MaxIncoming;
        }
        private static void RecordVisit(Room room,Navigator navigator)
        {
            if(room==null)return;
            VisitSet set=visits.GetValue(room,delegate(Room key){return new VisitSet();});
            foreach(Visit v in set.Active)if(System.Object.ReferenceEquals(v.Navigator.Target,navigator))
            {v.Expiry=Time.time+VisitTimeout;return;}
            set.Active.Add(new Visit{Navigator=new WeakReference(navigator),Expiry=Time.time+VisitTimeout});
        }
        private sealed class Attempt {internal float Next; }
        private static readonly ConditionalWeakTable<Navigator,Attempt> attempts=new ConditionalWeakTable<Navigator,Attempt>();
        private static bool disabled; internal static int LastPathChecks;
        private struct Candidate
        {
            internal int Cell,Distance,Occupants;
            internal Room Room;
            internal Candidate(int cell,int distance,int occupants,Room room)
            {Cell=cell;Distance=distance;Occupants=occupants;Room=room;}
        }
        internal static int ComparePath(int cost,int occupants,int cell,int bestCost,int bestOccupants,int bestCell)
        {
            int result=cost.CompareTo(bestCost);
            if(result!=0)return result;
            result=occupants.CompareTo(bestOccupants);
            return result!=0?result:cell.CompareTo(bestCell);
        }
        private static void Offer(List<Candidate> candidates, int origin, int cell, Room room, DrowningMonitor drowning)
        {
            if(!Grid.IsValidCell(cell) || cell==origin || Grid.WorldIdx[cell]!=Grid.WorldIdx[origin])return;
            if(Grid.IsSolidCell(cell) || Game.Instance.roomProber.GetCavityForCell(cell)!=room.cavity)return;
            if(drowning!=null && (drowning.canDrownToDeath || drowning.livesUnderWater) && !drowning.IsCellSafe(cell))return;
            int distance=Grid.GetCellDistance(origin,cell);
            if(distance<0 || distance>MaxDistance)return;
            foreach(Candidate c in candidates)if(c.Cell==cell)return;
            int occupants=room.creatures.Count+room.cavity.fishes.Count;
            candidates.Add(new Candidate(cell,distance,occupants,room));
        }
        private static bool MissingDrinkEffect(Effects effects,MilkFeeder.Instance feeder)
        {
            if(feeder.milkStorage==null)return false;
            foreach(var pair in MilkFeederConfig.EffectsPerDrinkableLiquid)
            {
                if(pair==null || String.IsNullOrEmpty(pair.second))continue;
                if(feeder.milkStorage.GetAmountAvailable(pair.first)>0 && !effects.HasEffect(pair.second))return true;
            }
            return false;
        }
        private static int FindDestination(IdleStates.Instance smi,out Room selectedRoom)
        {
            selectedRoom=null;
            GameObject go=smi.gameObject;
            if(go==null || smi.navigator==null || smi.kpid==null || go.GetComponent<CreatureBrain>()==null)return Grid.InvalidCell;
            KPrefabID id=smi.kpid;
            if(id.HasTag(GameTags.StationaryIdling) || id.HasTag(GameTags.Dead) || id.HasTag(GameTags.Trapped) ||
                id.HasTag(GameTags.Creatures.Wild) || id.HasTag(GameTags.Creatures.Bagged) ||
                id.HasTag(GameTags.Creatures.Confined))return Grid.InvalidCell;
            if(id.HasTag(GameTags.Creatures.Behaviour_InteractWithCritterCondo) ||
                id.HasTag(GameTags.Creatures.Behaviour_TryToDrinkMilkFromFeeder))return Grid.InvalidCell;
            DrowningMonitor drowning=go.GetComponent<DrowningMonitor>();
            if(drowning!=null && drowning.Drowning)return Grid.InvalidCell;
            Effects effects=go.GetComponent<Effects>();
            if(effects==null || Game.Instance==null || Game.Instance.roomProber==null)return Grid.InvalidCell;
            int origin=Grid.PosToCell(go);
            if(!Grid.IsValidCell(origin))return Grid.InvalidCell;
            RoomProber prober=Game.Instance.roomProber;
            CavityInfo current=prober.GetCavityForCell(origin);
            // Do not pull animals from an existing valid stable or compete with
            // native service behaviours once they have entered their destination.
            if(current!=null && current.room!=null && current.room.roomType==Db.Get().RoomTypes.CreaturePen)return Grid.InvalidCell;
            var ranch=go.GetSMI<RanchableMonitor.Instance>();
            var condo=go.GetSMI<CritterCondoInteractMontior.Instance>();
            var drink=go.GetSMI<DrinkMilkMonitor.Instance>();
            // Respect native assignments and priorities. Readiness is separate
            // from grooming: a fully groomed animal may still need harvesting.
            if(ranch!=null && ranch.ShouldGoGetRanched())return Grid.InvalidCell;
            bool ranchable=ranch!=null && ranch.IsRunning() &&
                ranch.ChoreConsumer!=null && ranch.ChoreConsumer.IsChoreEqualOrAboveCurrentChorePriority<RanchedStates>();
            if(ranchable && ranch.TargetRanchStation!=null && ranch.TargetRanchStation.IsRunning() &&
                ranch.TargetRanchStation.HasRancher)ranchable=false;
            bool needRanch=ranchable && !effects.HasEffect("Ranched");
            var shear=ranchable?go.GetSMI<IShearable>():null;
            var milk=ranchable?go.GetSMI<IMilkable>():null;
            bool needShear=shear!=null && shear.IsFullyGrown();
            bool needMilk=milk!=null && milk.IsReadyToBeMilked();
            bool needCondo=condo!=null && condo.IsRunning() && condo.IsInsideState(condo.sm.lookingForCondo);
            bool needDrink=drink!=null && drink.IsRunning() && drink.def.consumesMilk && drink.IsInsideState(drink.sm.lookingToDrinkMilk);
            if(!needRanch && !needShear && !needMilk && !needCondo && !needDrink)return Grid.InvalidCell;
            List<Candidate> candidates=new List<Candidate>();
            foreach(Room room in prober.rooms)
            {
                if(room==null || room.cavity==null || room.cavity.dirty || room.roomType!=Db.Get().RoomTypes.CreaturePen || !HasVisitSlot(room,prober))continue;
                foreach(KPrefabID building in room.buildings)
                {
                    if(building==null)continue;
                    int buildingCell=Grid.PosToCell(building.gameObject);
                    if(!Grid.IsValidCell(buildingCell) || Grid.WorldIdx[buildingCell]!=Grid.WorldIdx[origin] ||
                        Grid.GetCellDistance(origin,buildingCell)>MaxDistance+4)continue;
                    Tag type=building.PrefabTag;
                    bool swimmer=id.HasTag(GameTags.Creatures.Swimmer);
                    // Known vanilla station families. Each station's own
                    // eligibility callback remains the final readiness gate.
                    bool grooming=needRanch && (type==(Tag)"RanchStation" || type==(Tag)"UnderwaterRanchStation");
                    bool shearing=needShear && (type==(Tag)"ShearingStation" || type==(Tag)"UnderwaterShearingStation");
                    bool milking=needMilk && (type==(Tag)"MilkingStation" || type==(Tag)"UnderwaterMilkingStation");
                    bool aquatic=type==(Tag)"UnderwaterRanchStation" || type==(Tag)"UnderwaterShearingStation" || type==(Tag)"UnderwaterMilkingStation";
                    if((grooming || shearing || milking) && swimmer==aquatic)
                    {
                        RanchStation.Instance station=building.GetSMI<RanchStation.Instance>();
                        Operational operational=building.GetComponent<Operational>();
                        if(station!=null && station.IsRunning() && operational!=null && operational.IsOperational &&
                            station.def!=null && station.def.IsCritterEligibleToBeRanchedCb!=null &&
                            station.def.IsCritterEligibleToBeRanchedCb(go,station))
                        {
                            int cell=station.GetRanchNavTarget();
                            if(id.HasTag(GameTags.Creatures.Flyer) && Grid.IsValidCell(cell))cell=Grid.CellAbove(cell);
                            Offer(candidates,origin,cell,room,drowning);
                        }
                    }
                    if(needCondo)
                    {
                        CritterCondo.Instance c=building.GetSMI<CritterCondo.Instance>();
                        if(c!=null && c.IsRunning() && c.def.condoTag==condo.def.condoPrefabTag &&
                            !String.IsNullOrEmpty(c.def.effectId) && !effects.HasEffect(c.def.effectId) && c.CanBeReserved())
                            Offer(candidates,origin,c.GetInteractStartCell(),room,drowning);
                    }
                    if(needDrink)
                    {
                        MilkFeeder.Instance feeder=building.GetSMI<MilkFeeder.Instance>();
                        bool underwater=building.PrefabTag==(Tag)"UnderwaterMilkFeeder";
                        if(feeder!=null && feeder.IsRunning() && underwater==drink.isAquaticCreature &&
                            feeder.IsReadyToStartFeeding() && MissingDrinkEffect(effects,feeder))
                        {
                            Offer(candidates,origin,drink.GetDrinkCellOf(feeder,false),room,drowning);
                            Offer(candidates,origin,drink.GetDrinkCellOf(feeder,true),room,drowning);
                        }
                    }
                }
            }
            candidates.Sort(delegate(Candidate a,Candidate b){
                int result=a.Distance.CompareTo(b.Distance);
                return result!=0?result:a.Cell.CompareTo(b.Cell);
            });
            int best=Grid.InvalidCell,bestCost=int.MaxValue,bestOccupants=int.MaxValue;
            for(int i=0;i<candidates.Count && i<MaxPathChecks;i++)
            {
                Candidate c=candidates[i];
                LastPathChecks++; int cost=smi.navigator.GetNavigationCost(c.Cell);
                if(cost<0 || !smi.navigator.CanReach(c.Cell))continue;
                if(best==Grid.InvalidCell || ComparePath(cost,c.Occupants,c.Cell,bestCost,bestOccupants,best)<0)
                {best=c.Cell;bestCost=cost;bestOccupants=c.Occupants;selectedRoom=c.Room;}
            }
            return best;
        }
        public static bool ChooseDestination(IdleStates.Instance __0)
        {
            LastPathChecks=0; if(disabled || __0==null || __0.navigator==null)return true;
            try
            {
                Attempt a=attempts.GetValue(__0.navigator,delegate(Navigator key){return new Attempt();});
                float now=Time.time;
                if(a.Next>now && a.Next-now<=RetrySeconds)return true;
                a.Next=now+RetrySeconds;
                Room room;
                int cell=FindDestination(__0,out room);
                if(!Grid.IsValidCell(cell))return true;
                // Invoke exactly the same movement API as the original idle state.
                // Normal native movement completion and interruption remain active.
                if(__0.navigator.GoTo(cell,null)){RecordVisit(room,__0.navigator);return false;}
                return true;
            }
            catch(Exception ex)
            {
                disabled=true;
                Debug.LogWarning("[CritterReturn] return hook disabled for this session: "+ex);
                return true;
            }
        }
    }
}
