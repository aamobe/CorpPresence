using CorpPresence;

internal static class AutomationChecks
{
    internal static void Run()
    {
        void Expect(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }
        var counter = EmporiumEntry.Instance.frontInvinvElement;
        var station = counter.Put(new GameItem("corp_presence_forge_anvil"));
        var stock = new GameSlotInventory { mayInventoryAddItemFunc = (item, _) => item.identifier == "sample" };
        var tray = new GameGridInventory(10, 8);
        var panel = MachineHelper.Panel("Stock", stock, "input");
        var row = new MachineryPanelRow(panel, MachineHelper.Panel("Tray", tray, "output"));
        station.SetContentWindow(new PixelWindow());
        station.contentWindow.Attach(row);
        ProductionStaging.Attach(station, "forge_anvil");
        var reserve = (GameGridInventory)((object[])row.GetPanel("corp_feed_reserve").Content)[0];
        Expect(row.PanelKeys.SequenceEqual(new[] {"input", "output", "corp_feed_reserve"}), "reserve changed save ordering");
        Expect(reserve.Capacity == 80 && !reserve.mayInventoryAddItemFunc(new GameItem("wrong"), reserve), "stock filter or area");
        int first = 0, second = 0;
        var left = new MachineryButton("Left");
        var right = new MachineryButton("Right");
        MachineAutomation.Bind(station, left, "left", () => first++);
        MachineAutomation.Bind(station, right, "right", () =>
        {
            if (stock.childItem is {} feed && tray.childItems.Count < tray.Capacity) { feed.Destroy(); second++; }
        });
        left.Click();
        Expect(first == 1, "manual factory should work before conversion");
        var kit = MachineAutomation.Definition().Shell();
        kit.identifier = MachineAutomation.ItemId;
        kit.unitCount = 2;
        Expect(!kit.canThisTargetItemFunc(kit, new GameItem("vanilla")), "non-mod target accepted");
        station.SnapshotTags();
        kit.onThisTargetItemFunc(kit, station);
        kit.onThisTargetItemFunc(kit, station);
        Expect(kit.unitCount == 1 && !kit.canThisTargetItemFunc(kit, station), "kit must be consumed exactly once");
        MachineAutomation.RunNight(11, () => true);
        Expect(first == 1 && second == 0, "multi-mode machine started before mode selection");
        bool unselectedEligible = false;
        MachineAutomation.AfterBoostEligible(station, ref unselectedEligible);
        Expect(!unselectedEligible, "multi-mode machine accepted turbo before selecting a mode");
        right.Click();
        reserve.Put(new GameItem("sample"));
        tray.Capacity = 0;
        MachineAutomation.AfterBoost(station);
        Expect(stock.childItem != null && second == 0, "turbo consumed stock with a full output tray");
        MachineAutomation.RunNight(12, () => true);
        Expect(stock.childItem != null && second == 0, "full tray consumed a batch");
        tray.Capacity = 80;
        MachineAutomation.RunNight(13, () => true);
        Expect(second == 1 && stock.childItem == null, "night should process exactly one selected batch");
        var loaded = counter.Put(new GameItem(station.identifier));
        loaded.Tags = station.Tags.ToDictionary(x => x.Key, x => x.Value.Clone());
        loaded.SnapshotTags();
        station.Destroy();
        MachineAutomation.Bind(loaded, left, "left", () => first++);
        MachineAutomation.Bind(loaded, right, "right", () => second++);
        MachineAutomation.RunNight(13, () => true);
        Expect(second == 1, "same night replayed after load");
        MachineAutomation.RunNight(14, () => false);
        Expect(second == 1, "stale store ran a batch");
        MachineAutomation.RunNight(14, () => true);
        Expect(first == 1 && second == 2, "reload lost the installed mode");
        left.Click();
        Expect(first == 2, "retrofitted button must still produce immediately");
        bool eligible = false;
        MachineAutomation.AfterBoostEligible(loaded, ref eligible);
        Expect(eligible, "retrofitted machine must accept turbo");
        MachineAutomation.AfterBoost(loaded);
        Expect(first == 3, "turbo must process once");
        MachineAutomation.RunNight(15, () => true);
        MachineAutomation.RunNight(15, () => true);
        Expect(first == 4, "manual/turbo must not consume or repeat nightly batch");
        eligible = false;
        MachineAutomation.AfterBoostEligible(new GameItem("vanilla"), ref eligible);
        Expect(!eligible, "vanilla turbo eligibility changed");
        loaded.Destroy();
        Console.WriteLine("PASS retrofit: ownership, one kit, feed filters, full output, mode selection, nightly batch and same-night reload");
    }
}
