using System;
using System.Linq;

namespace CorpPresence;

internal static partial class Forge
{
    internal static bool IsGoodIngot(GameItem item)
    {
        try
        {
            if (item?.identifier != "metal_ingot") return false;
            string grade = IngotPurityHelper.GetPurity(item);
            return grade == IngotPurityHelper.INGOT_PURITY_HIGH || grade == IngotPurityHelper.INGOT_PURITY_VERY_HIGH
                || grade == IngotPurityHelper.INGOT_PURITY_PERFECT;
        }
        catch { return false; }
    }

    private static GameItem FurnaceCoil(GameSlotInventory slot) => slot?.childItem is { } item
        && item.parentInventory == slot && MachineService.IsStockPart(item, RodMaterial.IndustrialCoil) ? item : null;

    internal static int FurnaceCharge(GameItem machine, GameSlotInventory coil) => MachineService.CoilCharge(machine, FurnaceCoil(coil));

    internal static void FinishFurnaceNight(GameItem machine, GameSlotInventory battery, GameGridInventory modules,
        GameInventory input, GameInventory output, GameSlotInventory coil = null) => WorkshopCycle.Run(machine, () => HookGuard.Run("精锻熔炉过夜", () =>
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
        var installed = FurnaceCoil(coil);
        int charge = FurnaceCharge(machine, coil);
        int made = SmeltBillets(input, output, limit, (ingot, billet) => WorkshopCycle.DrawForCurrentStock(battery, charge,
            () => IngotReady(input, ingot) && billet.parentInventory == output && output.childItems.Contains(billet)
                && billet.unitCount == 1 && FurnaceCoil(coil) == installed && FurnaceCharge(machine, coil) == charge));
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
                finally { if (!committed) IndustrialWorkbench.Discard(billet); }
            }
        }
        return made;
    }

    private static GameItem FrameFixture(GameSlotInventory slot) => MachineService.Handbook && slot?.childItem is { } item
        && item.parentInventory == slot && MachineService.IsPrecisionSupport(item) ? item : null;

    internal static int FrameWaterMl(GameSlotInventory fixture) => FrameFixture(fixture) == null ? WaterPerBillet : 75;

    internal static string StrikeFrame(GameInventory input, GameSlotInventory alloy, GameSlotInventory water,
        GameSlotInventory battery, GameInventory output, GameSlotInventory fixture = null)
    {
        var session = StoreSession.Capture();
        string locked = MeridianIndustrial.RecipeError(CorpState.Current);
        if (locked != null || !session.IsCurrent) return locked ?? MeridianIndustrial.Changed;
        bool Owned(GameItem item) => item != null && item.unitCount > 0 && GeneralHelper.IsItemOwned(item);
        var billet = input.childItems.FirstOrDefault(item => Owned(item) && item.identifier == BilletId);
        var powder = alloy.childItem;
        var vessel = water.childItem;
        var cell = battery.childItem;
        var installed = FrameFixture(fixture);
        int waterMl = FrameWaterMl(fixture);
        if (billet == null || !Owned(powder) || powder.identifier != MeridianIndustrial.AlloyId)
            return L.K("workshop.meridian.forgeFeed", "需要 1 块精锻钢胚和 1 包耐磨合金粉。", "Load one forged billet and one packet of wear-resistant alloy powder.");
        string waterKey = Liquid.GetCurrentPartFromId("water");
        int waterBefore = vessel?.GetTagReadonly(waterKey)?.GetInt() ?? 0;
        if (!Owned(vessel) || !vessel.IsTag("LIQUID_CONTAINER_TAG") || vessel.IsTag("WINE_CONTAINER_TAG")
            || waterBefore < waterMl * 1000)
            return L.F("workshop.meridian.forgeWater", "水箱需有 {0} 毫升水。", "The quench tank needs {0} ml of water.", waterMl);
        int waterAfter = waterBefore - waterMl * 1000;
        if (!Owned(cell) || !PowerHelper.CanDrawPowerSource(cell, BilletPower))
            return L.K("workshop.meridian.forgePower", "锻工业框架需要 6 电。", "Forging a frame requires 6 charge.");

        var frame = Goods.Make(IndustrialGoods.Frame);
        if (frame == null) return MeridianIndustrial.Changed;
        bool made = false;
        bool StockCurrent() => session.IsCurrent && billet.parentInventory == input && input.childItems.Contains(billet) && Owned(billet)
            && alloy.childItem == powder && powder.parentInventory == alloy && Owned(powder)
            && water.childItem == vessel && vessel.parentInventory == water && Owned(vessel)
            && vessel.GetTagReadonly(waterKey).GetInt() == waterBefore
            && battery.childItem == cell && FrameFixture(fixture) == installed
            && frame.parentInventory == output && output.childItems.Contains(frame) && frame.unitCount == 1;
        try
        {
            GeneralHelper.SetItemOwned(frame);
            if (!ProductionOutput.TryAddSeparate(output, frame))
                return L.K("production.forge.strike.outputTrayFull", "成品槽放不下了", "The output tray is full");
            if (!WorkshopCycle.DrawForCurrentStock(battery, BilletPower, StockCurrent)) return MeridianIndustrial.Changed;
            vessel.ModifyTag(waterKey, t => t.SetInt(waterAfter), skipValidate: true);
            billet.unitCount--;
            powder.unitCount--;
            made = true;
            RefreshSpent(billet);
            RefreshSpent(powder);
            HookGuard.Run("工业锻造水箱刷新", () => WaterFeatureHelper.OnLiquidChanged(vessel, WaterFeatureHelper.GetWaterFeature(vessel)?.IsExposed() ?? false));
            return null;
        }
        finally { if (!made) IndustrialWorkbench.Discard(frame); }
    }

    private static void RefreshSpent(GameItem item) => HookGuard.Run("工业锻造原料刷新", () =>
    {
        if (item.unitCount == 0) item.Destroy();
        else item.SetUnitCount(item.unitCount);
    });
}
