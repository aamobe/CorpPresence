using CorpPresence;

internal static class ModHelper
{
    internal static readonly Dictionary<string, string> Blocks = new();
    internal static int Calls;
    public static void BlockAutosave(string owner, string reason)
    {
        Calls++;
        Blocks[owner] = reason;
    }

    public static bool UnblockAutosave(string owner) => Blocks.Remove(owner);
}

internal static class InventorySaveGuardChecks
{
    internal static void Run(Action<bool, string> check, PlayerStore store)
    {
        SaveSlot.CurrentStore = store;
        StoreSession.Invalidate();
        ModHelper.Blocks["other"] = "busy";
        InventorySaveGuard.Install();
        StoreSession.RecordInventoryLoad("factory changed, all recovered", false);
        check(ModHelper.Blocks.Count == 1 && ModHelper.Calls == 0, "an advisory leaves native save commands alone");
        StoreSession.RecordInventoryLoad("company item missing", true);
        StoreSession.RecordInventoryLoad("still missing", true);
        check(ModHelper.Blocks.ContainsKey("CorpPresence") && ModHelper.Calls == 1,
            "an incomplete restore blocks scheduled and manual intraday saves once");
        StoreSession.RecordInventoryLoad("verified", false);
        check(!ModHelper.Blocks.ContainsKey("CorpPresence") && ModHelper.Blocks["other"] == "busy",
            "verified retry clears only our own save block");
        StoreSession.RecordInventoryLoad("company data unreadable", true);
        StoreSession.Invalidate();
        check(!ModHelper.Blocks.ContainsKey("CorpPresence"), "store transition releases the previous save block");
        StoreSession.RecordInventoryLoad("missing again", true);
        InventorySaveGuard.Uninstall();
        check(ModHelper.Blocks.Count == 1 && ModHelper.Blocks["other"] == "busy", "unload preserves other mods' blocks");
        StoreSession.Invalidate();
        StoreSession.RecordInventoryLoad("after unload", true);
        check(!ModHelper.Blocks.ContainsKey("CorpPresence"), "disabled mod cannot reacquire a save block");
        StoreSession.Invalidate();
    }
}
