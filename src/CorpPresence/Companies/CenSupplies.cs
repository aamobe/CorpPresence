using System;

namespace CorpPresence;

internal static class CenSupplies
{
    internal const string BatteryOrder = "@cen_charge24";
    private const string Scrap = "scrap_metal";
    private const string Glass = "empty_beer_bottle";
    internal const string Pump = "cen_pump_pack";
    internal const string Classifier = "@" + PowderClassifier.Key;
    internal const string LubricantOrder = "@mechanical_lubricant";
    internal const string FeederOrder = "@cen_feeder";
    internal const string ScrewdriverOrder = "screwdriver";
    internal const string FilledTestJug = "@cen_test_water", EmptyTestJug = "@cen_test_receiver";
    internal static readonly CatalogEntry[] All =
    {
        Supply("glass", 30, "workshop.cen.glass", "玻璃筐 · 3 个空啤酒瓶", "Glass basket · 3 empty beer bottles", Glass, Glass, Glass),
        Supply("metal", 45, "workshop.cen.metal", "机修筐 · 3 件废金属", "Mechanic’s basket · 3 scrap metal", Scrap, Scrap, Scrap),
        Supply("salvage", 55, "workshop.cen.salvage", "拆旧筐 · 废金属、电子残料、旧炉衬各 1", "Salvage basket · 1 scrap, 1 electronic salvage, 1 spent lining", Scrap, "@" + WorkshopMaterials.Electronics, "@" + WorkshopMaterials.Lining),
        Supply("@" + PowderBox.Key, 20, "workshop.cen.emptyBox", "空接粉盒", "Empty powder box"),
        Supply(BatteryOrder, 16, "workshop.cen.battery", "电池 · 24 电", "Battery · 24 charge"),
        Supply(Pump, 65, "workshop.cen.pump", "旧泵拆料包 · 2 件电子残料、1 件废金属", "Pump pack · 2 electronic salvage, 1 scrap metal", "@" + WorkshopMaterials.Electronics, "@" + WorkshopMaterials.Electronics, Scrap),
        Supply(Classifier, 220, "workshop.cen.classifier", "分级机（含通量筛）", "Powder classifier with throughput screen"),
        Supply(LubricantOrder, 8, "workshop.industrial.lubricant.name", "机修润滑料", "Mechanical Lubricant"),
        Supply(FeederOrder, 220, "workshop.industrial.cenFeeder.name", "阿岑的旧给料机", "Cen's Old Feeder"),
        Supply(ScrewdriverOrder, 25, "workshop.industrial.screwdriver.name", "螺丝刀", "Screwdriver"),
#if LOWER_FOUNDRY_PREVIEW
        Supply(FilledTestJug, 14, null, "试水桶（已装清水）", "Test jug (clean water)"),
        Supply(EmptyTestJug, 10, null, "空接液桶", "Empty receiving jug")
#endif
    };

    private static CatalogEntry Supply(string id, int price, string key, string zh, string en, params string[] contents) =>
        new() { Id = id, MinTier = 0, FixedBaseValue = price, FixedListValue = price, IgnoreOrderRate = true, NoQuantityQuota = true,
            LabelKey = key, Label = zh, LabelEn = en, Contents = contents.Length == 0 ? null : contents,
            Factory = id switch
            {
                BatteryOrder => _ => MakeBattery(),
#if LOWER_FOUNDRY_PREVIEW
                FilledTestJug => _ => MakeTestJug(full: true),
                EmptyTestJug => _ => MakeTestJug(full: false),
#endif
                _ => null
            } };

#if LOWER_FOUNDRY_PREVIEW
    private static GameItem MakeTestJug(bool full)
    {
        var jug = ItemRegistry.Create("water_jug");
        if (jug == null) return null;
        bool ready = false;
        try
        {
            GeneralHelper.SetItemOwned(jug);
            if (!AlcoholPreparationStation.IsWaterContainer(jug)) return null;
            if (full) WaterHelper.FillWithPureWater(jug);
            var parts = WaterHelper.GetLiquidParts(jug);
            if (!full) AlcoholPreparationStation.WriteParts(jug, parts, new int[parts.Length]);
            int water = Liquid.Liquids.FindIndex(liquid => liquid.identifier == "water");
            ready = full ? water >= 0 && parts[water] >= 160_000 : WaterHelper.GetFreeCapacity(jug) >= 160_000;
            return ready ? jug : null;
        }
        finally { if (!ready) jug.Destroy(); }
    }
#endif

    internal static CatalogEntry Kit(string choice) =>
        choice is "glass" or "metal" or "salvage" ? Array.Find(All, e => e.Id == choice) : null;

#if LOWER_FOUNDRY_PREVIEW
    internal static readonly CatalogEntry FoundryKit = new()
    {
        Id = WorkshopState.FoundryKit,
        Label = "锻造开工筐", LabelEn = "Foundry Starter Crate",
        Contents = new[] { Scrap, Scrap, Glass, ScrewdriverOrder, BatteryOrder, BatteryOrder }
    };
#endif

    internal static GameItem MakeBattery()
    {
        GameItem item = ItemRegistry.Create("energy_credit");
        if (item == null) return null;
        try
        {
            PowerHelper.SetPowerSourceAt(item, 24);
            if (item.GetTagReadonly("power_source_item_energy")?.GetInt() == 24 && PowerHelper.CanDrawPowerSource(item, 24))
                return item;
        }
        catch { item.Destroy(); throw; }
        item.Destroy();
        return null;
    }
}
