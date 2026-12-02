#if LOWER_FOUNDRY_PREVIEW
using CorpPresence;
using System.Runtime.CompilerServices;

internal static class SpentInsertRecoveryChecks
{
    private const string Life = "CORP_FOUNDRY_CUTS_REMAINING";
    private static readonly int[] PlainPowder = { 14, 6, 2, 1, 2 };
    private static readonly int[] LayeredPowder = { 17, 7, 3, 2, 3 };

    internal static void Run()
    {
        foreach (bool feeder in new[] { false, true })
        {
            var counter = EmporiumEntry.Instance.frontInvinvElement;
            var machine = feeder ? MineralCrusher.FeederDefinition.Shell() : MineralCrusher.Definition.Shell();
            machine.identifier = "corp_presence_" + (feeder ? MineralCrusher.FeederKey : MineralCrusher.Key);
            counter.Put(machine);
            var intake = machine.Slot("input");
            var receiver = machine.Slot("receiver");
            var power = machine.Slot("power");
            intake.ParentItem = receiver.ParentItem = power.ParentItem = machine;
            var cell = power.Put(new GameItem("energy_credit"));
            var box = receiver.Put(Goods.Make(PowderBox.Key));
            int cost = feeder ? FeederAssembly.BaseCharge : 12;
            try
            {
                RejectInvalidStock(intake);
                foreach (var kind in new[] { FoundryLayup.Kind.Plain, FoundryLayup.Kind.ThreeLayer, FoundryLayup.Kind.Pattern })
                {
                    var item = Insert(kind);
                    var expected = kind == FoundryLayup.Kind.Plain ? PlainPowder : LayeredPowder;
                    Check(GraphUtils.CanAccept(intake, item));
                    intake.Put(item);
                    cell.Charge = cost * 2;
                    int[] full = { PowderColor.Capacity, 0, 0, 0, 0 };
                    PowderBox.WriteComposition(box, full);
                    machine.Night();
                    Check(item.parentInventory == intake && item.unitCount == 1 && cell.Charge == cost * 2);
                    Check(box.Parts.SequenceEqual(full));

                    // Allow exactly this lot, keeping pre-existing powder in another component.
                    int[] start = { 0, PowderColor.Capacity - expected.Sum(), 0, 0, 0 };
                    var final = start.Zip(expected, (a, b) => a + b).ToArray();
                    PowderBox.WriteComposition(box, start);
                    machine.Night();
                    Check(item.unitCount == 0 && !intake.childItems.Contains(item));
                    Check(cell.Charge == cost && box.Parts.SequenceEqual(final));
                    machine.Night();
                    Check(cell.Charge == cost && box.Parts.SequenceEqual(final));
                }
                Console.WriteLine($"PASS spent insert {(feeder ? "feeder" : "crusher")}: plain [14,6,2,1,2], three-layer and pattern [17,7,3,2,3], full box preserved, exact fit, empty-input retry.");
                DebitChanges(machine, box, cell, cost, counter);
            }
            finally { counter.Expel(machine); }
        }
        SieveStockChangeChecks.Run();
    }

    private static void RejectInvalidStock(GameInventory intake)
    {
        void Reject(FoundryLayup.Kind kind, Action<GameItem> invalidate)
        {
            var item = Insert(kind);
            invalidate(item);
            item.SyncModifiedState();
            Check(!GraphUtils.CanAccept(intake, item));
        }
        var plain = FoundryLayup.Kind.Plain;
        Reject(plain, item => LowerFoundry.SetRemaining(item, 1));
        Reject(plain, item => LowerFoundry.SetRemaining(item, -1));
        Reject(plain, item => LowerFoundry.SetRemaining(item, 999));
        Reject(plain, item => item.DisableTag(Life));
        Reject(plain, item => item.Tags.Remove(Life));
        Reject(plain, item => item.DisableTag(RodMaterial.AssayTag));
        Reject(plain, item => item.ModifyTag(RodMaterial.Tag, tag => tag.Enable().SetString("1|bad")));
        Reject(plain, item => item.ModifyTag(FoundryLayup.Tag, tag => tag.Enable().SetString("99|unknown")));
        Reject(FoundryLayup.Kind.ThreeLayer, item => item.DisableTag(RodJacket.MassTag));
        Reject(plain, item => item.Owned = false);
        Reject(plain, item => item.unitCount = 2);
    }

    private static GameItem Insert(FoundryLayup.Kind kind)
    {
        var core = new GameSlotInventory();
        var facing = new GameSlotInventory();
        var power = new GameSlotInventory();
        var tray = new GameGridInventory(4, 4);
        RodCondition.Evaluate(new RodMaterial(37, 17, 5, 3, 6), RodProcess.Temper)
            .WriteFormed(core.Put(Goods.Make(SinteringRecipes.TrialRod)));
        if (kind != FoundryLayup.Kind.Plain)
            RodCondition.Evaluate(new RodMaterial(7, 2, 4, 4, 2), RodProcess.Harden)
                .WriteFormed(facing.Put(Goods.Make(RodMaterial.Strip)));
        power.Put(new GameItem("energy_credit") { Charge = LowerFoundry.FormCharge });
        Check(FoundryLayup.Form(kind, core, facing, power, tray, LowerFoundry.Insert) == MineralStop.Ready);
        var item = tray.childItems.Single();
        Check(LowerFoundry.Remaining(item) > 1 && FoundryLayup.Read(item) == kind);
        tray.Expel(item);
        LowerFoundry.SetRemaining(item, 0);
        item.SnapshotTags();
        return item;
    }

    private static void DebitChanges(GameItem machine, GameItem box, GameItem cell, int cost, GameInventory counter)
    {
        var receiver = machine.Slot("receiver");
        var intake = machine.Slot("input");
        int[] start = { 2, 4, 3, 5, 7 };
        var received = start.Zip(LayeredPowder, (a, b) => a + b).ToArray();
        foreach (string change in new[] { "remove", "replace", "repair" })
        {
            var item = intake.Put(Insert(FoundryLayup.Kind.ThreeLayer));
            PowderBox.WriteComposition(box, start);
            var replacement = Goods.Make(PowderBox.Key);
            PowderBox.WriteComposition(replacement, start);
            cell.Charge = cost * 2;
            int debits = 0;
            PowerHelper.AfterDraw = debited =>
            {
                if (debited != cell) return;
                debits++;
                if (change == "repair")
                {
                    LowerFoundry.SetRemaining(item, LowerFoundry.RatedBatches(RodCondition.Read(item)));
                    return;
                }
                receiver.Expel(box);
                counter.Put(box);
                if (change == "replace") receiver.Put(replacement);
            };
            try { machine.Night(); }
            finally { PowerHelper.AfterDraw = null; }
            Check(debits == 1 && cell.Charge == cost * 2 && item.parentInventory == intake && item.unitCount == 1);
            Check(box.Parts.SequenceEqual(start) && replacement.Parts.SequenceEqual(start));
            string receipt = machine.GetTagReadonly(MineralNightReport.Crusher).GetString();
            Check(receipt.Split('|')[0] == ((int)MineralStop.StockChanged).ToString());
            if (change == "repair")
            {
                Check(LowerFoundry.Remaining(item) > 0 && !GraphUtils.CanAccept(intake, item));
                machine.Night();
                Check(cell.Charge == cost * 2 && item.unitCount == 1 && box.Parts.SequenceEqual(start));
                LowerFoundry.SetRemaining(item, 0);
            }
            else
            {
                Check(box.parentInventory == counter);
                if (change == "replace") receiver.Expel(replacement);
                counter.Expel(box);
                receiver.Put(box);
            }
            machine.Night();
            Check(cell.Charge == cost && item.unitCount == 0 && box.Parts.SequenceEqual(received));
            machine.Night();
            Check(cell.Charge == cost && box.Parts.SequenceEqual(received));
        }
        Console.WriteLine($"PASS {machine.identifier} mid-debit: receiver removal, equal-composition replacement, restored insert life; battery refunded; retry recovered exactly once.");
    }

    private static void Check(bool result, [CallerArgumentExpression(nameof(result))] string expression = null)
    {
        if (!result) throw new InvalidOperationException("Spent insert recovery: " + expression);
    }
}
#endif
