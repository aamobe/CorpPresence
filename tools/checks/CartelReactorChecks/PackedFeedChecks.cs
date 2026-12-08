using CorpPresence;

internal static class PackedFeedChecks
{
    internal static void Run()
    {
        foreach (bool feeder in new[] { false, true })
        foreach (string id in new[] { "compacted_junk", "compacted_scrap_metal" })
        {
            var machine = (feeder ? MineralCrusher.FeederDefinition : MineralCrusher.Definition).Shell();
            var counter = EmporiumEntry.Instance.frontInvinvElement;
            counter.Put(machine);
            var intake = machine.Slot("input");
            intake.ParentItem = machine.Slot("receiver").ParentItem = machine.Slot("power").ParentItem = machine;
            var power = machine.Slot("power").Put(new GameItem("energy_credit"));
            var box = machine.Slot("receiver").Put(Goods.Make(PowderBox.Key));
            var pack = new GameItem(id);
            Check(!GraphUtils.CanAccept(intake, pack), "An identifier alone is not a native pack");
            pack.EnableTag("COMPACTED_MATERIAL_TAG");
            int batch = feeder ? FeederAssembly.BatchSize : 3;
            int cost = feeder ? FeederAssembly.BaseCharge : 12;
            void SetUnits(int units) => pack.ModifyTag("COMPACTED_MATERIAL_COUNT_INT", t => t.Enable().SetInt(units));
            int Units() => pack.GetTagReadonly("COMPACTED_MATERIAL_COUNT_INT").GetInt();
            SetUnits(batch + 1);
            Check(GraphUtils.CanAccept(intake, pack), "Crusher input should accept a native " + id);
            Check(!GraphUtils.CanAccept(intake, new GameItem("screw_box")), "Unrelated packs should not become feed");
            intake.Put(pack);
            machine.Night();
            Check(Units() == batch + 1 && box.Parts.Sum() == 0, "An empty battery must leave the pack alone");
            power.Charge = 2 * cost;
            box.Parts = new[] { 450, 0, 0, 0, 0 };
            machine.Night();
            Check(Units() == batch + 1 && box.Parts.Sum() == 450 && power.Charge == 2 * cost,
                "A box with too little space must preserve both pack and charge");
            box.Parts = new int[5];
            PowerHelper.AfterDraw = _ => SetUnits(batch);
            try { machine.Night(); }
            finally { PowerHelper.AfterDraw = null; }
            Check(Units() == batch && power.Charge == 2 * cost && box.Parts.Sum() == 0,
                "A pack changed during debit must abort the batch and refund power");
            SetUnits(batch + 1);
            machine.Night();
            Check(Units() == 1 && pack.parentInventory == intake && pack.unitCount == 1
                && box.Parts.Sum() == batch * 100 && power.Charge == cost,
                "One native pack should supply a complete batch and retain its last unit");
            if (id == "compacted_scrap_metal")
                Check(box.Parts[0] == batch * 75, "Compacted scrap must use the scrap recipe");
            pack.BeforeDestroy = () => throw new InvalidOperationException("pack still in grid");
            machine.Night();
            Check(pack.parentInventory == intake && Units() == 1 && power.Charge == cost && box.Parts.Sum() == batch * 100,
                "Failure before the final native debit cannot pay powder or burn the ordinary cell");
            pack.BeforeDestroy = null;
            pack.AfterDestroy = () => throw new InvalidOperationException("pack already removed");
            machine.Night();
            Check(!intake.childItems.Contains(pack) && power.Charge == 0 && box.Parts.Sum() == (batch + 1) * 100,
                "Only the last consumed unit removes the pack");
            power.Charge = cost;
            machine.Night();
            Check(power.Charge == cost && box.Parts.Sum() == (batch + 1) * 100, "Retry cannot pay a destroyed pack twice");
            counter.Expel(machine);
        }
        Console.WriteLine("Packed junk and scrap: admission, charge, space, stale stock, nightly limit and final unit passed.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
