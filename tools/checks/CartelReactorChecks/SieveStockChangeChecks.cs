#if LOWER_FOUNDRY_PREVIEW
using CorpPresence;
using System.Runtime.CompilerServices;

internal static class SieveStockChangeChecks
{
    private static readonly int[] Ore = { 45, 12, 6, 3, 7 };
    private static readonly int[] Empty = new int[5];

    internal static void Run()
    {
        foreach (var change in new[] { "replace", "contents", "pure bin", "tailings", "coil" })
            FeedBatch(change);
        ReturnBatch();
        Console.WriteLine("PASS sieve night: replaced feed/coil, changed box and bins, exact charges and retry, queued tailings with replaced guide and an independent feed box.");
    }

    private static void FeedBatch(string change)
    {
        var counter = EmporiumEntry.Instance.frontInvinvElement;
        var sieve = Machine(counter);
        var input = sieve.Slot("input");
        var box = input.Put(Goods.Make(PowderBox.Key));
        var spare = Goods.Make(PowderBox.Key);
        var cell = sieve.Slot("power").Put(new GameItem("energy_credit"));
        var coil = Coil();
        var mounted = sieve.Slot("service_coil");
        bool usingCoil = change == "coil";
        if (usingCoil) mounted.Put(coil);
        int cost = usingCoil ? 9 : 12;
        cell.Charge = cost;
        try
        {
            // No feed, full destination and insufficient power keep both ledgers untouched.
            sieve.Night();
            Check(cell.Charge == cost);
            PowderBox.WriteComposition(box, Ore);
            PowderBox.WriteComposition(spare, Ore);
            SetBin(sieve, false, 0, PowderSieveRules.BinCapacity);
            sieve.Night();
            Check(cell.Charge == cost && box.Parts.SequenceEqual(Ore));
            SetBin(sieve, false, 0, 0);
            cell.Charge = cost - 1;
            sieve.Night();
            Check(cell.Charge == cost - 1 && box.Parts.SequenceEqual(Ore));
            cell.Charge = cost;
            int draws = 0;
            int[] amended = { 9, 3, 7, 17, 5 };
            PowerHelper.AfterDraw = drawn =>
            {
                Check(drawn == cell);
                draws++;
                switch (change)
                {
                    case "replace": input.Expel(box); input.Put(spare); break;
                    case "contents": PowderBox.WriteComposition(box, amended); break;
                    case "pure bin": SetBin(sieve, false, 0, 13); break;
                    case "tailings": SetBin(sieve, true, 1, 19); break;
                    case "coil": mounted.Expel(coil); mounted.Put(Coil()); break;
                }
            };
            try { sieve.Night(); }
            finally { PowerHelper.AfterDraw = null; }
            Check(draws == 1 && cell.Charge == cost);
            var actual = change == "contents" ? amended : Ore;
            Check(box.Parts.SequenceEqual(actual) && spare.Parts.SequenceEqual(Ore));
            int[] initialBins = { change == "pure bin" ? 13 : 0, 0, 0, 0, 0 };
            int[] initialTailings = { 0, change == "tailings" ? 19 : 0, 0, 0, 0 };
            Check(Bins(sieve).SequenceEqual(initialBins) && PowderSieve.ReadBin(sieve, 5).SequenceEqual(initialTailings));
            Check(sieve.GetTagReadonly(MineralNightReport.Sieve).GetString().StartsWith($"{(int)MineralStop.StockChanged}|0|0|", StringComparison.Ordinal));
            sieve.Night();
            var recovered = actual.Select(amount => amount / 2).ToArray();
            var tails = actual.Zip(recovered, (a, b) => a - b).ToArray();
            Check(cell.Charge == 0 && input.childItems.Single().Parts.SequenceEqual(Empty));
            Check(Bins(sieve).SequenceEqual(initialBins.Zip(recovered, (a, b) => a + b)));
            Check(PowderSieve.ReadBin(sieve, 5).SequenceEqual(initialTailings.Zip(tails, (a, b) => a + b)));
            if (change == "replace") Check(box.Parts.SequenceEqual(Ore));
        }
        finally { counter.Expel(sieve); }
    }

    private static void ReturnBatch()
    {
        var counter = EmporiumEntry.Instance.frontInvinvElement;
        var sieve = Machine(counter);
        var cell = sieve.Slot("power").Put(new GameItem("energy_credit") { Charge = 24 });
        sieve.Slot("return_screen").Put(Goods.Make(ClassifierGoods.Screen));
        var guide = Goods.Make(RodMaterial.ReturnGuide);
        RodCondition.Evaluate(new RodMaterial(64, 18, 8, 8, 2), RodProcess.Temper).WriteFormed(guide);
        var guideSlot = sieve.Slot("return_guide");
        guideSlot.Put(guide);
        var input = sieve.Slot("input");
        var fresh = input.Put(Goods.Make(PowderBox.Key));
        PowderBox.WriteComposition(fresh, Ore);
        sieve.ModifyTag("CORP_SIEVE_RESIEVE_ONCE", tag => tag.Enable().SetBool(true));
        for (int i = 0; i < Ore.Length; i++) SetBin(sieve, true, i, Ore[i]);
        try
        {
            PowerHelper.AfterDraw = _ => guideSlot.Expel(guide);
            try { sieve.Night(); }
            finally { PowerHelper.AfterDraw = null; }
            Check(PowderSieve.TailingsQueued(sieve) && PowderSieve.ReadBin(sieve, 5).SequenceEqual(Ore));
            Check(Bins(sieve).SequenceEqual(Empty) && cell.Charge == 24);
            guideSlot.Put(guide);
            PowerHelper.AfterDraw = _ => input.Expel(fresh);
            try { sieve.Night(); }
            finally { PowerHelper.AfterDraw = null; }
            Check(!PowderSieve.TailingsQueued(sieve) && cell.Charge == 12 && fresh.Parts.SequenceEqual(Ore));
            var recovered = Ore.Select(x => x / 2).ToArray();
            Check(Bins(sieve).SequenceEqual(recovered) && PowderSieve.ReadBin(sieve, 5).SequenceEqual(Ore.Zip(recovered, (a, b) => a - b)));
            sieve.Night();
            Check(cell.Charge == 12);
        }
        finally { counter.Expel(sieve); }
    }

    private static GameItem Machine(GameInventory counter)
    {
        var sieve = counter.Put(PowderSieve.Definition.Shell());
        sieve.identifier = "corp_presence_" + PowderSieve.Key;
        foreach (string key in new[] { "power", "input", "service_coil", "return_screen", "return_guide" })
            sieve.Slot(key).ParentItem = sieve;
        return sieve;
    }

    private static GameItem Coil()
    {
        var coil = Goods.Make(RodMaterial.IndustrialCoil);
        RodCondition.Evaluate(new RodMaterial(64, 7, 7, 20, 2), RodProcess.Densify).WriteFormed(coil);
        return coil;
    }

    private static int[] Bins(GameItem sieve) => Enumerable.Range(0, 5).Select(i => PowderSieve.ReadBin(sieve, i)[i]).ToArray();
    private static void SetBin(GameItem sieve, bool mixed, int i, int value) =>
        sieve.ModifyTag((mixed ? "CORP_SIEVE_RECOVERY_" : "CORP_SIEVE_BIN_") + i, tag => tag.Enable().SetInt(value));
    private static void Check(bool ok, [CallerArgumentExpression(nameof(ok))] string expression = null)
    {
        if (!ok) throw new InvalidOperationException("Sieve settlement: " + expression);
    }
}
#endif
