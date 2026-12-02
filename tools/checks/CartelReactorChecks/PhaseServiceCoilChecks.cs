using CorpPresence;
using System.Runtime.CompilerServices;
using System.Text.Json;

internal static class PhaseServiceCoilChecks
{
    private const string Peak = "CORP_PHASE_LIFT", Whole = "CORP_PHASE_WHOLE";
    private static readonly string[] Panels = { "power", "control", "service_pump", "service_kit", "service_coil" };

    internal static void Run()
    {
        var workshop = CorpState.Current.Workshop;
        var previous = workshop.PhaseSite;
        var handbook = workshop.FeederTrial;
        int clock = StoreStation.Day;
        try
        {
            Check(MachineService.Handbook);
            foreach (int peak in new[] { 16, 24, 32 })
            {
                Verify(peak, null);
                Verify(peak, "ordinary");
                Verify(peak, "low loss");
                Verify(peak, "lost handbook");
            }
            Verify(16, "low loss", belowLoad: true);
            foreach (string mutation in new[] { "remove", "replace", "rating", "handbook", "peak", "route", "day", "fill counter" })
                Verify(24, "low loss", mutation);
        }
        finally { workshop.PhaseSite = previous; workshop.FeederTrial = handbook; StoreStation.Day = clock; }
        Console.WriteLine("PASS phase station service: native covers and physical coils, actual debits 16/24/32 or 13/21/29, 16 cannot lift intact, equal-rated substitutions and changed settings/date refund and retry once.");

        void Verify(int peak, string fit, string mutation = null, bool belowLoad = false)
        {
            StoreStation.Day = clock;
            workshop.FeederTrial = handbook;
            workshop.PhaseSite = null;
            Check(PhaseSite.Survey() == PhaseResult.Ready);
            StoreStation.Day++;
            var station = PhaseRecoveryStation.Definitions[PhaseRecoveryStation.Key].Shell();
            station.identifier = "corp_presence_" + PhaseRecoveryStation.Key;
            Check(station.contentWindow.childElement.PanelKeys.SequenceEqual(Panels));
            var counter = EmporiumEntry.Instance.frontInvinvElement;
            var arrivals = EmporiumEntry.Instance.backInvinvElement;
            int counterCapacity = arrivals.Capacity;
            counter.Put(station);
            var panel = station.contentWindow.childElement.GetPanel("service_coil");
            var mount = panel.Inventory as GameSlotInventory ?? ((object[])panel.Content).OfType<GameSlotInventory>().Single();
            var power = (GameSlotInventory)station.Slot("power");
            power.ParentItem = mount.ParentItem = station;
            var cell = power.Put(new GameItem("energy_credit"));
            var coil = Coil(fit == "ordinary" ? RodProcess.Cast : RodProcess.Densify);
            var driver = DirectoryMaster.Item("screwdriver", true);
            var controls = ((object[])station.contentWindow.childElement.GetPanel("control").Content).OfType<MachineryButton>().ToArray();
            try
            {
                workshop.FeederTrial = null;
                Check(panel.Hidden && !GraphUtils.CanAccept(mount, coil) && !MachineService.TryOpen(driver, station));
                workshop.FeederTrial = handbook;
                Check(!MachineService.TryOpen(new GameItem("wire"), station) && MachineService.TryOpen(driver, station));
                Check(!panel.Hidden && GraphUtils.CanAccept(mount, coil) && !GraphUtils.CanAccept(mount, Goods.Make(RodMaterial.IndustrialCoil)));
                if (fit != null) mount.Put(coil);
                MachineService.Close(station);
                Check(panel.Hidden && (fit != null ? !coil.MayRemove() : !GraphUtils.CanAccept(mount, coil)));
                if (fit == "lost handbook") workshop.FeederTrial = null;
                bool intact = peak != 16 || belowLoad;
                if (intact) controls[0].Click();
                for (int preset = 16; preset <= peak; preset += 8) controls[1].Click();
                Check(station.GetTagReadonly(Peak).GetInt() == peak && station.GetTagReadonly(Whole).GetBool() == intact);
                int cost = fit == "low loss" ? peak - 3 : peak;
                var site = workshop.PhaseSite;
                if (belowLoad)
                {
                    cell.Charge = 40;
                    controls[2].Click();
                    Check(cell.Charge == 40 && site.DispatchDay == null && site.PowerSpent == 0 && site.Route == PhaseRoute.None);
                    return;
                }
                cell.Charge = cost - 1;
                controls[2].Click();
                Check(cell.Charge == cost - 1 && site.DispatchDay == null && site.PowerSpent == 0);
                cell.Charge = cost;
                if (mutation != null)
                {
                    int dispatchDay = StoreStation.Day;
                    int debits = 0;
                    var other = Coil(RodProcess.Densify);
                    PowerHelper.AfterDraw = drawn =>
                    {
                        if (drawn != cell) return;
                        debits++;
                        switch (mutation)
                        {
                            case "remove": mount.Expel(coil); break;
                            case "replace": mount.Expel(coil); mount.UncheckedAccept(other); break;
                            case "rating": coil.DisableTag(RodCondition.ProcessTag); break;
                            case "handbook": workshop.FeederTrial = null; break;
                            case "peak": station.ModifyTag(Peak, t => t.Enable().SetInt(32)); break;
                            case "route": station.ModifyTag(Whole, t => t.Enable().SetBool(false)); break;
                            case "day": StoreStation.Day++; break;
                            case "fill counter": arrivals.Capacity = arrivals.childItems.Count; break;
                        }
                    };
                    try { controls[2].Click(); }
                    finally { PowerHelper.AfterDraw = null; }
                    if (debits != 1 || cell.Charge != cost || site.Route != PhaseRoute.None || site.DispatchDay.HasValue
                        || site.PowerSpent != 0 || site.LiftSetting.HasValue || site.StationId.HasValue)
                        throw new InvalidOperationException($"Phase service coil {mutation}: {debits} draws, remaining {cell.Charge}/{cost}, site {site.Route}, spent {site.PowerSpent}");
                    if (mutation == "replace") mount.Expel(other);
                    if (mutation is "remove" or "replace") mount.UncheckedAccept(coil);
                    if (mutation == "rating")
                    {
                        RodCondition.Evaluate(new RodMaterial(64, 7, 7, 20, 2), RodProcess.Densify).WriteFormed(coil);
                        coil.SyncModifiedState();
                    }
                    workshop.FeederTrial = handbook;
                    StoreStation.Day = dispatchDay;
                    arrivals.Capacity = counterCapacity;
                    station.ModifyTag(Peak, t => t.Enable().SetInt(peak));
                    station.ModifyTag(Whole, t => t.Enable().SetBool(intact));
                }
                controls[2].Click();
                Check(cell.Charge == 0 && site.PowerSpent == cost && site.LiftSetting == peak && site.DispatchDay == StoreStation.Day
                    && site.Route == (intact ? PhaseRoute.Whole : PhaseRoute.Parts) && site.StationId == station.GetUniqueID() && site.Valid());
                Check(mount.childItem == (fit == null ? null : coil) && coil.unitCount == 1);
                // Give a second launch enough energy: idempotence must come from the attached dispatch receipt.
                cell.Charge = cost;
                workshop.PhaseSite = JsonSerializer.Deserialize<PhaseSiteState>(JsonSerializer.Serialize(site));
                controls[2].Click();
                Check(cell.Charge == cost && workshop.PhaseSite.PowerSpent == cost && workshop.PhaseSite.LiftSetting == peak
                    && workshop.PhaseSite.DispatchDay == site.DispatchDay && workshop.PhaseSite.StationId == site.StationId);
            }
            finally
            {
                PowerHelper.AfterDraw = null;
                workshop.FeederTrial = handbook;
                arrivals.Capacity = counterCapacity;
                counter.Expel(station);
            }
        }
    }

    private static GameItem Coil(RodProcess process)
    {
        var coil = Goods.Make(RodMaterial.IndustrialCoil);
        RodCondition.Evaluate(new RodMaterial(64, 7, 7, 20, 2), process).WriteFormed(coil);
        return coil;
    }

    private static void Check(bool pass, [CallerArgumentExpression(nameof(pass))] string expression = null)
    {
        if (!pass) throw new InvalidOperationException("Phase service coil: " + expression);
    }
}
