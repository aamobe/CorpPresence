namespace CorpPresence {
static class GeneralHelper {public static void SetItemOwned(GameItem item){}}
class Visitor {public int Day;public string Kind;}
static class Companies {public static List<Company> All=new();public static Company ByCharacter(string id)=>All.SingleOrDefault(c=>c.CharacterId==id);public static CompanyState StateOf(Company company)=>CorpState.Current.Companies[company.Id];}
static class NightSettlement {public static bool TryBegin(CompanyState s,int day)=>true;}
class Company {public string Id="pastel",CharacterId="character",Name="Company";public List<CatalogEntry> Catalog;public string PhoneNumber="72783";}
class CompanyState {public bool TrafficOn,VipOn,DealerJoined;public int DealerSinceDay,Coop;public bool CardGiven;public double WeekSales;public List<Visitor> Visitors=new();public Dictionary<string,int> LimitedBought=new();public List<Order> Orders=new();}
class GameInventory {public Action AfterAttach;public List<GameItem> childItems=new();public Func<GameItem,GameInventory,SlotMarker,int> maxSlotAmountItemFunc;public Func<GameItem,GameInventory,bool> mayInventoryAddItemFunc;public Action<GameItem,GameInventory,SlotMarker> onSlotRemoveItemEndFunc;}
class GameGridInventory:GameInventory {public bool HasCrateSlot=true, HasSpace=true;public bool CanTakeAnything()=>HasSpace;public SlotMarker TryFindOneValidInventorySlot(GameItem item)=>HasCrateSlot?new SlotMarker { inventory=this, item=item, numTransfer=item.unitCount }:null;}
class GameItemElement:GameItem {public bool IsDestroyed()=>DestroyCount>0;}
class GraphNodeStorage {}
class SlotMarker
{
    public GameInventory inventory;
    public GameItem item, targetItem;
    public int numTransfer;
    public void TryAcceptOnce() => GraphUtils.TryAcceptAll(inventory, item);
}
class PixelWindow {public GameInventory Inventory;}
static class DirectoryUtils {public static (PixelWindow,GameInventory) CreateInventoryWindow(int w,int h){var inv=new GameInventory();return (new PixelWindow{Inventory=inv},inv);}}
static class ItemDirectory {public static GameItem CreateEmptyItem()=>new GameItem();}
static class Compat {public static T Cast<T>(object value)=>(T)value;}
static class GraphUtils {public static void EmporiumTryAdd(GameInventory inventory,GameItem item){}public static bool CanAccept(GameInventory inventory,GameItem item)=>inventory.childItems.Count<Capacity;public static int Capacity=2;public static bool Stacking,IgnoreDeclaredLimit;public static List<T> FindChildrenType<T>(GraphNodeStorage node)=>new(){(T)(object)((GameItem)node).Inner};public static List<T> FindAllChildrenType<T>(GraphNodeStorage node)=>((GameItem)node).Inner.childItems.Cast<T>().ToList();public static void TryAcceptAll(GameInventory inv,GameItem item){if(Stacking){var cap=IgnoreDeclaredLimit?5:(inv.maxSlotAmountItemFunc?.Invoke(item,inv,null)??5);var target=inv.childItems.FirstOrDefault(x=>x.identifier==item.identifier&&x.unitCount<cap);if(target!=null){target.unitCount+=item.unitCount;item.unitCount=0;return;}}if(inv.childItems.Count>=Capacity)return; inv.childItems.Add(item);item.parentInventory=inv;inv.AfterAttach?.Invoke();}}
class ItemMouseDragHandler {public static ItemMouseDragHandler current;public bool IsDraggingItem;}
class EmporiumEntry {public static EmporiumEntry Instance;public GameGridInventory frontInvinvElement,backInvinvElement;public GameInventory invElement;public List<GameItem> OwnedItems=new();public List<GameItem> GetAllOwnedItems(bool isBurglary=false,bool includeAfterhour=true)=>OwnedItems;}
class StoreClient {}
class Client {public StoreClient GetClientBlueprint()=>null;}
class DialogUIManager {public void CurrentClientLeave(){}}
class StoreUIManager {public static StoreUIManager Instance;public void Notify(string message){}}
static partial class CompanyVisitors {private static int Day=>StoreStation.Day;public static Action Receipt(Company c,CompanyState s,List<Order> orders)=>CreateDeliveryReceipt(c,s,orders,false);}
static partial class Services {private static int _closedDay=-1;private static bool _nightlyRunning;private static int Day=>StoreStation.Day;public static Func<string> PayHook;public static string Pay(Company c,int fee,string kind)=>PayHook?.Invoke();}
class PlayerStore
{
    public List<(string, int)> ActivePermits = new();
    public int contrabandMarkupLow = 35, contrabandMarkupMid = 70, contrabandMarkupHigh = 100, contrabandMarkupCritial = 150;
    public string runID = "run";
    public Dictionary<string, string> modData = new();
    public static PlayerStore Instance => SaveSlot.CurrentStore;
    public void AddNightLog(string text, string color = null) { }
    public Client currentClientInstance;

    public static List<GameItem> Placed = new();
    public readonly List<(GameItem Crate, string[] Packed)> PlacementAttempts = new();
    public bool RefusePlacement;
    public Action AfterPlacement;
    public bool TryAddDirectSellingItemToTable(GameItem crate, bool isOwend)
    {
        // 名片等直接落柜的单件没有箱内库存。
        PlacementAttempts.Add((crate, crate.Inner?.childItems.Select(i => i.identifier).ToArray() ?? []));
        if (RefusePlacement) return false;
        Placed.Add(crate);
        crate.parentInventory = new GameInventory();
        AfterPlacement?.Invoke();
        return true;
    }

    public int Cash, CreditAttempts, Credits;
    public Action BeforeCredit, AfterCredit;
    public void PayMoney(int amount, bool playRegisterSound) => Cash -= amount;
    public void ModCash(int amount, bool playSound)
    {
        CreditAttempts++;
        if (playSound) throw new InvalidOperationException("Unexpected native audio");
        BeforeCredit?.Invoke();
        Cash += amount;
        Credits++;
        AfterCredit?.Invoke();
    }
}
class EmporiumAudioPlayer
{
    public static EmporiumAudioPlayer Instance;
    public void PlayRegister() { }
}
class NegociationUIManager
{
    public static NegociationUIManager Instance;
    public RegisterAudio audioSourceCashRegister;
}
class RegisterAudio
{
    public Action OnPlay;
    public void Play() => OnPlay?.Invoke();
}
class Character {public GameItem MakeItem(string id)=>Goods.Factory();}
static class Engine {public static Character Find(string id)=>null;}
}
namespace CorpPresence.Malice {class RebelCo:CorpPresence.Company {}static class CrateFillGate {public static bool Allows(CorpPresence.GameInventory inv)=>true;public static object Enter(CorpPresence.GameInventory inv)=>null;public static void Restore(object value){}}}
namespace UnityEngine {class Object {public static T FindObjectOfType<T>() where T:class=>null;}}
namespace CorpPresence.Malice {static class MaliceState {public static void Get(){}}}

namespace CorpPresence.Malice {static class Malice {public static bool IsInstalled => false; public static int? Limit(CorpPresence.CatalogEntry entry) => null;}}

namespace CorpPresence.UI
{
    internal static class Notebook
    {
        internal static int Refreshes;
        internal static void Refresh() => Refreshes++;
    }
}

// Node migration is covered by IndustrialRetirementChecks against the compiled mod.
namespace CorpPresence { static class IndustrialRetirement { internal static void MigrateNodes(List<SaveItemNode> nodes, bool preview) {} } }
