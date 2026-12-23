using System;
using System.Reflection;
using HarmonyLib;

namespace CorpPresence;

// In 1.0.2 the pause menu, save hotkey and timer all consult this native gate.
// Direct day-end saves do not use it. Never cancel or redirect the slot writer.
internal static class InventorySaveGuard
{
    private static MethodInfo _block;
    private static MethodInfo _unblock;
    private static bool _held;

    internal static void Install()
    {
        try
        {
            var block = AccessTools.Method(typeof(ModHelper), "BlockAutosave", new[] { typeof(string), typeof(string) });
            var unblock = AccessTools.Method(typeof(ModHelper), "UnblockAutosave", new[] { typeof(string) });
            if (block == null || unblock == null) return; // Earlier retail builds.
            _block = block;
            _unblock = unblock;
        }
        catch (Exception error)
        {
            ModLog.Warn("原版日内保存保护接口不可用：" + error.Message);
            return;
        }
        StoreSession.InventoryPauseChanged += Update;
        Update(StoreSession.CompanyProgressPaused);
    }

    internal static void Uninstall()
    {
        StoreSession.InventoryPauseChanged -= Update;
        Update(false);
    }

    private static void Update(bool paused)
    {
        if (_held == paused) return;
        try
        {
            if (paused) _block.Invoke(null, new object[] { Main.DisplayName, "Company inventory or data incomplete. Reload the original save." });
            else _unblock.Invoke(null, new object[] { Main.DisplayName });
            _held = paused;
        }
        catch (Exception error)
        {
            ModLog.Warn("切换日内保存保护失败：" + error.Message);
        }
    }
}
