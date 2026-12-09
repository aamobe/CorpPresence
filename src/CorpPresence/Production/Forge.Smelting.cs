using System;
using System.Linq;
namespace CorpPresence;
internal static partial class Forge
{
    internal static void FinishFurnaceNight(GameItem machine, GameSlotInventory battery, GameGridInventory modules,
        GameInventory input, GameInventory output) => WorkshopCycle.Run(machine, () => HookGuard.Run("精锻熔炉过夜", () =>
    {
        machine.ModifyTag("MACHINERY_DRAWN_POWER_BASE", t => t.Enable().SetInt(FurnacePower));
        ModuleHelper.ComputeModuleEffect(modules.childItems.ToList(), machine);
        ModuleHelper.ApplyBasicModuleEffect(modules, null, machine);
        long speed = Math.Max(0, machine.GetTagReadonly("CURRENT_PROCESSING_SPEED_TAG").GetInt());
        long accumulated = speed + Math.Max(0, machine.GetTagReadonly(CarryTag).GetInt());
        long available = input.childItems.Where(item => IsGoodIngot(item) && GeneralHelper.IsItemOwned(item))
            .Sum(i => (long)Math.Max(0, i.unitCount));
        int limit = (int)Math.Min(accumulated / SpeedScale, available);
        if (limit == 0) return;
        int charge = MachineryHelper.GetMachinePowerUsage(machine);
        int made = SmeltBillets(input, output, limit, (ingot, billet) => WorkshopCycle.DrawForCurrentStock(battery, charge,
            () => IngotReady(input, ingot) && billet.parentInventory == output && output.childItems.Contains(billet)
                && billet.unitCount == 1 && MachineryHelper.GetMachinePowerUsage(machine) == charge));
        int carry = made == limit ? (int)Math.Min(99L, accumulated - (long)made * SpeedScale) : 0;
        machine.ModifyTag(CarryTag, t => t.Enable().SetInt(carry));
        if (made > 0) MachineHelper.OnMachineActioned(machine, modules);
    }));

    private static bool IngotReady(GameInventory input, GameItem ingot) => ingot.parentInventory == input
        && input.childItems.Contains(ingot) && ingot.unitCount > 0 && GeneralHelper.IsItemOwned(ingot) && IsGoodIngot(ingot);

    private static int SmeltBillets(GameInventory input, GameInventory output, int limit, Func<GameItem, GameItem, bool> drawPower)
    {
        int made = 0;
        foreach (var ingot in input.childItems.Where(IsGoodIngot).ToArray())
        {
            while (made < limit && IngotReady(input, ingot))
            {
                var billet = Goods.Make("forged_billet");
                if (billet == null) return made;
                bool committed = false;
                try
                {
                    GeneralHelper.SetItemOwned(billet);
                    if (!ProductionOutput.TryAddSeparate(output, billet) || !IngotReady(input, ingot)
                        || (made == 0 && !drawPower(ingot, billet))) return made;
                    ingot.unitCount--;
                    committed = true;
                    made++;
                    RefreshSpent(ingot);
                }
                finally { if (!committed) billet.Destroy(); }
            }
        }
        return made;
    }

    private static void RefreshSpent(GameItem item) => HookGuard.Run("钢胚加工原料刷新", () =>
    {
        if (item.unitCount == 0) item.Destroy();
        else item.SetUnitCount(item.unitCount);
    });
}
