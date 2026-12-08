using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace CorpPresence;

internal static class FoldedFactory
{
    internal const string Key = "folded_factory";
    private const string AssemblyMaterialTag = "CORP_FOLD_ASSEMBLY_MATERIAL";
    private const string MadeRunTag = "CORP_FOLD_MADE_RUN";
    private const string CycleTag = "CORP_FOLD_NIGHT", ModeTag = "CORP_FOLD_MODE", ReserveTag = "CORP_FOLD_RESERVE";
    private const string ConductiveTag = "CORP_FOLD_HOLD_CONDUCTIVE", PickupTag = "CORP_FOLD_PICKUP", ReportTag = "CORP_FOLD_REPORT";
    private enum Priority { Paused, Glass, Sort }
    private const string PickupGradeTag = "CORP_FOLD_PICKUP_GRADE";
    private enum PickupGrade { All, Conductive, Fatigue, Unknown }
    private sealed record Ports(string Label, Action<List<GameItem>> Process, GameSlotInventory Powder = null,
        GameSlotInventory[] Inputs = null, Func<SinteringRecipes.Recipe> Recipe = null, GameGridInventory Output = null,
        Action Refresh = null, Func<int[]> TrialBlend = null);
    private sealed record Bays(GameSlotInventory Crusher, GameSlotInventory Sieve, GameSlotInventory Furnace,
        GameGridInventory Pickup, GameSlotInventory Fixture, Action Refresh);

    private static readonly ConditionalWeakTable<GameItem, Ports> Machines = new();
    private static readonly ConditionalWeakTable<GameItem, Bays> Controllers = new();
    private static readonly int[] Reserves = { 0, 30, 60, 120 };

    internal static readonly Goods.Def Definition = new()
    {
        Name = "折叠工厂", NameEn = "Folded Factory", Value = 450,
        Company = "mineral", Art = "folded-factory", Fallback = "furnace",
        W = 3, H = 3, Types = new[] { "MACHINE" }, Shell = Build
    };

    internal static RodMaterial AssemblyMaterial(GameItem item) => Goods.IdOf(item) == Key
        && RodMaterial.ReadTag(item, AssemblyMaterialTag) is { PowderPoints: > 0 and <= 3 * PowderColor.Capacity } material ? material : null;

    internal static void WriteAssemblyMaterial(GameItem item, RodMaterial material) => material.Write(item, AssemblyMaterialTag);

    internal static bool AcceptMaterial(GameItem item, string key)
    {
        if (key == MeridianCoreIntake.TimingCore) return CoreCalibration.IsVerified(item, IndustrialCoreKind.Timing);
        if (!MachineService.IsStockPart(item, key)) return false;
        var stock = RodCondition.Read(item);
        if (FoundryPreview.Enabled && stock.Material.PowderPoints > PowderColor.Capacity) return false;
        return key switch
        {
            RodMaterial.PressureShell => IndustrialPump.PressureStock(stock),
            RodMaterial.FeedShaft => (stock.Traits & RodTrait.Fatigue) != 0,
            RodMaterial.IndustrialCoil => true,
            _ => false
        };
    }

    internal static bool IsFoldedPlate(GameItem plate) => PlateRun(plate) is { Length: > 0 } run
        && run == CorpState.Current?.RunId && GeneralHelper.IsItemOwned(plate) && !StorePlacement.Destroyed(plate);

    internal static void PreservePlate(GameItem item)
    {
        if (HasFoldedStamp(item)) item.mayStackItemFunc = null;
    }

    internal static bool HasFoldedStamp(GameItem item) => !string.IsNullOrEmpty(PlateRun(item));

    private static string PlateRun(GameItem item) => IsPlate(item) && item.GetTagReadonly(MadeRunTag) is { } tag
        && tag.IsEnabled() ? tag.GetString() : null;

    private static bool IsPlate(GameItem item) =>
        item?.identifier == "corp_presence_" + CraftingStation.SiliconPlate && item.unitCount == 1;

    internal static void RegisterCrusher(GameItem machine, GameSlotInventory receiver, Action process) =>
        Register(machine, new("矿粉破碎", _ => process(), Powder: receiver));

    internal static void RegisterSieve(GameItem machine, GameSlotInventory inlet, Action process, Action refresh) =>
        Register(machine, new("过夜筛粉", _ => process(), Powder: inlet, Refresh: refresh));

    internal static void RegisterFurnace(GameItem machine, GameSlotInventory[] inputs, Func<SinteringRecipes.Recipe> recipe,
        Func<int[]> trialBlend, GameGridInventory output, Action<List<GameItem>> process) =>
        Register(machine, new("过夜烧结", process, Inputs: inputs, Recipe: recipe, Output: output, TrialBlend: trialBlend));

    private static void Register(GameItem machine, Ports ports)
    {
        Machines.Add(machine, ports);
        machine.onCycleEndSlotItemFunc = (_, _, _) => HookGuard.Run(ports.Label, () =>
        {
            long night = (long)StoreStation.GetDayCounter() + 1;
            if (night > 0 && machine.GetTagReadonly(CycleTag).GetLong() == night) return;
            var bay = machine.parentInventory;
            var controller = bay?.GetParentItem();
            if (controller != null && Controllers.TryGetValue(controller, out var docks)
                && (bay == docks.Crusher || bay == docks.Sieve || bay == docks.Furnace))
            {
                if (!ShopInventory.Contains(controller)) return;
                if (Mode(controller) != Priority.Paused)
                {
                    RunNight(controller, docks);
                    return;
                }
            }
            WorkshopCycle.Run(machine, () =>
            {
                if (night > 0) Stamp(machine, -night);
                ports.Process(null);
            });
        });
    }

    private static bool IsMachine(GameItem item, string key) => item?.identifier == "corp_presence_" + key
        && item.unitCount == 1 && GeneralHelper.IsItemOwned(item) && !StorePlacement.Destroyed(item);

    private static Ports GetPorts(GameItem machine) => machine != null && machine.unitCount == 1
        && GeneralHelper.IsItemOwned(machine) && !StorePlacement.Destroyed(machine)
        && Machines.TryGetValue(machine, out var ports) ? ports : null;

    private static Priority Mode(GameItem factory) => factory.GetTagReadonly(ModeTag).GetInt() switch
    {
        1 => Priority.Glass,
        2 => Priority.Sort,
        _ => Priority.Paused
    };

    private static int Reserve(GameItem factory)
    {
        int value = factory.GetTagReadonly(ReserveTag).GetInt();
        return Array.IndexOf(Reserves, value) < 0 ? 0 : value;
    }

    private static PickupGrade Grade(GameItem factory)
    {
        var tag = factory.GetTagReadonly(PickupGradeTag);
        return tag == null || !tag.IsEnabled() ? PickupGrade.All : tag.GetInt() switch
        {
            0 => PickupGrade.All, 1 => PickupGrade.Conductive, 2 => PickupGrade.Fatigue, _ => PickupGrade.Unknown
        };
    }

    private static bool MatchesPickup(GameItem factory, GameSlotInventory fixture, GameItem product)
    {
        if (!RodMaterial.IsRod(product.identifier) && !RodMaterial.IsShortRod(product.identifier)) return true;
        var grade = Grade(factory);
        if (grade == PickupGrade.All) return true;
        if (product.unitCount != 1 || AlloyForms.FittedPrecisionSupport(fixture) == null || !GeneralHelper.IsItemOwned(product)
            || StorePlacement.Destroyed(product) || RodMaterial.ReadTag(product, RodMaterial.Tag) is not { PowderPoints: <= PowderColor.Capacity }
            || RodCondition.Read(product) is not { } rod) return false;
        return grade switch
        {
            PickupGrade.Conductive => (rod.Labels(rod.Core) & RodLabel.HighConductivity) != 0,
            PickupGrade.Fatigue => (rod.Traits & RodTrait.Fatigue) != 0,
            _ => false
        };
    }

    private static void RunNight(GameItem factory, Bays bays)
    {
        WorkshopCycle.Run(factory, () =>
        {
            var mode = Mode(factory);
            long night = (long)StoreStation.GetDayCounter() + 1;
            if (mode == Priority.Paused || night <= 0 || factory.GetTagReadonly(CycleTag).GetLong() == night
                || !ShopInventory.Contains(factory)) return;
            Stamp(factory, night);
            var session = StoreSession.Capture();
            var crusher = bays.Crusher.childItem;
            var sieve = bays.Sieve.childItem;
            var furnace = bays.Furnace.childItem;
            var crusherPorts = GetPorts(crusher);
            var sievePorts = GetPorts(sieve);
            var furnacePorts = GetPorts(furnace);
            int reserve = Reserve(factory);
            bool hold = factory.GetTagReadonly(ConductiveTag).GetBool();
            int direct = 0, sorted = 0, toKiln = 0, collected = 0;

            bool Present(GameSlotInventory slot, GameItem item) =>
                session.IsCurrent && item != null && ReferenceEquals(slot.childItem, item) && ShopInventory.Contains(factory);

            if (Present(bays.Crusher, crusher)) RunMachine(crusher, crusherPorts, night);
            if (crusherPorts?.Powder?.childItem is { } supply && Present(bays.Crusher, crusher))
            {
                var powder = Classify(supply);
                var silica = Present(bays.Furnace, furnace) ? furnacePorts?.Recipe()?.Ingredients
                    .FirstOrDefault(ingredient => ingredient.Component == PowderComponent.Silica) : null;
                if (mode == Priority.Glass && silica != null && Qualifies(powder, silica))
                    direct = FeedSilica(supply, furnacePorts.Inputs, silica, reserve,
                        () => Present(bays.Crusher, crusher) && Present(bays.Furnace, furnace) && crusherPorts.Powder.childItem == supply);
                else if (!(hold && powder.Branch == PowderComponent.Conductive) && Present(bays.Sieve, sieve)
                    && PowderSieve.AcceptsFactoryFeed(sieve)
                    && sievePorts?.Powder?.childItem is { } inlet)
                {
                    var stock = PowderBox.InspectTransfer(supply, inlet);
                    if (stock != null) sorted = Move(stock, Math.Min(stock.Limit, stock.From.Sum() - reserve));
                }
            }

            if (Present(bays.Sieve, sieve)) RunMachine(sieve, sievePorts, night);
            if (Present(bays.Furnace, furnace) && furnacePorts != null)
            {
                bool FurnacePresent() => Present(bays.Furnace, furnace);
                bool PickupOpen() => FurnacePresent() && Mode(factory) != Priority.Paused && factory.GetTagReadonly(PickupTag).GetBool();
                bool Selected(GameItem product) => MatchesPickup(factory, bays.Fixture, product);
                if (PickupOpen()) collected += Collect(furnacePorts.Output, bays.Pickup, PickupOpen, Selected);
                if (FurnacePresent() && Present(bays.Sieve, sieve) && sievePorts != null && furnacePorts.Recipe() is { } recipe)
                {
                    if (FoundryPreview.Enabled && recipe.Id == SinteringRecipes.TrialRod)
                    {
                        var blend = furnacePorts.TrialBlend();
                        if (blend != null && (!hold || blend[(int)PowderComponent.Conductive] == 0))
                            foreach (var slot in furnacePorts.Inputs)
                            {
                                if (!FurnacePresent() || !Present(bays.Sieve, sieve)) break;
                                toKiln = PowderSieve.StageFactoryBlend(sieve, slot, blend, reserve);
                                if (toKiln != 0) break;
                            }
                        if (toKiln != 0) HookGuard.Run("刷新折叠试配筛分仓", sievePorts.Refresh);
                    }
                    else toKiln = FeedBins(sieve, sievePorts.Refresh, furnacePorts.Inputs, recipe, reserve, hold,
                            () => FurnacePresent() && Present(bays.Sieve, sieve));
                }
                if (FurnacePresent())
                {
                    var delivered = new List<GameItem>();
                    RunMachine(furnace, furnacePorts, night, delivered);
                    if (CorpState.Current?.RunId is { Length: > 0 } run)
                        foreach (var plate in delivered)
                        {
                            if (!FurnacePresent()) break;
                            if (!IsPlate(plate) || !GeneralHelper.IsItemOwned(plate) || StorePlacement.Destroyed(plate)
                                || plate.parentInventory != furnacePorts.Output || !furnacePorts.Output.childItems.Contains(plate)) continue;
                            plate.ModifyTag(MadeRunTag, tag => tag.Enable().SetString(run), skipValidate: true);
                            plate.mayStackItemFunc = null;
                            HookGuard.Run("刷新折叠硅板产地", plate.ValidateShapeState);
                            Goods.Relabel(plate, CraftingStation.SiliconPlate);
                        }
                }
                if (PickupOpen()) collected += Collect(furnacePorts.Output, bays.Pickup, PickupOpen, Selected);
            }
            if (!session.IsCurrent) return;
            string report = FormattableString.Invariant($"{direct}/{sorted}/{toKiln}/{collected}");
            factory.ModifyTag(ReportTag, tag => tag.Enable().SetString(report), skipValidate: true);
            HookGuard.Run("刷新折叠调度实绩", factory.ValidateShapeState);
            bays.Refresh();
        });
    }

    private static void Stamp(GameItem machine, long night)
    {
        machine.ModifyTag(CycleTag, tag => tag.Enable().SetLong(night), skipValidate: true);
        HookGuard.Run("刷新过夜调度记录", machine.ValidateShapeState);
    }

    private static void RunMachine(GameItem machine, Ports ports, long night, List<GameItem> delivered = null)
    {
        if (ports == null) return;
        long last = machine.GetTagReadonly(CycleTag).GetLong();
        if (last == night || last == -night) return;
        Stamp(machine, night);
        HookGuard.Run(ports.Label, () => ports.Process(delivered));
    }

    private static PowderClassification Classify(GameItem box)
    {
        var parts = new int[PowderBox.ComponentCount];
        return PowderBox.IsOwnedBox(box) && PowderBox.Read(box, parts) <= PowderColor.Capacity
            ? PowderClassification.FromParts(parts) : default;
    }

    private static bool Qualifies(PowderClassification powder, SinteringIngredient want) =>
        powder.Branch == want.Component && powder.Grade >= want.MinimumGrade;

    private static int Need(GameSlotInventory[] inputs, SinteringIngredient want)
    {
        int have = 0;
        var parts = new int[PowderBox.ComponentCount];
        foreach (var slot in inputs)
        {
            var box = slot.childItem;
            if (PowderBox.IsOwnedBox(box) && PowderBox.Read(box, parts) <= PowderColor.Capacity
                && Qualifies(PowderClassification.FromParts(parts), want))
                have += parts[(int)want.Component];
        }
        return Math.Max(0, want.Points - have);
    }

    private static int FeedSilica(GameItem supply, GameSlotInventory[] inputs, SinteringIngredient want, int reserve, Func<bool> current)
    {
        int moved = 0;
        int needed = Need(inputs, want);
        foreach (var slot in inputs)
        {
            if (needed == 0 || !current()) break;
            var stock = PowderBox.InspectTransfer(supply, slot.childItem);
            if (stock == null) continue;
            var target = PowderClassification.FromParts(stock.To);
            if (target.Grade != PowderGrade.Empty && !Qualifies(target, want)) continue;
            int available = stock.From.Sum() - reserve;
            if (available <= 0) break;
            int limit = Math.Min(stock.Limit, available);
            if (limit == 0) continue;
            int component = (int)want.Component;
            var goal = want with { Points = stock.To[component] + needed };
            int amount = PowderTransfer.ToGoal(stock.From, stock.To, stock.Capacity, goal, WaterHelper.SplitProportionally);
            if (amount < 0 || amount > limit) amount = limit;
            var plan = stock.Plan(amount);
            if (plan == null || !plan.Qualified(want)) continue;
            int sent = Move(stock, amount);
            if (sent == 0) continue;
            moved += sent;
            needed -= Math.Min(needed, plan.Moved[component]);
        }
        return moved;
    }

    private static int Move(PowderBox.TransferStock stock, int amount)
    {
        if (amount <= 0) return 0;
        try { return PowderBox.Transfer(stock, amount) ? amount : 0; }
        catch (Exception error)
        {
            ModLog.Warn("折叠转料刷新中断：" + error.GetType().Name);
            var expected = stock.Plan(amount);
            var actual = PowderBox.InspectTransfer(stock.Source, stock.Target);
            return expected != null && actual != null && expected.SourceAfter.SequenceEqual(actual.From)
                && expected.TargetAfter.SequenceEqual(actual.To) ? amount : 0;
        }
    }

    private static int FeedBins(GameItem sieve, Action refresh, GameSlotInventory[] inputs,
        SinteringRecipes.Recipe recipe, int reserve, bool hold, Func<bool> current)
    {
        int moved = 0;
        foreach (var want in recipe.Ingredients)
        {
            if (!current()) break;
            if (hold && want.Component == PowderComponent.Conductive) continue;
            int needed = Need(inputs, want);
            foreach (var slot in inputs)
            {
                if (needed == 0 || !current()) break;
                var box = slot.childItem;
                var parts = new int[PowderBox.ComponentCount];
                if (!PowderBox.IsOwnedBox(box) || PowderBox.Read(box, parts) >= PowderColor.Capacity) continue;
                var stock = PowderClassification.FromParts(parts);
                if (stock.Grade != PowderGrade.Empty && !Qualifies(stock, want)) continue;
                int sent = PowderSieve.FeedFactory(sieve, want.Component, box, parts, reserve, needed);
                needed -= sent;
                moved += sent;
            }
        }
        if (moved > 0 && current()) HookGuard.Run("刷新折叠工厂筛分仓", refresh);
        return moved;
    }

    private static int Collect(GameGridInventory source, GameGridInventory target, Func<bool> current, Func<GameItem, bool> selected)
    {
        int moved = 0;
        foreach (var item in source.childItems.ToArray())
        {
            if (!current()) break;
            if (item.parentInventory != source || !item.MayRemove() || item.MaxNumRemove() < item.unitCount || !selected(item)) continue;
            ProductionOutput.TryAddSeparate(target, item, manufactured: false);
            if (item.parentInventory == target && target.childItems.Contains(item)) moved++;
            else if (item.parentInventory == null && !StorePlacement.Destroyed(item))
                ProductionOutput.TryAddSeparate(source, item, manufactured: false);
        }
        return moved;
    }

    private static GameItem Build()
    {
        var crusher = new GameSlotInventory(3, 3) { mayInventoryAddItemFunc = (item, _) =>
            IsMachine(item, MineralCrusher.Key) || IsMachine(item, MineralCrusher.FeederKey) };
        var sieve = new GameSlotInventory(3, 3) { mayInventoryAddItemFunc = (item, _) => IsMachine(item, PowderSieve.Key) };
        var furnace = new GameSlotInventory(3, 3) { mayInventoryAddItemFunc = (item, _) => IsMachine(item, SinteringStation.Key) };
        var pickup = new GameGridInventory(ProductionTraySize.Width, ProductionTraySize.Height) { mayInventoryAddItemFunc = (_, _) => false };
        var summary = new MachineryText(uppercase: false);
        var priority = new MachineryButton();
        var reserve = new MachineryButton();
        var conductive = new MachineryButton();
        var destination = new MachineryButton();
        var grade = new MachineryButton();
        bool coverOpen = false;
        var fixture = MachineService.PrecisionFixture(() => coverOpen);
        var close = new MachineryButton(L.K("workshop.pump.close", "合上检修盖", "Close cover"));
        var cover = MachineHelper.Panel(L.K("workshop.bench.fixture", "精密夹具", "Precision fixture"),
            MachineryStack.Vertical(fixture, close), "service_fixture").SetHidden(true);
        var window = new PixelWindow(true, null, WindowStyle.Machinery);
        window.Attach(new MachineryPanelRow(
            MachineHelper.Panel(Goods.NameOf(MineralCrusher.Key), crusher, "crusher"),
            MachineHelper.Panel(Goods.NameOf(PowderSieve.Key), sieve, "sieve"),
            MachineHelper.Panel(Goods.NameOf(SinteringStation.Key), furnace, "furnace"),
            MachineHelper.Panel(L.K("workshop.fold.pickup", "提货区", "Pickup"), pickup, "pickup"),
            MachineHelper.Panel(L.K("workshop.fold.control", "夜班调度", "Night scheduling"),
                MachineryStack.Vertical(summary, priority, reserve, conductive, destination, grade), "control"), cover)
            .SetColumns(2).SetDisplayOrder(4, 0, 1, 2, 3, 5));
        var machine = ItemDirectory.CreateEmptyItem().SetContentWindow(window);
        machine.EnableTag("CONTAINER_TAG");
        var bays = new Bays(crusher, sieve, furnace, pickup, fixture, Refresh);
        Controllers.Add(machine, bays);
        MachineService.Register(machine, () => Goods.IdOf(machine) == Key && MachineService.Handbook, open =>
        {
            coverOpen = open;
            cover.SetHidden(!open);
        });
        close.SetCallback(() => MachineService.Close(machine));
        fixture.onSlotAddItemEndFunc += (_, _, _) => Refresh();
        fixture.onSlotRemoveItemEndFunc += (_, _, _) => Refresh();
        machine.onCycleEndSlotItemFunc = (_, _, _) => HookGuard.Run("折叠工厂夜班", () => RunNight(machine, bays));
        priority.SetCallback(() => Configure(() => machine.ModifyTag(ModeTag, tag => tag.Enable().SetInt(((int)Mode(machine) + 1) % 3))));
        reserve.SetCallback(() => Configure(() => machine.ModifyTag(ReserveTag, tag =>
            tag.Enable().SetInt(Reserves[(Array.IndexOf(Reserves, Reserve(machine)) + 1) % Reserves.Length]))));
        conductive.SetCallback(() => Toggle(ConductiveTag));
        destination.SetCallback(() => Toggle(PickupTag));
        grade.SetCallback(() => Configure(() => machine.ModifyTag(PickupGradeTag,
            tag => tag.Enable().SetInt(Grade(machine) switch { PickupGrade.All => 1, PickupGrade.Conductive => 2, _ => 0 }))));
        window.openCallback += () => { MachineService.OpenWindow(machine); Refresh(); };
        window.closeCallback += () => MachineService.Close(machine);
        return machine;

        void Configure(Action change)
        {
            WorkshopCycle.Run(machine, change);
            Refresh();
        }

        void Toggle(string key) => Configure(() =>
            machine.ModifyTag(key, tag => tag.Enable().SetBool(!machine.GetTagReadonly(key).GetBool())));

        void Refresh()
        {
            priority.SetText(Mode(machine) switch
            {
                Priority.Glass => L.K("workshop.fold.glass", "合格硅粉直送优先", "Direct qualifying silica"),
                Priority.Sort => L.K("workshop.fold.sort", "分类优先", "Sort first"),
                _ => L.K("workshop.fold.paused", "调度暂停", "Scheduling paused")
            });
            reserve.SetText(L.F("workshop.fold.reserve", "每来源保留 {0} 点", "Reserve {0} points per source", Reserve(machine)));
            conductive.SetText(machine.GetTagReadonly(ConductiveTag).GetBool()
                ? L.K("workshop.fold.hold", "保留导电粉", "Reserve conductive powder")
                : L.K("workshop.fold.allow", "允许调度导电粉", "Route conductive powder"));
            destination.SetText(machine.GetTagReadonly(PickupTag).GetBool()
                ? L.K("workshop.fold.toPickup", "成品到提货区", "Products to pickup")
                : L.K("workshop.fold.local", "成品留烧结站", "Products stay at the kiln"));
            var rule = Grade(machine);
            grade.SetText(rule switch
            {
                PickupGrade.All => L.K("workshop.fold.gradeAll", "提货棒料 · 全部", "Collect rods: all"),
                PickupGrade.Conductive => L.K("workshop.fold.gradeConductive", "提货棒料 · 高导电", "Collect rods: high conductivity"),
                PickupGrade.Fatigue => L.K("workshop.fold.gradeFatigue", "提货棒料 · 耐疲劳", "Collect rods: fatigue resistant"),
                _ => L.K("workshop.fold.gradeUnknown", "提货规格未知 · 点此恢复全部", "Unknown rod grade. Select to collect all.")
            });
            string needed = rule is PickupGrade.Conductive or PickupGrade.Fatigue && AlloyForms.FittedPrecisionSupport(fixture) == null
                ? "\n" + L.K("workshop.fold.needFixture", "用螺丝刀装入精密支承后，符合规格的棒料才会提货。", "Use a screwdriver to fit a precision support for graded rod pickup.") : "";
            string report = machine.GetTagReadonly(ReportTag).GetString();
            var body = AssemblyMaterial(machine);
            string material = body == null ? "" : "\n" + L.F("workshop.fold.bodyMass",
                "机身 {0} 点（金／硅／稀／导／渣）\n{1}", "Body: {0} points (metal / silica / rare / conductive / residue)\n{1}",
                body.PowderPoints, string.Join(" / ", body.Parts().Select(part => (part / 2m).ToString("0.#"))));
            summary.SetText(L.K("workshop.fold.setup", "装入原机并备好电池和粉盒。", "Dock existing machines with their own batteries and boxes.")
                + (string.IsNullOrEmpty(report) ? "" : "\n" + L.F("workshop.fold.report",
                    "上夜直送／送筛／粉仓补料／提货  {0}", "Last night: direct / to sieve / bin feed / pickup  {0}", report)) + material + needed);
        }
    }
}
