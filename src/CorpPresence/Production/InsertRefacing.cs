using System.Collections.Generic;

namespace CorpPresence;

internal static class InsertRefacing
{
    internal const string Key = "reface_sizing_insert";

    private sealed record Work(GameSlotInventory InsertSlot, GameSlotInventory StripSlot, GameItem Insert,
        GameItem Strip, RodCondition Worn, RodCondition StripStock, RodCondition Renewed, RodCondition[] Returns);

    internal static bool Accept(GameItem item) => FoundryPreview.Enabled && (LowerFoundry.ExhaustedComposite(item)
        || item?.identifier == "corp_presence_" + RodMaterial.Strip && item.unitCount == 1
            && GeneralHelper.IsItemOwned(item) && !StorePlacement.Destroyed(item)
            && RodCondition.Read(item) is { Jacket: null, Material.PowderPoints: > 0 and <= PowderColor.Capacity });

    private static Work Plan(GameSlotInventory[] slots)
    {
        GameSlotInventory insertSlot = null, stripSlot = null;
        foreach (var slot in slots)
        {
            var item = slot.childItem;
            if (!Accept(item) || !LowerFoundry.InSlot(slot, item)) continue;
            if (item.identifier == "corp_presence_" + RodMaterial.Strip) stripSlot ??= slot;
            else insertSlot ??= slot;
        }
        if (insertSlot == null || stripSlot == null) return null;
        var insert = insertSlot.childItem;
        var strip = stripSlot.childItem;
        var worn = RodCondition.Read(insert);
        var stripStock = RodCondition.Read(strip);
        var old = worn.Jacket;
        if (stripStock.Material.PowderPoints < old.Material.PowderPoints) return null;

        int halfPoints = (int)(old.Material.PowderPoints * 2);
        var parts = WaterHelper.SplitProportionally(stripStock.Material.Parts(), halfPoints);
        var face = new RodMaterial(parts[0], parts[1], parts[2], parts[3], parts[4]);
        var core = RodCondition.Evaluate(worn.CoreMaterial, worn.Process, worn.Assay);
        var renewed = RodCondition.WithJacket(core, new(face, stripStock.Assay, stripStock.Process));
        var recovered = RodCondition.Evaluate(old.Material, old.Process, old.Assay);
        var excess = stripStock.Material.TakeAway(face);
        var returns = excess.PowderPoints == 0 ? new[] { recovered }
            : new[] { recovered, stripStock with { Material = excess } };
        return new(insertSlot, stripSlot, insert, strip, worn, stripStock, renewed, returns);
    }

    private static bool Fits(Work work, GameGridInventory output) => output != null
        && MachineAppearance.CanFit(output, "corp_presence_" + RodMaterial.Offcut, work.Returns.Length, separateUnit: true);

    internal static string Status(GameSlotInventory[] slots, GameGridInventory output)
    {
        var work = Plan(slots);
        if (work == null)
            return L.T("主料放用尽的复合裁料刃件，辅料放重量足以更换原套的板带。",
                "Load a spent composite insert and a rolled strip weighing at least as much as its jacket.");
        string preview = string.Format(L.T("换套后 {0} 批 · 原芯保留 · 退回 {1:0.#} 点旧套、{2:0.#} 点板带余料",
            "{0} batches after refacing · original core retained · returns {1:0.#} points of old jacket and {2:0.#} points of spare strip"),
            LowerFoundry.RatedBatches(work.Renewed), work.Returns[0].Material.PowderPoints,
            work.Returns.Length == 2 ? work.Returns[1].Material.PowderPoints : 0);
        return Fits(work, output) ? preview : preview + "\n" + MineralNightReport.Reason(MineralStop.Full);
    }

    internal static void Craft(GameSlotInventory[] slots, GameGridInventory output)
    {
        var session = StoreSession.Capture();
        if (!session.IsCurrent || !FoundryPreview.Enabled || !IndustrialWorkbench.Learned(Key)) return;
        var work = Plan(slots);
        if (work == null || !Fits(work, output)) return;
        var layup = FoundryLayup.Read(work.Insert);

        var returned = new List<GameItem>(work.Returns.Length);
        bool committed = false;
        bool writingInsert = false;
        try
        {
            foreach (var stock in work.Returns)
            {
                var item = DirectoryMaster.Item("corp_presence_" + RodMaterial.Offcut, isOwned: true);
                if (item == null) return;
                returned.Add(item);
                stock.WriteFormed(item);
            }
            if (!ProductionOutput.TryAddSeparateBatch(output, returned)) return;
            if (!session.IsCurrent || !IndustrialWorkbench.Learned(Key)
                || !LowerFoundry.InSlot(work.InsertSlot, work.Insert) || !LowerFoundry.ExhaustedComposite(work.Insert)
                || RodCondition.Read(work.Insert) != work.Worn || FoundryLayup.Read(work.Insert) != layup
                || !LowerFoundry.InSlot(work.StripSlot, work.Strip) || !Accept(work.Strip)
                || RodCondition.Read(work.Strip) != work.StripStock) return;
            for (int i = 0; i < returned.Count; i++)
                if (!LowerFoundry.InOutput(output, returned[i]) || returned[i].identifier != "corp_presence_" + RodMaterial.Offcut
                    || RodCondition.Read(returned[i]) != work.Returns[i]) return;

            writingInsert = true;
            work.Renewed.WriteFormed(work.Insert);
            LowerFoundry.SetRemaining(work.Insert, LowerFoundry.RatedBatches(work.Renewed));
            work.Strip.unitCount = 0;
            committed = true;
            HookGuard.Run("换套板带出库", () => IndustrialWorkbench.Discard(work.Strip));
            HookGuard.Run("刷新换套刃件", () => Goods.Relabel(work.Insert, LowerFoundry.Insert));
        }
        finally
        {
            if (!committed)
            {
                if (writingInsert)
                    HookGuard.Run("恢复旧裁料刃件", () =>
                    {
                        work.Worn.WriteFormed(work.Insert);
                        LowerFoundry.SetRemaining(work.Insert, 0);
                    });
                foreach (var item in returned)
                    HookGuard.Run("撤回换套边料", () => IndustrialWorkbench.Discard(item));
            }
        }
    }
}
