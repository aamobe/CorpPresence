using System.Runtime.CompilerServices;
using UnityEngine.SceneManagement;

namespace CorpPresence
{
    internal sealed class GameInventory : GraphNodeStorage
    {
        private readonly List<GraphNodeStorage> _children = new();
        internal bool Unreadable;
        public List<GraphNodeStorage> parents { get; } = new();
        public List<GraphNodeStorage> children => Unreadable ? throw new InvalidOperationException("inventory unavailable") : _children;
        internal void Accept(GameItem item) { children.Add(item); item.parentInventory = this; }
        internal void Expel(GameItem item) { children.Remove(item); item.parentInventory = null; }
    }

    internal static class GraphUtils
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool DestroyIfUnplaced(GameItem item, string context)
        {
            if (item.parentInventory != null) return true;
            item.Destroy();
            return false;
        }
    }

    internal sealed class SaveState { internal List<SaveItemNode> saveItems; }

    internal static class SaveManager
    {
        internal static Action<GameInventory, GameItem> AfterChildPlacement;
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void DecodeNodes(List<SaveItemNode> nodes)
        {
            foreach (var node in nodes)
            {
                node.tempLink = DirectoryMaster.Item(node.identifier, isOwned: true);
                node.tempLink.uniqueId = node.uniqueId;
                node.tempLink.unitCount = node.unitCount;
                if (node.spritePath != null) node.tempLink.spritePath = node.spritePath;
                node.tempLink.state = node.itemState.Clone();
                node.tempLink.modifiedState = node.itemState.Clone();
            }
            foreach (var node in nodes)
            {
                if (node.childItems.Count == 0 || node.childItemInventoryNode[0] != 0) continue;
                var slot = new GameInventory { parents = { node.tempLink } };
                node.tempLink.children.Add(slot);
                var item = nodes.Single(child => child.uuid == node.childItems[0]).tempLink;
                slot.Accept(item);
                AfterChildPlacement?.Invoke(slot, item);
            }
        }
    }
    internal sealed class PlayerStore
    {
        internal string runID = "test";
        internal Dictionary<string, string> modData = new();
        internal bool HasSave = true, ThrowAfterLate, HasCompanyItem;
        internal int Loads, Saves, DecodeFailures; internal bool FailInventory; internal string cassettePlayerInvJSON;
        internal GameItem Decoded, NextDecoded;
        internal bool RefusePlacement, RefuseFirstPlacement, IncludeNestedItem, MissingChildSlot;
        internal bool SavedMachineTags, CompanyNestedItem, CompanyGrandchild;
        internal GameInventory ExtraInventory;
        internal SaveItemNode BackItem;
        internal string dumpingGroundStashInvJSON, storePosterItemInvJSON, frontInvJSON;
        internal bool SkipFront;
        internal Action AfterPlacement;

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void LoadGame()
        {
            if (!HasSave) return;
            Loads++;
            var e = EmporiumEntry.Instance;
            e.invElement.children.Clear();
            e.backInvinvElement.children.Clear();
            DecodeSavedInventory("main inventory", "main", e.invElement);
            DecodeSavedInventory("back room", "back", e.backInvinvElement);
            foreach (var inventory in e.OtherInventories)
                DecodeSavedInventory("other", "other", inventory);
            e.stashHolderElement.children.Clear();
            e.posterHolderElement.children.Clear();
            e.frontInvinvElement.children.Clear();
            DecodeSavedInventory("hidden stash", dumpingGroundStashInvJSON, e.stashHolderElement);
            DecodeSavedInventory("store poster item", storePosterItemInvJSON, e.posterHolderElement);
            if (!SkipFront) DecodeSavedInventory("front counter", frontInvJSON, e.frontInvinvElement);
            if (ExtraInventory != null)
            {
                ExtraInventory.children.Clear();
                DecodeSavedInventory("unmapped", "extra", ExtraInventory);
            }
            AfterPlacement?.Invoke();
            if (Probe.Alternate && !Probe.DropCompany)
                e.invElement.Accept(new GameItem { identifier = "corp_presence_test", spritePath = "corp_test", uniqueId = 42 });
            ModHook.FireLate();
            ModHook.FireLate();
            if (ThrowAfterLate) throw new InvalidOperationException("Injected after the native completion signal.");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void DecodeSavedInventory(string what, string json, GameInventory inventory)
        {
            try { DecodeSaveItem(json, inventory); }
            catch (InvalidOperationException) { DecodeFailures++; }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void DecodeSaveItem(string json, GameInventory inventory)
        {
            if (FailInventory && (json == "main" || json == "back"))
                throw new InvalidOperationException(json == "main" && !CorpPresence.Probe.UnknownInput ? "打印机结构不兼容" : "FutureTech stopped an unsafe store decode");
            if (json == "main") DecodeInventory(inventory);
            if (json == "back" && BackItem != null)
            {
                SaveManager.DecodeNodes(new() { BackItem });
                inventory.Accept(BackItem.tempLink);
                return;
            }
            if (json is "back" or "other")
                SaveManager.DecodeNodes(new() { new() { identifier = "vanilla_test" } });
            if (json is "extra" or "no-carrier" or "broken-nodes")
            {
                var saved = new SaveItemNode { identifier = "corp_presence_test", uniqueId = 72, unitCount = 2, spritePath = "corp_test" };
                // The game logs native node failures and missing carriers, then returns normally.
                try
                {
                    var nodes = new List<SaveItemNode> { saved };
                    if (json == "broken-nodes") nodes.Add(new() { identifier = "broken_native" });
                    SaveManager.DecodeNodes(nodes);
                }
                catch (InvalidOperationException) { return; }
                if (json == "no-carrier") return;
                inventory.Accept(saved.tempLink);
                if (Probe.ChangeSavedCount) saved.unitCount = 1;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void DecodeInventory(GameInventory inventory)
        {
            var first = new SaveItemNode { identifier = HasCompanyItem ? "corp_presence_test" : "vanilla_test", uuid = 1 };
            var next = new SaveItemNode { identifier = "vanilla_test", uuid = 2 };
            var nodes = new List<SaveItemNode> { first, next };
            if (SavedMachineTags)
            {
                first.itemState.Tags.Add("STANDARD_MACHINE_TAG");
                first.itemState.Tags.Add("IS_OWNED_TAG");
            }
            if (IncludeNestedItem)
            {
                first.childItems.Add(3);
                first.childItemInventoryNode.Add(MissingChildSlot ? 1 : 0);
                var nested = new SaveItemNode { identifier = CompanyNestedItem ? "corp_presence_test" : "nested_item", uuid = 3 };
                nodes.Add(nested);
                if (CompanyGrandchild)
                {
                    nested.childItems.Add(4);
                    nested.childItemInventoryNode.Add(0);
                    nodes.Add(new SaveItemNode { identifier = "corp_presence_test", uuid = 4 });
                }
            }
            SaveManager.DecodeNodes(nodes);
            if (first.tempLink.spritePath == "unknown" && first.tempLink.IsTag("STANDARD_MACHINE_TAG"))
                throw new InvalidOperationException("Machine upgrade loader cannot handle a placeholder without module slots.");
            Decoded = first.tempLink;
            NextDecoded = next.tempLink;
            if (RefuseFirstPlacement) GraphUtils.DestroyIfUnplaced(Decoded, "load: target inventory refused a saved item");
            else inventory.Accept(Decoded);
            if (!RefusePlacement) inventory.Accept(NextDecoded);
            GraphUtils.DestroyIfUnplaced(NextDecoded, "load: target inventory refused a saved item");
        }

        internal static GameItem DecodeCompanyItem()
        {
            var node = new SaveItemNode { identifier = "corp_presence_test" };
            SaveManager.DecodeNodes(new() { node });
            return node.tempLink;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void SaveGame()
        {
            Saves++;
            SavedByAutosave = IsAutosaving;
        }

        // Both the timer and the pause-menu action enter the same native scope.
        public bool IsAutosaving { get; private set; }
        internal bool SavedByAutosave;
        public void AutoSave()
        {
            IsAutosaving = true;
            try { SaveGame(); }
            finally { IsAutosaving = false; }
        }
    }

    internal static class SaveSlot
    {
        internal static PlayerStore CurrentStore;
        internal static bool CanWrite(string key) => CurrentStore?.modData.TryGetValue(key, out var data) != true || data != "unreadable";
    }
    internal static class Settings { internal static bool MaliceMode; }
    internal sealed class CorpState
    {
        internal bool LegacyIndustrialLayout => false;
        private readonly PlayerStore _store = SaveSlot.CurrentStore;
        internal static CorpState Current;
        internal string RunId => _store?.runID;
        internal bool IsBoundTo(PlayerStore store) => ReferenceEquals(_store, store);
        internal static void BeginNewRun() { }
        internal static void EndNewRun() { }
        internal static CorpState Get() => Current ??= new CorpState();
        internal static void Save() { }
    }

    internal static class Probe
    {
        internal static readonly int[] RepairCalls = new int[4];
        internal static int Repairs => RepairCalls.Sum();
        internal static bool SkipNativeLoad, Alternate, DropCompany, BypassNodes, UnknownInput, ChangeSavedCount, AlternateDummy;
        internal static bool PlaceBeforeLate;
        internal static GameInventory BrokenBranch;
        internal static bool AlternateDecode(string json, GameInventory inventory)
        {
            if (!Alternate || json != "main") return true;
            inventory.children.Clear();
            if (PlaceBeforeLate)
            {
                if (BrokenBranch != null) inventory.children.Add(BrokenBranch);
                inventory.Accept(new GameItem { identifier = "corp_presence_test", spritePath = "corp_test", uniqueId = 42 });
                return false;
            }
            if (AlternateDummy)
            {
                var dummy = ItemDirectory.CreateEmptyItem("corp_presence_test");
                dummy.spritePath = "corp_test";
                dummy.uniqueId = 42;
                inventory.Accept(dummy);
            }
            if (BypassNodes) return false;
            var saved = new SaveItemNode { identifier = "corp_presence_test", uniqueId = 42 };
            SaveManager.DecodeNodes(new() { saved });
            GraphUtils.DestroyIfUnplaced(saved.tempLink, "load: target inventory refused a saved item");
            return false;
        }
        internal static bool SkipLoadWithLateSignal()
        {
            if (!SkipNativeLoad) return true;
            ModHook.FireLate();
            return false;
        }
    }
    internal static partial class ModHook
    {
        internal static event Action OnGameLoadedLate;
        internal static void FireLate() => OnGameLoadedLate?.Invoke();
    }
    internal sealed class EmporiumEntry
    {
        internal static EmporiumEntry Instance;
        internal readonly List<GameItem> Published = new(), OwnedOnly = new();
        internal int ItemScans, OwnedScans;
        internal bool FailItemScan;
        internal List<GameItem> GetAllItems()
        {
            ItemScans++;
            if (FailItemScan) throw new InvalidOperationException("external inventory not ready");
            return new(Published);
        }
        internal List<GameItem> GetAllOwnedItems(bool isBurglary = false, bool includeAfterhour = true)
        {
            OwnedScans++;
            return new(OwnedOnly);
        }
        internal readonly GameInventory invElement = new(), backInvinvElement = new(), hiddenElement = new(),
            showcaseElement = new(), soldElement = new(), hirelingInv = new(), vendingMachineElement = new(),
            vendingFountainElement = new(), cassettePlayerElement = new();
        internal readonly Container trashcan = new(), dossier = new();
        internal readonly GameInventory frontInvinvElement = new();
        internal GameInventory stashHolderElement { get; } = new();
        internal GameInventory posterHolderElement { get; } = new();
        internal GameInventory[] OtherInventories => new[] { hiddenElement, showcaseElement, soldElement, hirelingInv,
            vendingMachineElement, vendingFountainElement, trashcan.contentWindow.child, dossier.contentWindow.child };
        internal sealed class Container { internal readonly Window contentWindow = new(); }
        internal sealed class Window { internal readonly GameInventory child = new(); }
        internal bool enabled = true;
        internal readonly UnityEngine.GameObject gameObject = new();
        internal int Starts;
        internal void RunStartIfEnabled()
        {
            if (!enabled || Starts != 0) return;
            Starts++;
            SaveSlot.CurrentStore.LoadGame();
        }
    }

    internal static class Ext
    {
        internal sealed class Event
        {
            internal Action Once;
            internal void Publish()
            {
                var action = Once;
                Once = null;
                action?.Invoke();
            }
        }
        internal static readonly Event BeforeSave = new(), StateReset = new();
    }
    internal static class Cleanup { internal static void BeforeSave() { } }
    internal static class CargoWarehouse { internal static void ResetControllerStock() { } }
    internal static class CatalogPricing { internal static void Reset() { } }
    internal static class Crates
    {
        internal static void Reset() { }
        internal static void RebindLoaded() => Probe.RepairCalls[0]++;
    }
    internal static class ItemTags { internal static void RemoveRestoredMedicinePurity() => Probe.RepairCalls[1]++; }
    internal static partial class Goods { internal static void RestoreLegacyFootprints() => Probe.RepairCalls[2]++; }
    internal static class Forge { internal static void AfterStoreLoaded() => Probe.RepairCalls[3]++; }
    internal static class Services { internal static void ResetNightly() { } }
    internal static class Engine { internal static bool BuyActive; }
    internal static class Main { internal const string DisplayName = "CorpPresence"; }
    internal sealed class ReputationUIManager
    {
        internal static ReputationUIManager Instance = new();
        internal readonly Label reputationNotifierTMP = new();
        internal sealed class Label { internal string text; }
        internal float notifierTimer;
    }
    internal sealed class StoreUIManager
    {
        internal static StoreUIManager Instance = new();
        internal int Notices;
        internal string LastNotice;
        internal void Notify(string message)
        {
            Notices++;
            LastNotice = message;
            ReputationUIManager.Instance.reputationNotifierTMP.text = message;
            ReputationUIManager.Instance.notifierTimer = 3f;
        }
    }
    internal static class L { internal static string K(string key, string zh, string en) => en; }
    internal static partial class Hooks
    {
        private static int _pendingVendingWater;
        private static void Guard(string _, Action action) => action();
    }
}

namespace CorpPresence.Malice
{
    internal static class MaliceState { internal static void Get() { } }
}
namespace CorpPresence.UI
{
    internal static class CargoSortWindow { internal static void Close() { } }
    internal static class CompanyWindow { internal static void Close() { } }
}
namespace UnityEngine
{
    internal static class JsonUtility
    {
        internal static T FromJson<T>(string json) where T : class =>
            (json == "main" && !CorpPresence.Probe.UnknownInput ? new CorpPresence.SaveState { saveItems = new() {
                new CorpPresence.SaveItemNode { identifier = "corp_presence_test", uniqueId = 42 }
            } } : null) as T;
    }
    internal static class Time { internal static float realtimeSinceStartup; }
    internal sealed class GameObject { internal Scene scene; }
}
namespace UnityEngine.SceneManagement
{
    internal record struct Scene(string name);
    internal enum LoadSceneMode { Single }
    internal static class SceneManager
    {
        internal static event Action<Scene, Scene> activeSceneChanged;
        internal static event Action<Scene, LoadSceneMode> sceneLoaded;
        internal static void Load(Scene scene) => sceneLoaded?.Invoke(scene, LoadSceneMode.Single);
        internal static void ChangeActive(Scene previous, Scene next) => activeSceneChanged?.Invoke(previous, next);
    }
}
