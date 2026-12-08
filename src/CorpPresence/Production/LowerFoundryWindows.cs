#if LOWER_FOUNDRY_PREVIEW
using System;
using System.Linq;

namespace CorpPresence;

internal static class LowerFoundryWindows
{
    private static bool Ready => LowerMachinist.StarterUnlocked(CorpState.Current);
    private const string LayupSelectionTag = "CORP_FOUNDRY_ANVIL_LAYUP";

    internal static string StructureName(FoundryLayup.Kind kind) => kind switch
    {
        FoundryLayup.Kind.ThreeLayer => L.K("workshop.layup.three", "三枚合", "Three-layer"),
        FoundryLayup.Kind.Pattern => L.K("workshop.layup.pattern", "大马士革纹层", "Damascus pattern"),
        FoundryLayup.Kind.Unknown => L.K("workshop.layup.unknown", "未知结构", "Unknown structure"),
        _ => L.K("workshop.layup.plain", "原棒成形", "Form supplied stock")
    };

    internal static GameItem Anvil()
    {
        GameItem machine = null;
        FoundryLayup.Kind Selected()
        {
            var tag = machine?.GetTagReadonly(LayupSelectionTag);
            if (tag == null || !tag.IsEnabled()) return FoundryLayup.Kind.Plain;
            return tag.GetInt() switch { 1 => FoundryLayup.Kind.ThreeLayer, 2 => FoundryLayup.Kind.Pattern, _ => FoundryLayup.Kind.Unknown };
        }
        var power = new GameSlotInventory();
        var input = new GameSlotInventory(3, 3) { mayInventoryAddItemFunc = (item, _) => Ready && (Selected() == FoundryLayup.Kind.Plain
            ? LowerFoundry.AcceptFormStock(item) : FoundryLayup.Unlocked(Selected()) && LowerFoundry.AcceptStock(item)) };
        var strip = new GameSlotInventory(3, 3) { mayInventoryAddItemFunc = (item, _) => Ready && Selected() != FoundryLayup.Kind.Plain
            && FoundryLayup.Unlocked(Selected()) && FoundryLayup.AcceptStrip(item) };
        var stripPanel = MachineHelper.Panel(L.K("workshop.layup.strip", "层料板带", "Layer strip"), strip, "foundry_layup_strip").SetHidden(true);
        var output = Output();
        var summary = new MachineryText(uppercase: false);
        var hand = new MachineryButton(L.T("制作手用刀", "Make hand tool"));
        var insert = new MachineryButton(L.T("制作裁料刃件", "Make sizing insert"));
        var select = new MachineryButton();
        var window = MachineHelper.CreateMachineryWindow(true, MachineHelper.PowerPanel(power),
            MachineHelper.Panel(L.T("棒料", "Rod stock"), input, "input"),
            MachineHelper.Panel(L.T("锻造", "Forming"), MachineryStack.Vertical(summary, hand, insert, select), "control"),
            MachineHelper.Panel(L.T("出料", "Output"), output, "output"), stripPanel);
        machine = ItemDirectory.CreateEmptyItem().SetContentWindow(window);
        machine.EnableTag("CONTAINER_TAG");
        MachineHelper.SetupBatterySlot(power, machine);
        MachineryHelper.InitMachinery(machine, LowerFoundry.FormCharge);
        void Refresh()
        {
            var kind = Selected();
            bool plain = kind == FoundryLayup.Kind.Plain;
            stripPanel.SetHidden(plain && strip.childItem == null);
            select.SetText(StructureName(kind) + (FoundryLayup.Unlocked(FoundryLayup.Kind.ThreeLayer) ? "  ›" : ""));
            var stock = plain ? (LowerFoundry.AcceptFormStock(input.childItem) ? RodCondition.Read(input.childItem) : null)
                : FoundryLayup.Preview(kind, input.childItem, strip.childItem);
            string hint = !Ready || (!plain && !FoundryLayup.Unlocked(kind)) ? MineralNightReport.Reason(MineralStop.Locked)
                : stock == null ? (plain ? L.T("放入至少 15 点的棒料。", "Load at least 15 points of rod stock.")
                    : L.T("放入裸芯棒与一条板带，总重至多 100 点。", "Load a plain core and one strip, totalling at most 100 points."))
                : L.T($"耗 6 电 · 成品 {stock.Material.PowderPoints:0.#} 点 · 刃件 {LowerFoundry.RatedBatches(stock)} 批",
                    $"6 charge · {stock.Material.PowderPoints:0.#} points · insert life {LowerFoundry.RatedBatches(stock)} batches");
            if (!plain && kind != FoundryLayup.Kind.Unknown)
                hint += kind == FoundryLayup.Kind.ThreeLayer ? L.T("\n精裁 40% / 40% / 余料", "\nCut 40% / 40% / remainder")
                    : L.T("\n精裁 60% / 20% / 余料", "\nCut 60% / 20% / remainder");
            summary.SetText(hint);
        }
        select.SetCallback(() => WorkshopCycle.Run(machine, () =>
        {
            if (!Ready || !FoundryLayup.Unlocked(FoundryLayup.Kind.ThreeLayer)) return;
            var kind = Selected();
            if (kind == FoundryLayup.Kind.Plain)
                machine.ModifyTag(LayupSelectionTag, t => t.Enable().SetInt(1));
            else if (kind == FoundryLayup.Kind.ThreeLayer && FoundryLayup.Unlocked(FoundryLayup.Kind.Pattern))
                machine.ModifyTag(LayupSelectionTag, t => t.Enable().SetInt(2));
            else machine.DisableTag(LayupSelectionTag);
            Refresh();
        }));
        Wire(hand, LowerFoundry.HandTool);
        Wire(insert, LowerFoundry.Insert);
        Watch(input, Refresh);
        Watch(strip, Refresh);
        Watch(power, Refresh);
        window.openCallback += Refresh;
        return machine;

        void Wire(MachineryButton button, string product) => MachineAutomation.Bind(machine, button, product, () => WorkshopCycle.Run(machine, () =>
        {
            if (!Ready) return;
            var kind = Selected();
            Report(kind == FoundryLayup.Kind.Plain ? LowerFoundry.Form(input, power, output, product)
                : FoundryLayup.Form(kind, input, strip, power, output, product));
            Refresh();
        }));
    }

    internal static GameItem Workbench()
    {
        var input = Feed();
        var output = Output();
        var summary = new MachineryText(uppercase: false);
        var split = new MachineryButton(L.T("基础对半分", "Split in half"));
        var cut = new MachineryButton(L.T("三段精裁", "Cut three segments"));
        var part = new MachineryButton(L.T("车给料轴", "Form feed shaft"));
        var qualify = new MachineryButton(L.T("验收样轴", "Inspect sample shaft"));
        var select = new MachineryButton(L.T("下一项工艺", "Next recipe"));
        var run = new MachineryButton(L.T("执行成形", "Run forming recipe"));
        var middleStatus = new MachineryText(uppercase: false);
        var upperStatus = new MachineryText(uppercase: false);
        var upperNext = new MachineryButton(L.T("下一项上层工艺", "Next upper-tier recipe"));
        var upperRun = new MachineryButton(L.T("执行上层工艺", "Run upper-tier recipe"));
        int recipeIndex = 0;
        int upperIndex = 0;
        var controls = new MachineryTabs();
        string CurrentRecipe() => LowerFoundry.MiddleRecipes[recipeIndex];
        string UpperRecipe() => LowerFoundry.UpperRecipes[upperIndex];
        bool MiddleReady() => LowerFoundry.MiddleUnlocked(CorpState.Current?.Workshop);
        bool UpperReady() => LowerFoundry.UpperUnlocked(CorpState.Current);
        bool AssemblyAccepts(string recipe, GameItem item) => IndustrialWorkbench.Learned(recipe) && IndustrialWorkbench.Accept(recipe, item);
        bool TerminalVisible() => Ready && UpperReady() && controls.selected == 2
            && (UpperRecipe() is FoldedFactory.Key or PhaseRecoveryStation.Key) && IndustrialWorkbench.Learned(UpperRecipe());
        bool RefacingSelected() => controls.selected == 2 && UpperRecipe() == InsertRefacing.Key;
        input.mayInventoryAddItemFunc = (item, _) => Ready && (RefacingSelected()
            ? Goods.IdOf(item) == LowerFoundry.Insert && AssemblyAccepts(InsertRefacing.Key, item)
            : LowerFoundry.AcceptStock(item)
            || LowerFoundry.AcceptShaftSample(item) || AlloyForms.Accept(RodMaterial.FeedShaft, item)
            || MiddleReady() && LowerFoundry.MiddleRecipes.Any(key => IndustrialWorkbench.Accept(key, item))
            || UpperReady() && Goods.IdOf(item) is not (IndustrialGoods.Contact or RodMaterial.IndustrialCoil
                or PhaseRecoveryStation.Drive or MeridianCoreIntake.TimingCore or MeridianCoreIntake.PhaseCore or SleeveOiling.Lubricant)
                && LowerFoundry.UpperRecipes.Any(key => AssemblyAccepts(key, item)));
        var oil = new GameSlotInventory(2, 2) { mayInventoryAddItemFunc = (item, _) =>
            Ready && MiddleReady() && Goods.IdOf(item) == SleeveOiling.Lubricant && SleeveOiling.Accept(item) };
        var oilPanel = MachineHelper.Panel(L.T("润滑料", "Lubricant"), oil, "foundry_oil").SetHidden(true);
        var mate = new GameSlotInventory(3, 3) { mayInventoryAddItemFunc = (item, _) => Ready && UpperReady()
            && (RefacingSelected() ? Goods.IdOf(item) == RodMaterial.Strip && AssemblyAccepts(InsertRefacing.Key, item)
            : Goods.IdOf(item) switch
            {
                IndustrialGoods.Contact => AssemblyAccepts(IndustrialPump.Key, item) || AssemblyAccepts(JointWaterWork.Kit, item),
                RodMaterial.IndustrialCoil => AssemblyAccepts(CoreCalibration.Key, item) || AssemblyAccepts(FoldedFactory.Key, item)
                    || AssemblyAccepts(PhaseRecoveryStation.Drive, item),
                RodMaterial.FeedShaft => AssemblyAccepts(PhaseRecoveryStation.Winch, item),
                PhaseRecoveryStation.Drive => AssemblyAccepts(PhaseRecoveryStation.Key, item),
                RodMaterial.Strip => AssemblyAccepts(RodCladding.Thin, item) || AssemblyAccepts(RodCladding.Thick, item),
                _ => false
            }) };
        var matePanel = MachineHelper.Panel(L.T("装配辅料", "Assembly stock"), mate, "foundry_assembly_mate").SetHidden(true);
        var drive = new GameSlotInventory(2, 2) { mayInventoryAddItemFunc = (item, _) => TerminalVisible()
            && Goods.IdOf(item) == (UpperRecipe() == FoldedFactory.Key ? RodMaterial.FeedShaft : RodMaterial.PressureShell)
            && IndustrialWorkbench.Accept(UpperRecipe(), item) };
        var core = new GameSlotInventory(2, 2) { mayInventoryAddItemFunc = (item, _) => TerminalVisible()
            && Goods.IdOf(item) == (UpperRecipe() == FoldedFactory.Key ? MeridianCoreIntake.TimingCore : MeridianCoreIntake.PhaseCore)
            && IndustrialWorkbench.Accept(UpperRecipe(), item) };
        var drivePanel = MachineHelper.Panel(L.T("次级结构件", "Secondary structure"), drive, "foundry_terminal_drive").SetHidden(true);
        var corePanel = MachineHelper.Panel(L.T("已校核心", "Verified core"), core, "foundry_terminal_core").SetHidden(true);
        bool open = false;
        var mount = new GameSlotInventory(2, 2)
        {
            mayInventoryAddItemFunc = (item, _) => open && Ready && LowerFoundry.AcceptInsert(item),
            mayInventoryRemoveItemFunc = (_, _) => open,
            maxSlotRemoveItemFunc = (_, _, _) => open ? 1 : 0
        };
        var close = new MachineryButton(L.T("合上检修盖", "Close cover"));
        var cover = MachineHelper.Panel(L.T("裁料刃件", "Sizing insert"), MachineryStack.Vertical(mount, close), "service_cutter").SetHidden(true);
        var fixture = MachineService.PrecisionFixture(() => open);
        var fixturePanel = MachineHelper.Panel(L.K("workshop.bench.fixture", "精密夹具", "Precision fixture"),
            fixture, "service_fixture").SetHidden(true);
        controls.AddTab(L.T("基础", "Basic"), MachineryStack.Vertical(summary, split, cut, part));
        controls.AddTab(L.T("中层", "Middle tier"), MachineryStack.Vertical(middleStatus, qualify, select, run));
        controls.AddTab(L.T("上层", "Upper tier"), MachineryStack.Vertical(upperStatus, upperNext, upperRun));
        var window = MachineHelper.CreateMachineryWindow(true, MachineHelper.Panel(L.T("棒料", "Rod stock"), input, "input"),
            MachineHelper.Panel(L.T("备料", "Stock forming"), controls, "control"),
            MachineHelper.Panel(L.T("出料", "Output"), output, "output"), cover, oilPanel, matePanel, drivePanel, corePanel, fixturePanel);
        var machine = ItemDirectory.CreateEmptyItem().SetContentWindow(window);
        machine.EnableTag("CONTAINER_TAG");
        MachineService.Register(machine, () => machine.identifier == "corp_presence_" + CraftingStation.Key && Ready, visible =>
        {
            open = visible;
            cover.SetHidden(!visible);
            fixturePanel.SetHidden(!visible || !MachineService.Handbook);
        });
        close.SetCallback(() => MachineService.Close(machine));
        var sources = new[] { input, oil, mate, drive, core };
        Action refresh = () =>
        {
            var rod = input.childItem;
            int batches = LowerFoundry.Remaining(mount.childItem);
            var segments = batches > 0 && LowerFoundry.InSlot(mount, mount.childItem) && LowerFoundry.InSlot(input, rod)
                && RodMaterial.IsRod(rod.identifier) && LowerFoundry.AcceptStock(rod)
                ? LowerFoundry.Segments(RodCondition.Read(rod), FoundryLayup.Read(mount.childItem)) : null;
            string status = batches == 0 ? L.T("用螺丝刀装入刃件可三段精裁", "Fit a sizing insert with a screwdriver to cut three segments")
                : L.T($"刃件余 {batches} 批", $"Insert: {batches} batches left");
            if (batches == 0 && LowerFoundry.ExhaustedInsert(mount.childItem))
                status = IndustrialWorkbench.Learned(InsertRefacing.Key) && RodJacket.Read(mount.childItem) != null
                    ? L.K("workshop.insert.wornJacket", "刃件已耗尽。用螺丝刀卸下，可在上层换套留芯，也可整件回粉。",
                        "Insert worn out. Remove it with the screwdriver to reface it on the upper tier or recycle the whole insert.")
                    : L.K("workshop.insert.wornRecycle", "刃件已耗尽。用螺丝刀卸下，放入破碎机或给料机回粉。",
                        "Insert worn out. Remove it with the screwdriver and load it into the crusher or feeder to recover powder.");
            if (segments != null)
            {
                status += " · " + string.Join(" / ", segments.Select(x => FormattableString.Invariant($"{x.Material.PowderPoints:0.#}"))) + L.T(" 点", " points");
                if (Ready && controls.selected == 0 && AlloyForms.FittedPrecisionSupport(fixture) != null)
                    status += "\n" + ShaftForecast(segments);
            }
            summary.SetText(status);
            bool middle = Ready && MiddleReady();
            oilPanel.SetHidden(!middle);
            middleStatus.SetText(!middle
                ? L.T("安装已试切的刃件，再放入 ≥18 点的合格给料轴验收。样轴保留。",
                    "Fit a tested insert, then inspect a qualifying feed shaft of at least 18 points. Keep the shaft.")
                : IndustrialWorkbench.Status(CurrentRecipe(), sources, null, output, fixture));
            bool upper = Ready && UpperReady();
            matePanel.SetHidden(!upper);
            bool terminal = TerminalVisible();
            drivePanel.SetHidden(!terminal);
            corePanel.SetHidden(!terminal);
            upperStatus.SetText(upper ? IndustrialWorkbench.Status(UpperRecipe(), sources, null, output, fixture)
                : L.T("结清子午线检修规格单后开放。", "Complete Meridian's service specification to unlock these recipes."));
        };
        void Form(string key) => WorkshopCycle.Run(machine, () =>
        {
            if (!Ready || !IndustrialWorkbench.Learned(key)) return;
            IndustrialWorkbench.Craft(key, sources, null, output, fixture);
            refresh();
        });
        MachineAutomation.Bind(machine, split, "split", () => Form(RodMaterial.ShortRod));
        MachineAutomation.Bind(machine, part, "shaft", () => Form(RodMaterial.FeedShaft));
        MachineAutomation.Bind(machine, cut, "cut", () => WorkshopCycle.Run(machine, () =>
        {
            if (!Ready) return;
            Report(LowerFoundry.Cut(input, mount, output));
            refresh();
        }));
        qualify.SetCallback(() => WorkshopCycle.Run(machine, () =>
        {
            if (!Ready) return;
            var result = LowerFoundry.QualifyMiddle(input, mount);
            StoreUIManager.Instance?.Notify(result == MineralStop.Ready
                ? L.T("中层成形与借测已开放。", "Middle-tier forming and the feeder trial are open.")
                : L.T("请核对样轴、已领开工筐和刃件余量。", "Check the sample shaft, starter delivery and tested insert."));
            refresh();
        }));
        select.SetCallback(() =>
        {
            if (controls.selected != 1 || !Ready || !MiddleReady()) return;
            recipeIndex = (recipeIndex + 1) % LowerFoundry.MiddleRecipes.Length;
            refresh();
        });
        void RestoreMode(string mode)
        {
            int upper = Array.IndexOf(LowerFoundry.UpperRecipes, mode);
            int middle = Array.IndexOf(LowerFoundry.MiddleRecipes, mode);
            if (upper >= 0) { upperIndex = upper; controls.Select(2); }
            else if (middle >= 0) { recipeIndex = middle; controls.Select(1); }
            refresh();
        }
        foreach (string recipe in LowerFoundry.MiddleRecipes)
            MachineAutomation.Register(machine, recipe, () => { if (MiddleReady()) Form(recipe); }, () => RecipeLabel(recipe), () => RestoreMode(recipe));
        run.SetCallback(() => { if (controls.selected == 1 && MiddleReady()) MachineAutomation.Choose(machine, CurrentRecipe()); });
        upperNext.SetCallback(() =>
        {
            if (controls.selected != 2 || !Ready || !UpperReady()) return;
            int count = LowerFoundry.UpperRecipes.Length;
            for (int offset = 1; offset <= count; offset++)
            {
                int next = (upperIndex + offset) % count;
                if (!IndustrialWorkbench.Learned(LowerFoundry.UpperRecipes[next])) continue;
                upperIndex = next;
                refresh();
                break;
            }
        });
        foreach (string recipe in LowerFoundry.UpperRecipes)
            MachineAutomation.Register(machine, recipe, () => { if (UpperReady()) Form(recipe); }, () => RecipeLabel(recipe), () => RestoreMode(recipe));
        upperRun.SetCallback(() => { if (controls.selected == 2 && UpperReady()) MachineAutomation.Choose(machine, UpperRecipe()); });
        Watch(input, refresh);
        Watch(mount, refresh);
        Watch(fixture, refresh);
        Watch(oil, refresh);
        Watch(mate, refresh);
        Watch(drive, refresh);
        Watch(core, refresh);
        Watch(output, refresh);
        machine.onLoaded += _ => RestoreMode(MachineAutomation.SelectedKey(machine));
        controls.onChanged += _ => refresh();
        window.openCallback += () => { MachineService.OpenWindow(machine); refresh(); };
        window.closeCallback += () => MachineService.Close(machine);
        return machine;
    }

    private static string RecipeLabel(string recipe) => recipe switch
    {
        LowerFoundry.FrameForm => Goods.NameOf(IndustrialGoods.Frame),
        LowerFoundry.ContactForm => Goods.NameOf(IndustrialGoods.Contact),
        RodCladding.Thick => L.T("厚外套复合棒", "Thick-jacket composite rod"),
        InsertRefacing.Key => L.T("刃件换套", "Reface sizing insert"),
        SleeveOiling.Recipe => L.T("给料轴套润滑", "Oil feed sleeve"),
        _ => Goods.NameOf(recipe)
    };

    private static GameSlotInventory Feed() => new(3, 3)
    {
        mayInventoryAddItemFunc = (item, _) => Ready && LowerFoundry.AcceptStock(item)
    };
    private static GameGridInventory Output() => new(ProductionTraySize.Width, ProductionTraySize.Height) { mayInventoryAddItemFunc = (_, _) => false };

    private static string ShaftForecast(RodCondition[] segments)
    {
        var shafts = segments.Select(AlloyForms.PreviewFeedShaft).ToArray();
        var order = WorkshopSaleOffer.Find("part_feed_shaft");
        var weights = string.Join(" / ", shafts.Select(shaft => shaft == null ? "—" : FormattableString.Invariant($"{shaft.Material.PowderPoints:0.#}")));
        return L.F("workshop.bench.shaftWeights", "轴重 {0} 点", "Shaft weights {0} pts", weights)
            + "\n" + L.F("workshop.bench.shaftSpecs", "样轴达标 {0} · 常规达标 {1}", "Sample spec {0} · Standard spec {1}",
                shafts.Count(LowerFoundry.QualifiesShaftSample), shafts.Count(shaft => WorkshopSaleQuote.RodQualifies(order, shaft)));
    }

    private static void Watch(GameInventory inventory, Action refresh)
    {
        inventory.onSlotAddItemEndFunc += (_, _, _) => refresh();
        inventory.onSlotRemoveItemEndFunc += (_, _, _) => refresh();
    }

    private static void Report(MineralStop result)
    {
        if (result == MineralStop.Ready) return;
        StoreUIManager.Instance?.Notify(result == MineralStop.Locked
            ? L.T("请装入有余量的裁料刃件。", "Fit a sizing insert with remaining life.")
            : result == MineralStop.Insufficient
                ? L.T("请放入合格的棒料。", "Load qualifying rod stock.")
                : MineralNightReport.Reason(result));
    }
}
#endif
