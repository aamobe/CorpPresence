using CorpPresence;
using System.Runtime.CompilerServices;
using System.Text.Json;

internal static class CoreCalibrationCoilChecks
{
    internal static void Run()
    {
        var workshop = CorpState.Current.Workshop;
        var receipts = workshop.CoreIntake;
        try
        {
            foreach (var kind in new[] { IndustrialCoreKind.Timing, IndustrialCoreKind.Phase })
            {
                RunJob(kind, null);
                RunJob(kind, RodProcess.Cast);
                RunJob(kind, RodProcess.Densify);
            }
            RunJob(IndustrialCoreKind.Timing, RodProcess.Densify, fitAfterPretest: true);
        }
        finally { workshop.CoreIntake = receipts; }
        Console.WriteLine("PASS calibration service coil: original 8/12 and 10/18 charges, fitted 5/9 and 7/15 charges, exact thresholds, physical cover and reload, legacy pretest and mid-debit substitutions.");
    }

    private const string Stamp = "CORP_CORE_PRETEST";
    private static readonly string[] Panels = { "power", "input", "part", "fixture", "output", "control", "service_coil" };
    private static GameSlotInventory Port(GameItem rig) => ((object[])rig.contentWindow.childElement.GetPanel("service_coil").Content).OfType<GameSlotInventory>().Single();
    private static void Click(GameItem rig, int operation) => ((object[])rig.contentWindow.childElement.GetPanel("control").Content).OfType<MachineryButton>().ElementAt(operation).Click();
    private static GameItem Stock(string id, RodMaterial material, RodProcess process)
    {
        var part = Goods.Make(id);
        RodCondition.Evaluate(material, process).WriteFormed(part);
        return part;
    }
    private static GameItem Coil(RodProcess process) => Stock(RodMaterial.IndustrialCoil, new(64, 7, 7, 20, 2), process);

    private static void RunJob(IndustrialCoreKind kind, RodProcess? mountedProcess, bool fitAfterPretest = false)
    {
        var counter = EmporiumEntry.Instance.backInvinvElement;
        var workshop = CorpState.Current.Workshop;
        workshop.CoreIntake = null;
        Check(MeridianCoreIntake.Claim(kind) == SaleStatus.Ready);
        var original = counter.childItems.Single(i => i.uniqueId == workshop.CoreIntake.Id(kind));
        var rig = CoreCalibration.Definition.Shell();
        rig.identifier = "corp_presence_" + CoreCalibration.Key;
        counter.Put(rig);
        Check(rig.contentWindow.childElement.PanelKeys.SequenceEqual(Panels));
        foreach (var key in Panels.Where(k => k != "control" && k != "service_coil")) rig.Slot(key).ParentItem = rig;
        Port(rig).ParentItem = rig;
        var driver = DirectoryMaster.Item("screwdriver", true);
        var tested = kind == IndustrialCoreKind.Timing ? Coil(RodProcess.Densify) : Stock(RodMaterial.AxialLead, new(77, 0, 0, 23, 0), RodProcess.Align);
        counter.Expel(original);
        rig.Slot("input").Put(original);
        rig.Slot("part").Put(tested);
        var shell = kind == IndustrialCoreKind.Phase ? rig.Slot("fixture").Put(Stock(RodMaterial.PressureShell, new(66, 12, 18, 3, 1), RodProcess.Cast)) : null;
        var cell = rig.Slot("power").Put(new GameItem("energy_credit"));
        var coil = mountedProcess is { } process ? Coil(process) : null;
        var handbook = workshop.FeederTrial;
        workshop.FeederTrial = null;
        try { Check(!MachineService.TryOpen(driver, rig) && !GraphUtils.CanAccept(Port(rig), tested)); }
        finally { workshop.FeederTrial = handbook; }
        Check(rig.contentWindow.childElement.GetPanel("service_coil").Hidden && !GraphUtils.CanAccept(Port(rig), Coil(RodProcess.Densify)));
        void Install()
        {
            Check(MachineService.TryOpen(driver, rig) && !rig.contentWindow.childElement.GetPanel("service_coil").Hidden);
            Check(!GraphUtils.CanAccept(Port(rig), Goods.Make(RodMaterial.IndustrialCoil)) && !GraphUtils.CanAccept(Port(rig), original));
            Check(GraphUtils.CanAccept(Port(rig), coil));
            Port(rig).Put(coil);
            ((object[])rig.contentWindow.childElement.GetPanel("service_coil").Content).OfType<MachineryButton>().Single().Click();
            Check(rig.contentWindow.childElement.GetPanel("service_coil").Hidden && !Port(rig).mayInventoryRemoveItemFunc(coil, Port(rig)));
        }
        if (coil != null && !fitAfterPretest) Install();
        int pre = (kind == IndustrialCoreKind.Timing ? 8 : 10) - (mountedProcess == RodProcess.Densify && !fitAfterPretest ? 3 : 0);
        int verify = (kind == IndustrialCoreKind.Timing ? 12 : 18) - (mountedProcess == RodProcess.Densify ? 3 : 0);
        cell.Charge = pre - 1;
        Click(rig, 0);
        Check(cell.Charge == pre - 1 && !original.GetTagReadonly(Stamp).IsEnabled());
        cell.Charge = pre;
        void SwapDuringDebit(int operation, bool replace)
        {
            var socket = Port(rig);
            var twin = Coil(RodProcess.Densify);
            int start = cell.Charge;
            bool callback = false;
            PowerHelper.AfterDraw = _ =>
            {
                callback = true;
                Check(MachineService.TryOpen(driver, rig));
                socket.Expel(coil);
                if (replace) socket.Put(twin);
            };
            try { Click(rig, operation); }
            finally { PowerHelper.AfterDraw = null; }
            Check(callback && cell.Charge == start && original.unitCount == 1 && tested.unitCount == 1 && !rig.Slot("output").childItems.Any());
            Check(original.GetTagReadonly(Stamp).IsEnabled() == (operation == 1) && (shell == null || shell.parentInventory == rig.Slot("fixture")));
            if (replace) socket.Expel(twin);
            socket.Put(coil);
            rig.contentWindow.closeCallback?.Invoke();
        }
        if (mountedProcess == RodProcess.Densify && !fitAfterPretest) SwapDuringDebit(0, false);
        Click(rig, 0);
        string legacyStamp = FormattableString.Invariant($"1;{(int)kind};{tested.GetUniqueID()};{shell?.GetUniqueID() ?? 0}");
        Check(cell.Charge == 0 && original.GetTagReadonly(Stamp).IsEnabled() && original.GetTagReadonly(Stamp).GetString() == legacyStamp);
        if (fitAfterPretest) Install();
        if (mountedProcess == RodProcess.Densify)
        {
            int coilId = coil.GetUniqueID(), originalId = original.GetUniqueID(), partId = tested.GetUniqueID();
            rig = Reload(rig, counter);
            original = rig.Slot("input").childItems.Single();
            tested = rig.Slot("part").childItems.Single();
            shell = rig.Slot("fixture").childItems.SingleOrDefault();
            cell = rig.Slot("power").childItems.Single();
            coil = Port(rig).childItem;
            Check(coil.GetUniqueID() == coilId && original.GetUniqueID() == originalId && tested.GetUniqueID() == partId
                && MachineService.HasLowLossCoil(coil) && original.GetTagReadonly(Stamp).GetString() == legacyStamp);
            Check(rig.contentWindow.childElement.GetPanel("service_coil").Hidden);
            Check(MachineService.TryOpen(driver, rig) && Port(rig).mayInventoryRemoveItemFunc(coil, Port(rig)));
            rig.contentWindow.Show();
            Check(rig.contentWindow.childElement.GetPanel("service_coil").Hidden);
        }
        cell.Charge = verify - 1;
        Click(rig, 0);
        Click(rig, 1);
        Check(cell.Charge == verify - 1 && original.unitCount == 1 && tested.unitCount == 1 && !rig.Slot("output").childItems.Any());
        cell.Charge = verify;
        if (mountedProcess == RodProcess.Densify) SwapDuringDebit(1, true);
        Click(rig, 1);
        Check(cell.Charge == 0 && original.unitCount == 0 && tested.unitCount == 0 && Port(rig).childItem == coil
            && (coil == null || coil.unitCount == 1) && (shell == null || shell.unitCount == 1 && shell.parentInventory == rig.Slot("fixture")));
        var product = rig.Slot("output").childItems.Single();
        Check(CoreCalibration.IsVerified(product, kind));
        Click(rig, 1);
        Check(rig.Slot("output").childItems.Single() == product);
        counter.Expel(rig);
    }

    private sealed record SavedTag(bool Enabled, int Number, string Text);
    private sealed record SavedItem(string Key, int Id, Dictionary<string, SavedTag> Tags);
    private static GameItem Reload(GameItem old, GameInventory counter)
    {
        var keys = Panels.Where(key => key != "control").ToArray();
        GameInventory Storage(GameItem rig, string key) => key == "service_coil" ? Port(rig) : rig.Slot(key);
        var data = keys.Select(key => Storage(old, key).childItems.Select(item =>
            new SavedItem(item.identifier, item.GetUniqueID(), item.Tags.ToDictionary(t => t.Key,
                t => new SavedTag(t.Value.IsEnabled(), t.Value.GetInt(), t.Value.GetString())))).ToArray()).ToArray();
        var reloaded = JsonSerializer.Deserialize<SavedItem[][]>(JsonSerializer.Serialize(data));
        counter.Expel(old);
        var rig = counter.Put(CoreCalibration.Definition.Shell());
        rig.identifier = old.identifier;
        rig.uniqueId = old.GetUniqueID();
        for (int i = 0; i < keys.Length; i++)
        {
            var slot = Storage(rig, keys[i]);
            slot.ParentItem = rig;
            foreach (var saved in reloaded[i])
            {
                var item = DirectoryMaster.Item(saved.Key, true);
                item.uniqueId = saved.Id;
                foreach (var (key, savedTag) in saved.Tags)
                    item.ModifyTag(key, tag =>
                    {
                        if (savedTag.Enabled) tag.Enable();
                        tag.SetInt(savedTag.Number).SetString(savedTag.Text);
                    });
                slot.childItems.Add(item);
                item.parentInventory = slot;
                item.SnapshotTags();
            }
        }
        rig.contentWindow.Show();
        return rig;
    }

    private static void Check(bool result, [CallerArgumentExpression(nameof(result))] string condition = null)
    {
        if (!result) throw new InvalidOperationException("Calibration service coil: " + condition);
    }
}
