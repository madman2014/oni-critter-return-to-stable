using System;
using UnityEngine;
using Klei.AI;
using CritterReturn;
public static class ReturnTests
{
 static int checks;
 static void Check(bool ok,string s){checks++;if(!ok)throw new Exception(s);}
 static void Reset(){Game.Instance=new Game();Array.Clear(Grid.WorldIdx,0,Grid.WorldIdx.Length);Grid.Solid.Clear();Time.time+=40;}
 static Room Stable(){var r=new Room{roomType=Db.Get().RoomTypes.CreaturePen,cavity=new CavityInfo()};r.cavity.room=r;Game.Instance.roomProber.rooms.Add(r);return r;}
 static KPrefabID Building(Room r,int cell,string tag){var go=new GameObject{Cell=cell};var b=new KPrefabID{gameObject=go,PrefabTag=tag};r.buildings.Add(b);Game.Instance.roomProber.Cells[cell]=r.cavity;return b;}
 static RanchStation.Instance Ranch(Room r,int cell,bool ready=true){var b=Building(r,cell,"RanchStation");b.gameObject.Put(new Operational{IsOperational=ready});var s=b.gameObject.Put(new RanchStation.Instance{Cell=cell});s.def.IsCritterEligibleToBeRanchedCb=(g,x)=>!g.GetComponent<Effects>().HasEffect("Ranched");return s;}
 static IdleStates.Instance Animal(bool ranch=true){var go=new GameObject{Cell=0};go.Put(new CreatureBrain());go.Put(new Effects());if(ranch)go.Put(new RanchableMonitor.Instance());return new IdleStates.Instance{gameObject=go,kpid=new KPrefabID{gameObject=go},navigator=new Navigator{gameObject=go}};}
 static bool Return(IdleStates.Instance a){return !ReturnPolicy.ChooseDestination(a);}
 static void Cost(IdleStates.Instance a,int cell,int cost){a.navigator.Costs[cell]=cost;}
 static void NoReturn(IdleStates.Instance a,string label){Check(!Return(a)&&a.navigator.Calls==0,label);}
 public static int Main()
 {
  Reset();var r=Stable();Ranch(r,10);Ranch(Stable(),30);var a=Animal();Cost(a,10,90);Cost(a,30,20);Check(Return(a)&&a.navigator.Destination==30,"choose path cost not geometric distance");
  Reset();r=Stable();Ranch(r,10);Ranch(Stable(),30);a=Animal();Cost(a,30,50);Check(Return(a)&&a.navigator.Destination==30,"unreachable nearest ignored");
  Reset();r=Stable();Ranch(r,10);a=Animal();Cost(a,10,10);a.gameObject.GetComponent<Effects>().Active.Add("Ranched");NoReturn(a,"active effect");
  a=Animal();Cost(a,10,10);a.kpid.Tags.Add(GameTags.Creatures.Wild);NoReturn(a,"wild excluded");
  a=Animal();Cost(a,10,10);a.kpid.Tags.Add(GameTags.Creatures.Bagged);NoReturn(a,"bagged excluded");
  a=Animal();Cost(a,10,10);a.gameObject.GetComponent<RanchableMonitor.Instance>().Called=true;NoReturn(a,"native ranch chore already ready");
  a=Animal();Cost(a,10,10);Game.Instance.roomProber.Cells[0]=r.cavity;NoReturn(a,"already in stable");Game.Instance.roomProber.Cells.Remove(0);
  a=Animal();Cost(a,10,10);Grid.WorldIdx[10]=1;NoReturn(a,"different world");Grid.WorldIdx[10]=0;
  a=Animal();Cost(a,10,10);Grid.Solid.Add(10);NoReturn(a,"solid cell");Grid.Solid.Clear();
  a=Animal();Cost(a,10,10);a.gameObject.Put(new DrowningMonitor{canDrownToDeath=true}).Unsafe.Add(10);NoReturn(a,"unsafe cell");
  Reset();Ranch(Stable(),10,false);a=Animal();Cost(a,10,10);NoReturn(a,"disabled ranch station");
  Reset();Ranch(Stable(),150);a=Animal();Cost(a,150,1);NoReturn(a,"distance bound");
  Reset();r=Stable();Ranch(r,10);a=Animal();Cost(a,10,10);var b=Animal();Cost(b,10,10);var c=Animal();Cost(c,10,10);
  var d=Animal();Cost(d,10,10);var e=Animal();Cost(e,10,10);
  Check(Return(a)&&Return(b)&&Return(c)&&Return(d),"four returning animals");NoReturn(e,"in-flight cap");
  a.gameObject.Cell=10;Time.time+=9;Check(Return(e),"slot released after arrival");
  Check(!Return(e)&&e.navigator.Calls==1,"retry cooldown");
  Reset();r=Stable();var building=Building(r,10,"CritterCondo");building.gameObject.Put(new CritterCondo.Instance{Cell=10});
  a=Animal(false);a.gameObject.Put(new CritterCondoInteractMontior.Instance());Cost(a,10,10);Check(Return(a),"condo missing buff");
  b=Animal(false);b.gameObject.Put(new CritterCondoInteractMontior.Instance());b.gameObject.GetComponent<Effects>().Active.Add("CondoEffect");Cost(b,10,10);NoReturn(b,"condo buff present");
  b=Animal(false);b.gameObject.Put(new CritterCondoInteractMontior.Instance()).def.condoPrefabTag="Wrong";Cost(b,10,10);NoReturn(b,"wrong condo");
  b=Animal(false);b.gameObject.Put(new CritterCondoInteractMontior.Instance()).State=new object();Cost(b,10,10);NoReturn(b,"condo cooldown");
  Reset();r=Stable();building=Building(r,10,"MilkFeeder");var feeder=building.gameObject.Put(new MilkFeeder.Instance{Cell=10});feeder.milkStorage.Amounts["Milk"]=20;Game.Instance.roomProber.Cells[11]=r.cavity;
  a=Animal(false);a.gameObject.Put(new DrinkMilkMonitor.Instance());Cost(a,10,20);Cost(a,11,10);Check(Return(a)&&a.navigator.Destination==11,"drink interaction side");
  b=Animal(false);b.gameObject.Put(new DrinkMilkMonitor.Instance());b.gameObject.GetComponent<Effects>().Active.Add("HadMilk");Cost(b,10,10);NoReturn(b,"drink buff present");
  b=Animal(false);b.gameObject.Put(new DrinkMilkMonitor.Instance()).isAquaticCreature=true;Cost(b,10,10);NoReturn(b,"wrong feeder type");
  feeder.milkStorage.Amounts.Clear();b=Animal(false);b.gameObject.Put(new DrinkMilkMonitor.Instance());Cost(b,10,10);NoReturn(b,"no drinkable supply");
  Reset();Ranch(Stable(),10);a=Animal();Cost(a,10,10);a.navigator.Fail=true;Check(!Return(a)&&a.navigator.Calls==1,"failed native movement falls back");
  Reset();a=Animal();for(int i=1;i<=42;i++){Ranch(Stable(),i);Cost(a,i,50-i);}Check(Return(a)&&a.navigator.Checks==36&&a.navigator.Destination==36,"bounded path checks");
  // Harvest demand is independent of grooming and other buffs.
  Reset();r=Stable();building=Building(r,10,"ShearingStation");building.gameObject.Put(new Operational());
  var service=building.gameObject.Put(new RanchStation.Instance{Cell=10});
  service.def.IsCritterEligibleToBeRanchedCb=(g,x)=>g.GetSMI<IShearable>()!=null&&g.GetSMI<IShearable>().IsFullyGrown();
  a=Animal();a.gameObject.GetComponent<Effects>().Active.Add("Ranched");a.gameObject.Put<IShearable>(new ShearableMock());Cost(a,10,10);
  Check(Return(a)&&a.navigator.Destination==10,"groomed but shear-ready");
  b=Animal();b.gameObject.GetComponent<Effects>().Active.Add("Ranched");b.gameObject.Put<IShearable>(new ShearableMock{Ready=false});Cost(b,10,10);NoReturn(b,"not grown");
  b=Animal();Cost(b,10,10);NoReturn(b,"not shearable even without grooming");
  b=Animal();b.gameObject.Put<IShearable>(new ShearableMock());b.kpid.Tags.Add(GameTags.Creatures.Swimmer);Cost(b,10,10);NoReturn(b,"swimmer rejects land shear");
  Reset();r=Stable();building=Building(r,12,"UnderwaterShearingStation");building.gameObject.Put(new Operational());
  service=building.gameObject.Put(new RanchStation.Instance{Cell=12});service.def.IsCritterEligibleToBeRanchedCb=(g,x)=>true;
  a=Animal();a.kpid.Tags.Add(GameTags.Creatures.Swimmer);a.gameObject.Put<IShearable>(new ShearableMock());a.gameObject.GetComponent<Effects>().Active.Add("Ranched");Cost(a,12,10);
  Check(Return(a),"aquatic shearing");
  b=Animal();b.gameObject.Put<IShearable>(new ShearableMock());Cost(b,12,10);NoReturn(b,"land rejects aquatic shear");
  Reset();r=Stable();building=Building(r,10,"MilkingStation");building.gameObject.Put(new Operational());
  service=building.gameObject.Put(new RanchStation.Instance{Cell=10});service.def.IsCritterEligibleToBeRanchedCb=(g,x)=>g.GetSMI<IMilkable>()!=null&&g.GetSMI<IMilkable>().IsReadyToBeMilked();
  a=Animal();a.gameObject.GetComponent<Effects>().Active.Add("Ranched");a.gameObject.Put<IMilkable>(new MilkableMock());Cost(a,10,10);
  Check(Return(a),"groomed but milk-ready");
  b=Animal();b.gameObject.Put<IMilkable>(new MilkableMock{Ready=false});Cost(b,10,10);NoReturn(b,"milk immature");
  b=Animal();b.gameObject.Put<IMilkable>(new MilkableMock());b.kpid.Tags.Add(GameTags.Creatures.Swimmer);Cost(b,10,10);NoReturn(b,"swimmer rejects land milk");
  Reset();r=Stable();building=Building(r,12,"UnderwaterMilkingStation");building.gameObject.Put(new Operational());
  service=building.gameObject.Put(new RanchStation.Instance{Cell=12});service.def.IsCritterEligibleToBeRanchedCb=(g,x)=>true;
  a=Animal();a.kpid.Tags.Add(GameTags.Creatures.Swimmer);a.gameObject.Put<IMilkable>(new MilkableMock());Cost(a,12,10);Check(Return(a),"aquatic milking");
  b=Animal();b.kpid.Tags.Add(GameTags.Creatures.Swimmer);b.gameObject.Put<IMilkable>(new MilkableMock());b.gameObject.GetComponent<RanchableMonitor.Instance>().ChoreConsumer.Allow=false;Cost(b,12,10);NoReturn(b,"native chore priority");
  b=Animal();b.kpid.Tags.Add(GameTags.Creatures.Swimmer);b.gameObject.Put<IMilkable>(new MilkableMock());b.gameObject.GetComponent<RanchableMonitor.Instance>().TargetRanchStation=new RanchStation.Instance{HasRancher=true};Cost(b,12,10);NoReturn(b,"native worker assignment");
  b=Animal();b.kpid.Tags.Add(GameTags.Creatures.Swimmer);b.gameObject.Put<IMilkable>(new MilkableMock());Cost(b,12,10);service.def.IsCritterEligibleToBeRanchedCb=(g,x)=>false;NoReturn(b,"station callback rejects");
  Reset();r=Stable();building=Building(r,10,"MilkingStation");building.gameObject.Put(new Operational());service=building.gameObject.Put(new RanchStation.Instance{Cell=10});service.def.IsCritterEligibleToBeRanchedCb=(g,x)=>true;
  Ranch(Stable(),30);a=Animal();a.gameObject.Put<IMilkable>(new MilkableMock());Cost(a,10,90);Cost(a,30,15);Check(Return(a)&&a.navigator.Destination==30,"multiple service demands share path ranking");
  Reset();r=Stable();Ranch(r,10);
  a=Animal();Cost(a,10,10);b=Animal();Cost(b,10,10);c=Animal();Cost(c,10,10);d=Animal();Cost(d,10,10);
  Check(Return(a)&&Return(b)&&Return(c)&&Return(d),"four visit slots");
  Time.time+=59; e=Animal();Cost(e,10,10);NoReturn(e,"visit retained at 59 seconds");
  Time.time+=9;Check(Return(e),"visit released after 60 seconds");
  Check(Debug.Warnings==0,"no unexpected hook failure");
  Console.WriteLine("PASS "+checks+" actual policy assertions using mock game objects (not Unity runtime)");return 0;
 }
}
