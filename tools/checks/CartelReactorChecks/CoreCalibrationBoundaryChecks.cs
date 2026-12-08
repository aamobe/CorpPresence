#if LOWER_FOUNDRY_PREVIEW
using CorpPresence;
using System.Runtime.CompilerServices;

internal static class CoreCalibrationBoundaryChecks
{
    private const string Stamp = "CORP_CORE_PRETEST", Source = "CORP_CORE_VERIFIED_FROM";

    internal static void Pretest(GameItem rig, IndustrialCoreKind kind)
    {
        foreach (var role in new[] { "input", "power", "part", "fixture", "output" })
            rig.Slot(role).ParentItem = rig;
        var feed = rig.Slot("input").childItems.Single();
        var cell = rig.Slot("power").childItems.Single();
        int start = cell.Charge;
        int cost = kind == IndustrialCoreKind.Timing ? 8 : 10;
        feed.SnapshotTags();
        Click(rig, 0);
        var stored = feed.Tags.GetValueOrDefault(Stamp);
        var visible = feed.GetTagReadonly(Stamp);
        if (stored?.IsEnabled() != true || !visible.IsEnabled() || visible.GetString() != stored.GetString())
            throw new InvalidOperationException($"Core {kind} pretest: battery {start}->{cell.Charge}, stored '{stored?.GetString()}', readonly '{visible.GetString()}'.");
        Click(rig, 0);
        Check(cell.Charge == start - cost);
        if (kind == IndustrialCoreKind.Timing)
        {
            feed.DisableTag(Stamp);
            Click(rig, 1);
            Check(cell.Charge == start - cost && feed.unitCount == 1 && !rig.Slot("output").childItems.Any());
            var receipt = CorpState.Current.Workshop.CoreIntake;
            int original = feed.uniqueId;
            PowerHelper.AfterDraw = _ => receipt.Set(kind, original + 1);
            try { Click(rig, 0); }
            finally { PowerHelper.AfterDraw = null; receipt.Set(kind, original); }
            Check(!feed.GetTagReadonly(Stamp).IsEnabled() && cell.Charge == start - cost);
            feed.ModifyTag(Stamp, t => t.Enable()); // Restore the previously paid, matching stamp.
        }
    }

    internal static void VerifyBoundaries(GameItem rig, IndustrialCoreKind kind)
    {
        var power = rig.Slot("power");
        var cell = power.childItems.Single();
        var feed = rig.Slot("input").childItems.Single();
        var part = rig.Slot("part").childItems.Single();
        var output = rig.Slot("output");
        var counter = EmporiumEntry.Instance.frontInvinvElement;
        int before = cell.Charge;
        void Retained()
        {
            Check(feed.unitCount == 1 && feed.parentInventory == rig.Slot("input"));
            Check(part.unitCount == 1 && part.parentInventory == rig.Slot("part"));
            Check(cell.Charge == before && !output.childItems.Any());
        }
        feed.DisableTag(MeridianCoreIntake.OriginTag);
        Check(!MeridianCoreIntake.IsIssued(CorpState.Current, feed, kind));
        Click(rig, 1);
        Retained();
        feed.ModifyTag(MeridianCoreIntake.OriginTag, t => t.Enable());

        void ChangeOutputBeforeDebit(Action<GameItem> change)
        {
            GameItem staged = null;
            GraphUtils.AfterAccept = (inventory, product) =>
            {
                if (inventory == output) { staged = product; change(product); }
            };
            try { Click(rig, 1); }
            finally { GraphUtils.AfterAccept = null; }
            Check(staged != null && staged.unitCount == 0 && staged.parentInventory == null);
            Retained();
        }
        foreach (string tag in new[] { Source, MeridianCoreIntake.OriginTag })
        {
            bool? validDuringPlacement = null;
            ChangeOutputBeforeDebit(product =>
            {
                product.SnapshotTags();
                product.DisableTag(tag);
                validDuringPlacement = CoreCalibration.IsVerified(product, kind);
            });
            Check(validDuringPlacement == false);
        }
        if (kind == IndustrialCoreKind.Timing)
        {
            ChangeOutputBeforeDebit(product => product.identifier = "corp_presence_wrong_core");
            ChangeOutputBeforeDebit(_ => StoreSession.Invalidate());
            var otherCell = new GameItem("energy_credit") { Charge = before };
            ChangeOutputBeforeDebit(_ => { Move(cell, counter); power.Put(otherCell); });
            Check(otherCell.Charge == before);
            power.Expel(otherCell);
            Move(cell, power);
            var partSlot = part.parentInventory;
            PowerHelper.AfterDraw = _ => Move(part, counter);
            try { Click(rig, 1); }
            finally { PowerHelper.AfterDraw = null; }
            Check(part.unitCount == 1 && part.parentInventory == counter);
            Move(part, partSlot);
            Retained();
            Move(cell, counter);
            power.Put(otherCell);
            PowerHelper.AfterDraw = _ => StoreSession.Invalidate();
            try { Click(rig, 1); }
            finally { PowerHelper.AfterDraw = null; }
            Check(otherCell.Charge == 0); // Its debit belonged to the old session. Do not credit the new one.
            power.Expel(otherCell);
            Move(cell, power);
            Retained();
        }
        GameItem moved = null;
        PowerHelper.AfterDraw = _ =>
        {
            moved = output.childItems.Single();
            Move(moved, counter);
        };
        try { Click(rig, 1); }
        finally { PowerHelper.AfterDraw = null; }
        Check(moved != null && moved.unitCount == 0 && !counter.childItems.Contains(moved));
        Retained();
        Console.WriteLine($"PASS {kind} core boundary: immediate pretest snapshot, duplicate click, active origin and source, output rollback and unchanged materials.");
    }

    private static void Move(GameItem item, GameInventory into) { item.parentInventory?.Expel(item); into.Put(item); }
    private static void Click(GameItem machine, int index) => ((object[])machine.contentWindow.childElement.GetPanel("control").Content)
        .OfType<MachineryButton>().ElementAt(index).Click();
    private static void Check(bool ok, [CallerArgumentExpression(nameof(ok))] string expression = null)
    {
        if (!ok) throw new InvalidOperationException("Core calibration boundary: " + expression);
    }
}
#endif
