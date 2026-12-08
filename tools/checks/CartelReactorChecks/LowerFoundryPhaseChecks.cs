#if LOWER_FOUNDRY_PREVIEW
using CorpPresence;
using System.Runtime.CompilerServices;
using System.Text.Json;

internal static class LowerFoundryPhaseChecks
{
    internal static void Run(GameItem bench, GameItem rig, GameItem foldedPlate, GameInventory counter)
    {
        Check(IndustrialWorkbench.Learned(RodCladding.Thin) && IndustrialWorkbench.Learned(RodCladding.Thick));
        var root = CorpState.Current;
        var main = (GameSlotInventory)bench.Slot("input");
        var oil = (GameSlotInventory)bench.Slot("foundry_oil");
        var mate = (GameSlotInventory)bench.Slot("foundry_assembly_mate");
        var structure = (GameSlotInventory)bench.Slot("foundry_terminal_drive");
        var core = (GameSlotInventory)bench.Slot("foundry_terminal_core");
        var output = (GameGridInventory)bench.Slot("output");
        var remainderStock = new GameGridInventory(9, 6);
        var slots = new[] { main, oil, mate, structure, core };
        var fixture = new GameSlotInventory();
        var mechanical = TrialAlloy.MechanicalBlend();
        var axial = new[] { 77, 0, 0, 23, 0 };
        var pressure = new[] { 66, 12, 18, 3, 1 };

        void RunRecipe(string key) => IndustrialWorkbench.Craft(key, slots, null, output, fixture);
        GameItem RunFor(string key, string product = null)
        {
            RunRecipe(key);
            var result = output.childItems.First(item => Goods.IdOf(item) == (product ?? key));
            return Take(result);
        }
        GameItem ForgeStock(int[] blend, RodProcess process, params string[] recipes)
        {
            var stock = Goods.Make(SinteringRecipes.TrialRod);
            RodCondition.Evaluate(RodMaterial.ForOutput(blend, 2), process).WriteFormed(stock);
            foreach (string recipe in recipes)
            {
                Move(stock, main);
                stock = RunFor(recipe, recipe == LowerFoundry.FrameForm ? IndustrialGoods.Frame
                    : recipe == LowerFoundry.ContactForm ? IndustrialGoods.Contact : null);
                foreach (var leftover in output.childItems.ToArray()) Move(leftover, remainderStock);
            }
            return stock;
        }

        VerifyLayeredTools();
        LowerFoundryDieChecks.Run(bench, ForgeStock(pressure, RodProcess.Densify, RodMaterial.Strip));

        var referenceShell = ForgeStock(pressure, RodProcess.Cast, RodMaterial.Strip, RodMaterial.PressureShell);
        var alignment = ForgeStock(axial, RodProcess.Align, RodMaterial.WireBlank, RodMaterial.AxialLead);
        Check((RodCondition.Read(alignment).Traits & RodTrait.AxialConductor) != 0 && GraphUtils.CanAccept(main, alignment));
        Check(MeridianCoreIntake.Claim(IndustrialCoreKind.Phase) == SaleStatus.Ready);
        var original = counter.childItems.Single(item => Goods.IdOf(item) == MeridianCoreIntake.PhaseFeed);
        ReloadWorkshop();
        Check(MeridianCoreIntake.Claim(IndustrialCoreKind.Phase) == SaleStatus.TrialSettled
            && counter.childItems.Single(item => Goods.IdOf(item) == MeridianCoreIntake.PhaseFeed) == original);
        Move(rig.Slot("power").childItems.Single(), remainderStock);
        var rigCell = Cell(rig, 28);
        Move(original, rig.Slot("input"));
        Move(alignment, rig.Slot("part"));
        Push(rig, 0);
        Check(rigCell.Charge == 28); // The reference shell matters to both operations.
        Move(referenceShell, rig.Slot("fixture"));
        CoreCalibrationBoundaryChecks.Pretest(rig, IndustrialCoreKind.Phase);
        CoreCalibrationBoundaryChecks.VerifyBoundaries(rig, IndustrialCoreKind.Phase);
        Push(rig, 1);
        var phaseCore = Take(rig.Slot("output").childItems.Single());
        Check(rigCell.Charge == 0 && original.unitCount == 0 && alignment.unitCount == 0
            && referenceShell.unitCount == 1 && CoreCalibration.IsVerified(phaseCore, IndustrialCoreKind.Phase));
        Take(referenceShell);

        var framework = ForgeStock(TrialAlloy.DefaultBlend(), RodProcess.Cast, RodMaterial.Strip, LowerFoundry.FrameForm);
        var shaft = ForgeStock(mechanical, RodProcess.Temper, RodMaterial.ShortRod, RodMaterial.FeedShaft);
        Move(framework, main);
        Move(shaft, mate);
        var winch = RunFor(PhaseRecoveryStation.Winch);
        var winchMaterial = RodMaterial.Read(framework).Add(RodMaterial.Read(shaft));
        Check(PhaseRecoveryStation.AssemblyMaterial(winch) == winchMaterial);
        var lead = ForgeStock(axial, RodProcess.Align, RodMaterial.WireBlank, RodMaterial.AxialLead);
        var winding = ForgeStock(TrialAlloy.ConductiveBlend(), RodProcess.Densify, RodMaterial.WireBlank, RodMaterial.IndustrialCoil);
        Move(lead, main);
        Move(winding, mate);
        var drive = RunFor(PhaseRecoveryStation.Drive);
        var driveMaterial = RodMaterial.Read(lead).Add(RodMaterial.Read(winding));
        Check(PhaseRecoveryStation.AssemblyMaterial(drive) == driveMaterial);
        Check(shaft.unitCount == 0 && framework.unitCount == 0 && lead.unitCount == 0 && winding.unitCount == 0);
        Check(!GraphUtils.CanAccept(core, Goods.Make(MeridianCoreIntake.PhaseCore)));
        Check(!GraphUtils.CanAccept(mate, Goods.Make(PhaseRecoveryStation.Drive)));
        Move(winch, main);
        Move(drive, mate);
        var tabs = (MachineryTabs)bench.contentWindow.childElement.GetPanel("control").Content;
        tabs.SelectTab(2);
        var next = tabs.Panels[2].Items.OfType<MachineryButton>().First();
        for (int i = 0; i < LowerFoundry.UpperRecipes.Length && !GraphUtils.CanAccept(core, phaseCore); i++) next.Click();
        Move(referenceShell, structure);
        Move(phaseCore, core);
        output.Capacity = 0;
        RunRecipe(PhaseRecoveryStation.Key);
        Check(winch.unitCount == 1 && drive.unitCount == 1 && referenceShell.unitCount == 1 && phaseCore.unitCount == 1);
        output.Capacity = 9;
        var station = RunFor(PhaseRecoveryStation.Key);
        Move(station, counter);
        Check(winch.unitCount == 0 && drive.unitCount == 0 && referenceShell.unitCount == 0 && phaseCore.unitCount == 0);
        Check(PhaseRecoveryStation.AssemblyMaterial(station) == winchMaterial.Add(driveMaterial).Add(RodMaterial.Read(referenceShell)));

        var contact = ForgeStock(TrialAlloy.ConductiveBlend(), RodProcess.Densify, RodMaterial.WireBlank, LowerFoundry.ContactForm);
        var lubricant = Goods.Make(SleeveOiling.Lubricant);
        Check(!GraphUtils.CanAccept(main, Goods.Make(CraftingStation.SiliconPlate)));
        Move(foldedPlate, main);
        Move(contact, mate);
        Move(lubricant, oil);
        var kit = RunFor(JointWaterWork.Kit);
        Check(foldedPlate.unitCount == 0 && contact.unitCount == 0 && lubricant.unitCount == 0);

        PhaseServiceCoilChecks.Run();
        var lift = (GameSlotInventory)station.Slot("power");
        var dispatchPower = Cell(station, 24);
        Check(PhaseSite.Survey() == PhaseResult.Ready);
        Check(PhaseSite.Dispatch(station, lift, PhaseRoute.Whole, 24) == PhaseResult.Surveying && dispatchPower.Charge == 24);
        StoreStation.Day++;
        Check(PhaseSite.Dispatch(station, lift, PhaseRoute.Whole, 16) == PhaseResult.Load && dispatchPower.Charge == 24);
        Check(PhaseSite.Dispatch(station, lift, PhaseRoute.Whole, 24) == PhaseResult.Ready && dispatchPower.Charge == 0);
        ReloadWorkshop();
        Check(PhaseSite.Claim() == PhaseResult.EnRoute);
        StoreStation.Day += 2;
        int capacity = counter.Capacity;
        counter.Capacity = counter.childItems.Count;
        Check(PhaseSite.Claim() == PhaseResult.Space && root.Workshop.PhaseSite.CargoId == null);
        counter.Capacity = capacity;
        Check(PhaseSite.Claim() == PhaseResult.Ready);
        ReloadWorkshop();
        var recovered = counter.childItems.Single(item => item.uniqueId == root.Workshop.PhaseSite.CargoId);
        Check(PhaseSite.Claim() == PhaseResult.Used);

        var sleeve = ForgeStock(mechanical, RodProcess.Densify, RodMaterial.ShortRod, RodMaterial.PorousBlank, RodMaterial.FeedSleeve);
        Move(sleeve, main);
        Move(Goods.Make(SleeveOiling.Lubricant), oil);
        RunRecipe(SleeveOiling.Recipe);
        Check(SleeveOiling.Oil(sleeve) == 1);
        Take(sleeve);
        var installedShell = ForgeStock(pressure, RodProcess.Cast, RodMaterial.Strip, RodMaterial.PressureShell);
        Check(MachineService.TryOpen(DirectoryMaster.Item("screwdriver", true), recovered));
        var scored = recovered.Slot("sleeve").childItems.Single();
        Check(RodCondition.IsScoredSleeve(scored));
        Take(scored);
        var recycler = MineralCrusher.Definition.Shell();
        recycler.identifier = "corp_presence_" + MineralCrusher.Key;
        Move(recycler, counter);
        var recyclerFeed = recycler.Slot("input");
        var recycleBox = recycler.Slot("receiver").Put(Goods.Make(PowderBox.Key));
        var recyclingPower = Cell(recycler, 12);
        Check(!GraphUtils.CanAccept(recyclerFeed, sleeve));
        Move(scored, recyclerFeed);
        PowderBox.WriteComposition(recycleBox, new[] { PowderColor.Capacity, 0, 0, 0, 0 });
        recycler.Night();
        Check(scored.unitCount == 1 && recyclingPower.Charge == 12);
        PowderBox.WriteComposition(recycleBox, new int[5]);
        recycler.Night();
        Check(scored.unitCount == 0 && recyclingPower.Charge == 0
            && recycleBox.Parts.SequenceEqual(new[] { 11, 3, 1, 1, 0 }));
        Move(sleeve, recovered.Slot("sleeve"));
        Move(installedShell, recovered.Slot("shell"));
        MachineService.Close(recovered);
        var wetPower = Cell(recovered, 58);
        Water(recovered, "water", 200_000, 200_000);
        var drain = Water(recovered, "receiver", 0, 200_000);
        Push(recovered, 1);
        Check(wetPower.Charge == 40 && IndustrialPump.Passed(recovered, IndustrialPump.Test.Restart) != null);

        var berth = station.Slot("service_pump");
        berth.ParentItem = station;
        Move(recovered, berth);
        Move(kit, station.Slot("service_kit"));
        int cash = SaveSlot.CurrentStore.GetCash();
        Check(JointWaterWork.Sign(station) == SaleStatus.Ready && JointWaterWork.PayNext() == SaleStatus.Short);
        Check(berth.mayInventoryRemoveItemFunc(recovered, berth) == false);
        StoreStation.Day++;
        station.Night();
        Check(JointWaterWork.PayNext() == SaleStatus.Paid && SaveSlot.CurrentStore.GetCash() == cash + 90);
        ReloadWorkshop();
        Check(JointWaterWork.PayNext() == SaleStatus.Short);
        StoreStation.Day++;
        station.Night();
        Check(kit.unitCount == 0 && wetPower.Charge == 24 && JointWaterWork.PayNext() == SaleStatus.Paid
            && SaveSlot.CurrentStore.GetCash() == cash + 225);
        ReloadWorkshop();
        StoreStation.Day++;
        station.Night();
        station.Night();
        Check(root.Workshop.JointWaterWork.ServiceNights == 1 && wetPower.Charge == 12 && JointWaterWork.PayNext() == SaleStatus.Short);
        StoreStation.Day++;
        station.Night();
        Check(root.Workshop.JointWaterWork.ServiceNights == 2 && wetPower.Charge == 0 && WaterHelper.GetLiquidParts(drain).Sum() == 200_000
            && berth.mayInventoryRemoveItemFunc(recovered, berth));
        Check(JointWaterWork.PayNext() == SaleStatus.Paid && SaveSlot.CurrentStore.GetCash() == cash + 460);
        ReloadWorkshop();
        Check(JointWaterWork.PayNext() == SaleStatus.TrialSettled && SaveSlot.CurrentStore.GetCash() == cash + 460);
        Console.WriteLine("PASS preview phase and joint service: verified core, formed parts, folded plate, single intact arrival, old sleeve recycled, two wet shifts and three reload-safe payouts.");
        LowerFoundryInsertSales.Run(EmporiumEntry.Instance.frontInvinvElement);
        FoundryLayupChecks.Run();
        FoundryCommitChecks.Run();

        void ReloadWorkshop()
        {
            var state = JsonSerializer.Deserialize<WorkshopState>(JsonSerializer.Serialize(root.Workshop));
            Check(state.Valid());
            root.Workshop = state;
        }

        void VerifyLayeredTools()
        {
            var anvil = LowerFoundryWindows.Anvil();
            var feed = (GameSlotInventory)anvil.Slot("input");
            var power = (GameSlotInventory)anvil.Slot("power");
            var tray = (GameGridInventory)anvil.Slot("output");
            var cell = Cell(anvil, 24);

            GameItem Tool(string cladding, int[] jacketBlend, string kind, int expectedBatches)
            {
                var frame = ForgeStock(mechanical, RodProcess.Temper);
                var strip = ForgeStock(jacketBlend, RodProcess.Cast, RodMaterial.Strip);
                Move(frame, main);
                Move(strip, mate);
                var bar = RunFor(cladding, RodMaterial.CladRod);
                var offcut = Take(output.childItems.Single());
                var stock = RodCondition.Read(bar);
                Check(stock.Jacket != null && stock.Material.Add(RodMaterial.Read(offcut))
                    == RodMaterial.Read(frame).Add(RodMaterial.Read(strip)));
                Check(LowerFoundry.AcceptFormStock(bar) && !LowerFoundry.AcceptStock(bar));
                Move(bar, feed);
                Check(LowerFoundry.Form(feed, power, tray, kind) == MineralStop.Ready);
                var tool = Take(tray.childItems.Single());
                Check(RodCondition.Read(tool) == stock && LowerFoundry.Remaining(tool) == expectedBatches);
                return tool;
            }

            var thin = Tool(RodCladding.Thin, pressure, LowerFoundry.Insert, 14);
            var thick = Tool(RodCladding.Thick, pressure, LowerFoundry.Insert, 16);
            var plainFace = Tool(RodCladding.Thick, TrialAlloy.DefaultBlend(), LowerFoundry.Insert, 12);
            var handTool = Tool(RodCladding.Thin, pressure, LowerFoundry.HandTool, 0);
            Check(cell.Charge == 0 && RodCondition.Read(thin).Core == RodCondition.Read(thick).Core
                && RodCondition.Read(thin).Jacket.Material.PowderPoints == 10
                && RodCondition.Read(thick).Jacket.Material.PowderPoints == 20
                && RodCondition.Read(plainFace).Surface.Wear < 60 && RodCondition.Read(handTool).Jacket != null);

            bench.identifier = "corp_presence_" + CraftingStation.Key;
            Move(bench, EmporiumEntry.Instance.frontInvinvElement);
            Check(MachineService.TryOpen(DirectoryMaster.Item("screwdriver", true), bench));
            var mount = ((object[])bench.contentWindow.childElement.GetPanel("service_cutter").Content)
                .OfType<GameSlotInventory>().Single();
            Move(thick, mount);
            var cutStock = ForgeStock(mechanical, RodProcess.Cast);
            Move(cutStock, main);
            output.Capacity = 2;
            Check(LowerFoundry.Cut(main, mount, output) == MineralStop.Full && LowerFoundry.Remaining(thick) == 16);
            output.Capacity = 9;
            GraphUtils.AfterAccept = (inventory, _) => { if (inventory == output) StoreSession.Invalidate(); };
            try
            {
                Check(LowerFoundry.Cut(main, mount, output) == MineralStop.Locked && LowerFoundry.Remaining(thick) == 16
                    && main.childItem == cutStock && cutStock.unitCount == 1 && output.childItems.Count == 0);
            }
            finally { GraphUtils.AfterAccept = null; }
            Check(LowerFoundry.Cut(main, mount, output) == MineralStop.Ready && LowerFoundry.Remaining(thick) == 15
                && output.childItems.Select(RodMaterial.Read).Aggregate((a, b) => a.Add(b)) == RodMaterial.Read(cutStock));
            foreach (var segment in output.childItems.ToArray()) Move(segment, remainderStock);
            VerifyRefacing(thick, mount);
            MachineService.Close(bench);
            Console.WriteLine("PASS preview layered tools: thin and thick options, rated wear and core/skin persistence, mounted cut and full-output retry.");
        }

        void VerifyRefacing(GameItem insert, GameSlotInventory mount)
        {
            const string remaining = "CORP_FOUNDRY_CUTS_REMAINING";
            var savedCore = RodCondition.Read(insert);
            int originalId = insert.GetUniqueID();
            Check(IndustrialWorkbench.Learned(InsertRefacing.Key) && !IndustrialWorkbench.Accept(InsertRefacing.Key, insert));
            var cutBin = new GameGridInventory(9, 6);
            for (int batches = 15; batches > 0; batches--)
            {
                Move(ForgeStock(mechanical, RodProcess.Cast), main);
                Check(LowerFoundry.Cut(main, mount, output) == MineralStop.Ready && LowerFoundry.Remaining(insert) == batches - 1);
                foreach (var segment in output.childItems.ToArray()) Move(segment, cutBin);
            }
            Check(cutBin.childItems.Count == 45 && insert.GetTagReadonly(remaining).IsEnabled());
            Take(insert);
            var replacement = ForgeStock(TrialAlloy.DefaultBlend(), RodProcess.Temper, RodMaterial.Strip);
            var replacementStock = RodCondition.Read(replacement);
            var spare = ForgeStock(TrialAlloy.DefaultBlend(), RodProcess.Temper, RodMaterial.Strip);
            Check(IndustrialWorkbench.Accept(InsertRefacing.Key, insert) && IndustrialWorkbench.Accept(InsertRefacing.Key, replacement));
            var controls = (MachineryTabs)bench.contentWindow.childElement.GetPanel("control").Content;
            controls.SelectTab(2);
            var actions = controls.Panels[2].Items.OfType<MachineryButton>().ToArray();
            var display = controls.Panels[2].Items.OfType<MachineryText>().Single();
            string refacingHint = IndustrialWorkbench.Status(InsertRefacing.Key, slots, null, output, fixture);
            for (int i = 0; i < LowerFoundry.UpperRecipes.Length && display.Text != refacingHint; i++) actions[0].Click();
            Check(display.Text == refacingHint && !GraphUtils.CanAccept(main, replacement) && !GraphUtils.CanAccept(mate, insert));
            Move(insert, main);
            Move(replacement, mate);

            void Reface() => RunRecipe(InsertRefacing.Key);
            void CheckUnchanged()
            {
                Check(main.childItem == insert && insert.GetUniqueID() == originalId && RodCondition.Read(insert) == savedCore);
                Check(replacement.unitCount == 1 && RodCondition.Read(replacement) == replacementStock && output.childItems.Count == 0);
            }
            insert.DisableTag(remaining);
            insert.ModifyTag(remaining, tag => tag.SetInt(0)); // Disabled payloads survive in native saves.
            Check(!IndustrialWorkbench.Accept(InsertRefacing.Key, insert));
            Reface();
            CheckUnchanged();
            insert.ModifyTag(remaining, tag => tag.Enable().SetInt(0));

            output.Capacity = 1; // The old jacket and the surplus strip need separate places.
            Reface();
            CheckUnchanged();
            output.Capacity = 2;
            GraphUtils.AfterAccept = (inv, _) => { if (inv == output) StoreSession.Invalidate(); };
            try { Reface(); }
            finally { GraphUtils.AfterAccept = null; }
            CheckUnchanged();

            GraphUtils.AfterAccept = (inv, _) =>
            {
                if (inv != output || mate.childItem != replacement) return;
                Take(replacement);
                Move(spare, mate);
            };
            try { Reface(); }
            finally { GraphUtils.AfterAccept = null; }
            CheckUnchanged();
            Check(mate.childItem == spare && spare.unitCount == 1 && LowerFoundry.Remaining(insert) == 0);
            Take(spare);
            Move(replacement, mate);
            actions[1].Click();

            var renewed = RodCondition.Read(insert);
            Check(main.childItem == insert && insert.GetUniqueID() == originalId && insert.unitCount == 1
                && replacement.unitCount == 0 && mate.childItem == null);
            Check(renewed.CoreMaterial == savedCore.CoreMaterial && renewed.Core == savedCore.Core
                && renewed.Process == savedCore.Process && renewed.Assay == savedCore.Assay);
            Check(renewed.Jacket.Material.PowderPoints == savedCore.Jacket.Material.PowderPoints
                && renewed.Jacket.Assay == replacementStock.Assay && renewed.Jacket.Process == replacementStock.Process
                && renewed.Jacket.Material != savedCore.Jacket.Material && LowerFoundry.Remaining(insert) == 12);
            Check(output.childItems.Count == 2 && output.childItems.All(item => Goods.IdOf(item) == RodMaterial.Offcut && item.unitCount == 1));
            var refunds = output.childItems.Select(RodCondition.Read).ToArray();
            Check(refunds.Contains(RodCondition.Evaluate(savedCore.Jacket.Material, savedCore.Jacket.Process, savedCore.Jacket.Assay)));
            Check(refunds.Contains(RodCondition.Evaluate(replacementStock.Material.TakeAway(renewed.Jacket.Material),
                replacementStock.Process, replacementStock.Assay)));
            Check(refunds[0].Material.Add(refunds[1].Material).Add(renewed.Material) == savedCore.Material.Add(replacementStock.Material));
            foreach (var offcut in output.childItems.ToArray()) Move(offcut, cutBin);
            Move(spare, mate);
            Reface();
            Check(mate.childItem == spare && spare.unitCount == 1 && output.childItems.Count == 0);

            // Reopen this item's persisted tag values on a fresh instance before retrying.
            var restored = ReloadInsert(insert);
            Check(restored.GetUniqueID() == originalId && LowerFoundry.Remaining(restored) == 12 && RodCondition.Read(restored) == renewed);
            // The saved main slot already contains a healthy insert after the repair.
            main.childItems.Add(restored);
            restored.parentInventory = main;
            Reface();
            Check(main.childItem == restored && mate.childItem == spare && spare.unitCount == 1 && output.childItems.Count == 0);
            Take(spare);
            Move(restored, mount);
            controls.SelectTab(0);
            output.Capacity = 9;
            Move(ForgeStock(mechanical, RodProcess.Cast), main);
            Check(LowerFoundry.Cut(main, mount, output) == MineralStop.Ready && LowerFoundry.Remaining(restored) == 11);
            foreach (var segment in output.childItems.ToArray()) Move(segment, cutBin);
            Take(restored);

            // Half-point stock can match the jacket exactly. One free place must then suffice.
            var shortByHalf = savedCore.Jacket.Material.TakeAway(new RodMaterial(1, 0, 0, 0, 0));
            var oddJacket = savedCore.Jacket with { Material = shortByHalf };
            var oddStock = RodCondition.WithJacket(RodCondition.Evaluate(savedCore.CoreMaterial, savedCore.Process, savedCore.Assay), oddJacket);
            var oddInsert = Goods.Make(LowerFoundry.Insert);
            oddStock.WriteFormed(oddInsert);
            oddInsert.ModifyTag(remaining, tag => tag.Enable().SetInt(0));
            var tooLight = oddJacket.Material.TakeAway(new RodMaterial(1, 0, 0, 0, 0));
            (replacementStock with { Material = tooLight }).WriteFormed(spare);
            controls.SelectTab(2);
            Move(oddInsert, main);
            Move(spare, mate);
            output.Capacity = 1;
            Reface();
            Check(LowerFoundry.Remaining(oddInsert) == 0 && RodCondition.Read(oddInsert) == oddStock
                && spare.unitCount == 1 && output.childItems.Count == 0);
            (replacementStock with { Material = oddJacket.Material }).WriteFormed(spare);
            Reface();
            Check(LowerFoundry.Remaining(oddInsert) == 12 && spare.unitCount == 0
                && RodCondition.Read(output.childItems.Single()) == RodCondition.Evaluate(oddJacket.Material, oddJacket.Process, oddJacket.Assay));
            Take(oddInsert);
            Take(output.childItems.Single());
            output.Capacity = 9;
            controls.SelectTab(0);
            Console.WriteLine("PASS preview insert refacing: actual exhaustion, full tray and rollback, identical core, both offcuts, rerating and reload-safe reinstall.");
        }
    }

    private sealed record SavedTag(bool Enabled, int Number, string Text);

    private static GameItem ReloadInsert(GameItem original)
    {
        var data = JsonSerializer.Serialize(original.Tags.ToDictionary(entry => entry.Key,
            entry => new SavedTag(entry.Value.IsEnabled(), entry.Value.GetInt(), entry.Value.GetString())));
        var restored = Goods.Make(LowerFoundry.Insert);
        restored.uniqueId = original.GetUniqueID();
        foreach (var (key, value) in JsonSerializer.Deserialize<Dictionary<string, SavedTag>>(data))
            restored.ModifyTag(key, tag =>
            {
                if (value.Enabled) tag.Enable();
                tag.SetInt(value.Number).SetString(value.Text);
            });
        original.Destroy();
        return restored;
    }

    private static GameItem Take(GameItem item)
    {
        item.parentInventory?.Expel(item);
        return item;
    }
    private static void Move(GameItem item, GameInventory slot)
    {
        Check(GraphUtils.CanAccept(slot, item));
        slot.Put(Take(item));
    }
    private static GameItem Cell(GameItem item, int charge) => item.Slot("power").Put(new GameItem("energy_credit") { Charge = charge });
    private static GameItem Water(GameItem pump, string slot, int volume, int capacity)
    {
        var item = new GameItem("water_jug");
        item.EnableTag("LIQUID_CONTAINER_TAG");
        item.EnableTag("LIQUID_CONTAINER_BASE_PRICE_TAG");
        item.ModifyTag("water", tag => tag.SetInt(volume));
        item.ModifyTag("capacity", tag => tag.SetInt(capacity));
        return pump.Slot(slot).Put(item);
    }
    private static void Push(GameItem machine, int index) => ((object[])machine.contentWindow.childElement.GetPanel("control").Content)
        .OfType<MachineryButton>().ElementAt(index).Click();
    private static void Check(bool condition, [CallerArgumentExpression(nameof(condition))] string evidence = null)
    {
        if (!condition) throw new InvalidOperationException("Phase flow differs: " + evidence);
    }
}
#endif
