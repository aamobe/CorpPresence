using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace CorpPresence;

// Single-item process sockets retain their native type and their saved position.
// Append the reserve to the panel row after the original storage graph is complete.
internal static class ProductionStaging
{
    private sealed record Dock(MachineryPanel Panel, GameSlotInventory Slot);
    private sealed record Bays(GameGridInventory Stock, List<Dock> Docks, GameGridInventory Finished);
    private static readonly ConditionalWeakTable<GameItem, Bays> Machines = new();

    internal static void Attach(GameItem machine, string key)
    {
        if (key is not ("forge_furnace" or "forge_anvil" or "isomer_reactor" or "crafting_station"
            or "mineral_growth_station" or "sintering_station" or "powder_sieve" or "industrial_pump"
            or "phase_recovery_station" or "rat_wheel_generator" or "core_calibration_bench" or "mineral_crusher" or "cen_feeder" or "powder_classifier"
            or "perfume_oil_extractor" or "seafood_sealer")) return;
        if (Machines.TryGetValue(machine, out _) || machine.contentWindow?.childElement is not MachineryPanelRow row) return;
        var docks = new List<Dock>();
        foreach (var panel in row.Panels)
        {
            if (panel.role is not ("input" or "water" or "liquid" or "tank" or "secondary" or "solid" or "part"
                or "silica" or "service_kit" or "rat_charge_1" or "rat_charge_2" or "alloy" or "extra" or "receiver" or "plastic" or "foundry_oil" or "foundry_assembly_mate"
                or "foundry_layup_strip" or "foundry_terminal_core" or "foundry_terminal_drive")) continue;
            var storage = new List<GraphNodeStorage>();
            panel.CollectStorage(storage);
            foreach (var slot in storage.OfType<GameSlotInventory>()) docks.Add(new Dock(panel, slot));
        }
        if (docks.Count == 0) return;
        var stock = new GameGridInventory(ProductionTraySize.Width, ProductionTraySize.Height);
        stock.mayInventoryAddItemFunc = (item, _) => item != machine && GeneralHelper.IsItemOwned(item)
            && docks.Any(d => Accepts(d, item));
        var fill = new MachineryButton(L.K("production.automation.load", "补入工位", "Load sockets"));
        fill.SetCallback(() => WorkshopCycle.Run(machine, () => Fill(machine)));
        row.Add(MachineHelper.Panel(L.K("production.automation.reserve", "备料区", "Feed reserve"), MachineryStack.Vertical(stock, fill), "corp_feed_reserve"));
        GameGridInventory finished = null;
        if (docks.Any(d => IsReceivingDock(d.Panel.role)))
        {
            finished = new GameGridInventory(ProductionTraySize.Width, ProductionTraySize.Height) { mayInventoryAddItemFunc = (_, _) => false };
            row.Add(MachineHelper.Panel(L.K("production.sintering.output", "出料", "Output"), finished, "corp_finished_receivers"));
        }
        Machines.Add(machine, new Bays(stock, docks, finished));
        var cycle = machine.onCycleEndSlotItemFunc;
        if (cycle != null) machine.onCycleEndSlotItemFunc = (item, inventory, marker) =>
        {
            WorkshopCycle.Run(machine, () => Fill(machine));
            cycle(item, inventory, marker);
        };
    }

    private static bool IsReceivingDock(string role) => role is "receiver" or "rat_charge_1" or "rat_charge_2";

    private static bool Finished(string role, GameItem item)
    {
        if (!IsReceivingDock(role) || item == null || !GeneralHelper.IsItemOwned(item)) return false;
        if (role != "receiver")
            return item.GetTagReadonly("power_source_item_max_energy").GetInt() > 0 &&
                item.GetTagReadonly("power_source_item_energy").GetInt() >= item.GetTagReadonly("power_source_item_max_energy").GetInt();
        if (PowderBox.IsOwnedBox(item)) return PowderBox.Read(item, stackalloc int[PowderBox.ComponentCount]) >= PowderColor.Capacity;
        return item.IsTag("LIQUID_CONTAINER_TAG") && WaterHelper.GetFreeCapacity(item) == 0;
    }

    private static bool Accepts(Dock dock, GameItem item) => !dock.Panel.isHidden
        && dock.Slot.mayInventoryAddItemFunc?.Invoke(item, dock.Slot) == true;

    internal static void Fill(GameItem machine)
    {
        if (!Machines.TryGetValue(machine, out var bays) || !ShopInventory.Contains(machine)
            || !GeneralHelper.IsItemOwned(machine) || StoreSession.CompanyProgressPaused || !SaveSlot.CanWrite("CorpPresence")) return;
        var session = StoreSession.Capture();
        foreach (var dock in bays.Docks)
        {
            if (!session.IsCurrent || !ShopInventory.Contains(machine)) return;
            if (bays.Finished != null && Finished(dock.Panel.role, dock.Slot.childItem)
                && dock.Slot.childItem.MayRemove() && dock.Slot.childItem.MaxNumRemove() >= dock.Slot.childItem.unitCount)
                ProductionOutput.TryAdd(bays.Finished, dock.Slot.childItem, manufactured: false);
            if (!session.IsCurrent || dock.Slot.childItem != null) continue;
            var next = bays.Stock.childItems.FirstOrDefault(item => item != null && item.parentInventory == bays.Stock && Accepts(dock, item));
            if (next != null && GraphUtils.CanAccept(dock.Slot, next)) GraphUtils.TryAcceptAll(dock.Slot, next);
        }
    }
}
