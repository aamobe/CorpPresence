#if LOWER_FOUNDRY_PREVIEW
using CorpPresence;

internal static class FoldedPlateDeliveryChecks
{
    internal static void Run()
    {
        var counter = EmporiumEntry.Instance.frontInvinvElement;
        var factory = counter.Put(FoldedFactory.Definition.Shell());
        factory.identifier = "corp_presence_" + FoldedFactory.Key;
        var dock = factory.Slot("furnace");
        dock.ParentItem = factory;
        var kiln = SinteringStation.Definition.Shell();
        kiln.identifier = "corp_presence_" + SinteringStation.Key;
        dock.Put(kiln);
        var tray = kiln.Slot("output");
        var power = kiln.Slot("power");
        power.ParentItem = kiln;
        var cell = power.Put(new GameItem("energy_credit") { Charge = 36 });
        var inlet = ((GameSlotInventory[])kiln.contentWindow.childElement.GetPanel("input").Content)[0];
        var box = inlet.Put(Goods.Make(PowderBox.Key));
        var coil = Goods.Make(RodMaterial.IndustrialCoil);
        RodCondition.Evaluate(new RodMaterial(64, 7, 7, 20, 2), RodProcess.Densify).WriteFormed(coil);
        kiln.Slot("service_coil").Put(coil);
        kiln.ModifyTag("CORP_SINTERING_RECIPE", t => t.Enable().SetString(CraftingStation.SiliconPlate));
        ((object[])factory.contentWindow.childElement.GetPanel("control").Content).OfType<MachineryButton>().First().Click();
        var old = Goods.Make(CraftingStation.SiliconPlate);
        var outsider = Goods.Make(CraftingStation.SiliconPlate);
        if (!ProductionOutput.TryAddSeparate(tray, old)) throw new Exception("Failed to stage the existing plate");
        var faults = new List<string>();
        int day = StoreStation.Day;
        try
        {
            bool Received(GameItem plate) => plate != null && tray.childItems.Contains(plate) && plate.parentInventory == tray;
            void Expect(bool pass, string failure) { if (!pass) faults.Add(failure); }
            void NextNight() { StoreStation.Day++; cell.Charge = 36; PowderBox.WriteComposition(box, new[] { 0, 30, 0, 0, 0 }); }
            NextNight();
            GameItem made = null;
            GraphUtils.AfterAccept = (inventory, item) =>
            {
                if (inventory != tray || made != null) return;
                made = item;
                ProductionOutput.TryAddSeparate(tray, outsider);
            };
            factory.Night();
            GraphUtils.AfterAccept = null;
            Expect(Received(made) && FoldedFactory.IsFoldedPlate(made) && cell.Charge == 27 && box.Parts.Sum() == 0,
                "successful kiln delivery");
            Expect(Received(old) && Received(outsider) && !FoldedFactory.HasFoldedStamp(old) && !FoldedFactory.HasFoldedStamp(outsider),
                "unrelated plate in add callback was stamped");

            const string stamp = "CORP_FOLD_MADE_RUN";
            made.SnapshotTags();
            made.DisableTag(stamp);
            Expect(!FoldedFactory.HasFoldedStamp(made) && !FoldedFactory.IsFoldedPlate(made)
                && !IndustrialWorkbench.Accept(JointWaterWork.Kit, made), "disabled origin accepted for service kit");
            made.ModifyTag(stamp, t => t.Enable().SetString("another-run"));
            Expect(!FoldedFactory.IsFoldedPlate(made), "foreign run origin accepted");

            foreach (bool onDebit in new[] { false, true })
            foreach (bool move in new[] { false, true })
            {
                NextNight();
                GameItem staged = null;
                void ChangeProduct()
                {
                    if (move) { tray.Expel(staged); counter.Put(staged); }
                    else staged.identifier = "wire";
                }
                GraphUtils.AfterAccept = (inventory, item) =>
                {
                    if (inventory != tray) return;
                    staged = item;
                    if (!onDebit) ChangeProduct();
                };
                if (onDebit) PowerHelper.AfterDraw = _ => ChangeProduct();
                factory.Night();
                GraphUtils.AfterAccept = null;
                PowerHelper.AfterDraw = null;
                Expect(staged != null && staged.unitCount == 0 && staged.parentInventory == null
                    && !staged.GetTagReadonly(stamp).IsEnabled() && box.Parts.Sum() == 30 && cell.Charge == 36,
                    $"product changed during {(onDebit ? "debit" : "placement")} ({(move ? "moved" : "changed ID")}) consumed inputs or retained staged product");
            }

            NextNight();
            PowderBox.WriteComposition(box, new[] { 0, 60, 0, 0, 0 });
            kiln.ModifyTag("CURRENT_PROCESSING_SPEED_TAG", t => t.SetInt(200));
            var attempts = new List<GameItem>();
            GraphUtils.AfterAccept = (inventory, item) =>
            {
                if (inventory != tray) return;
                attempts.Add(item);
                if (attempts.Count == 2) item.identifier = "wire";
            };
            factory.Night();
            GraphUtils.AfterAccept = null;
            Expect(attempts.Count == 2 && Received(attempts[0]) && FoldedFactory.IsFoldedPlate(attempts[0])
                && attempts[1].parentInventory == null && !attempts[1].GetTagReadonly(stamp).IsEnabled()
                && box.Parts.Sum() == 30 && cell.Charge == 27, "partial two-batch shift did not receipt just the committed batch");
            kiln.ModifyTag("CURRENT_PROCESSING_SPEED_TAG", t => t.SetInt(100));
            NextNight();
            int capacity = tray.Capacity;
            tray.Capacity = tray.childItems.Count;
            factory.Night();
            Expect(box.Parts.Sum() == 30 && cell.Charge == 36, "full kiln spent powder or charge");
            tray.Capacity = capacity;

            NextNight();
            counter.Expel(factory); // Registered machine still belongs to a controller outside the active shop.
            kiln.Night();
            Expect(cell.Charge == 36 && box.Parts.Sum() == 30, "stale docked callback ran as standalone");
            NextNight();
            dock.Expel(kiln);
            counter.Put(kiln);
            int count = tray.childItems.Count;
            kiln.Night();
            Expect(tray.childItems.Count == count + 1 && !FoldedFactory.HasFoldedStamp(tray.childItems.Last()) && cell.Charge == 27,
                "fresh standalone kiln did not produce an ordinary plate");
            counter.Put(factory);
            counter.Expel(kiln);
            dock.Put(kiln);
            PowderBox.WriteComposition(box, new[] { 0, 30, 0, 0, 0 });
            factory.Night();
            Expect(tray.childItems.Count == count + 1 && box.Parts.Sum() == 30 && cell.Charge == 27, "redocking repeated the standalone shift");
        }
        finally
        {
            GraphUtils.AfterAccept = null;
            PowerHelper.AfterDraw = null;
            StoreStation.Day = day;
            factory.parentInventory?.Expel(factory);
        }
        if (faults.Count > 0) throw new InvalidOperationException("Folded kiln: " + string.Join(" | ", faults));
        Console.WriteLine("PASS folded kiln receipts: only committed plates signed, disabled and foreign origins rejected, moved/replaced outputs aborted at placement and power debit, detached docks and standalone/night order respected.");
    }
}
#endif
