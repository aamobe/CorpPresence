namespace CorpPresence;

internal static class InventoryChecks
{
    internal static void Run(PlayerStore store, EmporiumEntry entry, Action<bool, string> check)
    {
        bool Reported(string detail) => StoreSession.InventoryLoadReport.Contains(detail);
        bool Paused() => StoreSession.CompanyProgressPaused;

        store.frontInvJSON = "no-carrier";
        store.LoadGame();
        check(Paused() && Reported("前柜台") && Reported("缺少=2"),
            "native decoder returning without a carrier cannot confirm front counter restoration");

        store.frontInvJSON = "extra";
        store.SkipFront = true;
        store.LoadGame();
        check(Paused(), "a missing non-empty counter decode cannot clear the prior pause");
        store.SkipFront = false;
        store.frontInvJSON = null;
        store.storePosterItemInvJSON = "";
        store.LoadGame();
        check(!Paused() && Reported("完整解码"), "old saves and saves outside the store need no poster or front data");

        DirectoryMaster.Native["broken_native"] = () => throw new InvalidOperationException("native factory failed");
        store.dumpingGroundStashInvJSON = "broken-nodes";
        store.LoadGame();
        DirectoryMaster.Native.Remove("broken_native");
        check(Paused() && Reported("藏匿处") && Reported("缺少=2"),
            "a caught native node failure is checked against the saved stash items");

        store.dumpingGroundStashInvJSON = null;
        store.storePosterItemInvJSON = "invalid";
        store.LoadGame();
        check(Paused() && Reported("海报"), "nonempty JSON returning before any nodes cannot clear a confirmed pause");
        store.storePosterItemInvJSON = "extra";
        store.frontInvJSON = "extra";
        store.LoadGame();
        check(!Paused(), "verified poster and front inventories clear the pause");

        store.AfterPlacement = () =>
        {
            ((GameItem)entry.posterHolderElement.children.Single()).unitCount--;
            ((GameItem)entry.frontInvinvElement.children.Single()).unitCount++;
        };
        store.LoadGame();
        check(Paused() && Reported("海报") && Reported("缺少=1"),
            "the same UID and surplus quantity in a different inventory cannot cover a shortage");

        store.AfterPlacement = null;
        store.storePosterItemInvJSON = store.frontInvJSON = null;
        store.CompanyGrandchild = true;
        store.LoadGame();
        check(!Paused(), "nested company item still in a restored backpack is counted");
        store.AfterPlacement = () => entry.invElement.children.Remove(store.Decoded);
        store.LoadGame();
        check(Paused() && Reported("主库存"), "detached backpack cannot cover nested company items");
        store.AfterPlacement = null;
        store.CompanyGrandchild = false;
        store.LoadGame();
        store.frontInvJSON = "invalid";
        store.LoadGame();
        check(!Paused() && !Reported("完整解码"), "unreadable JSON alone does not prove a new company loss");
        store.frontInvJSON = null;
    }
}
