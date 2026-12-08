#if LOWER_FOUNDRY_PREVIEW
using CorpPresence;
using System.Runtime.CompilerServices;

internal static class FoldedPickupChecks
{
    private static readonly string[] Panels = { "crusher", "sieve", "furnace", "pickup", "control", "service_fixture" };
    private const string GradeTag = "CORP_FOLD_PICKUP_GRADE";
    private static readonly RodMaterial AtThreshold = new(72, 0, 7, 21, 0);
    private static readonly RodMaterial Below = new(72, 1, 6, 21, 0);
    private static readonly RodMaterial Mechanical = new(67, 20, 5, 4, 4);

    internal static void Run()
    {
        var workshop = CorpState.Current.Workshop;
        var handbook = workshop.FeederTrial;
        var counter = EmporiumEntry.Instance.frontInvinvElement;
        var factory = Factory(counter);
        var driver = DirectoryMaster.Item("screwdriver", true);
        int day = StoreStation.Day;
        try
        {
            var slot = Fixture(factory);
            var mount = Support(true);
            var buttons = Buttons(factory);
            Check(buttons.Length == 5 && factory.contentWindow.childElement.GetPanel("service_fixture").Hidden);
            workshop.FeederTrial = null;
            Check(!MachineService.TryOpen(driver, factory) && !GraphUtils.CanAccept(slot, mount));
            workshop.FeederTrial = handbook;
            Check(!GraphUtils.CanAccept(slot, mount) && !MachineService.TryOpen(new GameItem("wire"), factory));
            Check(MachineService.TryOpen(driver, factory) && !factory.contentWindow.childElement.GetPanel("service_fixture").Hidden);
            Check(GraphUtils.CanAccept(slot, mount) && !GraphUtils.CanAccept(slot, Support(false)) && !GraphUtils.CanAccept(slot, new GameItem("wire")));
            slot.Put(mount);
            int serial = mount.GetUniqueID();
            MachineService.Close(factory);
            Check(factory.contentWindow.childElement.GetPanel("service_fixture").Hidden && !mount.MayRemove());
            var kiln = SinteringStation.Definition.Shell();
            kiln.identifier = "corp_presence_" + SinteringStation.Key;
            factory.Slot("furnace").Put(kiln);
            var tray = kiln.Slot("output");
            var pickup = factory.Slot("pickup");
            GameItem Stage(GameItem item)
            {
                Check(ProductionOutput.TryAddSeparate(tray, item));
                return item;
            }
            void Night() { StoreStation.Day++; factory.Night(); }
            var ordinary = Stage(Rod(SinteringRecipes.TrialRod, Below));
            buttons[3].Click(); // Pickup enabled, scheduling still paused.
            Night();
            Check(ordinary.parentInventory == tray);
            buttons[0].Click();
            Night();
            Check(ordinary.parentInventory == pickup);
            buttons[3].Click();
            var high = Stage(Rod(SinteringRecipes.TrialRod, AtThreshold));
            Night();
            Check(high.parentInventory == tray);
            buttons[3].Click();
            factory.SnapshotTags();
            factory.contentWindow.Show();
            string allLabel = buttons[4].Text;
            buttons[4].Click();
            string highLabel = buttons[4].Text;
            Check(factory.GetTagReadonly(GradeTag).IsEnabled() && factory.GetTagReadonly(GradeTag).GetInt() == 1 && highLabel != allLabel);
            var shortBar = Stage(Rod(RodMaterial.ShortRod, AtThreshold));
            var stack = Rod(RodMaterial.ShortRod, AtThreshold);
            stack.SetUnitCount(2);
            Stage(stack);
            var capacityBar = Stage(HeavyRod(2 * PowderColor.Capacity));
            var oversized = Stage(HeavyRod(2 * PowderColor.Capacity + 1));
            Check(RodCondition.Read(stack).Core.Conductivity == 70 && RodMaterial.Read(oversized).PowderPoints == PowderColor.Capacity + 0.5m);
            var near = Stage(Rod(RodMaterial.ShortRod, Below));
            var fatigue = Stage(Rod(SinteringRecipes.TrialRod, Mechanical, RodProcess.Temper));
            var missing = Stage(Goods.Make(SinteringRecipes.ConductiveRod)); // Nominal legacy stock has no assay of actual material used.
            var corrupt = Stage(Rod(SinteringRecipes.TrialRod, AtThreshold));
            corrupt.ModifyTag(RodMaterial.Tag, t => t.Enable().SetString("1|bad"));
            var disabled = Stage(Rod(SinteringRecipes.ConductiveRod, AtThreshold));
            disabled.SnapshotTags();
            disabled.DisableTag(RodMaterial.Tag);
            var clad = Stage(Clad());
            var plate = Stage(Goods.Make(CraftingStation.SiliconPlate));
            pickup.Capacity = pickup.childItems.Count;
            Night();
            Check(new[] { high, shortBar, plate }.All(i => i.parentInventory == tray));
            pickup.Capacity = 54;
            Night();
            Check(new[] { high, shortBar, capacityBar, plate }.All(i => i.parentInventory == pickup));
            if (stack.parentInventory != tray || stack.unitCount != 2 || oversized.parentInventory != tray)
                throw new InvalidOperationException($"Folded grade accepted invalid stock: stacked in pickup={stack.parentInventory == pickup}, overweight in pickup={oversized.parentInventory == pickup}");
            Check(new[] { near, fatigue, missing, corrupt, disabled, clad }.All(i => i.parentInventory == tray));
            buttons[4].Click();
            string fatigueLabel = buttons[4].Text;
            Check(factory.GetTagReadonly(GradeTag).GetInt() == 2 && fatigueLabel != highLabel);
            Night();
            Check(fatigue.parentInventory == pickup && near.parentInventory == tray);

            // Reconstruct the original slots and saved part identity before exercising the persisted rule.
            var loaded = Factory(counter);
            foreach (var entry in factory.Tags) loaded.Tags[entry.Key] = entry.Value.Clone();
            loaded.SnapshotTags();
            factory.Slot("furnace").Expel(kiln);
            loaded.Slot("furnace").Put(kiln);
            var remounted = Goods.Make(RodMaterial.ClassifierSupport);
            remounted.uniqueId = serial;
            foreach (var entry in mount.Tags) remounted.Tags[entry.Key] = entry.Value.Clone();
            Fixture(loaded).UncheckedAccept(remounted);
            counter.Expel(factory);
            factory = loaded;
            slot = Fixture(factory);
            pickup = factory.Slot("pickup");
            buttons = Buttons(factory);
            factory.contentWindow.Show();
            Check(buttons[4].Text == fatigueLabel && slot.childItem.GetUniqueID() == serial && MachineService.IsPrecisionSupport(slot.childItem));
            var moreFatigue = Stage(Rod(RodMaterial.ShortRod, Mechanical, RodProcess.Temper));
            Night();
            Check(moreFatigue.parentInventory == pickup && near.parentInventory == tray);
            Check(MachineService.TryOpen(driver, factory));
            slot.Expel(remounted);
            slot.onSlotRemoveItemEndFunc?.Invoke(remounted, slot, null);
            Check(Summary(factory).Text.Contains("precision support", StringComparison.OrdinalIgnoreCase));
            var idle = Stage(Rod(RodMaterial.ShortRod, Mechanical, RodProcess.Temper));
            var scrap = Stage(Goods.Make(RodMaterial.Offcut));
            Night();
            Check(idle.parentInventory == tray && scrap.parentInventory == pickup);
            buttons[4].Click();
            Check(factory.GetTagReadonly(GradeTag).GetInt() == 0 && buttons[4].Text == allLabel);
            Night();
            Check(tray.childItems.Count == 0 && new[] { missing, disabled, corrupt, near, idle, clad }.All(i => i.parentInventory == pickup));
            Check(stack.parentInventory == pickup && stack.unitCount == 2 && oversized.parentInventory == pickup);
            slot.Put(remounted);
            slot.onSlotAddItemEndFunc?.Invoke(remounted, slot, null);
            MachineService.Close(factory);
            buttons[4].Click();
            Check(factory.GetTagReadonly(GradeTag).GetInt() == 1);
            Check(!Summary(factory).Text.Contains("precision support", StringComparison.OrdinalIgnoreCase));
            var inserted = Stage(Rod(SinteringRecipes.TrialRod, AtThreshold));
            var waiting = Stage(Rod(SinteringRecipes.TrialRod, AtThreshold));
            GraphUtils.AfterAccept = (accepted, item) =>
            {
                if (accepted != pickup || item != inserted) return;
                slot.Expel(remounted);
                throw new InvalidOperationException("Injected after accepted pickup");
            };
            try { Night(); }
            finally { GraphUtils.AfterAccept = null; }
            Check(inserted.parentInventory == pickup);
            Check(waiting.parentInventory == tray);
            Check(Collected(factory) == 1);
            Check(MachineService.TryOpen(driver, factory));
            slot.Put(remounted);
            MachineService.Close(factory);
            var stillWaiting = Stage(Rod(SinteringRecipes.TrialRod, AtThreshold));
            GraphUtils.AfterAccept = (accepted, item) =>
            {
                if (accepted != pickup || item != waiting) return;
                factory.ModifyTag(GradeTag, t => t.Enable().SetInt(2));
            };
            try { Night(); }
            finally { GraphUtils.AfterAccept = null; }
            Check(waiting.parentInventory == pickup && stillWaiting.parentInventory == tray && Collected(factory) == 1);

            factory.ModifyTag(GradeTag, t => t.Enable().SetInt(99));
            var otherPlate = Stage(Goods.Make(CraftingStation.SiliconPlate));
            Night();
            Check(otherPlate.parentInventory == pickup && stillWaiting.parentInventory == tray);
            buttons[4].Click();
            Check(factory.GetTagReadonly(GradeTag).GetInt() == 0);
            factory.Night();
            Check(stillWaiting.parentInventory == tray); // The preceding shift has already settled today.
            Night();
            Check(stillWaiting.parentInventory == pickup);
            var redirected = Stage(Rod(SinteringRecipes.TrialRod, AtThreshold));
            GraphUtils.AfterAccept = (accepted, item) =>
            {
                if (accepted != pickup || item != redirected) return;
                pickup.Expel(item);
                counter.Put(item);
                throw new InvalidOperationException("Injected after redirected pickup");
            };
            try { Night(); }
            finally { GraphUtils.AfterAccept = null; }
            Check(redirected.parentInventory == counter && Collected(factory) == 0);
            counter.Expel(redirected);
            Console.WriteLine("PASS folded quality pickup: screwdriver, persisted fixture and mode, explicit core >=70/fatigue, exact capacity; stacked, overweight and invalid records held unless collecting all; live mode and fixture changes counted physical moves.");
        }
        finally
        {
            GraphUtils.AfterAccept = null;
            workshop.FeederTrial = handbook;
            counter.Expel(factory);
            StoreStation.Day = day;
        }
    }

    private static GameItem Factory(GameInventory counter)
    {
        var factory = counter.Put(FoldedFactory.Definition.Shell());
        factory.identifier = "corp_presence_" + FoldedFactory.Key;
        Check(factory.contentWindow.childElement.PanelKeys.SequenceEqual(Panels));
        factory.Slot("furnace").ParentItem = Fixture(factory).ParentItem = factory;
        return factory;
    }

    private static GameSlotInventory Fixture(GameItem machine)
    {
        var panel = machine.contentWindow.childElement.GetPanel("service_fixture");
        return panel.Inventory as GameSlotInventory ?? ((object[])panel.Content).OfType<GameSlotInventory>().Single();
    }

    private static MachineryButton[] Buttons(GameItem factory) =>
        ((object[])factory.contentWindow.childElement.GetPanel("control").Content).OfType<MachineryButton>().ToArray();

    private static MachineryText Summary(GameItem factory) =>
        ((object[])factory.contentWindow.childElement.GetPanel("control").Content).OfType<MachineryText>().Single();

    private static GameItem Support(bool trued)
    {
        var support = Goods.Make(RodMaterial.ClassifierSupport);
        (RodCondition.Evaluate(new RodMaterial(68, 8, 15, 8, 1), RodProcess.Temper) with { Trued = trued }).WriteFormed(support);
        return support;
    }

    private static GameItem Rod(string key, RodMaterial material, RodProcess process = RodProcess.Cast)
    {
        var rod = Goods.Make(key);
        RodCondition.Evaluate(material, process).WriteFormed(rod);
        return rod;
    }

    private static GameItem Clad()
    {
        var clad = Goods.Make(RodMaterial.CladRod);
        var stock = RodCondition.WithJacket(RodCondition.Evaluate(Below, RodProcess.Cast), new(new(4, 0, 0, 6, 0), AtThreshold, RodProcess.Cast));
        stock.WriteFormed(clad);
        Check(RodCondition.Read(clad).Core.Conductivity == 69 && RodCondition.Read(clad).Surface.Conductivity == 70);
        return clad;
    }

    private static GameItem HeavyRod(int halfPoints)
    {
        int conductor = (halfPoints + 3) / 4;
        return Rod(SinteringRecipes.TrialRod, new(halfPoints - conductor, 0, 0, conductor, 0));
    }

    private static int Collected(GameItem factory) => int.Parse(factory.GetTagReadonly("CORP_FOLD_REPORT").GetString().Split('/')[3]);

    private static void Check(bool pass, [CallerArgumentExpression(nameof(pass))] string expression = null)
    {
        if (!pass) throw new InvalidOperationException("Folded pickup: " + expression);
    }
}
#endif
