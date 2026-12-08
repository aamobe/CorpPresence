using CorpPresence;
using System.Text.Json;

internal static class LowerFoundryChecks
{
    internal static void Run()
    {
        VerifyDisabledProductionTags();
        var receipt = new WorkshopState { CenKit = "foundry_preview", CenKitRemaining = 7 };
        Check(receipt.Valid());
        receipt.CenKitRemaining = 0;
        Check(receipt.Valid());
        receipt.CenKitRemaining = 8;
        Check(!receipt.Valid());
        var scrap = CrusherBatch.Parts(CrusherFeed.Scrap, 0).ToArray();
        var glass = CrusherBatch.Parts(CrusherFeed.Glass, 0).ToArray();
        var firstBlend = new[] { 68, 18, 5, 4, 5 };
        var firstBatch = TrialAlloy.Plan(new[] { scrap, glass }, firstBlend, out _);
        Check(firstBatch != null && firstBatch.Spent.SequenceEqual(firstBlend));
        Check(TrialAlloy.Plan(new[] { scrap }, new[] { 75, 10, 5, 5, 5 }, out _) != null);
        RunStartingStock(firstBlend);
        VerifyMiddleBlends();
        var proportions = new[] { 64, 18, 8, 8, 2 };
        var fifty = RodMaterial.ForOutput(proportions, 2);
        var cast = RodCondition.Evaluate(fifty, RodProcess.Cast);
        var tempered = RodCondition.Evaluate(fifty, RodProcess.Temper);
        var source = new GameSlotInventory(3, 3);
        var power = new GameSlotInventory();
        var tray = new GameGridInventory(6, 4);
        var toolSlot = new GameSlotInventory(2, 2);
        var cell = power.Put(new GameItem("energy_credit") { Charge = 12 });
        var handStock = source.Put(Stock(cast));
        Check(LowerFoundry.Form(source, power, tray, LowerFoundry.HandTool) == MineralStop.Ready);
        var handTool = tray.childItems.Single();
        Check(handStock.unitCount == 0 && handTool.identifier == "corp_presence_" + LowerFoundry.HandTool && cell.Charge == 6);
        Check(RodCondition.Read(handTool) == cast);
        var insertStock = source.Put(Stock(tempered));
        tray.Capacity = 1;
        Check(LowerFoundry.Form(source, power, tray, LowerFoundry.Insert) == MineralStop.Full);
        Check(insertStock.unitCount == 1 && tray.childItems.Count == 1 && cell.Charge == 6);
        tray.Capacity = 2;
        Check(LowerFoundry.Form(source, power, tray, LowerFoundry.Insert) == MineralStop.Ready);
        var insert = tray.childItems.Last();
        Check(insertStock.unitCount == 0 && cell.Charge == 0 && LowerFoundry.Remaining(insert) == 12);
        tray.Expel(insert);
        toolSlot.Put(insert);

        var whole = source.Put(Stock(cast));
        tray.Capacity = 3;
        Check(LowerFoundry.Cut(source, toolSlot, tray) == MineralStop.Full);
        Check(whole.unitCount == 1 && tray.childItems.Count == 1 && LowerFoundry.Remaining(insert) == 12);
        tray.Capacity = 4;
        Check(LowerFoundry.Cut(source, toolSlot, tray) == MineralStop.Ready);
        var segments = tray.childItems.Skip(1).Select(RodCondition.Read).ToArray();
        Check(whole.unitCount == 0 && LowerFoundry.Remaining(insert) == 11);
        Check(segments.Select(x => x.Material.PowderPoints).SequenceEqual(new[] { 25m, 15m, 10m }));
        Check(segments.Select(x => x.Material).Aggregate((left, right) => left.Add(right)) == fifty);
        Check(segments.All(x => x.Assay == cast.Assay && x.Process == cast.Process));
        var nextStock = Stock(RodCondition.Evaluate(RodMaterial.ForOutput(firstBatch.Spent, 2), RodProcess.Cast));
        Check(LowerFoundry.Segments(RodCondition.Read(nextStock))[0].Core is { Load: >= 50, Wear: >= 40, Brittleness: <= 10 });
        nextStock.Destroy();
        toolSlot.Expel(insert);
        source.Put(Stock(cast));
        Check(LowerFoundry.Cut(source, toolSlot, tray) != MineralStop.Ready && LowerFoundry.Remaining(insert) == 11);
        Console.WriteLine("PASS lower foundry: formed hand tool and fatigue insert, stock transfer, full-tray retries, three conserved cuts and physical wear.");
    }

    private static void VerifyDisabledProductionTags()
    {
        var sinter = SinteringStation.Definition.Shell();
        const string job = "CORP_SINTERING_ROD_JOB";
        // Native saves keep the values of disabled tags.
        sinter.ModifyTag(job, t => t.SetString("densify"));
        Check(sinter.GetTagReadonly(job).GetString() == "densify" && !RodTreatmentJob.HasQueue(sinter));
        sinter.ModifyTag(job, t => t.Enable());
        Check(RodTreatmentJob.Read(sinter) == RodProcess.Densify);

        var sleeve = Goods.Make(RodMaterial.FeedSleeve);
        const string oil = "CORP_SLEEVE_OIL";
        sleeve.ModifyTag(oil, t => t.SetInt(1));
        Check(sleeve.GetTagReadonly(oil).GetInt() == 1 && SleeveOiling.Oil(sleeve) == 0);
        sleeve.ModifyTag(oil, t => t.Enable());
        Check(SleeveOiling.Oil(sleeve) == 1);

        sleeve.ModifyTag(RodCondition.ScoredSleeveTag, t => t.SetInt(1));
        Check(!RodCondition.IsScoredSleeve(sleeve));
        var alloy = new RodMaterial(82, 12, 6, 0, 0);
        var bare = RodCondition.Evaluate(alloy, RodProcess.Temper);
        var contact = Goods.Make(RodMaterial.WetContact);
        var jacket = new RodJacket(new RodMaterial(8, 6, 2, 0, 0), alloy, RodProcess.Harden);
        var clad = RodCondition.WithJacket(bare, jacket);
        clad.WriteFormed(contact);
        string oldMass = contact.GetTagReadonly(RodJacket.MassTag).GetString();
        string oldAssay = contact.GetTagReadonly(RodJacket.AssayTag).GetString();
        RodJacket.Wear(contact, clad, (int)(jacket.Material.PowderPoints * 2));
        contact.ModifyTag(RodJacket.MassTag, t => t.SetString(oldMass));
        contact.ModifyTag(RodJacket.AssayTag, t => t.SetString(oldAssay));
        contact.ModifyTag(RodJacket.ProcessTag, t => t.SetString("harden"));
        Check(!RodJacket.HasTags(contact) && RodCondition.Read(contact) == bare);
        contact.ModifyTag(RodJacket.MassTag, t => t.Enable());
        Check(RodCondition.Read(contact) == null); // Half an enabled jacket record is corrupt.
        contact.ModifyTag(RodJacket.AssayTag, t => t.Enable());
        Check(RodJacket.Read(contact)?.Process == RodProcess.Cast);

        var freshBar = Goods.Make(SinteringRecipes.TrialRod);
        alloy.Write(freshBar);
        freshBar.ModifyTag(RodCondition.ProcessTag, t => t.SetString("temper"));
        Check(RodCondition.Read(freshBar)?.Process == RodProcess.Cast);
        var unrecorded = Goods.Make(SinteringRecipes.TrialRod);
        unrecorded.ModifyTag(RodMaterial.Tag, t => t.SetString(freshBar.GetTagReadonly(RodMaterial.Tag).GetString()));
        Check(RodMaterial.Read(unrecorded) == null);
        var support = Goods.Make(RodMaterial.ClassifierSupport);
        bare.WriteFormed(support);
        support.ModifyTag("CORP_STOCK_TRUED", t => t.SetInt(1));
        Check(RodCondition.CanTrue(bare) && RodCondition.Read(support)?.Trued == false);

        var fatigue = RodCondition.Evaluate(RodMaterial.ForOutput(TrialAlloy.MechanicalBlend(), 2), RodProcess.Temper);
        foreach (var (stock, capacity) in new[] { (RodCondition.Evaluate(alloy, RodProcess.Cast), 8), (fatigue, 12) })
        {
            var insert = Goods.Make(LowerFoundry.Insert);
            stock.WriteFormed(insert);
            insert.ModifyTag("CORP_FOUNDRY_CUTS_REMAINING", t => t.SetInt(capacity));
            Check(LowerFoundry.Remaining(insert) == 0);
            insert.ModifyTag("CORP_FOUNDRY_CUTS_REMAINING", t => t.Enable());
            Check(LowerFoundry.Remaining(insert) == capacity);
        }
        Console.WriteLine("PASS native disabled tags: stale treatment, oil, scored, jacket, process, stock, truing and batch payloads remain inactive.");
    }

    private static void RunStartingStock(int[] blend)
    {
        var sinter = SinteringStation.Definition.Shell();
        ((GameSlotInventory)sinter.Slot("power")).Put(new GameItem("energy_credit") { Charge = 12 });
        var feedSlots = (GameSlotInventory[])sinter.contentWindow.childElement.GetPanel("input").Content;
        var metal = feedSlots[0].Put(Crush("scrap_metal"));
        var glass = feedSlots[1].Put(Crush("empty_beer_bottle"));
        TrialAlloy.Save(sinter, blend);
        sinter.ModifyTag("CORP_SINTERING_RECIPE", t => t.Enable().SetString(SinteringRecipes.TrialRod));
        sinter.Night();
        var found = sinter.Slot("output").childItems.ToArray();
        Check(found.Length == 2 && metal.Parts.Sum() + glass.Parts.Sum() == 100);
        var feed = new GameSlotInventory(3, 3);
        var power = new GameSlotInventory();
        power.Put(new GameItem("energy_credit") { Charge = 12 });
        var output = new GameGridInventory(6, 4);
        var mount = new GameSlotInventory(2, 2);
        var production = new[] { feed };
        var noFixture = new GameSlotInventory();
        sinter.Slot("output").Expel(found[0]);
        feed.Put(found[0]);
        AlloyForms.Craft(RodMaterial.ShortRod, production, output, noFixture);
        var halves = output.childItems.ToArray();
        Check(halves.Length == 2);
        output.Expel(halves[0]);
        feed.Put(halves[0]);
        Check(LowerFoundry.Form(feed, power, output, LowerFoundry.HandTool) == MineralStop.Ready);
        output.Expel(halves[1]);
        feed.Put(halves[1]);
        Check(LowerFoundry.Form(feed, power, output, LowerFoundry.Insert) == MineralStop.Ready);
        var tool = output.childItems.Last();
        output.Expel(tool);
        mount.Put(tool);
        sinter.Slot("output").Expel(found[1]);
        feed.Put(found[1]);
        Check(LowerFoundry.Cut(feed, mount, output) == MineralStop.Ready && LowerFoundry.Remaining(tool) == 7);
        var cutStock = output.childItems[1];
        output.Expel(cutStock);
        feed.Put(cutStock);
        AlloyForms.Craft(RodMaterial.FeedShaft, production, output, noFixture);
        var shaft = output.childItems.Single(i => i.identifier == "corp_presence_" + RodMaterial.FeedShaft);
        Check(RodCondition.Read(shaft).Material.PowderPoints == 22.5m);
        VerifyMiddleQualification(shaft, output, feed, mount);
        Console.WriteLine("PASS raw scrap and bottle through crusher, sinter, both tools, three cuts and a feed shaft.");
    }

    private static void VerifyMiddleQualification(GameItem shaft, GameGridInventory output,
        GameSlotInventory feed, GameSlotInventory mount)
    {
        var workshop = CorpState.Current.Workshop;
        var previousKit = workshop.CenKit;
        int previousRemaining = workshop.CenKitRemaining;
        workshop.CenKit = WorkshopState.FoundryKit;
        workshop.CenKitRemaining = 0;
        Check(!LowerFoundry.MiddleUnlocked(workshop));
        Check(LowerFoundry.QualifyMiddle(feed, mount) == MineralStop.Insufficient);
        output.Expel(shaft);
        feed.Put(shaft);
        GameItem insert = mount.childItem;
        mount.Expel(insert);
        Check(LowerFoundry.QualifyMiddle(feed, mount) == MineralStop.Insufficient);
        mount.Put(insert);
        Check(LowerFoundry.QualifyMiddle(feed, mount) == MineralStop.Ready);
        Check(LowerFoundry.MiddleUnlocked(workshop) && workshop.FoundryShaftSampleId == shaft.GetUniqueID()
            && shaft.parentInventory == feed && LowerFoundry.Remaining(insert) == 7);
        feed.Expel(shaft);
        Check(LowerFoundry.QualifyMiddle(feed, mount) == MineralStop.Ready && workshop.FoundryShaftSampleId == shaft.GetUniqueID());
        workshop.CenKitRemaining = 1;
        Check(!workshop.Valid() && !LowerFoundry.MiddleUnlocked(workshop));
        workshop.FoundryShaftSampleId = null;
        workshop.CenKit = previousKit;
        workshop.CenKitRemaining = previousRemaining;
    }

    internal static void VerifyMarket()
    {
        var root = CorpState.Current;
        LowerMachinist.Starter = false;
        LowerMachinist.SecondVisit = false;
        var offer = WorkshopSaleOffer.Find("silica");
        Check(!WorkshopSaleQuote.Unlocked(offer, root));
        LowerMachinist.Starter = true;
        Check(WorkshopSaleQuote.Unlocked(offer, root));
        Check(!WorkshopSaleQuote.Unlocked(WorkshopSaleOffer.BatchRod, root));
        Check(!WorkshopSaleQuote.Unlocked(WorkshopSaleOffer.Find("wire"), root));

        var shop = EmporiumEntry.Instance;
        shop.ListedOutput = shop.frontInvinvElement;
        var box = Goods.Make(PowderBox.Key);
        box.Parts = new[] { 0, 119, 0, 0, 0 };
        shop.ListedOutput.Put(box);
        int cash = SaveSlot.CurrentStore.GetCash();
        var quote = new WorkshopSaleQuote(offer);
        Check(quote.Amount == 40 && quote.Submit() == SaleStatus.Paid);
        Check(box.Parts.SequenceEqual(new[] { 0, 59, 0, 0, 0 }) && SaveSlot.CurrentStore.GetCash() == cash + 40);
        root.Workshop = JsonSerializer.Deserialize<WorkshopState>(JsonSerializer.Serialize(root.Workshop));
        Check(new WorkshopSaleQuote(offer).Submit() == SaleStatus.DailyLimit && SaveSlot.CurrentStore.GetCash() == cash + 40);

        root.Workshop.CenKit = WorkshopState.FoundryKit;
        root.Workshop.CenKitRemaining = 0;
        root.Workshop.FoundryShaftSampleId = 717;
        var bar = Stock(RodCondition.Evaluate(RodMaterial.ForOutput(TrialAlloy.MechanicalBlend(), 2), RodProcess.Temper));
        shop.ListedOutput.Put(bar);
        Check(WorkshopSaleQuote.Unlocked(WorkshopSaleOffer.BatchRod, root));
        Check(new WorkshopSaleQuote(WorkshopSaleOffer.FatigueRod, bar).Submit() == SaleStatus.Paid);
        Check(bar.parentInventory == null && SaveSlot.CurrentStore.GetCash() == cash + 130 && box.Parts[1] == 59);
        Console.WriteLine("PASS preview market: starter powder sale, independent middle-tier alloy quote and no repeated payout after reload.");
    }

    internal static void VerifyMeridianReferral()
    {
        var root = CorpState.Current;
        var shop = EmporiumEntry.Instance.frontInvinvElement;
        var offer = WorkshopSaleOffer.MeridianFeederSpec;
        int cash = SaveSlot.CurrentStore.GetCash();
        StoreStation.Day = 19;
        var stock = RodCondition.Evaluate(RodMaterial.ForOutput(TrialAlloy.DefaultBlend(), 2), RodProcess.Cast);
        var feed = new GameSlotInventory(3, 3);
        var output = new GameGridInventory(6, 4);
        var fixture = new GameSlotInventory();
        feed.Put(Stock(stock));
        AlloyForms.Craft(RodMaterial.ShortRod, new[] { feed }, output, fixture);
        var segment = output.childItems.First();
        output.Expel(segment);
        feed.Put(segment);
        AlloyForms.Craft(RodMaterial.FeedShaft, new[] { feed }, output, fixture);
        var shaft = output.childItems.Single(item => item.identifier == offer.ItemId);
        output.Expel(shaft);
        shop.Put(shaft);

        var trial = new FeederTrialState { LoanId = 972, ToolsRemaining = 0, Batches = 2, LastNight = 18 };
        root.Workshop.FeederTrial = trial;
        Check(!WorkshopSaleQuote.Unlocked(offer, root));
        Check(new WorkshopSaleQuote(offer, shaft).Submit() == SaleStatus.Unavailable);
        trial.Returned = true;
        trial.ReturnInFlight = true;
        Check(!WorkshopSaleQuote.Unlocked(offer, root) && shaft.parentInventory == shop);
        trial.ReturnInFlight = false;
        Check(WorkshopSaleQuote.Unlocked(offer, root));
        Check(!MeridianIndustrial.Eligible(root));
        var tooLight = Goods.Make(RodMaterial.FeedShaft);
        stock.WriteFormed(tooLight);
        new RodMaterial(20, 0, 0, 0, 0).Write(tooLight);
        stock.Assay.Write(tooLight, RodMaterial.AssayTag);
        shop.Put(tooLight);
        Check(new WorkshopSaleQuote(offer, tooLight).Check() == SaleStatus.Short);
        Check(new WorkshopSaleQuote(offer, shaft).Submit() == SaleStatus.Paid);
        Check(trial.Handbook && shaft.parentInventory == null && SaveSlot.CurrentStore.GetCash() == cash + 120);
        root.Workshop = JsonSerializer.Deserialize<WorkshopState>(JsonSerializer.Serialize(root.Workshop));
        Check(root.Workshop.FeederTrial.Handbook && new WorkshopSaleQuote(offer, shaft).Submit() == SaleStatus.TrialSettled);
        Check(SaveSlot.CurrentStore.GetCash() == cash + 120 && tooLight.parentInventory == shop);
        Console.WriteLine("PASS preview referral: returned feeder, qualified physical shaft, service handbook and one 68-credit payout across reload.");
    }

#if LOWER_FOUNDRY_PREVIEW
    private static void VerifyPrecisionWorkbench()
    {
        var counter = EmporiumEntry.Instance.frontInvinvElement;
        var bench = LowerFoundryWindows.Workbench();
        bench.identifier = "corp_presence_" + CraftingStation.Key;
        counter.Put(bench);
        var input = (GameSlotInventory)bench.Slot("input");
        var output = (GameGridInventory)bench.Slot("output");
        var fixture = (GameSlotInventory)bench.Slot("service_fixture");
        var controls = (MachineryTabs)bench.contentWindow.childElement.GetPanel("control").Content;
        var middle = controls.Panels[1].Items.OfType<MachineryButton>().Last();
        var upper = controls.Panels[2].Items.OfType<MachineryButton>().ToArray();
        var upperText = controls.Panels[2].Items.OfType<MachineryText>().Single();
        var material = new RodMaterial(68, 8, 15, 8, 1);
        var stock = RodCondition.Evaluate(material, RodProcess.Temper);

        GameItem Take(string id)
        {
            var item = output.childItems.Single(candidate => Goods.IdOf(candidate) == id);
            output.Expel(item);
            return item;
        }
        GameItem Roll(decimal expected)
        {
            controls.Select(1);
            bench.contentWindow.Show();
            input.Put(Stock(stock));
            upper[1].Click();
            Check(output.childItems.Count == 0);
            middle.Click();
            Check(output.childItems.Any(item => Goods.IdOf(item) == RodMaterial.Strip));
            var strip = Take(RodMaterial.Strip);
            var mass = RodMaterial.Read(strip);
            Check(mass.PowderPoints == expected && mass.Add(RodMaterial.Read(Take(RodMaterial.Offcut))) == material);
            return strip;
        }

        var strip = Roll(40);
        controls.Select(2);
        bench.contentWindow.Show();
        for (int n = 0; n < LowerFoundry.UpperRecipes.Length
            && !upperText.Text.StartsWith(Goods.NameOf(RodMaterial.ClassifierSupport) + "\n"); n++) upper[0].Click();
        Check(upperText.Text.StartsWith(Goods.NameOf(RodMaterial.ClassifierSupport) + "\n"));
        input.Put(strip);
        upper[1].Click();
        var support = Take(RodMaterial.ClassifierSupport);
        Check(MachineService.IsPrecisionSupport(support)
            && RodMaterial.Read(support).Add(RodMaterial.Read(Take(RodMaterial.Offcut))) == RodMaterial.Read(strip));
        Check(!GraphUtils.CanAccept(fixture, support));
        Check(MachineService.TryOpen(DirectoryMaster.Item("screwdriver", true), bench) && GraphUtils.CanAccept(fixture, support));
        fixture.Put(support);
        MachineService.Close(bench);
        Check(fixture.mayInventoryRemoveItemFunc(support, fixture) == false);
        Roll(42.5m);
        Check(fixture.childItem == support);
        counter.Expel(bench);
        Console.WriteLine("PASS preview precision workbench: the first click on silently restored middle and upper tabs forms stock; a trued support raises the same 50-point roll from 40 to 42.5 points, preserving all five components.");
    }

    internal static void VerifyUpperWorkshop()
    {
        var root = CorpState.Current;
        var state = root.Workshop.FeederTrial;
        root.Workshop.FeederTrial = null;
        Check(!IndustrialWorkbench.Learned(LowerFoundry.FrameForm) && !IndustrialWorkbench.Learned(IndustrialPump.Key));
        Check(!WaterStationRepair.Unlocked(root) && WaterStationRepair.Claim() == SaleStatus.Unavailable);
        root.Workshop.FeederTrial = state;
        Check(IndustrialWorkbench.Learned(LowerFoundry.FrameForm) && IndustrialWorkbench.Learned(IndustrialPump.Key));
        ShellForecastChecks.Run();
        VerifyPrecisionWorkbench();
        Check(root.Workshop.FirstOverhaul == null && WaterStationRepair.Unlocked(root));
        Check(!IndustrialWorkbench.Learned(CoreCalibration.Key)
            && !IndustrialWorkbench.Learned(FoldedFactory.Key)
            && MeridianCoreIntake.Claim(IndustrialCoreKind.Timing) == SaleStatus.Unavailable);

        var bench = LowerFoundryWindows.Workbench();
        var primary = (GameSlotInventory)bench.Slot("input");
        var mate = (GameSlotInventory)bench.Slot("foundry_assembly_mate");
        var tray = (GameGridInventory)bench.Slot("output");
        var inputs = new[] { primary, mate };
        var fixture = new GameSlotInventory();
        void Craft(string key) => IndustrialWorkbench.Craft(key, inputs, null, tray, fixture);
        GameItem Take(string id)
        {
            var item = tray.childItems.Single(i => i.identifier == "corp_presence_" + id);
            tray.Expel(item);
            return item;
        }

        var bar = RodMaterial.ForOutput(TrialAlloy.DefaultBlend(), 2);
        primary.Put(Stock(RodCondition.Evaluate(bar, RodProcess.Cast)));
        Craft(RodMaterial.Strip);
        var strip = Take(RodMaterial.Strip);
        Take(RodMaterial.Offcut);
        primary.Put(strip);
        tray.Capacity = 1;
        Craft(LowerFoundry.FrameForm);
        Check(strip.unitCount == 1 && tray.childItems.Count == 0);
        tray.Capacity = 9;
        Craft(LowerFoundry.FrameForm);
        var frame = Take(IndustrialGoods.Frame);
        var frameMass = RodCondition.Read(frame).Material;
        Check(frameMass.PowderPoints == 32 && frameMass.Add(RodMaterial.Read(Take(RodMaterial.Offcut))) == RodMaterial.Read(strip));

        var conductive = RodMaterial.ForOutput(TrialAlloy.ConductiveBlend(), 2);
        primary.Put(Stock(RodCondition.Evaluate(conductive, RodProcess.Densify)));
        Craft(RodMaterial.WireBlank);
        var wire = Take(RodMaterial.WireBlank);
        Take(RodMaterial.Offcut);
        primary.Put(wire);
        Craft(LowerFoundry.ContactForm);
        var contact = Take(IndustrialGoods.Contact);
        var contactMass = RodCondition.Read(contact).Material;
        Check(contactMass.PowderPoints == 18 && contactMass.Add(RodMaterial.Read(Take(RodMaterial.Offcut))) == RodMaterial.Read(wire));

        primary.Put(frame);
        var legacyContact = Goods.Make(IndustrialGoods.Contact);
        Check(!GraphUtils.CanAccept(mate, legacyContact));
        var oldSlot = new GameSlotInventory();
        oldSlot.Put(legacyContact);
        IndustrialWorkbench.Craft(IndustrialPump.Key, new[] { primary, oldSlot }, null, tray, fixture);
        Check(frame.unitCount == 1 && legacyContact.unitCount == 1 && tray.childItems.Count == 0);
        mate.Put(contact);
        tray.Capacity = 0;
        Craft(IndustrialPump.Key);
        Check(frame.unitCount == 1 && contact.unitCount == 1);
        tray.Capacity = 9;
        var lighterFrame = frameMass.TakeAway(new RodMaterial(1, 0, 0, 0, 0));
        GraphUtils.AfterAccept = (_, item) =>
        {
            if (item.identifier == "corp_presence_" + IndustrialPump.Key) lighterFrame.Write(frame);
        };
        try { Craft(IndustrialPump.Key); }
        finally { GraphUtils.AfterAccept = null; }
        Check(frame.unitCount == 1 && contact.unitCount == 1 && tray.childItems.Count == 0);
        frameMass.Write(frame);
        Craft(IndustrialPump.Key);
        var pump = Take(IndustrialPump.Key);
        Check(frame.unitCount == 0 && contact.unitCount == 0 && IndustrialPump.BodyMaterial(pump) == frameMass.Add(contactMass));
        string body = pump.GetTagReadonly("CORP_PUMP_BODY_MATERIAL").GetString();
        var reopened = Goods.Make(IndustrialPump.Key);
        reopened.ModifyTag("CORP_PUMP_BODY_MATERIAL", t => t.Enable().SetString(body));
        Check(IndustrialPump.BodyMaterial(reopened) == frameMass.Add(contactMass));
        var counter = EmporiumEntry.Instance.backInvinvElement;
        counter.Put(pump);
        var legacyPump = counter.Put(Goods.Make(IndustrialPump.Key));
        Check(WaterStationRepair.EligibleBuiltPump(pump) && !WaterStationRepair.EligibleBuiltPump(legacyPump));
        Craft(IndustrialPump.Key);
        Check(tray.childItems.Count == 0);
        Console.WriteLine("PASS upper workshop: tracked strip and wire into frame/contact/pump, five-component balance, blocked output retry and body record reload.");

        EmporiumEntry.Instance.ListedOutput = counter;
        counter.Capacity = counter.childItems.Count;
        Check(WaterStationRepair.Claim() == SaleStatus.Short && root.Workshop.PumpRepair == null);
        counter.Capacity += 5;
        Check(WaterStationRepair.Claim() == SaleStatus.Ready);
        var loan = WaterStationRepair.Find();
        int loanId = loan.uniqueId;
        var predated = JsonSerializer.Deserialize<WorkshopState>(JsonSerializer.Serialize(root.Workshop));
        predated.PumpRepair.IssuedDay = state.Spec.CompletedDay.Value - 1;
        Check(!predated.Valid());
        ReloadReceipt();
        Check(WaterStationRepair.Claim() == SaleStatus.Ready && WaterStationRepair.Find() == loan
            && root.Workshop.PumpRepair.PumpId == loanId && !WaterStationRepair.EligibleBuiltPump(loan));

        var mechanical = RodMaterial.ForOutput(TrialAlloy.MechanicalBlend(), 2);
        var denseWire = RodCondition.Evaluate(conductive, RodProcess.Densify);
        var tempered = RodCondition.Evaluate(mechanical, RodProcess.Temper);
        var shellStock = RodCondition.Evaluate(RodMaterial.ForOutput(new[] { 66, 12, 18, 3, 1 }, 2), RodProcess.Cast);
        Check(IndustrialPump.PressureStock(shellStock));
        var tool = DirectoryMaster.Item("screwdriver", true);
        var oldSleeve = ((GameSlotInventory)loan.Slot("sleeve")).childItem;
        Check(!SleeveOiling.Accept(oldSleeve));
        var oldCoil = ((GameSlotInventory)loan.Slot("coil")).childItem;
        var loanCell = LoadWater(loan, 30, 120_000);
        Push(loan, 0);
        Check(loanCell.Charge == 30 && IndustrialPump.Passed(loan, IndustrialPump.Test.Flow) == null);
        Check(MachineService.TryOpen(tool, loan));
        loan.Slot("sleeve").Expel(oldSleeve);
        Oil(Fit(loan, "sleeve", RodMaterial.FeedSleeve, RodCondition.Evaluate(mechanical, RodProcess.Densify)));
        MachineService.Close(loan);
        Push(loan, 0);
        Push(loan, 1);
        Check(loanCell.Charge == 0 && ((GameSlotInventory)loan.Slot("coil")).childItem == oldCoil);
        Check(WaterStationRepair.Check(out _) == SaleStatus.Outstanding);
        UnloadWater(loan, 120_000);
        int cash = SaveSlot.CurrentStore.GetCash();
        Check(WaterStationRepair.Check(out int repairPay) == SaleStatus.Ready && repairPay == WaterPumpRepairState.BasePay);
        SaveSlot.CurrentStore.PayoutLimit = 80;
        try { Check(WaterStationRepair.Submit(repairPay) == SaleStatus.Partial); }
        finally { SaveSlot.CurrentStore.PayoutLimit = null; }
        ReloadReceipt();
        Check(SaveSlot.CurrentStore.GetCash() == cash + 80 && loan.parentInventory == null
            && !WaterStationRepair.EngineeringCleared(root) && !IndustrialWorkbench.Learned(CoreCalibration.Key));
        Check(WaterStationRepair.Submit() == SaleStatus.Paid && WaterStationRepair.Claim() == SaleStatus.TrialSettled);
        ReloadReceipt();
        Check(WaterStationRepair.Submit() == SaleStatus.TrialSettled && WaterStationRepair.EngineeringCleared(root)
            && SaveSlot.CurrentStore.GetCash() == cash + repairPay);
        Console.WriteLine("PASS preview water station repair: counter full, unique loan on reload, fitted sleeve, 120 mL wet test, partial payout and one final receipt.");

        // Exercise the other order choice from before issue, with the same real workbench-built pump.
        root.Workshop.PumpRepair = null;
        Check(MachineService.TryOpen(tool, pump));
        Fit(pump, "shaft", RodMaterial.FeedShaft, tempered);
        Oil(Fit(pump, "sleeve", RodMaterial.FeedSleeve, RodCondition.Evaluate(mechanical, RodProcess.Densify)));
        Fit(pump, "coil", RodMaterial.IndustrialCoil, denseWire);
        Fit(pump, "basket", RodMaterial.FilterBasket, denseWire);
        Fit(pump, "shell", RodMaterial.PressureShell, shellStock);
        MachineService.Close(pump);
        var buildCell = LoadWater(pump, 37, 160_000);
        Push(pump, 0);
        Push(pump, 1);
        Check(WaterStationRepair.Check(out _, pump) == SaleStatus.Short);
        Push(pump, 2);
        Check(buildCell.Charge == 0);
        UnloadWater(pump, 160_000);
        Check(WaterStationRepair.Check(out int buildPay, pump) == SaleStatus.Ready
            && buildPay == WaterPumpRepairState.BaseBuildPay + WaterPumpRepairState.LowLossBonus);
        Check(WaterStationRepair.Submit(buildPay + 1, pump) == SaleStatus.Changed && pump.parentInventory == counter);
        Check(WaterStationRepair.Submit(buildPay, pump) == SaleStatus.Paid);
        ReloadReceipt();
        Check(WaterStationRepair.Submit(buildPay, pump) == SaleStatus.TrialSettled && pump.parentInventory == null
            && root.Workshop.PumpRepair.FabricatedPumpId == pump.uniqueId && root.Workshop.PumpRepair.PumpId == 0
            && SaveSlot.CurrentStore.GetCash() == cash + repairPay + buildPay);
        Console.WriteLine("PASS preview water station installation: real assembled pump, 160 mL/37 charge, pressure gate, stale quote and one 360-credit payment after reload.");

        Check(IndustrialWorkbench.Learned(CoreCalibration.Key));
        Check(IndustrialWorkbench.Learned(FoldedFactory.Key));
        Check(IndustrialWorkbench.Learned(PhaseRecoveryStation.Winch) && IndustrialWorkbench.Learned(PhaseRecoveryStation.Drive)
            && IndustrialWorkbench.Learned(PhaseRecoveryStation.Key) && IndustrialWorkbench.Learned(JointWaterWork.Kit));
        Check(MeridianCoreIntake.Claim(IndustrialCoreKind.Timing) == SaleStatus.Ready);
        var timing = counter.childItems.Single(i => Goods.IdOf(i) == MeridianCoreIntake.TimingFeed);
        var intake = root.Workshop.CoreIntake;
        root.Workshop.CoreIntake = JsonSerializer.Deserialize<CoreIntakeState>(JsonSerializer.Serialize(intake));
        Check(MeridianCoreIntake.Claim(IndustrialCoreKind.Timing) == SaleStatus.TrialSettled
            && MeridianCoreIntake.IsIssued(root, timing, IndustrialCoreKind.Timing));

        primary.Put(Stock(RodCondition.Evaluate(bar, RodProcess.Cast)));
        Craft(RodMaterial.Strip);
        primary.Put(Take(RodMaterial.Strip));
        Take(RodMaterial.Offcut);
        Craft(LowerFoundry.FrameForm);
        var rigFrame = Take(IndustrialGoods.Frame);
        Take(RodMaterial.Offcut);
        var rigCoil = MakeCoil();
        primary.Put(rigFrame);
        Check(GraphUtils.CanAccept(mate, rigCoil));
        mate.Put(rigCoil);
        var rigMass = RodMaterial.Read(rigFrame).Add(RodMaterial.Read(rigCoil));
        Craft(CoreCalibration.Key);
        var rig = Take(CoreCalibration.Key);
        Check(rigFrame.unitCount == 0 && rigCoil.unitCount == 0 && CoreCalibration.AssemblyMaterial(rig) == rigMass);
        counter.Put(rig);

        var replacement = MakeCoil();
        var coreCell = ((GameSlotInventory)rig.Slot("power")).Put(new GameItem("energy_credit") { Charge = 20 });
        counter.Expel(timing);
        ((GameSlotInventory)rig.Slot("input")).Put(timing);
        ((GameSlotInventory)rig.Slot("part")).Put(replacement);
        Push(rig, 1);
        Check(coreCell.Charge == 20 && timing.unitCount == 1);
        CoreCalibrationBoundaryChecks.Pretest(rig, IndustrialCoreKind.Timing);
        Check(coreCell.Charge == 12);
        CoreCalibrationBoundaryChecks.VerifyBoundaries(rig, IndustrialCoreKind.Timing);
        var rigOutput = (GameGridInventory)rig.Slot("output");
        rigOutput.Capacity = 0;
        Push(rig, 1);
        Check(coreCell.Charge == 12 && timing.unitCount == 1 && replacement.unitCount == 1);
        rigOutput.Capacity = 1;
        Push(rig, 1);
        Check(coreCell.Charge == 0 && timing.unitCount == 0 && replacement.unitCount == 0
            && CoreCalibration.IsVerified(rigOutput.childItems.Single(), IndustrialCoreKind.Timing));
        Push(rig, 1);
        Check(rigOutput.childItems.Count == 1 && MeridianCoreIntake.Claim(IndustrialCoreKind.Timing) == SaleStatus.TrialSettled);
        Console.WriteLine("PASS preview core calibration: recorded frame/coil rig, unique original, pretest and full-output retry, one physical verified timing core.");

        var verified = rigOutput.childItems.Single();
        var drive = (GameSlotInventory)bench.Slot("foundry_terminal_drive");
        var core = (GameSlotInventory)bench.Slot("foundry_terminal_core");
        var tabs = (MachineryTabs)bench.contentWindow.childElement.GetPanel("control").Content;
        Check(!GraphUtils.CanAccept(core, verified));
        tabs.SelectTab(2);
        Check(!GraphUtils.CanAccept(core, verified)); // First upper recipe is a non-terminal operation.
        var upperButtons = tabs.Panels[2].Items.OfType<MachineryButton>().ToArray();
        for (int i = 0; i < LowerFoundry.UpperRecipes.Length && !GraphUtils.CanAccept(core, verified); i++) upperButtons[0].Click();
        Check(!GraphUtils.CanAccept(core, Goods.Make(MeridianCoreIntake.TimingCore)) && GraphUtils.CanAccept(core, verified));
        tabs.SelectTab(0);
        Check(!GraphUtils.CanAccept(core, verified));
        tabs.SelectTab(2);
        var factoryCoil = MakeCoil();
        primary.Put(Stock(shellStock));
        Craft(RodMaterial.Strip);
        primary.Put(Take(RodMaterial.Strip));
        Take(RodMaterial.Offcut);
        Craft(RodMaterial.PressureShell);
        var shell = Take(RodMaterial.PressureShell);
        Take(RodMaterial.Offcut);
        primary.Put(Stock(tempered));
        Craft(RodMaterial.ShortRod);
        var shortStock = tray.childItems.ToArray();
        foreach (var item in shortStock) tray.Expel(item);
        primary.Put(shortStock[0]);
        Craft(RodMaterial.FeedShaft);
        var shaft = Take(RodMaterial.FeedShaft);
        Take(RodMaterial.Offcut);
        Check(GraphUtils.CanAccept(drive, shaft) && GraphUtils.CanAccept(primary, shell) && GraphUtils.CanAccept(mate, factoryCoil));
        primary.Put(shell);
        mate.Put(factoryCoil);
        drive.Put(shaft);
        rigOutput.Expel(verified);
        core.Put(verified);
        var terminalInputs = new[] { primary, mate, drive, core };
        int day = StoreStation.Day;
        StoreStation.Day = root.Workshop.FoundryServiceDay.Value - 1;
        upperButtons[1].Click();
        Check(tray.childItems.Count == 0 && terminalInputs.All(slot => slot.childItem?.unitCount == 1)
            && !core.mayInventoryAddItemFunc(verified, core) && !drive.mayInventoryAddItemFunc(shaft, drive));
        StoreStation.Day = day;
        tray.Capacity = 0;
        upperButtons[1].Click();
        Check(terminalInputs.All(slot => slot.childItem?.unitCount == 1));
        tray.Capacity = 9;
        FoldedAssemblyChecks.Run(terminalInputs, tray, fixture);
        IndustrialWorkbench.Craft(FoldedFactory.Key, terminalInputs, null, tray, fixture);
        var factory = Take(FoldedFactory.Key);
        Check(shell.unitCount == 0 && factoryCoil.unitCount == 0 && shaft.unitCount == 0 && verified.unitCount == 0);
        counter.Put(factory);
        var foldedPlate = VerifyFactoryNight(factory);
        LowerFoundryPhaseChecks.Run(bench, rig, foldedPlate, counter);

        GameItem MakeCoil()
        {
            primary.Put(Stock(denseWire));
            Craft(RodMaterial.WireBlank);
            primary.Put(Take(RodMaterial.WireBlank));
            Take(RodMaterial.Offcut);
            Craft(RodMaterial.IndustrialCoil);
            Take(RodMaterial.Offcut);
            return Take(RodMaterial.IndustrialCoil);
        }

        void ReloadReceipt()
        {
            var loaded = JsonSerializer.Deserialize<WorkshopState>(JsonSerializer.Serialize(root.Workshop));
            Check(loaded.Valid());
            root.Workshop = loaded;
        }

        static GameItem Fit(GameItem machine, string slot, string key, RodCondition stock)
        {
            var item = Goods.Make(key);
            stock.WriteFormed(item);
            var inventory = (GameSlotInventory)machine.Slot(slot);
            Check(GraphUtils.CanAccept(inventory, item));
            return inventory.Put(item);
        }

        static void Oil(GameItem sleeve) => sleeve.ModifyTag("CORP_SLEEVE_OIL", tag => tag.Enable().SetInt(1));

        static GameItem LoadWater(GameItem machine, int charge, int volume)
        {
            LoadVessel("water", volume);
            LoadVessel("receiver", 0);
            return ((GameSlotInventory)machine.Slot("power")).Put(new GameItem("energy_credit") { Charge = charge });

            void LoadVessel(string slot, int amount)
            {
                var vessel = new GameItem("container");
                vessel.EnableTag("LIQUID_CONTAINER_TAG");
                vessel.EnableTag("LIQUID_CONTAINER_BASE_PRICE_TAG");
                vessel.ModifyTag("capacity", tag => tag.SetInt(160_000));
                vessel.ModifyTag("water", tag => tag.SetInt(amount));
                ((GameSlotInventory)machine.Slot(slot)).Put(vessel);
            }
        }

        static void UnloadWater(GameItem machine, int volume)
        {
            var from = (GameSlotInventory)machine.Slot("water");
            var to = (GameSlotInventory)machine.Slot("receiver");
            Check(WaterHelper.GetLiquidParts(from.childItem).Sum() == 0 && WaterHelper.GetLiquidParts(to.childItem).Sum() == volume);
            from.Expel(from.childItem);
            to.Expel(to.childItem);
            var power = (GameSlotInventory)machine.Slot("power");
            power.Expel(power.childItem);
        }

        static void Push(GameItem machine, int button) => ((object[])machine.contentWindow.childElement.GetPanel("control").Content)
            .OfType<MachineryButton>().ElementAt(button).Click();

        static GameItem VerifyFactoryNight(GameItem factory)
        {
            var crusher = Dock("crusher", MineralCrusher.Key, MineralCrusher.Definition);
            var sieve = Dock("sieve", PowderSieve.Key, PowderSieve.Definition);
            var furnace = Dock("furnace", SinteringStation.Key, SinteringStation.Definition);
            var inputs = (GameSlotInventory[])furnace.contentWindow.childElement.GetPanel("input").Content;
            var box = inputs[0].Put(Goods.Make(PowderBox.Key));
            var charge = ((GameSlotInventory)furnace.Slot("power")).Put(new GameItem("energy_credit") { Charge = 24 });
            var oven = (GameGridInventory)furnace.Slot("output");
            var pickup = (GameGridInventory)factory.Slot("pickup");
            int[] blend = TrialAlloy.MechanicalBlend();
            TrialAlloy.Save(furnace, blend);

            sieve.ModifyTag("CORP_SIEVE_RESIEVE_ONCE", tag => tag.SetBool(true));
            Check(sieve.GetTagReadonly("CORP_SIEVE_RESIEVE_ONCE").GetBool());
            Check(!PowderSieve.TailingsQueued(sieve));
            var initial = new[] { 96, 60, 50, 50, 50 };
            foreach (var (amount, index) in initial.Select((value, index) => (value, index)))
                SetBin(index, amount);
            Push(factory, 0); // Glass first; the selected preset is alloy, so use the screened bins.
            Push(factory, 1); // Reserve 30 per component.
            Push(factory, 3); // Collect the kiln output automatically.
            factory.Night();
            Check(Bins().SequenceEqual(initial) && EmptyBox() && charge.Charge == 24 && pickup.childItems.Count == 0);

            SetBin(0, 97);
            initial[0] = 97;
            StoreStation.Day++;
            Push(factory, 2); // Preserve the conductive bin.
            factory.Night();
            Check(Bins().SequenceEqual(initial) && EmptyBox() && charge.Charge == 24);
            Push(factory, 2);

            StoreStation.Day++;
            oven.Capacity = 1;
            factory.Night();
            Check(Bins().SequenceEqual(initial) && EmptyBox() && charge.Charge == 24);
            oven.Capacity = 6;
            StoreStation.Day++;
            charge.Charge = 0;
            factory.Night();
            Check(Bins().SequenceEqual(initial) && EmptyBox() && pickup.childItems.Count == 0);

            charge.Charge = 24;
            StoreStation.Day++;
            sieve.Night(); // A nested native callback can trigger the entire scheduled night.
            var output = pickup.childItems.ToArray();
            Check(output.Length == 2 && output.All(item => RodMaterial.Read(item) == RodMaterial.ForOutput(blend, 2))
                && Bins().SequenceEqual(initial.Zip(blend, (have, spent) => have - spent))
                && charge.Charge == 12 && EmptyBox() && oven.childItems.Count == 0);
            factory.Night();
            furnace.Night();
            Check(charge.Charge == 12 && pickup.childItems.SequenceEqual(output));

            var select = ((MachineryTabs)furnace.contentWindow.childElement.GetPanel("control").Content).Panels[0].Items
                .OfType<MachineryButton>().First();
            select.Click();
            var crusherCell = ((GameSlotInventory)crusher.Slot("power")).Put(new GameItem("energy_credit") { Charge = 12 });
            var glassBox = ((GameSlotInventory)crusher.Slot("receiver")).Put(Goods.Make(PowderBox.Key));
            var bottle = crusher.Slot("input").Put(new GameItem("empty_beer_bottle"));
            StoreStation.Day++;
            crusher.Night();
            Check(crusherCell.Charge == 0 && charge.Charge == 0 && bottle.unitCount == 0
                && pickup.childItems.Count == 3 && pickup.childItems.Count(FoldedFactory.IsFoldedPlate) == 1
                && glassBox.Parts.Sum() == 65);
            Console.WriteLine("PASS preview folded factory: certified-core assembly, per-bin reserves, missing/held stock, full or unpowered kiln, one 100-point charge into two rods, and traceable glass bypass.");
            return pickup.childItems.Single(FoldedFactory.IsFoldedPlate);

            GameItem Dock(string slot, string key, Goods.Def definition)
            {
                var machine = definition.Shell();
                machine.identifier = "corp_presence_" + key;
                var dock = (GameSlotInventory)factory.Slot(slot);
                dock.ParentItem = factory;
                Check(GraphUtils.CanAccept(dock, machine));
                return dock.Put(machine);
            }
            void SetBin(int index, int amount) => sieve.ModifyTag("CORP_SIEVE_BIN_" + index, tag => tag.Enable().SetInt(amount));
            int[] Bins() => Enumerable.Range(0, PowderBox.ComponentCount).Select(i => PowderSieve.ReadBin(sieve, i)[i]).ToArray();
            bool EmptyBox() => box.Parts.Sum() == 0;
        }
    }
#endif

    private static void VerifyMiddleBlends()
    {
        var scrap = Crush("scrap_metal").Parts;
        var glass = PowderSieveRules.Sort(Crush("empty_beer_bottle").Parts, PowderSieveRules.RecoveryRate(0));
        var silica = new[] { 0, glass[1], 0, 0, 0 };
        var mechanical = TrialAlloy.MechanicalBlend();
        var planned = TrialAlloy.Plan(new[] { scrap, silica }, mechanical, out _);
        Check(planned != null && planned.Spent.SequenceEqual(mechanical) && planned.Total == 100);
        Check(scrap.Sum() - planned.Remaining[0].Sum() == 89 && silica.Sum() - planned.Remaining[1].Sum() == 11);
        var bar = RodMaterial.ForOutput(planned.Spent, 2);
        var axle = RodCondition.Evaluate(bar, RodProcess.Temper);
        Check((axle.Traits & RodTrait.Fatigue) != 0 && axle.Core.Load >= 50);
        var sleeve = RodCondition.Evaluate(bar, RodProcess.Densify);
        Check(sleeve.Surface.Porosity is >= 5 and <= 9 && sleeve.Surface.Wear >= 40);

        var electronicParts = Crush("corp_presence_salvage_electronics").Parts;
        var sort = PowderSieveRules.Sort(electronicParts.Select(n => 2 * n).ToArray(), PowderSieveRules.RecoveryRate(0));
        var metal = new[] { scrap[0] + sort[0], 0, 0, 0, 0 };
        var conductive = new[] { 0, 0, 0, sort[3], 0 };
        var winding = TrialAlloy.ConductiveBlend();
        planned = TrialAlloy.Plan(new[] { metal, conductive }, winding, out _);
        Check(planned != null && planned.Spent.SequenceEqual(winding) && planned.Total == 100);
        var wire = RodCondition.Evaluate(RodMaterial.ForOutput(planned.Spent, 2), RodProcess.Cast);
        Check(wire.Core.Conductivity >= 60 && wire.Core.Brittleness <= 2);
        Check(TrialAlloy.Plan(new[] { metal, new[] { 0, 0, 0, 19, 0 } }, winding, out _) == null);
        Console.WriteLine("PASS middle blends: recycled scrap and screened glass for shaft and sleeve; sorted metal and electronics for coils.");
    }

    private static GameItem Crush(string id)
    {
        var crusher = MineralCrusher.Definition.Shell();
        ((GameSlotInventory)crusher.Slot("power")).Put(new GameItem("energy_credit") { Charge = 24 });
        var receiver = crusher.Slot("receiver");
        var box = receiver.Put(Goods.Make(PowderBox.Key));
        crusher.Slot("input").Put(new GameItem(id));
        crusher.Night();
        Check(box.Parts.Sum() == 100);
        receiver.Expel(box);
        return box;
    }

    private static GameItem Stock(RodCondition stock)
    {
        var item = Goods.Make(SinteringRecipes.TrialRod);
        stock.Material.Write(item);
        if (stock.Process != RodProcess.Cast) stock.WriteProcess(item);
        return item;
    }

    private static void Check(bool condition)
    {
        if (!condition) throw new InvalidOperationException("Lower foundry flow differs.");
    }
}
