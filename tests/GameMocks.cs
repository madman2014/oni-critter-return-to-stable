using System;
using System.Collections.Generic;
using System.Reflection;
namespace HarmonyLib {
 public class Harmony {public void Patch(MethodInfo target,HarmonyMethod prefix=null,HarmonyMethod postfix=null,HarmonyMethod finalizer=null){}}
 public class HarmonyMethod {public int priority;public HarmonyMethod(Type t,string n){}}
 public static class Priority {public const int Last=0;}
 public static class AccessTools {public static MethodInfo Method(Type t,string n,Type[] p){return null;}}
}
namespace KMod {public class UserMod2 {public virtual void OnLoad(HarmonyLib.Harmony h){}}}
namespace UnityEngine {
 public class GameObject {
  public int Cell;
  private Dictionary<Type,object> parts=new Dictionary<Type,object>();
  public T GetComponent<T>() where T:class {object x;return parts.TryGetValue(typeof(T),out x)?x as T:null;}
  public T Put<T>(T v) where T:class {parts[typeof(T)]=v;return v;}
 }
 public static class Time {public static float time;}
 public static class Debug {public static int Warnings;public static void Log(string s){}public static void LogWarning(string s){Warnings++;Console.WriteLine(s);}}
}
namespace Klei.AI {public class Effects {
 public HashSet<string> Active=new HashSet<string>();
 public bool HasEffect(string s){return Active.Contains(s);}
}}
public struct Tag {
 string value; public static implicit operator Tag(string s){return new Tag{value=s};}
 public static bool operator==(Tag a,Tag b){return a.value==b.value;}public static bool operator!=(Tag a,Tag b){return !(a==b);}
 public override bool Equals(object o){return o is Tag && this==(Tag)o;}
 public override int GetHashCode(){return value==null?0:value.GetHashCode();}
}
public static class GameTags {
 public static Tag StationaryIdling="stationary",Dead="dead",Trapped="trapped",Idle="idle";
 public static class Creatures {
  public static Tag Wild="wild",Bagged="bagged",Confined="confined",Flyer="flyer",Swimmer="swimmer",
   Behaviour_InteractWithCritterCondo="condo",Behaviour_TryToDrinkMilkFromFeeder="drink";
 }
}
public class KPrefabID {
 public UnityEngine.GameObject gameObject; public Tag PrefabTag;public HashSet<Tag> Tags=new HashSet<Tag>();
 public bool HasTag(Tag t){return Tags.Contains(t);}
 public T GetComponent<T>() where T:class{return gameObject.GetComponent<T>();}
}
public static class SMExt {
 public static T GetSMI<T>(this UnityEngine.GameObject g) where T:class{return g.GetComponent<T>();}
 public static T GetSMI<T>(this KPrefabID k) where T:class{return k.gameObject.GetComponent<T>();}
}
public class CreatureBrain {}
public class DrowningMonitor {public bool Drowning,canDrownToDeath,livesUnderWater;public HashSet<int> Unsafe=new HashSet<int>();public bool IsCellSafe(int c){return !Unsafe.Contains(c);}}
public class Navigator {
 public UnityEngine.GameObject gameObject;public Dictionary<int,int> Costs=new Dictionary<int,int>();public int Destination=-1,Calls,Checks,Stops,Events;public bool Moving,Fail;
 public bool IsMoving(){return Moving;}public bool Stop(bool arrived,bool anim){Stops++;Moving=false;return true;}public void Trigger(int id,object arg){Events++;}public int GetNavigationCost(int c){Checks++;int v;return Costs.TryGetValue(c,out v)?v:-1;}
 public bool CanReach(int c){int v;return Costs.TryGetValue(c,out v)&&v>=0;}
 public bool GoTo(int c,object offsets){Calls++;if(Fail)return false;Destination=c;Moving=true;return true;}
}
public static class Grid {
 public const int InvalidCell=-1;public static byte[] WorldIdx=new byte[1000];public static HashSet<int> Solid=new HashSet<int>();
 public static int PosToCell(UnityEngine.GameObject g){return g.Cell;}public static bool IsValidCell(int c){return c>=0&&c<WorldIdx.Length;}
 public static bool IsSolidCell(int c){return Solid.Contains(c);}public static int GetCellDistance(int a,int b){return Math.Abs(a-b);}
 public static bool[] HasDoor=new bool[1000];public static int CellAbove(int c){return OffsetCell(c,0,1);}public static int CellBelow(int c){return OffsetCell(c,0,-1);}public static int CellLeft(int c){return OffsetCell(c,-1,0);}public static int CellRight(int c){return OffsetCell(c,1,0);}public static int OffsetCell(int c,int dx,int dy){int x=c%100+dx,y=c/100+dy;return x<0||x>=100||y<0||y>=10?-1:y*100+x;}
}
public class RoomType {}
public class RoomTypes {public RoomType CreaturePen=new RoomType();}
public class Db {public RoomTypes RoomTypes=new RoomTypes();static Db db=new Db();public static Db Get(){return db;}}
public class CavityInfo {public Room room;public bool dirty;public List<int> cells=new List<int>();public List<KPrefabID> fishes=new List<KPrefabID>();}
public class Room {public CavityInfo cavity;public RoomType roomType;public List<KPrefabID> buildings=new List<KPrefabID>(),creatures=new List<KPrefabID>();}
public class RoomProber {
 public List<Room> rooms=new List<Room>();public Dictionary<int,CavityInfo> Cells=new Dictionary<int,CavityInfo>();
 public CavityInfo GetCavityForCell(int c){CavityInfo x;return Cells.TryGetValue(c,out x)?x:null;}
}
public class Game {public static Game Instance=new Game();public RoomProber roomProber=new RoomProber();}
public class IdleStates {public class Instance {public UnityEngine.GameObject gameObject;public Navigator navigator;public KPrefabID kpid;}}
public class MonitorBase {public bool Running=true;public object State;public bool IsRunning(){return Running;}public bool IsInsideState(object state){return State==state;}}
public interface IShearable {bool IsFullyGrown();}
public interface IMilkable {bool IsReadyToBeMilked();}
public class ShearableMock:IShearable {public bool Ready=true;public bool IsFullyGrown(){return Ready;}}
public class MilkableMock:IMilkable {public bool Ready=true;public bool IsReadyToBeMilked(){return Ready;}}
public class RanchedStates {}
public class ChoreConsumer {public bool Allow=true;public bool IsChoreEqualOrAboveCurrentChorePriority<T>(){return Allow;}}
public class RanchableMonitor {public class Instance:MonitorBase {public bool Called;public RanchStation.Instance TargetRanchStation;public ChoreConsumer ChoreConsumer=new ChoreConsumer();public bool ShouldGoGetRanched(){return Called;}}}
public class RanchStation {
 public class Def {public Func<UnityEngine.GameObject,Instance,bool> IsCritterEligibleToBeRanchedCb;}
 public class Instance:MonitorBase {public Def def=new Def();public bool HasRancher;public int Cell;public int GetRanchNavTarget(){return Cell;}}
}
public class Operational {public bool IsOperational=true;}
public class CritterCondoInteractMontior {
 public object lookingForCondo=new object();public class Def {public Tag condoPrefabTag="Condo";}
 public class Instance:MonitorBase {public CritterCondoInteractMontior sm=new CritterCondoInteractMontior();public Def def=new Def();public Instance(){State=sm.lookingForCondo;}}
}
public class CritterCondo {
 public class Def {public Tag condoTag="Condo";public string effectId="CondoEffect";public Func<Instance,bool> IsCritterCondoOperationalCb=(c)=>true;}
 public class Instance:MonitorBase {public Def def=new Def();public bool Available=true;public int Cell;public bool CanBeReserved(){return Available;}public int GetInteractStartCell(){return Cell;}}
}
public class DrinkMilkMonitor {
 public object lookingToDrinkMilk=new object();public class Def {public bool consumesMilk=true;}
 public class Instance:MonitorBase {public DrinkMilkMonitor sm=new DrinkMilkMonitor();public Def def=new Def();public bool isAquaticCreature;public Instance(){State=sm.lookingToDrinkMilk;}public int GetDrinkCellOf(MilkFeeder.Instance m,bool back){return m.Cell+(back?1:0);}}
}
public class Storage {public Dictionary<Tag,float> Amounts=new Dictionary<Tag,float>();public float GetAmountAvailable(Tag t){float x;return Amounts.TryGetValue(t,out x)?x:0;}}
public class MilkFeeder {public class Instance:MonitorBase {public Storage milkStorage=new Storage();public bool Ready=true;public bool IsOperational=true;public int Cell;public bool IsReadyToStartFeeding(){return Ready;}}}
public class LiquidEffect {public Tag first;public string second;}
public static class MilkFeederConfig {public static LiquidEffect[] EffectsPerDrinkableLiquid={new LiquidEffect{first="Milk",second="HadMilk"},new LiquidEffect{first="Ink",second="HadInk"}};}

public class NavGrid {public struct Transition {public int x,y;}}
public enum GameHashes {NavigationFailed}
