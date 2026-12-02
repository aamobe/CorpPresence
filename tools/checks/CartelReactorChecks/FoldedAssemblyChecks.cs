#if LOWER_FOUNDRY_PREVIEW
using CorpPresence;
using System.Runtime.CompilerServices;

internal static class FoldedAssemblyChecks
{
    private const string Tag = "CORP_FOLD_ASSEMBLY_MATERIAL";

    internal static void Run(GameSlotInventory[] slots, GameGridInventory output, GameSlotInventory fixture)
    {
        var originals = slots.Select(slot => slot.childItem).ToArray();
        var shell = originals[0];
        var coil = originals[1];
        var shaft = originals[2];
        var core = originals[3];
        var solidMass = new[] { RodMaterial.Read(shell), RodMaterial.Read(coil), RodMaterial.Read(shaft) };
        var expected = solidMass[0].Add(solidMass[1]).Add(solidMass[2]);
        Check(expected == new RodMaterial(140, 17, 14, 20, 3));
        Check(CoreCalibration.IsVerified(core, IndustrialCoreKind.Timing) && RodMaterial.Read(core) == null);
        void Craft() => IndustrialWorkbench.Craft(FoldedFactory.Key, slots, null, output, fixture);
        void Aborted(Action<GameItem> change, Action restore)
        {
            GameItem staged = null;
            GraphUtils.AfterAccept = (inventory, product) =>
            {
                if (inventory != output) return;
                staged = product;
                change(product);
            };
            try { Craft(); }
            finally { GraphUtils.AfterAccept = null; restore(); }
            Check(staged != null && staged.unitCount == 0 && staged.parentInventory == null && output.childItems.Count == 0);
            Check(slots.Select(s => s.childItem).SequenceEqual(originals) && originals.All(i => i.unitCount == 1));
        }
        var transfer = new RodMaterial(0, 0, 0, 1, 0);
        // The whole-machine sum stays identical. Both real parts still pass their own requirements.
        bool stillQualified = false;
        Aborted(_ =>
        {
            Weigh(shell, solidMass[0].Add(transfer));
            Weigh(coil, solidMass[1].TakeAway(transfer));
            stillQualified = FoldedFactory.AcceptMaterial(shell, RodMaterial.PressureShell) && FoldedFactory.AcceptMaterial(coil, RodMaterial.IndustrialCoil);
        }, () => { Weigh(shell, solidMass[0]); Weigh(coil, solidMass[1]); });
        Check(stillQualified);
        var other = Goods.Make(RodMaterial.FeedShaft);
        RodCondition.Read(shaft).WriteFormed(other);
        Check(FoldedFactory.AcceptMaterial(other, RodMaterial.FeedShaft));
        Aborted(_ => { slots[2].Expel(shaft); slots[2].Put(other); },
            () => { slots[2].Expel(other); slots[2].Put(shaft); });
        Check(other.unitCount == 1);

        const string source = "CORP_CORE_VERIFIED_FROM";
        int origin = core.GetTagReadonly(source).GetInt();
        void Source(int id) => core.ModifyTag(source, t => t.Enable().SetInt(id));
        Aborted(_ => Source(origin + 1), () => Source(origin));
        Aborted(_ => core.ModifyTag(MeridianCoreIntake.OriginTag, t => t.Enable().SetString("different store")),
            () => core.ModifyTag(MeridianCoreIntake.OriginTag, t => t.Enable().SetString(CorpState.Current.RunId)));
        Check(CoreCalibration.IsVerified(core, IndustrialCoreKind.Timing));
        Aborted(product => { expected.Add(transfer).Write(product, Tag); product.SyncModifiedState(); }, () => { });
        Craft();
        var factory = output.childItems.Single();
        Check(FoldedFactory.AssemblyMaterial(factory) == expected && originals.All(item => item.unitCount == 0));
        Craft();
        Check(output.childItems.Single() == factory);
        VerifyRecord(factory, expected);
        FoldedPickupChecks.Run();
        Console.WriteLine($"PASS folded factory assembly: {string.Join("/", expected.Parts())} half-points from the original shell, coil and shaft; verified timing core separate, input and output tampering retained all four, retry created one machine.");
    }

    private static void Weigh(GameItem item, RodMaterial mass)
    {
        mass.Write(item);
        item.SyncModifiedState();
    }

    private static void VerifyRecord(GameItem factory, RodMaterial expected)
    {
        var legacy = FoldedFactory.Definition.Shell();
        legacy.identifier = factory.identifier;
        Check(FoldedFactory.AssemblyMaterial(legacy) == null);
        var control = (object[])legacy.contentWindow.childElement.GetPanel("control").Content;
        var counter = EmporiumEntry.Instance.frontInvinvElement;
        counter.Put(legacy);
        try
        {
            control.OfType<MachineryButton>().First().Click();
            legacy.Night();
            Check(legacy.GetTagReadonly("CORP_FOLD_NIGHT").GetLong() == StoreStation.GetDayCounter() + 1);
            Check(FoldedFactory.AssemblyMaterial(legacy) == null);
        }
        finally { counter.Expel(legacy); }
        legacy.Tags[Tag] = factory.Tags[Tag].Clone();
        legacy.SnapshotTags();
        Check(FoldedFactory.AssemblyMaterial(legacy) == expected);
        legacy.contentWindow.Show();
        var parts = string.Join(" / ", expected.Parts().Select(n => (n / 2m).ToString("0.#")));
        Check(control.OfType<MachineryText>().Single().Text.Contains(parts));
        legacy.DisableTag(Tag);
        Check(FoldedFactory.AssemblyMaterial(legacy) == null);
        legacy.ModifyTag(Tag, t => t.Enable().SetString("1|damaged"));
        Check(FoldedFactory.AssemblyMaterial(legacy) == null);
        new RodMaterial(6 * PowderColor.Capacity + 1, 0, 0, 0, 0).Write(legacy, Tag);
        legacy.SyncModifiedState();
        Check(FoldedFactory.AssemblyMaterial(legacy) == null);
        var wrongItem = Goods.Make(RodMaterial.IndustrialCoil);
        expected.Write(wrongItem, Tag);
        Check(FoldedFactory.AssemblyMaterial(wrongItem) == null);
    }

    private static void Check(bool condition, [CallerArgumentExpression(nameof(condition))] string expression = null)
    {
        if (!condition) throw new InvalidOperationException("Folded assembly: " + expression);
    }
}
#endif
