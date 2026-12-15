using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Klei.AI;
using UnityEngine;

namespace CritterReturn
{
    // Extra policy layered after the unchanged v0.1.2 service-return decision.
    // No global reachability changes: only the native idle query and actual idle step.
    internal static class FullBuffPolicy
    {
        const float RefreshSeconds=8f;
        const int ExitCandidateLimit=256;
        sealed class Status
        {
            internal bool Full,ActiveIdle,ReadyShear,ReadyMilk;
            internal float Next;
            internal RoomProber Prober;
            internal Effects Effects;
            internal KPrefabID Id;
            internal string[] Required=new string[0];
        }
        sealed class Offer
        {
            internal int Cell,Distance;
            internal bool Missing,Present;
        }
        static readonly ConditionalWeakTable<Navigator,Status> states=new ConditionalWeakTable<Navigator,Status>();
        [ThreadStatic] static Status queryScope;
        [ThreadStatic] static CavityInfo queryAllowed;
        static bool disabled;
        static int exits,blocked,fullChecks,unknownChecks;
        static float nextLog;

        internal static void Install(Harmony harmony,MethodInfo idle)
        {
            var qt=typeof(IdleStates).GetNestedType("MoveCellQuery",BindingFlags.Public|BindingFlags.NonPublic);
            var query=qt==null?null:AccessTools.Method(qt,"IsMatch",new[]{typeof(int),typeof(int),typeof(int)});
            var step=AccessTools.Method(typeof(Navigator),"BeginTransition",new[]{typeof(NavGrid.Transition)});
            var stop=AccessTools.Method(typeof(IdleStates),"StopNavigator",new[]{typeof(IdleStates.Instance)});
            if(query==null||step==null||stop==null)
            {
                harmony.Patch(idle,prefix:new HarmonyMethod(typeof(ReturnPolicy),"ChooseDestination"){priority=Priority.Last});
                Debug.LogWarning("[CritterReturn] full-buff hooks unavailable; original return retained");
                return;
            }
            // If an installation step fails, keep the original return hook available.
            try
            {
                harmony.Patch(query,prefix:new HarmonyMethod(typeof(FullBuffPolicy),"FilterIdleCell"){priority=Priority.Last});
                harmony.Patch(step,prefix:new HarmonyMethod(typeof(FullBuffPolicy),"GuardIdleStep"){priority=Priority.Last});
                harmony.Patch(stop,postfix:new HarmonyMethod(typeof(FullBuffPolicy),"IdleEnded"));
                harmony.Patch(idle,prefix:new HarmonyMethod(typeof(FullBuffPolicy),"ChooseDestination"){priority=Priority.Last},
                    finalizer:new HarmonyMethod(typeof(FullBuffPolicy),"ClearQuery"));
            }
            catch(Exception ex)
            {
                disabled=true;
                Debug.LogWarning("[CritterReturn] full-buff hook install failed; original return retained: "+ex);
                harmony.Patch(idle,prefix:new HarmonyMethod(typeof(ReturnPolicy),"ChooseDestination"){priority=Priority.Last});
            }
        }

        static bool IsPen(CavityInfo c)
        {return c!=null&&c.room!=null&&c.room.roomType==Db.Get().RoomTypes.CreaturePen;}

        static bool Eligible(IdleStates.Instance smi)
        {
            if(smi==null||smi.navigator==null||smi.kpid==null||smi.gameObject==null||
                smi.gameObject.GetComponent<CreatureBrain>()==null)return false;
            var id=smi.kpid;
            if(id.HasTag(GameTags.StationaryIdling)||id.HasTag(GameTags.Dead)||id.HasTag(GameTags.Trapped)||
               id.HasTag(GameTags.Creatures.Wild)||id.HasTag(GameTags.Creatures.Bagged)||id.HasTag(GameTags.Creatures.Confined)||
               id.HasTag(GameTags.Creatures.Behaviour_InteractWithCritterCondo)||
               id.HasTag(GameTags.Creatures.Behaviour_TryToDrinkMilkFromFeeder))return false;
            var drowning=smi.gameObject.GetComponent<DrowningMonitor>();
            return drowning==null||!drowning.Drowning;
        }
        static bool Safe(int origin,int cell,RoomProber prober,DrowningMonitor drowning,CavityInfo required)
        {
            if(!Grid.IsValidCell(cell)||Grid.WorldIdx[cell]!=Grid.WorldIdx[origin]||Grid.IsSolidCell(cell))return false;
            var c=prober.GetCavityForCell(cell);
            if(required!=null&&c!=required)return false;
            if(c!=null&&c.dirty)return false;
            return drowning==null||(!(drowning.canDrownToDeath||drowning.livesUnderWater)||drowning.IsCellSafe(cell));
        }
        static void AddOffer(Dictionary<int,Offer> offers,HashSet<string> required,Effects effects,
            int origin,int cell,RoomProber prober,Room room,DrowningMonitor drowning,string effect,bool service)
        {
            if(!Safe(origin,cell,prober,drowning,room.cavity))return;
            bool missing=service||!effects.HasEffect(effect);
            Offer o;
            if(!offers.TryGetValue(cell,out o))
            {
                o=new Offer{Cell=cell,Distance=Grid.GetCellDistance(origin,cell)};
                offers.Add(cell,o);
            }
            if(missing)o.Missing=true;
            else {o.Present=true;required.Add(effect);}
        }
        static bool Reach(Navigator nav,int origin,int cell,ref int budget)
        {
            if(cell==origin)return true;
            if(budget<=0)return false;
            budget--;
            return nav.GetNavigationCost(cell)>=0&&nav.CanReach(cell);
        }
        // Union of all relevant potential effects, not just the currently missing ones.
        // Busy/reserved stations are still a potential service, unlike disabled stations.
        // A reachable pending non-buff service also vetoes eviction.
        static bool Assess(IdleStates.Instance smi,Status st,int origin,ref int budget)
        {
            st.Full=false;st.Required=new string[0];st.Next=Time.time+RefreshSeconds;
            var go=smi.gameObject;var id=smi.kpid;var nav=smi.navigator;
            var effects=go.GetComponent<Effects>();
            st.Effects=effects;st.Id=id;st.Prober=Game.Instance.roomProber;
            if(effects==null)return false;
            var p=st.Prober;var drowning=go.GetComponent<DrowningMonitor>();
            var ranch=go.GetSMI<RanchableMonitor.Instance>();
            var condo=go.GetSMI<CritterCondoInteractMontior.Instance>();
            var drink=go.GetSMI<DrinkMilkMonitor.Instance>();
            if(ranch!=null&&ranch.ShouldGoGetRanched())return false;
            bool ranchable=ranch!=null&&ranch.IsRunning();
            bool condoable=condo!=null&&condo.IsRunning();
            bool drinkable=drink!=null&&drink.IsRunning()&&drink.def.consumesMilk;
            if(!ranchable&&!condoable&&!drinkable)return false;
            var shear=ranchable?go.GetSMI<IShearable>():null;
            var milk=ranchable?go.GetSMI<IMilkable>():null;
            bool needShear=shear!=null&&shear.IsFullyGrown();
            bool needMilk=milk!=null&&milk.IsReadyToBeMilked();st.ReadyShear=needShear;st.ReadyMilk=needMilk;
            bool swimmer=id.HasTag(GameTags.Creatures.Swimmer);
            var offers=new Dictionary<int,Offer>();var required=new HashSet<string>();
            foreach(Room room in p.rooms)
            {
                if(room==null||room.cavity==null||room.roomType!=Db.Get().RoomTypes.CreaturePen)continue;
                foreach(KPrefabID b in room.buildings)
                {
                    if(b==null)continue;
                    int bc=Grid.PosToCell(b.gameObject);
                    if(!Grid.IsValidCell(bc)||Grid.WorldIdx[bc]!=Grid.WorldIdx[origin])continue;
                    // A changing pen cannot establish a reliable full-buff verdict.
                    if(room.cavity.dirty){unknownChecks++;return false;}
                    Tag t=b.PrefabTag;
                    bool groom=ranchable&&(t==(Tag)"RanchStation"||t==(Tag)"UnderwaterRanchStation");
                    bool sh=needShear&&(t==(Tag)"ShearingStation"||t==(Tag)"UnderwaterShearingStation");
                    bool mi=needMilk&&(t==(Tag)"MilkingStation"||t==(Tag)"UnderwaterMilkingStation");
                    bool aquatic=t==(Tag)"UnderwaterRanchStation"||t==(Tag)"UnderwaterShearingStation"||t==(Tag)"UnderwaterMilkingStation";
                    if((groom||sh||mi)&&swimmer==aquatic)
                    {
                        var station=b.GetSMI<RanchStation.Instance>();var op=b.GetComponent<Operational>();
                        if(station!=null&&station.IsRunning()&&op!=null&&op.IsOperational&&station.def!=null&&
                            station.def.IsCritterEligibleToBeRanchedCb!=null&&
                            ((groom&&effects.HasEffect("Ranched"))||station.def.IsCritterEligibleToBeRanchedCb(go,station)))
                        {
                            int cell=station.GetRanchNavTarget();
                            if(id.HasTag(GameTags.Creatures.Flyer)&&Grid.IsValidCell(cell))cell=Grid.CellAbove(cell);
                            AddOffer(offers,required,effects,origin,cell,p,room,drowning,"Ranched",!groom);
                        }
                    }
                    if(condoable)
                    {
                        var c=b.GetSMI<CritterCondo.Instance>();
                        if(c!=null&&c.IsRunning()&&c.def.condoTag==condo.def.condoPrefabTag&&
                            !String.IsNullOrEmpty(c.def.effectId)&&c.def.IsCritterCondoOperationalCb!=null&&
                            c.def.IsCritterCondoOperationalCb(c))
                            AddOffer(offers,required,effects,origin,c.GetInteractStartCell(),p,room,drowning,c.def.effectId,false);
                    }
                    if(drinkable)
                    {
                        var f=b.GetSMI<MilkFeeder.Instance>();bool under=t==(Tag)"UnderwaterMilkFeeder";
                        if(f!=null&&f.IsRunning()&&f.IsOperational&&under==drink.isAquaticCreature&&f.milkStorage!=null)
                        {
                            foreach(var pair in MilkFeederConfig.EffectsPerDrinkableLiquid)
                            {
                                if(pair==null||String.IsNullOrEmpty(pair.second)||f.milkStorage.GetAmountAvailable(pair.first)<=0)continue;
                                AddOffer(offers,required,effects,origin,drink.GetDrinkCellOf(f,false),p,room,drowning,pair.second,false);
                                AddOffer(offers,required,effects,origin,drink.GetDrinkCellOf(f,true),p,room,drowning,pair.second,false);
                            }
                        }
                    }
                }
            }
            // No reachable positive service => no full-buff exclusion (not vacuous truth).
            if(required.Count==0)return false;
            var candidates=new List<Offer>(offers.Values);
            candidates.Sort(delegate(Offer a,Offer b){
                int r=b.Missing.CompareTo(a.Missing);if(r!=0)return r;
                r=a.Distance.CompareTo(b.Distance);return r!=0?r:a.Cell.CompareTo(b.Cell);
            });
            foreach(var o in candidates)
            {
                if(!o.Missing)break;
                if(o.Cell!=origin&&budget<=0){unknownChecks++;return false;}
                if(Reach(nav,origin,o.Cell,ref budget))return false;
            }
            foreach(var o in candidates)
            {
                if(o.Missing||!o.Present)continue;
                if(o.Cell!=origin&&budget<=0){unknownChecks++;return false;}
                if(!Reach(nav,origin,o.Cell,ref budget))continue;
                st.Required=new List<string>(required).ToArray();st.Full=true;fullChecks++;return true;
            }
            return false;
        }
        static bool StillFull(Status st)
        {
            if(st==null||!st.Full||st.Effects==null||st.Id==null||Game.Instance==null||Game.Instance.roomProber!=st.Prober)return false;
            if(st.Id.HasTag(GameTags.Dead)||st.Id.HasTag(GameTags.Trapped)||st.Id.HasTag(GameTags.Creatures.Bagged)||
                st.Id.HasTag(GameTags.Creatures.Confined)||st.Id.HasTag(GameTags.Creatures.Wild)||
                st.Id.HasTag(GameTags.Creatures.Behaviour_InteractWithCritterCondo)||
                st.Id.HasTag(GameTags.Creatures.Behaviour_TryToDrinkMilkFromFeeder))return false;
            foreach(string e in st.Required)if(!st.Effects.HasEffect(e)){st.Full=false;st.ActiveIdle=false;st.Next=0;return false;}
            return true;
        }
        static int Exit(IdleStates.Instance smi,Status st,int origin,CavityInfo current,ref int budget)
        {
            var p=st.Prober;var drowning=smi.gameObject.GetComponent<DrowningMonitor>();
            var found=new HashSet<int>();var cells=new List<int>();
            if(current.cells==null)return Grid.InvalidCell;
            // Search just beyond the pen boundary, including doorway thickness.
            foreach(int c in current.cells)
            {
                int[] near={Grid.CellLeft(c),Grid.CellRight(c),Grid.CellBelow(c),Grid.CellAbove(c)};
                foreach(int n in near)
                {
                    if(!Grid.IsValidCell(n)||p.GetCavityForCell(n)==current)continue;
                    for(int i=-1;i<=1;i++)for(int j=-1;j<=1;j++)
                    {
                        int x=Grid.OffsetCell(n,i,j);
                        if(x==origin||!Safe(origin,x,p,drowning,null)||Grid.HasDoor[x]||IsPen(p.GetCavityForCell(x))||
                            Grid.GetCellDistance(origin,x)>ReturnPolicy.MaxDistance||!found.Add(x))continue;
                        cells.Add(x);
                        if(cells.Count>=ExitCandidateLimit)break;
                    }
                    if(cells.Count>=ExitCandidateLimit)break;
                }
                if(cells.Count>=ExitCandidateLimit)break;
            }
            cells.Sort(delegate(int a,int b){int r=Grid.GetCellDistance(origin,a).CompareTo(Grid.GetCellDistance(origin,b));return r!=0?r:a.CompareTo(b);});
            int best=Grid.InvalidCell,bestCost=int.MaxValue;
            foreach(int c in cells)
            {
                if(budget<=0)break;
                budget--;int cost=smi.navigator.GetNavigationCost(c);
                if(cost<0||cost>=bestCost||!smi.navigator.CanReach(c))continue;
                best=c;bestCost=cost;
            }
            return best;
        }
        public static bool ChooseDestination(IdleStates.Instance __0)
        {
            queryScope=null;queryAllowed=null;
            // Preserve v0.1.2 exactly, including cooldown, 4 incoming slots and service priority.
            if(__0==null||__0.navigator==null)return ReturnPolicy.ChooseDestination(__0);
            Status st=states.GetValue(__0.navigator,delegate(Navigator n){return new Status();});
            st.ActiveIdle=false;
            if(!ReturnPolicy.ChooseDestination(__0)){st.Full=false;st.Next=0;return false;}
            if(disabled)return true;
            try
            {
                if(!Eligible(__0)||Game.Instance==null||Game.Instance.roomProber==null){st.Full=false;st.Next=0;return true;}
                int origin=Grid.PosToCell(__0.gameObject);if(!Grid.IsValidCell(origin))return true;
                var p=Game.Instance.roomProber;var current=p.GetCavityForCell(origin);
                if(current!=null&&current.dirty)return true;
                int budget=Math.Max(0,ReturnPolicy.MaxPathChecks-ReturnPolicy.LastPathChecks);
                bool cached=StillFull(st);
                float now=Time.time;
                var shearNow=__0.gameObject.GetSMI<IShearable>();var milkNow=__0.gameObject.GetSMI<IMilkable>();
                bool changed=cached&&((shearNow!=null&&shearNow.IsFullyGrown())!=st.ReadyShear||(milkNow!=null&&milkNow.IsReadyToBeMilked())!=st.ReadyMilk);
                if(st.Prober!=p||now>=st.Next||st.Next-now>RefreshSeconds||changed||(!cached&&st.Full))
                    cached=Assess(__0,st,origin,ref budget);
                if(!cached)return true;
                // Native ranch assignment/harvest may appear while a cached verdict is alive.
                var ranch=__0.gameObject.GetSMI<RanchableMonitor.Instance>();
                if(ranch!=null&&ranch.ShouldGoGetRanched()){st.Full=false;st.Next=0;return true;}
                st.ActiveIdle=true;
                if(IsPen(current))
                {
                    int cell=Exit(__0,st,origin,current,ref budget);
                    if(Grid.IsValidCell(cell)&&__0.navigator.GoTo(cell,null)){exits++;Report();return false;}
                    // Closed pens remain usable; do not force animals through walls.
                    queryAllowed=current;
                }
                queryScope=st;
                Report();return true;
            }
            catch(Exception ex)
            {
                disabled=true;st.ActiveIdle=false;queryScope=null;queryAllowed=null;
                Debug.LogWarning("[CritterReturn] full-buff policy disabled this session: "+ex);
                return true;
            }
        }
        public static void ClearQuery(){queryScope=null;queryAllowed=null;}
        public static bool FilterIdleCell(int __0,ref bool __result)
        {
            if(disabled||queryScope==null||!StillFull(queryScope)||!Grid.IsValidCell(__0))return true;
            var c=queryScope.Prober.GetCavityForCell(__0);
            if(Grid.HasDoor[__0]||(IsPen(c)&&c!=queryAllowed)){__result=false;return false;}
            return true;
        }
        public static void IdleEnded(IdleStates.Instance __0)
        {
            Status st;
            if(__0!=null&&__0.navigator!=null&&states.TryGetValue(__0.navigator,out st))st.ActiveIdle=false;
        }
        public static bool GuardIdleStep(Navigator __instance,NavGrid.Transition __0)
        {
            Status st;
            if(disabled||__instance==null||!states.TryGetValue(__instance,out st)||!st.ActiveIdle||
                !StillFull(st)||!st.Id.HasTag(GameTags.Idle))return true;
            try
            {
                int from=Grid.PosToCell(__instance.gameObject);
                if(!Grid.IsValidCell(from))return true;
                int to=Grid.OffsetCell(from,__0.x,__0.y);
                if(!Grid.IsValidCell(to))return true;
                var src=st.Prober.GetCavityForCell(from);var dst=st.Prober.GetCavityForCell(to);
                if(!IsPen(dst)||src==dst||dst.dirty||(src!=null&&src.dirty))return true;
                var drowning=__instance.gameObject.GetComponent<DrowningMonitor>();
                if(drowning!=null&&drowning.Drowning)return true;
                var ranch=__instance.gameObject.GetSMI<RanchableMonitor.Instance>();
                if(ranch!=null&&ranch.ShouldGoGetRanched())return true;
                
                
                // Native failed-navigation event lets IdleStates return to its loop.
                st.ActiveIdle=false;blocked++;
                if(!__instance.Stop(false,true))__instance.Trigger((int)GameHashes.NavigationFailed,null);
                Report();return false;
            }
            catch(Exception ex){disabled=true;st.ActiveIdle=false;Debug.LogWarning("[CritterReturn] idle boundary guard disabled: "+ex);return true;}
        }
        static void Report()
        {
            float now=Time.time;if(now<nextLog&&nextLog-now<30f)return;
            nextLog=now+30f;
            Debug.Log("[CritterReturn] full="+fullChecks+" exits="+exits+" idle_entry_blocks="+blocked+" unknown="+unknownChecks);
        }
    }
}
