using System;
using UnityEngine;
using Klei.AI;
using CritterReturn;

public static class FullBuffTests {
 static int checks;
 static void Check(bool ok,string name){checks++;if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);}
 static void Reset(){FullBuffPolicy.ClearQuery();Game.Instance=new Game();Array.Clear(Grid.WorldIdx,0,Grid.WorldIdx.Length);Array.Clear(Grid.HasDoor,0,Grid.HasDoor.Length);Grid.Solid.Clear();Time.time+=40;}
 static Room Pen(params int[] cells){var r=new Room{roomType=Db.Get().RoomTypes.CreaturePen,cavity=new CavityInfo()};r.cavity.room=r;Game.Instance.roomProber.rooms.Add(r);foreach(int c in cells){r.cavity.cells.Add(c);Game.Instance.roomProber.Cells[c]=r.cavity;}return r;}
 static KPrefabID Building(Room r,int cell,string tag){var g=new GameObject{Cell=cell};var b=new KPrefabID{gameObject=g,PrefabTag=tag};r.buildings.Add(b);Game.Instance.roomProber.Cells[cell]=r.cavity;return b;}
 static RanchStation.Instance Ranch(Room r,int c,string tag="RanchStation",bool operational=true){
   var b=Building(r,c,tag);b.gameObject.Put(new Operational{IsOperational=operational});var s=b.gameObject.Put(new RanchStation.Instance{Cell=c});s.def.IsCritterEligibleToBeRanchedCb=(g,x)=>!g.GetComponent<Effects>().HasEffect("Ranched");return s;
 }
 static CritterCondo.Instance Condo(Room r,int c,bool available=true){var b=Building(r,c,"CritterCondo");return b.gameObject.Put(new CritterCondo.Instance{Cell=c,Available=available});}
 static MilkFeeder.Instance Feeder(Room r,int c){var b=Building(r,c,"MilkFeeder");return b.gameObject.Put(new MilkFeeder.Instance{Cell=c});}
 static IdleStates.Instance Animal(int c,bool groomed=true,bool ranch=true){
   var g=new GameObject{Cell=c};g.Put(new CreatureBrain());var e=g.Put(new Effects());if(groomed)e.Active.Add("Ranched");if(ranch)g.Put(new RanchableMonitor.Instance());
   var a=new IdleStates.Instance{gameObject=g,kpid=new KPrefabID{gameObject=g},navigator=new Navigator{gameObject=g}};a.kpid.Tags.Add(GameTags.Idle);return a;
 }
 static void Cost(IdleStates.Instance a,int c,int cost=1){a.navigator.Costs[c]=cost;}
 static bool Choose(IdleStates.Instance a){FullBuffPolicy.ClearQuery();return FullBuffPolicy.ChooseDestination(a);}
 static bool Filtered(int c){bool v=true;return !FullBuffPolicy.FilterIdleCell(c,ref v)&&!v;}
 static bool Step(IdleStates.Instance a,int x,int y=0){return FullBuffPolicy.GuardIdleStep(a.navigator,new NavGrid.Transition{x=x,y=y});}
 static bool Exit(IdleStates.Instance a,int dest){return !Choose(a)&&a.navigator.Destination==dest;}
 public static int Main(){
   Reset();var r=Pen(101,102,103);Ranch(r,102);var a=Animal(101);Cost(a,102);Cost(a,104);
   Check(Exit(a,104),"only reachable grooming buff sufficient; leave pen");
   Reset();r=Pen(101,102,103);Ranch(r,102);Condo(r,103);a=Animal(101);a.gameObject.Put(new CritterCondoInteractMontior.Instance());Cost(a,102);Cost(a,103);Cost(a,104);
   Check(Choose(a)&&a.navigator.Calls==0&&!Filtered(102),"reachable missing condo prevents eviction");
   Reset();r=Pen(101,102,103);Ranch(r,102);Condo(r,103,false);a=Animal(101);a.gameObject.Put(new CritterCondoInteractMontior.Instance());Cost(a,102);Cost(a,103);Cost(a,104);
   Check(Choose(a)&&a.navigator.Calls==0,"reserved condo still counts as missing");
   Reset();r=Pen(101,102,103);Ranch(r,102);Condo(Pen(201,202),202);a=Animal(101);a.gameObject.Put(new CritterCondoInteractMontior.Instance());Cost(a,102);Cost(a,104);
   Check(Exit(a,104),"unreachable missing condo does not prevent exit");
   Reset();r=Pen(101,102,103);Ranch(r,102);Condo(Pen(201,202),202);a=Animal(101);a.gameObject.Put(new CritterCondoInteractMontior.Instance());Cost(a,102);Cost(a,202);Cost(a,104);
   Check(Choose(a)&&a.navigator.Calls==0,"other reachable pen supplies missing buff");
   a.gameObject.GetComponent<Effects>().Active.Add("CondoEffect");Time.time+=9;Check(Exit(a,104),"union of reachable buffs satisfied");
   Reset();r=Pen(101,102,103);Ranch(r,102);a=Animal(104);Cost(a,102);
   Check(Choose(a)&&Filtered(103)&&!Filtered(105),"full outside: native query excludes pen");
   Check(!Step(a,-1)&&a.navigator.Stops==1,"full idle entry blocked at real movement step");
   Reset();r=Pen(101,102,103);Ranch(r,102);a=Animal(104);Cost(a,102);Choose(a);a.kpid.Tags.Remove(GameTags.Idle);
   Check(Step(a,-1),"non-idle native chores not blocked");
   Reset();r=Pen(101,102,103);Ranch(r,102);a=Animal(104);Cost(a,102);Choose(a);FullBuffPolicy.IdleEnded(a);Check(Step(a,-1),"idle exit clears guard");
   Reset();r=Pen(101,102,103);Ranch(r,102);a=Animal(104);Cost(a,102);Choose(a);a.gameObject.GetComponent<Effects>().Active.Clear();
   Check(Step(a,-1)&&!Filtered(103),"expired buff immediately clears restriction");
   Time.time+=9;Check(!Choose(a)&&a.navigator.Destination==102,"original missing buff return retained");
   Reset();r=Pen(101,102,103);Ranch(r,102);a=Animal(101);Cost(a,102);Check(Choose(a)&&!Filtered(102)&&!Filtered(104),"closed pen retains local idle");
   Reset();r=Pen(101,102,103);Ranch(r,102);Grid.HasDoor[104]=true;a=Animal(101);Cost(a,102);Cost(a,104);Cost(a,105,2);Check(Exit(a,105),"choose outside beyond door not doorway");
   Reset();r=Pen(101,102,103);Ranch(r,102,"RanchStation",false);a=Animal(101);Cost(a,102);Cost(a,104);Check(Choose(a)&&a.navigator.Calls==0,"no operational buff service means no eviction");
   Reset();r=Pen(101,102,103);Ranch(r,102);a=Animal(104);Check(Choose(a)&&!Filtered(103),"no reachable buff service means no exclusion");
   Reset();r=Pen(101,102,103);Ranch(r,102);a=Animal(101);Cost(a,102);Cost(a,104);a.kpid.Tags.Add(GameTags.Creatures.Wild);Check(Choose(a)&&a.navigator.Calls==0,"wild animals unaffected");
   Reset();r=Pen(101,102,103);Ranch(r,102);a=Animal(101);Cost(a,102);Cost(a,104);a.gameObject.Put(new DrowningMonitor{Drowning=true});Check(Choose(a)&&a.navigator.Calls==0,"drowning animals unaffected");
   Reset();r=Pen(101,102,103);Ranch(r,102);var s=Ranch(r,103,"ShearingStation");s.def.IsCritterEligibleToBeRanchedCb=(g,x)=>true;a=Animal(101);a.gameObject.Put<IShearable>(new ShearableMock());Cost(a,102);Cost(a,103);Cost(a,104);Check(Choose(a)&&a.navigator.Calls==0,"pending reachable harvest prevents eviction");
   Reset();r=Pen(101,102,103);Ranch(r,102);var f=Feeder(r,103);f.milkStorage.Amounts["Milk"]=20;a=Animal(101);a.gameObject.Put(new DrinkMilkMonitor.Instance());Cost(a,102);Cost(a,103);Cost(a,104);Check(Choose(a)&&a.navigator.Calls==0,"available missing drink prevents eviction");
   a.gameObject.GetComponent<Effects>().Active.Add("HadMilk");Time.time+=9;Check(Exit(a,104),"available drink buff satisfied");
   Reset();r=Pen(101,102,103);Ranch(r,102);f=Feeder(r,103);a=Animal(101);a.gameObject.Put(new DrinkMilkMonitor.Instance());Cost(a,102);Cost(a,103);Cost(a,104);Check(Exit(a,104),"empty drink feeder not required");
   Reset();r=Pen(101,102,103);Ranch(r,102);a=Animal(101);Cost(a,102);Cost(a,104);a.gameObject.Put(new CritterCondoInteractMontior.Instance());for(int i=0;i<40;i++)Condo(Pen(200+i),200+i);Check(Choose(a)&&a.navigator.Calls==0&&a.navigator.Checks<=36,"unresolved reachability fails open with shared query budget");
   Reset();r=Pen(101,102,103);Ranch(r,102);a=Animal(101);Cost(a,102);Cost(a,104);r.cavity.dirty=true;Check(Choose(a)&&a.navigator.Calls==0,"dirty room fails open");
   Check(Debug.Warnings==0,"no unexpected hook exceptions");
   Console.WriteLine("PASS TOTAL "+checks);return 0;
 }
}
