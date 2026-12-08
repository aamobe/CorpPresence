namespace CorpPresence;

internal static class FoundryLayup
{
    internal enum Kind { Plain, ThreeLayer, Pattern, Unknown }
    internal const string Tag = "CORP_FOUNDRY_LAYUP";
    private const string ThreeCode = "1|three";
    private const string PatternCode = "1|pattern";

    internal static bool Unlocked(Kind kind)
    {
        var root = CorpState.Current;
        if (!FoundryPreview.Enabled || !LowerMachinist.StarterUnlocked(root)) return false;
        return kind switch
        {
            Kind.Plain => true,
            Kind.ThreeLayer => LowerFoundry.UpperUnlocked(root),
            Kind.Pattern => LowerFoundry.UpperUnlocked(root) && WaterStationRepair.EngineeringCleared(root),
            _ => false
        };
    }

    // Decode the marker independently of the material record so raw stock readers can reject unsupported data.
    internal static Kind StoredKind(GameItem item)
    {
        var tag = item?.GetTagReadonly(Tag);
        if (tag == null || !tag.IsEnabled()) return Kind.Plain;
        if (item.identifier is not ("corp_presence_" + LowerFoundry.HandTool or "corp_presence_" + LowerFoundry.Insert))
            return Kind.Unknown;
        return tag.GetString() switch { ThreeCode => Kind.ThreeLayer, PatternCode => Kind.Pattern, _ => Kind.Unknown };
    }

    private static bool HasLayers(RodCondition stock) => stock is { Jacket.Material.PowderPoints: >= 1,
        CoreMaterial.PowderPoints: >= 15, Material.PowderPoints: <= 100 };

    internal static Kind Read(GameItem item)
    {
        var kind = StoredKind(item);
        return kind is Kind.ThreeLayer or Kind.Pattern && !HasLayers(RodCondition.Read(item)) ? Kind.Unknown : kind;
    }

    internal static RodMaterial[] Layers(GameItem item)
    {
        var kind = StoredKind(item);
        if (kind is not (Kind.ThreeLayer or Kind.Pattern) || RodCondition.Read(item) is not { } stock || !HasLayers(stock))
            return null;
        var core = stock.CoreMaterial;
        var jacket = stock.Jacket.Material;
        var face = AlloyForms.TakePercent(jacket, 50);
        var otherFace = jacket.TakeAway(face);
        if (kind == Kind.ThreeLayer) return new[] { face, core, otherFace };
        var first = AlloyForms.TakePercent(core, 50);
        return new[] { first, face, core.TakeAway(first), otherFace };
    }

    internal static bool AcceptStrip(GameItem item) => item?.identifier == "corp_presence_" + RodMaterial.Strip
        && item.unitCount == 1 && GeneralHelper.IsItemOwned(item) && !StorePlacement.Destroyed(item)
        && StoredKind(item) == Kind.Plain && RodCondition.Read(item) is { Jacket: null, Material.PowderPoints: >= 1 and <= 85 };

    internal static RodCondition Preview(Kind kind, GameItem core, GameItem strip)
    {
        if (kind is not (Kind.ThreeLayer or Kind.Pattern) || !LowerFoundry.AcceptStock(core)
            || StoredKind(core) != Kind.Plain || !AcceptStrip(strip)) return null;
        var body = RodCondition.Read(core);
        var facing = RodCondition.Read(strip);
        return body.Material.PowderPoints + facing.Material.PowderPoints <= 100
            ? RodCondition.WithJacket(body, new(facing.Material, facing.Assay, facing.Process)) : null;
    }

    internal static MineralStop Form(Kind kind, GameSlotInventory coreSlot, GameSlotInventory stripSlot,
        GameSlotInventory power, GameGridInventory output, string product)
    {
        if (!Unlocked(kind)) return MineralStop.Locked;
        if (kind == Kind.Plain) return LowerFoundry.Form(coreSlot, power, output, product);
        var core = coreSlot.childItem;
        var strip = stripSlot.childItem;
        if (product is not (LowerFoundry.HandTool or LowerFoundry.Insert) || Preview(kind, core, strip) is not { } stock)
            return MineralStop.Insufficient;
        if (!WorkshopCycle.CanDrawPower(power, LowerFoundry.FormCharge)) return MineralStop.NoPower;
        string id = "corp_presence_" + product;
        if (!MachineAppearance.CanFit(output, id, separateUnit: true)) return MineralStop.Full;
        var session = StoreSession.Capture();
        var cell = power.childItem;
        var item = DirectoryMaster.Item(id, isOwned: true);
        if (item == null) return MineralStop.Insufficient;
        int batches = product == LowerFoundry.Insert ? LowerFoundry.RatedBatches(stock) : 0;
        bool committed = false;
        try
        {
            stock.WriteFormed(item);
            item.ModifyTag(Tag, tag => tag.Enable().SetString(kind == Kind.ThreeLayer ? ThreeCode : PatternCode), skipValidate: true);
            if (batches > 0) LowerFoundry.SetRemaining(item, batches);
            if (!ProductionOutput.TryAddSeparate(output, item)) return MineralStop.Full;
            bool Current() => session.IsCurrent && Unlocked(kind) && power.childItem == cell
                && LowerFoundry.InSlot(coreSlot, core) && LowerFoundry.InSlot(stripSlot, strip) && Preview(kind, core, strip) == stock
                && item.identifier == id && LowerFoundry.InOutput(output, item) && RodCondition.Read(item) == stock && Read(item) == kind
                && (batches == 0 || LowerFoundry.Remaining(item) == batches);
            if (!Current()) return MineralStop.Locked;
            if (!WorkshopCycle.DrawForCurrentStock(power, LowerFoundry.FormCharge, Current)) return MineralStop.NoPower;
            core.unitCount = 0;
            strip.unitCount = 0;
            committed = true;
            HookGuard.Run("层状锻件芯料出库", () => IndustrialWorkbench.Discard(core));
            HookGuard.Run("层状锻件板带出库", () => IndustrialWorkbench.Discard(strip));
            return MineralStop.Ready;
        }
        finally
        {
            if (!committed) HookGuard.Run("撤回未结算层状锻件", () => IndustrialWorkbench.Discard(item));
        }
    }
}
