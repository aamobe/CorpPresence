#if LOWER_FOUNDRY_PREVIEW
using CorpPresence;
using System.Runtime.CompilerServices;

internal static class FoundryShaftPreviewChecks
{
    internal static void Run()
    {
        var bench = LowerFoundryWindows.Workbench();
        bench.identifier = "corp_presence_" + CraftingStation.Key;
        var counter = EmporiumEntry.Instance.frontInvinvElement;
        counter.Put(bench);
        var feed = (GameSlotInventory)bench.Slot("input");
        var mount = ((object[])bench.contentWindow.childElement.GetPanel("service_cutter").Content).OfType<GameSlotInventory>().Single();
        var fixture = (GameSlotInventory)bench.Slot("service_fixture");
        var tray = bench.Slot("output");
        var tabs = (MachineryTabs)bench.contentWindow.childElement.GetPanel("control").Content;
        var summary = tabs.Panels[0].Items.OfType<MachineryText>().Single();
        var buttons = tabs.Panels[0].Items.OfType<MachineryButton>().ToArray();
        var driver = DirectoryMaster.Item("screwdriver", true);
        var mechanical = RodCondition.Evaluate(RodMaterial.ForOutput(TrialAlloy.MechanicalBlend(), 2), RodProcess.Temper);
        var supportStock = RodCondition.Evaluate(new RodMaterial(68, 8, 15, 8, 1), RodProcess.Temper) with { Trued = true };
        var support = Stock(RodMaterial.ClassifierSupport, supportStock);
        Check(MachineService.IsPrecisionSupport(support));

        foreach (var kind in new[] { FoundryLayup.Kind.Plain, FoundryLayup.Kind.ThreeLayer, FoundryLayup.Kind.Pattern })
        {
            var source = new GameSlotInventory();
            var strip = new GameSlotInventory();
            source.Put(Stock(SinteringRecipes.TrialRod, mechanical));
            if (kind != FoundryLayup.Kind.Plain) strip.Put(Stock(RodMaterial.Strip, mechanical));
            var cell = new GameSlotInventory();
            cell.Put(new GameItem("energy_credit") { Charge = 6 });
            var forged = new GameGridInventory(6, 4);
            Check(FoundryLayup.Form(kind, source, strip, cell, forged, LowerFoundry.Insert) == MineralStop.Ready);
            var insert = forged.childItems.Single();
            forged.Expel(insert);
            Check(MachineService.TryOpen(driver, bench));
            Put(mount, insert);
            Put(fixture, support);
            Check(!summary.Text.Contains("Shaft weights"));
            Remove(fixture, support);
            var rod = Stock(SinteringRecipes.TrialRod, mechanical);
            Put(feed, rod);
            Check(!summary.Text.Contains("Shaft weights"));
            Put(fixture, support);
            string forecast = summary.Text;
            Check(forecast.Contains("Shaft weights"));
            int life = LowerFoundry.Remaining(insert);
            void RevisitSizing()
            {
                tabs.SelectTab(1);
                tabs.SelectTab(0);
            }
            for (int n = 0; n < 3; n++) RevisitSizing();
            Check(summary.Text == forecast && feed.childItem == rod && mount.childItem == insert && fixture.childItem == support
                && rod.unitCount == 1 && RodCondition.Read(rod) == mechanical && LowerFoundry.Remaining(insert) == life && tray.childItems.Count == 0);
            if (kind == FoundryLayup.Kind.Plain)
            {
                Remove(feed, rod);
                var soft = Stock(SinteringRecipes.TrialRod, RodCondition.Evaluate(new RodMaterial(0, 0, 0, 0, 100), RodProcess.Cast));
                Put(feed, soft);
                Check(summary.Text.Contains("Shaft weights — / — / —") && summary.Text.Contains("Sample spec 0 · Standard spec 0"));
                Remove(feed, soft);
                Put(feed, rod);
                insert.ModifyTag(FoundryLayup.Tag, t => t.Enable().SetString("99|unknown"));
                RevisitSizing();
                Check(!summary.Text.Contains("Shaft weights") && tray.childItems.Count == 0 && rod.unitCount == 1);
                insert.DisableTag(FoundryLayup.Tag);
                RevisitSizing();
                Check(summary.Text == forecast && LowerFoundry.Remaining(insert) == life);
            }
            Remove(fixture, support);
            Check(!summary.Text.Contains("Shaft weights"));
            Put(fixture, support);
            Check(summary.Text == forecast);
            MachineService.Close(bench);
            buttons[1].Click();
            Check(rod.unitCount == 0 && tray.childItems.Count == 3 && LowerFoundry.Remaining(insert) == life - 1
                && !summary.Text.Contains("Shaft weights"));
            var segments = tray.childItems.ToArray();
            var weights = new List<string>();
            int samples = 0, regular = 0;
            foreach (var segment in segments)
            {
                tray.Expel(segment);
                Put(feed, segment);
                buttons[2].Click();
                var shaft = tray.childItems.Single(item => Goods.IdOf(item) == RodMaterial.FeedShaft);
                tray.Expel(shaft);
                counter.Put(shaft);
                weights.Add(FormattableString.Invariant($"{RodMaterial.Read(shaft).PowderPoints:0.#}"));
                if (LowerFoundry.AcceptShaftSample(shaft) && WorkshopSaleQuote.Eligible(shaft, WorkshopSaleOffer.MeridianFeederSpec)) samples++;
                if (WorkshopSaleQuote.Eligible(shaft, WorkshopSaleOffer.Find("part_feed_shaft"))) regular++;
                counter.Expel(shaft);
            }
            Check(forecast.Contains("Shaft weights " + string.Join(" / ", weights)) && forecast.Contains($"Sample spec {samples} · Standard spec {regular}"));
            Check(regular == 3 && samples == (kind == FoundryLayup.Kind.ThreeLayer ? 2 : 1));
            foreach (var scrap in tray.childItems.ToArray()) tray.Expel(scrap);
            Check(MachineService.TryOpen(driver, bench));
            Remove(fixture, support);
            Remove(mount, insert);
        }
        counter.Expel(bench);
        Console.WriteLine("PASS precision support sizing forecast: all three profiles matched real turned shaft masses and both order specifications; fitting, removal and repeated previews preserved stock and tool life.");
    }

    private static void Put(GameSlotInventory slot, GameItem item)
    {
        slot.Put(item);
        slot.onSlotAddItemEndFunc?.Invoke(item, slot, null);
    }

    private static void Remove(GameSlotInventory slot, GameItem item)
    {
        slot.Expel(item);
        slot.onSlotRemoveItemEndFunc?.Invoke(item, slot, null);
    }

    private static GameItem Stock(string key, RodCondition stock)
    {
        var item = Goods.Make(key);
        stock.WriteFormed(item);
        return item;
    }

    private static void Check(bool result, [CallerArgumentExpression(nameof(result))] string expression = null)
    {
        if (!result) throw new InvalidOperationException("Precision support shaft forecast: " + expression);
    }
}
#endif
