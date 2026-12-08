namespace CorpPresence;

internal static class ScrewdriverService
{
    // Directory.Create assigns the identifier after the native factory returns.
    internal static void AfterCreatePackingTool(string __0, GameItem __result)
    {
        if (__0 == MachineService.PartsOrganizer) AfterCreate(__result);
    }

    internal static void AfterCreate(GameItem __result)
    {
        if (__result == null) return;
        var use = __result.onThisTargetItemFunc;
        // Native targeting ORs all predicates on the tool, including other mods' handlers.
        __result.mayThisTargetItemFunc += MachineService.CanOpen;
        __result.canThisTargetItemFunc += MachineService.CanOpen;
        __result.onThisTargetItemFunc = (tool, target) =>
        {
            if (MachineService.CanOpen(tool, target))
                HookGuard.Run("工具打开公司设备检修盖", () => MachineService.TryOpen(tool, target));
            else
                use?.Invoke(tool, target);
        };
    }
}
