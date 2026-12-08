using System;
using System.Collections.Generic;
using System.Linq;

namespace CorpPresence;

internal static class LowerFoundry
{
    internal const string HandTool = RodMaterial.UtilityKnife;
    internal const string Insert = RodMaterial.CuttingInsert;
    internal const string FrameForm = "form_pump_frame", ContactForm = "press_pump_contact";
    private const string RemainingTag = "CORP_FOUNDRY_CUTS_REMAINING";
    internal const int FormCharge = 6;
    internal static readonly string[] MiddleRecipes = { RodMaterial.Strip, RodMaterial.ReturnGuide,
        RodMaterial.WireBlank, RodMaterial.IndustrialCoil, RodMaterial.PorousBlank, RodMaterial.FeedSleeve, SleeveOiling.Recipe };
    internal static readonly string[] UpperRecipes = { FrameForm, ContactForm, IndustrialPump.Key,
        RodMaterial.FilterBasket, RodMaterial.PressureShell, RodMaterial.AxialLead, CoreCalibration.Key, FoldedFactory.Key,
        PhaseRecoveryStation.Winch, PhaseRecoveryStation.Drive, PhaseRecoveryStation.Key, JointWaterWork.Kit,
        RodCladding.Thin, RodCladding.Thick, InsertRefacing.Key, RodMaterial.CastingDie, RodMaterial.ClassifierSupport };

    internal static bool MiddleUnlocked(WorkshopState workshop) =>
        workshop is { FoundryStarterDelivered: true, FoundryShaftSampleId: > 0 };

    internal static bool UpperUnlocked(CorpState root) => MeridianIndustrial.Referred(root)
        && root.Workshop.FoundryServiceDay <= StoreStation.GetDayCounter();

    internal static bool AcceptShaftSample(GameItem item) => MachineService.IsStockPart(item, RodMaterial.FeedShaft)
        && QualifiesShaftSample(RodCondition.Read(item));

    internal static bool QualifiesShaftSample(RodCondition stock) =>
        stock is { Material.PowderPoints: >= 18 and <= 100, Core: { Load: >= 50, Brittleness: <= 10 },
            Surface.Wear: >= 40 };

    internal static MineralStop QualifyMiddle(GameSlotInventory source, GameSlotInventory mount)
    {
        var workshop = CorpState.Current?.Workshop;
        if (workshop is not { FoundryStarterDelivered: true } || !StoreSession.Capture().IsCurrent
            || StoreSession.CompanyProgressPaused || !SaveSlot.CanWrite("CorpPresence")) return MineralStop.Locked;
        if (MiddleUnlocked(workshop)) return MineralStop.Ready;
        var shaft = source.childItem;
        var insert = mount.childItem;
        if (!InSlot(source, shaft) || !AcceptShaftSample(shaft) || !InSlot(mount, insert)) return MineralStop.Insufficient;
        int remaining = Remaining(insert);
        if (remaining == 0 || remaining == RatedBatches(RodCondition.Read(insert))) return MineralStop.Insufficient;
        int sample = shaft.GetUniqueID();
        if (sample <= 0) return MineralStop.Insufficient;
        workshop.FoundryShaftSampleId = sample;
        return MineralStop.Ready;
    }

    internal static int RatedBatches(RodCondition stock)
    {
        int core = (stock.Traits & RodTrait.Fatigue) != 0 ? 12 : 8;
        if (stock.Jacket is not { Material.PowderPoints: >= 6 } jacket
            || stock.Surface is not { Wear: >= 60, Brittleness: <= 12 }) return core;
        return core + (jacket.Material.PowderPoints >= 15 ? 4 : 2);
    }

    internal static bool AcceptStock(GameItem item) => item?.unitCount == 1 && GeneralHelper.IsItemOwned(item)
        && !StorePlacement.Destroyed(item) && (RodMaterial.IsRod(item.identifier) || RodMaterial.IsShortRod(item.identifier))
        && FoundryLayup.Read(item) == FoundryLayup.Kind.Plain
        && RodCondition.Read(item) is { Jacket: null, Material.PowderPoints: >= 15 and <= 100 };

    internal static bool AcceptFormStock(GameItem item) => AcceptStock(item) || RodCladding.Learned
        && item?.unitCount == 1 && GeneralHelper.IsItemOwned(item) && !StorePlacement.Destroyed(item)
        && (RodMaterial.IsRod(item.identifier) || RodMaterial.IsShortRod(item.identifier))
        && FoundryLayup.Read(item) == FoundryLayup.Kind.Plain
        && RodCondition.Read(item) is { Jacket.Material.PowderPoints: >= 4, CoreMaterial.PowderPoints: >= 15,
            Material.PowderPoints: <= 100 };

    internal static bool AcceptInsert(GameItem item) => item?.identifier == "corp_presence_" + Insert
        && item.unitCount == 1 && GeneralHelper.IsItemOwned(item) && !StorePlacement.Destroyed(item)
        && RodCondition.Read(item) is { Material.PowderPoints: >= 15 and <= 100, CoreMaterial.PowderPoints: >= 15 }
        && FoundryLayup.Read(item) != FoundryLayup.Kind.Unknown;

    internal static int Remaining(GameItem item)
    {
        if (!AcceptInsert(item)) return 0;
        if (item.GetTagReadonly(RemainingTag) is not { } tag || !tag.IsEnabled()) return 0;
        int batches = tag.GetInt();
        return batches > 0 && batches <= RatedBatches(RodCondition.Read(item)) ? batches : 0;
    }

    internal static bool ExhaustedInsert(GameItem item) => AcceptInsert(item)
        && item.GetTagReadonly(RemainingTag) is { } tag && tag.IsEnabled() && tag.GetInt() == 0;

    internal static bool ExhaustedComposite(GameItem item) => ExhaustedInsert(item) && RodJacket.Read(item) != null;

    internal static MineralStop Form(GameSlotInventory source, GameSlotInventory power, GameGridInventory output, string product)
    {
        var input = source.childItem;
        if (product is not (HandTool or Insert) || !AcceptFormStock(input)) return MineralStop.Insufficient;
        if (!WorkshopCycle.CanDrawPower(power, FormCharge)) return MineralStop.NoPower;
        string id = "corp_presence_" + product;
        if (!MachineAppearance.CanFit(output, id, separateUnit: true)) return MineralStop.Full;
        var stock = RodCondition.Read(input);
        var item = DirectoryMaster.Item(id, isOwned: true);
        if (item == null) return MineralStop.Insufficient;
        bool committed = false;
        var session = StoreSession.Capture();
        var cell = power.childItem;
        try
        {
            stock.WriteFormed(item);
            int batches = product == Insert ? RatedBatches(stock) : 0;
            if (batches > 0) SetRemaining(item, batches);
            if (!ProductionOutput.TryAddSeparate(output, item)) return MineralStop.Full;
            bool Current() => session.IsCurrent
                && InSlot(source, input) && AcceptFormStock(input) && RodCondition.Read(input) == stock
                && power.childItem == cell && InOutput(output, item) && item.identifier == id
                && FoundryLayup.StoredKind(item) == FoundryLayup.Kind.Plain && RodCondition.Read(item) == stock
                && (batches == 0 || Remaining(item) == batches);
            if (!Current()) return MineralStop.Locked;
            if (!WorkshopCycle.DrawForCurrentStock(power, FormCharge, Current)) return MineralStop.NoPower;
            input.unitCount = 0;
            committed = true;
            HookGuard.Run("锻造用料出库", () => IndustrialWorkbench.Discard(input));
            return MineralStop.Ready;
        }
        finally
        {
            if (!committed) HookGuard.Run("撤回未结算锻件", () => IndustrialWorkbench.Discard(item));
        }
    }

    internal static RodCondition[] Segments(RodCondition stock, FoundryLayup.Kind kind = FoundryLayup.Kind.Plain)
    {
        if (stock is not { Jacket: null, Material.PowderPoints: >= 15 and <= 100 } || kind == FoundryLayup.Kind.Unknown) return null;
        var (firstShare, secondShare) = kind switch
        {
            FoundryLayup.Kind.ThreeLayer => (40, 40),
            FoundryLayup.Kind.Pattern => (60, 20),
            _ => (50, 30)
        };
        var first = AlloyForms.TakePercent(stock.Material, firstShare);
        var rest = stock.Material.TakeAway(first);
        // Use the remaining components for subsequent cuts. The last segment is the exact remainder.
        int secondMass = (int)(stock.Material.PowderPoints * 2) * secondShare / 100;
        var parts = WaterHelper.SplitProportionally(rest.Parts(), secondMass);
        var second = new RodMaterial(parts[0], parts[1], parts[2], parts[3], parts[4]);
        return new[] { stock with { Material = first }, stock with { Material = second },
            stock with { Material = rest.TakeAway(second) } };
    }

    internal static MineralStop CutStatus(GameSlotInventory source, GameSlotInventory insertSlot, GameGridInventory output)
    {
        if (Remaining(insertSlot.childItem) == 0) return MineralStop.Locked;
        if (!AcceptStock(source.childItem) || !RodMaterial.IsRod(source.childItem.identifier)) return MineralStop.Insufficient;
        return MachineAppearance.CanFit(output, "corp_presence_" + RodMaterial.ShortRod, 3, separateUnit: true)
            ? MineralStop.Ready : MineralStop.Full;
    }

    internal static MineralStop Cut(GameSlotInventory source, GameSlotInventory insertSlot, GameGridInventory output)
    {
        var status = CutStatus(source, insertSlot, output);
        if (status != MineralStop.Ready) return status;
        var input = source.childItem;
        var insert = insertSlot.childItem;
        var stock = RodCondition.Read(input);
        var toolStock = RodCondition.Read(insert);
        int batches = Remaining(insert);
        var kind = FoundryLayup.Read(insert);
        var segments = Segments(stock, kind);
        var session = StoreSession.Capture();
        var items = new List<GameItem>(segments.Length);
        bool committed = false;
        try
        {
            foreach (var segment in segments)
            {
                var item = DirectoryMaster.Item("corp_presence_" + RodMaterial.ShortRod, isOwned: true);
                if (item == null) return MineralStop.Insufficient;
                items.Add(item);
                segment.WriteFormed(item);
            }
            if (!ProductionOutput.TryAddSeparateBatch(output, items)) return MineralStop.Full;
            if (!session.IsCurrent || !InSlot(source, input) || !AcceptStock(input) || RodCondition.Read(input) != stock
                || !InSlot(insertSlot, insert) || Remaining(insert) != batches || RodCondition.Read(insert) != toolStock
                || FoundryLayup.Read(insert) != kind
                || items.Where((item, i) => !InOutput(output, item) || item.identifier != "corp_presence_" + RodMaterial.ShortRod
                    || RodCondition.Read(item) != segments[i]).Any())
                return MineralStop.Locked;
            SetRemaining(insert, batches - 1);
            input.unitCount = 0;
            committed = true;
            HookGuard.Run("精裁用料出库", () => IndustrialWorkbench.Discard(input));
            return MineralStop.Ready;
        }
        finally
        {
            if (!committed)
                foreach (var item in items) HookGuard.Run("撤回未结算裁料", () => IndustrialWorkbench.Discard(item));
        }
    }

    internal static void SetRemaining(GameItem item, int batches)
    {
        item.ModifyTag(RemainingTag, tag => tag.Enable().SetInt(batches), skipValidate: true);
        // New products sync on grid insertion. Installed and refaced inserts stay in their slot.
        if (item.parentInventory != null) item.SyncModifiedState();
    }

    internal static bool InSlot(GameSlotInventory slot, GameItem item) => item != null && slot.childItem == item && item.parentInventory == slot;
    internal static bool InOutput(GameGridInventory output, GameItem item) => item.parentInventory == output
        && output.childItems.Contains(item) && item.unitCount == 1 && GeneralHelper.IsItemOwned(item) && !StorePlacement.Destroyed(item);
}
