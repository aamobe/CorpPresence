#if LOWER_FOUNDRY_PREVIEW
using CorpPresence;
using System.Runtime.CompilerServices;

internal static class FoundryCommitChecks
{
    internal static void Run()
    {
        SelectionUpdatesInOneWindow();
        FoundryMountedCacheChecks.Run();
        FoundryShaftPreviewChecks.Run();
        FoldedPlateDeliveryChecks.Run();
        CoreCalibrationCoilChecks.Run();
        SpentInsertRecoveryChecks.Run();
        var stock = RodCondition.Evaluate(RodMaterial.ForOutput(TrialAlloy.MechanicalBlend(), 2), RodProcess.Cast);
        GameItem Make(string key)
        {
            var item = Goods.Make(key);
            stock.WriteFormed(item);
            return item;
        }

        var badRod = Make(SinteringRecipes.TrialRod);
        var badStrip = Make(RodMaterial.Strip);
        foreach (var item in new[] { badRod, badStrip })
            item.ModifyTag(FoundryLayup.Tag, t => t.Enable().SetString("99|unsupported"));
        var bench = LowerFoundryWindows.Workbench();
        var benchFeed = (GameSlotInventory)bench.Slot("input");
        Check(!GraphUtils.CanAccept(benchFeed, badRod) && !InsertRefacing.Accept(badStrip));
        var restoredSlot = new GameSlotInventory();
        restoredSlot.Put(badRod); // Existing inventories may already hold unsupported stock.
        IndustrialWorkbench.Craft(RodMaterial.ShortRod, new[] { restoredSlot }, null, (GameGridInventory)bench.Slot("output"), new GameSlotInventory());
        Check(badRod.unitCount == 1 && bench.Slot("output").childItems.Count == 0);

        var anvil = LowerFoundryWindows.Anvil();
        var feed = (GameSlotInventory)anvil.Slot("input");
        var strip = (GameSlotInventory)anvil.Slot("foundry_layup_strip");
        var tray = anvil.Slot("output");
        var buttons = ((object[])anvil.contentWindow.childElement.GetPanel("control").Content).OfType<MachineryButton>().ToArray();
        var battery = anvil.Slot("power").Put(new GameItem("energy_credit") { Charge = 12 });
        var core = feed.Put(Make(SinteringRecipes.TrialRod));
        GraphUtils.AfterAccept = (inventory, item) => { if (inventory == tray) item.identifier = badStrip.identifier; };
        try { buttons[0].Click(); }
        finally { GraphUtils.AfterAccept = null; }
        Check(battery.Charge == 12 && core.unitCount == 1 && tray.childItems.Count == 0);

        var toolSlot = new GameSlotInventory();
        var insert = toolSlot.Put(Make(LowerFoundry.Insert));
        LowerFoundry.SetRemaining(insert, 8);
        var outbox = new GameGridInventory(6, 4);
        GraphUtils.AfterAccept = (inventory, item) => { if (inventory == outbox) item.identifier = badStrip.identifier; };
        try { Check(LowerFoundry.Cut(feed, toolSlot, outbox) == MineralStop.Locked); }
        finally { GraphUtils.AfterAccept = null; }
        Check(core.unitCount == 1 && LowerFoundry.Remaining(insert) == 8 && outbox.childItems.Count == 0);

        const string selection = "CORP_FOUNDRY_ANVIL_LAYUP";
        StoreSession.CompanyProgressPaused = true;
        try { buttons[2].Click(); }
        finally { StoreSession.CompanyProgressPaused = false; }
        Check(!anvil.GetTagReadonly(selection).IsEnabled());
        buttons[2].Click();
        var facing = strip.Put(Make(RodMaterial.Strip));
        GraphUtils.AfterAccept = (inventory, _) => { if (inventory == tray) buttons[2].Click(); };
        try { buttons[0].Click(); }
        finally { GraphUtils.AfterAccept = null; }
        Check(anvil.GetTagReadonly(selection).GetInt() == 1 && FoundryLayup.Read(tray.childItems.Single()) == FoundryLayup.Kind.ThreeLayer
            && battery.Charge == 6 && core.unitCount == 0 && facing.unitCount == 0);
        Console.WriteLine("PASS preview forging boundaries: unknown stock retained, changed products rolled back, and persisted structure selection guarded during a transaction.");
    }

    private static void SelectionUpdatesInOneWindow()
    {
        const string key = "CORP_FOUNDRY_ANVIL_LAYUP";
        var anvil = LowerFoundryWindows.Anvil();
        anvil.SnapshotTags();
        var window = anvil.contentWindow.Show();
        var layers = window.childElement.GetPanel("foundry_layup_strip");
        var controls = (object[])window.childElement.GetPanel("control").Content;
        var select = controls.OfType<MachineryButton>().Last();
        void Expect(FoundryLayup.Kind kind, int number, bool enabled)
        {
            var stored = anvil.Tags.GetValueOrDefault(key) ?? new TestTag();
            var visible = anvil.GetTagReadonly(key);
            Check(stored.IsEnabled() == enabled && stored.GetInt() == number);
            if (visible.IsEnabled() != enabled || visible.GetInt() != number)
                throw new InvalidOperationException($"Anvil selection {kind}: stored ({stored.IsEnabled()}, {stored.GetInt()}) but readonly snapshot ({visible.IsEnabled()}, {visible.GetInt()}).");
            Check(select.Text.StartsWith(LowerFoundryWindows.StructureName(kind), StringComparison.Ordinal));
            Check(layers.Hidden == (kind == FoundryLayup.Kind.Plain));
        }

        Expect(FoundryLayup.Kind.Plain, 0, false);
        select.Click();
        Expect(FoundryLayup.Kind.ThreeLayer, 1, true);
        StoreSession.CompanyProgressPaused = true;
        try { select.Click(); }
        finally { StoreSession.CompanyProgressPaused = false; }
        Expect(FoundryLayup.Kind.ThreeLayer, 1, true);
        WorkshopCycle.Run(anvil, select.Click);
        Expect(FoundryLayup.Kind.ThreeLayer, 1, true);
        select.Click();
        Expect(FoundryLayup.Kind.Pattern, 2, true);
        select.Click();
        Expect(FoundryLayup.Kind.Plain, 2, false);
        Console.WriteLine("PASS native anvil selection snapshots: one open window refreshed all three selections and the layer slot immediately; pause and nested clicks preserved the selection.");
    }

    private static void Check(bool result, [CallerArgumentExpression(nameof(result))] string expression = null)
    {
        if (!result) throw new InvalidOperationException("Foundry commit boundary: " + expression);
    }
}
#endif
