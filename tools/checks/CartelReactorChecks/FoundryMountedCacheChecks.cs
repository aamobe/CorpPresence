#if LOWER_FOUNDRY_PREVIEW
using CorpPresence;
using System.Runtime.CompilerServices;

internal static class FoundryMountedCacheChecks
{
    internal static void Run()
    {
        var core = RodCondition.Evaluate(RodMaterial.ForOutput(TrialAlloy.MechanicalBlend(), 2), RodProcess.Temper);
        var oldFace = RodCondition.Evaluate(new RodMaterial(12, 3, 1, 0, 0), RodProcess.Harden);
        var newFace = RodCondition.Evaluate(new RodMaterial(6, 3, 2, 4, 1), RodProcess.Cast);
        var feed = new GameSlotInventory();
        var strip = new GameSlotInventory();
        var power = new GameSlotInventory();
        var output = new GameGridInventory(6, 4);
        feed.Put(Stock(SinteringRecipes.TrialRod, core));
        strip.Put(Stock(RodMaterial.Strip, oldFace));
        power.Put(new GameItem("energy_credit") { Charge = LowerFoundry.FormCharge });
        Check(FoundryLayup.Form(FoundryLayup.Kind.ThreeLayer, feed, strip, power, output, LowerFoundry.Insert) == MineralStop.Ready);
        var insert = output.childItems.Single();
        output.Expel(insert);
        var mount = new GameSlotInventory();
        mount.Put(insert);
        insert.SnapshotTags();
        var initial = RodCondition.Read(insert);
        int rated = LowerFoundry.RatedBatches(initial);
        Check(rated >= 2 && LowerFoundry.Remaining(insert) == rated);
        for (int remaining = rated - 1; remaining >= 0; remaining--)
        {
            var raw = feed.Put(Stock(SinteringRecipes.TrialRod, core));
            Check(LowerFoundry.Cut(feed, mount, output) == MineralStop.Ready);
            int visible = LowerFoundry.Remaining(insert);
            if (visible != remaining)
                throw new InvalidOperationException($"Mounted sizing insert: expected {remaining} batches after cut, saw {visible}.");
            Check(mount.childItem == insert && raw.unitCount == 0 && output.childItems.Count == 3);
            foreach (var segment in output.childItems.ToArray()) output.Expel(segment);
        }
        var spare = feed.Put(Stock(SinteringRecipes.TrialRod, core));
        Check(LowerFoundry.ExhaustedComposite(insert) && LowerFoundry.Cut(feed, mount, output) == MineralStop.Locked);
        Check(feed.childItem == spare && spare.unitCount == 1 && output.childItems.Count == 0);

        mount.Expel(insert);
        var work = new GameSlotInventory();
        work.Put(insert);
        var replacement = strip.Put(Stock(RodMaterial.Strip, newFace));
        IndustrialWorkbench.Craft(InsertRefacing.Key, new[] { work, strip }, null, output, new GameSlotInventory());
        var expected = RodCondition.WithJacket(core, new(newFace.Material, newFace.Assay, newFace.Process));
        Check(work.childItem == insert && RodCondition.Read(insert) == expected);
        Check(FoundryLayup.Read(insert) == FoundryLayup.Kind.ThreeLayer && LowerFoundry.Remaining(insert) == LowerFoundry.RatedBatches(expected));
        Check(!LowerFoundry.ExhaustedComposite(insert) && replacement.unitCount == 0);
        Check(RodCondition.Read(output.childItems.Single()) == oldFace);
        Console.WriteLine($"PASS mounted insert readonly snapshots: {rated} consecutive cuts to zero, next cut blocked, in-place refacing exposed the new jacket and rated life immediately.");
    }

    private static GameItem Stock(string key, RodCondition stock)
    {
        var item = Goods.Make(key);
        stock.WriteFormed(item);
        return item;
    }

    private static void Check(bool result, [CallerArgumentExpression(nameof(result))] string expression = null)
    {
        if (!result) throw new InvalidOperationException("Mounted insert: " + expression);
    }
}
#endif
