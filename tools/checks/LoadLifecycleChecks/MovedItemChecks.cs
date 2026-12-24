namespace CorpPresence;

internal static class MovedItemChecks
{
    internal static void Run(Action<bool, string> check, PlayerStore store, EmporiumEntry entry)
    {
        const string id = "corp_presence_test";
        const int uid = 71001;
        var back = entry.backInvinvElement;
        var wall = new GameInventory();
        var ui = StoreUIManager.Instance;
        store.IncludeNestedItem = false;
        store.BackItem = new SaveItemNode { identifier = id, uniqueId = uid, spritePath = "corp_test" };
        InventorySaveGuard.Install();
        bool Paused() => StoreSession.CompanyProgressPaused;
        bool Blocked() => ModHelper.Blocks.ContainsKey("CorpPresence");
        bool Reported(string text) => StoreSession.InventoryLoadReport.Contains(text);

        void Load(Action<GameItem> relocate = null)
        {
            entry.Published.Clear();
            entry.OwnedOnly.Clear();
            entry.ItemScans = entry.OwnedScans = 0;
            wall.children.Clear();
            void Late()
            {
                if (relocate == null || back.children.Count == 0) return;
                var item = (GameItem)back.children.Single();
                back.Expel(item);
                relocate(item);
            }
            ModHook.OnGameLoadedLate += Late;
            try { store.LoadGame(); }
            finally { ModHook.OnGameLoadedLate -= Late; }
        }
        void Hang(GameItem item)
        {
            wall.Accept(item);
            entry.Published.Add(item);
        }

        Load();
        check(!Paused() && back.children.Count == 1 && entry.ItemScans == 0 && entry.OwnedScans == 0,
            "normal restoration needs no global inventory query");
        int notices = ui.Notices, warnings = ModLog.Warnings.Count;
        Load(Hang);
        check(!Paused() && !Blocked() && back.children.Count == 0 && ReferenceEquals(wall.children.Single(), store.BackItem.tempLink)
            && ui.Notices == notices && ModLog.Warnings.Count == warnings && !Reported("缺少=")
            && Reported("已核验跨库存转移的公司物品数量=1"),
            "late move of the original counter sign to a published hanging inventory keeps service and saves active");
        Load(item => { wall.Accept(item); entry.OwnedOnly.Add(item); });
        check(!Paused() && !Blocked(), "a mod publishing only owned items also supports relocated items");
        Load(item => entry.posterHolderElement.Accept(item));
        check(!Paused() && entry.ItemScans == 0, "a transfer into another decoded inventory needs no global scan");
        Load(wall.Accept);
        check(!Paused() && Reported("无法核验") && !Reported("完整解码"),
            "a private inventory outside store listings does not on its own prove a loss");

        Load(item => item.Destroy());
        check(Paused() && Blocked() && Reported("后仓") && Reported("缺少=1"), "losing the actual sign still pauses");
        Load(Hang);
        check(!Paused() && !Blocked() && ModHelper.Blocks.ContainsKey("other"),
            "a verified hanging item clears only the company block on a complete reload");
        Load(item => Hang(new GameItem { identifier = id, uniqueId = uid, spritePath = "corp_test" }));
        check(Paused(), "an unrelated object with the same ID and UID cannot replace the missing sign");
        Load(item => { Hang(item); item.uniqueId++; });
        check(Paused(), "a changed UID is not credited to the original stack");
        Load(item => { Hang(item); item.identifier = "corp_presence_other"; });
        check(Paused(), "changing the item type invalidates the relocation");
        Load(item => { Hang(item); item.Destroy(); });
        check(Paused(), "a destroyed but still listed item cannot cover a shortage");
        Load(item => { Hang(item); wall.children.Clear(); });
        check(Paused(), "a stale parent pointer cannot prove the item is attached");
        Load(item => { back.children.Add(item); item.parentInventory = wall; });
        check(Paused(), "a stale child in the old inventory cannot hide a broken link in the new one");
        Load(item => { Hang(item); item.spritePath = "unknown"; });
        check(Paused(), "a moved unknown placeholder is not an inventory item");
        var original = DirectoryMaster.Current.factoryDictionary[id];
        DirectoryMaster.Current.factoryDictionary[id] = () => null;
        Load(Hang);
        check(Paused() && Reported("缺少=1"), "a reskinned native placeholder on the wall is not the original item");
        DirectoryMaster.Current.factoryDictionary[id] = () => original();
        Load(Hang);
        check(!Paused() && !Blocked() && Reported("local_factory_replaced") && Reported("已核验"),
            "a wrapped factory and a verified move together only give the usual advisory");
        DirectoryMaster.Current.factoryDictionary[id] = original;
        store.BackItem.unitCount = 2;
        Load(item => { Hang(item); item.unitCount--; entry.Published.Add(item); entry.OwnedOnly.Add(item); });
        check(Paused() && Reported("缺少=1"), "duplicate listings of a moved partial stack cannot hide a lost unit");
        store.BackItem.unitCount = 1;
        Load(Hang);
        store.modData["CorpPresence"] = "unreadable";
        Load(Hang);
        check(Paused() && Blocked() && Reported("公司存档数据不可读"),
            "a verified move cannot override unreadable company data");
        store.modData.Remove("CorpPresence");
        Load(Hang);
        entry.FailItemScan = true;
        Load(Hang);
        check(!Paused() && !Blocked() && Reported("无法核验"),
            "unavailable external inventory is inconclusive and does not create a pause");
        Load(item => item.Destroy());
        check(Paused(), "failed external enumeration cannot hide a destroyed instance");
        Load(Hang);
        check(Paused() && Blocked(), "an inconclusive lookup cannot release a prior confirmed pause");
        entry.FailItemScan = false;

        store.storePosterItemInvJSON = store.frontInvJSON = "extra";
        store.AfterPlacement = () =>
        {
            var item = (GameItem)entry.posterHolderElement.children.Single();
            entry.posterHolderElement.Expel(item);
            entry.frontInvinvElement.Accept(item);
            ((GameItem)entry.frontInvinvElement.children.First()).unitCount--;
        };
        Load(Hang);
        check(Paused() && Reported("前柜台") && Reported("缺少=1") && !Reported("海报 ·"),
            "an incoming stack cannot be counted both for its origin and a matching destination shortage");
        store.storePosterItemInvJSON = store.frontInvJSON = null;
        store.AfterPlacement = null;

        store.IncludeNestedItem = store.CompanyGrandchild = true;
        store.AfterPlacement = () =>
        {
            entry.invElement.Expel(store.Decoded);
            Hang(store.Decoded);
        };
        Load(Hang);
        check(!Paused() && entry.ItemScans == 1 && entry.OwnedScans <= 1,
            "a published moved backpack carries its nested company items and shares one lookup per load");
        store.AfterPlacement = () =>
        {
            entry.invElement.Expel(store.Decoded);
            entry.Published.Add(store.Decoded);
        };
        Load(Hang);
        check(Paused() && Reported("主库存"), "a detached backpack cannot supply a nested item even if still listed");
        store.IncludeNestedItem = store.CompanyGrandchild = false;
        store.AfterPlacement = null;

        store.IncludeNestedItem = store.CompanyNestedItem = true;
        GameItem detached = null;
        SaveManager.AfterChildPlacement = (slot, item) => { slot.Expel(item); detached = item; };
        Load(item => { Hang(item); Hang(detached); });
        check(!Paused() && !Blocked() && !Reported("恢复不完整") && !Reported("容器子槽未接收物品"),
            "a temporarily detached child reattached by the late callback is not a permanent slot failure");
        store.RefuseFirstPlacement = true;
        Load(item => { Hang(item); Hang(detached); });
        check(!Paused() && Reported("原版目标库存拒收物品"),
            "losing an empty third-party container does not lose its already rescued company child");
        store.RefuseFirstPlacement = false;
        Load(Hang);
        check(Paused() && Reported("容器子槽未接收物品") && Reported("缺少=1"),
            "a child still detached at the end of the load is reported and protected");
        SaveManager.AfterChildPlacement = null;
        store.IncludeNestedItem = store.CompanyNestedItem = false;

        Probe.Alternate = Probe.PlaceBeforeLate = Probe.DropCompany = true;
        store.AfterPlacement = () =>
        {
            var item = (GameItem)entry.invElement.children.Single();
            entry.invElement.Expel(item);
            Hang(item);
        };
        Load(Hang);
        check(!Paused() && Reported("替代解码后已核验"), "a replacement decoder can place an item before another mod moves it");
        store.AfterPlacement = () =>
        {
            var item = (GameItem)entry.invElement.children.Single();
            entry.invElement.Expel(item);
            item.Destroy();
            entry.invElement.Accept(new GameItem { identifier = id, uniqueId = 42, spritePath = "corp_test" });
        };
        Load(Hang);
        check(Paused() && Reported("主库存"), "after replacement placement a same-UID impostor cannot mask destruction");
        Probe.BrokenBranch = new GameInventory { Unreadable = true };
        store.AfterPlacement = () =>
        {
            Probe.BrokenBranch.Unreadable = false;
            var item = entry.invElement.children.OfType<GameItem>().Single();
            entry.invElement.Expel(item);
            item.Destroy();
        };
        Load(Hang);
        check(Paused() && Reported("主库存 · 物品=corp_presence_test") && Reported("缺少=1"),
            "an unrelated unreadable branch during replacement cannot erase a known loss");
        Probe.BrokenBranch = null;
        Probe.Alternate = Probe.PlaceBeforeLate = Probe.DropCompany = false;
        store.AfterPlacement = null;
        store.BackItem = null;
        Load();
        check(!Paused() && !Blocked() && entry.ItemScans == 0, "no previous relocation is retained after a clean reload");
        InventorySaveGuard.Uninstall();
    }
}
