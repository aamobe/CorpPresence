#if LOWER_FOUNDRY_PREVIEW
using CorpPresence;
using System.Runtime.CompilerServices;
using System.Text.Json;

internal static class FoundryLayupChecks
{
    internal static void Run()
    {
        Check(FoundryLayup.Unlocked(FoundryLayup.Kind.ThreeLayer) && FoundryLayup.Unlocked(FoundryLayup.Kind.Pattern));
        var anvil = LowerFoundryWindows.Anvil();
        var feed = (GameSlotInventory)anvil.Slot("input");
        var skin = (GameSlotInventory)anvil.Slot("foundry_layup_strip");
        var power = (GameSlotInventory)anvil.Slot("power");
        var output = (GameGridInventory)anvil.Slot("output");
        var buttons = ((object[])anvil.contentWindow.childElement.GetPanel("control").Content).OfType<MachineryButton>().ToArray();
        Check(buttons.Length == 3);
        var cell = power.Put(new GameItem("energy_credit") { Charge = 48 });
        var mechanical = TrialAlloy.MechanicalBlend();
        int[] facing = { 66, 12, 18, 3, 1 };

        var original = Put(feed, Rod(mechanical));
        buttons[1].Click();
        var ordinary = Remove(output.childItems.Single());
        Check(original.unitCount == 0 && cell.Charge == 42 && FoundryLayup.Read(ordinary) == FoundryLayup.Kind.Plain);
        Check(FoundryLayup.Layers(ordinary) == null && RodCondition.Read(ordinary).Jacket == null);
        Cut(ordinary, new decimal[] { 25, 15, 10 });
        CheckShaftYield(null, "basic halves", new decimal[] { 25, 25 }, 2);
        CheckShaftYield(ordinary, "ordinary insert", new decimal[] { 25, 15, 10 }, 1);

        foreach (var kind in new[] { FoundryLayup.Kind.ThreeLayer, FoundryLayup.Kind.Pattern })
        {
            buttons[2].Click();
            var core = Put(feed, Rod(mechanical));
            var strip = Put(skin, Roll(facing));
            var coreStock = RodCondition.Read(core);
            var stripStock = RodCondition.Read(strip);
            int charge = cell.Charge;
            if (kind == FoundryLayup.Kind.ThreeLayer)
            {
                output.Capacity = 0;
                buttons[1].Click();
                Check(core.unitCount == 1 && strip.unitCount == 1 && cell.Charge == charge && output.childItems.Count == 0);
                output.Capacity = 4;
                var spareStrip = Roll(facing);
                DuringPlacement(() => { Remove(strip); Put(skin, spareStrip); });
                Check(strip.unitCount == 1 && spareStrip.unitCount == 1 && core.unitCount == 1
                    && skin.childItem == spareStrip && cell.Charge == charge && output.childItems.Count == 0);
                Remove(spareStrip);
                Put(skin, strip);
                var spareCell = new GameItem("energy_credit") { Charge = 24 };
                DuringPlacement(() => { Remove(cell); power.Put(spareCell); });
                Check(power.childItem == spareCell && spareCell.Charge == 24 && cell.Charge == charge
                    && feed.childItem == core && skin.childItem == strip && output.childItems.Count == 0);
                Remove(spareCell);
                power.Put(cell);
                cell.Charge = 5;
                buttons[1].Click();
                Check(cell.Charge == 5 && core.unitCount == 1 && strip.unitCount == 1 && output.childItems.Count == 0);
                cell.Charge = charge;
            }
            buttons[1].Click();
            var insert = Remove(output.childItems.Single());
            var stock = RodCondition.Read(insert);
            Check(Goods.IdOf(insert) == LowerFoundry.Insert && FoundryLayup.Read(insert) == kind && cell.Charge == charge - 6);
            Check(core.unitCount == 0 && strip.unitCount == 0 && stock.CoreMaterial == coreStock.Material
                && stock.Jacket.Material == stripStock.Material && stock.Material == coreStock.Material.Add(stripStock.Material));
            Check(stock.Process == coreStock.Process && stock.Assay == coreStock.Assay
                && stock.Jacket.Process == stripStock.Process && stock.Jacket.Assay == stripStock.Assay);
            InspectLayers(insert, kind);
            insert = Reload(insert);
            Check(RodCondition.Read(insert) == stock && FoundryLayup.Read(insert) == kind);
            InspectLayers(insert, kind);
            string layout = insert.GetTagReadonly(FoundryLayup.Tag).GetString();
            insert.ModifyTag(FoundryLayup.Tag, tag => tag.Enable().SetString("99|unsupported"));
            Check(FoundryLayup.Read(insert) == FoundryLayup.Kind.Unknown && FoundryLayup.Layers(insert) == null
                && !LowerFoundry.AcceptInsert(insert));
            insert.ModifyTag(FoundryLayup.Tag, tag => tag.Enable().SetString(layout));
            var lengths = kind == FoundryLayup.Kind.ThreeLayer ? new decimal[] { 20, 20, 10 } : new decimal[] { 30, 10, 10 };
            if (kind == FoundryLayup.Kind.ThreeLayer) CheckShaftYield(insert, "three-layer insert", lengths, 2);
            int batches = LowerFoundry.Remaining(insert);
            Check(batches > 0);
            for (int i = 0; i < batches; i++) Cut(insert, lengths);

            var newStrip = Roll(TrialAlloy.DefaultBlend(), RodProcess.Temper);
            var newFace = RodCondition.Read(newStrip);
            Put(feed, Rod(mechanical));
            Put(skin, Roll(facing));
            int priorCharge = cell.Charge;
            buttons[0].Click();
            var handTool = Remove(output.childItems.Single());
            Check(Goods.IdOf(handTool) == LowerFoundry.HandTool && FoundryLayup.Read(handTool) == kind && cell.Charge == priorCharge - 6);
            InspectLayers(handTool, kind);

            var wornSlot = new GameSlotInventory();
            var stripSlot = new GameSlotInventory();
            wornSlot.Put(insert);
            stripSlot.Put(newStrip);
            int id = insert.GetUniqueID();
            IndustrialWorkbench.Craft(InsertRefacing.Key, new[] { wornSlot, stripSlot }, null, output, new GameSlotInventory());
            var renewed = RodCondition.Read(insert);
            Check(wornSlot.childItem == insert && insert.GetUniqueID() == id && FoundryLayup.Read(insert) == kind
                && renewed.CoreMaterial == stock.CoreMaterial && renewed.Jacket.Material == newFace.Material
                && LowerFoundry.Remaining(insert) > 0 && newStrip.unitCount == 0);
            var returned = Remove(output.childItems.Single());
            Check(Goods.IdOf(returned) == RodMaterial.Offcut && RodMaterial.Read(returned) == stock.Jacket.Material);
            InspectLayers(insert, kind);
            Cut(Remove(insert), lengths);
        }
        Console.WriteLine("PASS preview anvil layups: both products, layer provenance, full tray and changed stocks, six charge, persisted and refaced sizing profiles.");

        void DuringPlacement(Action callback)
        {
            bool triggered = false;
            var previous = GraphUtils.AfterAccept;
            GraphUtils.AfterAccept = (inventory, _) =>
            {
                if (inventory != output || triggered) return;
                triggered = true;
                callback();
            };
            try { buttons[1].Click(); }
            finally { GraphUtils.AfterAccept = previous; }
            Check(triggered);
        }
    }

    private static void InspectLayers(GameItem item, FoundryLayup.Kind kind)
    {
        var stock = RodCondition.Read(item);
        var layers = FoundryLayup.Layers(item);
        var face = stock.Jacket.Material;
        var core = stock.CoreMaterial;
        var faceHalf = AlloyForms.TakePercent(face, 50);
        var coreHalf = AlloyForms.TakePercent(core, 50);
        var expected = kind == FoundryLayup.Kind.ThreeLayer
            ? new[] { faceHalf, core, face.TakeAway(faceHalf) }
            : new[] { coreHalf, faceHalf, core.TakeAway(coreHalf), face.TakeAway(faceHalf) };
        Check(layers != null && layers.SequenceEqual(expected) && layers.Aggregate((a,b) => a.Add(b)) == stock.Material);
    }

    private static void Cut(GameItem insert, decimal[] sizes)
    {
        var feed = new GameSlotInventory();
        var mount = new GameSlotInventory();
        var tray = new GameGridInventory(6, 4);
        var raw = feed.Put(Rod(TrialAlloy.DefaultBlend()));
        var mass = RodMaterial.Read(raw);
        mount.Put(insert);
        int before = LowerFoundry.Remaining(insert);
        Check(LowerFoundry.Cut(feed, mount, tray) == MineralStop.Ready && LowerFoundry.Remaining(insert) == before - 1);
        var parts = tray.childItems.Select(RodMaterial.Read).ToArray();
        Check(parts.Select(x => x.PowderPoints).SequenceEqual(sizes) && parts.Aggregate((a,b) => a.Add(b)) == mass && raw.unitCount == 0);
        Remove(insert);
    }

    private static void CheckShaftYield(GameItem insert, string route, decimal[] expectedLengths, int expectedQualified)
    {
        var feed = new GameSlotInventory();
        var output = new GameGridInventory(6, 4);
        var mount = new GameSlotInventory();
        var slots = new[] { feed };
        var stock = feed.Put(Rod(TrialAlloy.MechanicalBlend()));
        var initial = RodMaterial.Read(stock);
        Check(initial.PowderPoints == 50);
        if (insert == null)
            IndustrialWorkbench.Craft(RodMaterial.ShortRod, slots, null, output, new GameSlotInventory());
        else
        {
            mount.Put(insert);
            int life = LowerFoundry.Remaining(insert);
            Check(LowerFoundry.Cut(feed, mount, output) == MineralStop.Ready && LowerFoundry.Remaining(insert) == life - 1);
            Remove(insert);
        }

        var segments = output.childItems.ToArray();
        Check(stock.unitCount == 0 && segments.All(s => Goods.IdOf(s) == RodMaterial.ShortRod)
            && segments.Select(s => RodMaterial.Read(s).PowderPoints).SequenceEqual(expectedLengths));
        var records = new List<(RodMaterial Segment, RodMaterial Shaft, RodMaterial Offcut, bool Qualified)>();
        foreach (var segment in segments)
        {
            var before = RodMaterial.Read(segment);
            Put(feed, Remove(segment));
            IndustrialWorkbench.Craft(RodMaterial.FeedShaft, slots, null, output, new GameSlotInventory());
            var shaft = Remove(output.childItems.Single(i => Goods.IdOf(i) == RodMaterial.FeedShaft));
            var scrap = Remove(output.childItems.Single(i => Goods.IdOf(i) == RodMaterial.Offcut));
            Check(segment.unitCount == 0 && shaft.unitCount == 1 && scrap.unitCount == 1 && Goods.IdOf(scrap) == RodMaterial.Offcut);
            var shaftMass = RodMaterial.Read(shaft);
            var scrapMass = RodMaterial.Read(scrap);
            Check(shaftMass.Add(scrapMass) == before);
            records.Add((before, shaftMass, scrapMass, LowerFoundry.AcceptShaftSample(shaft)));
        }

        var qualified = records.Where(r => r.Qualified).ToArray();
        Check(qualified.Length == expectedQualified);
        var leftovers = records.Where(r => !r.Qualified).Select(r => r.Segment.PowderPoints).ToArray();
        Check(qualified.Sum(r => r.Shaft.PowderPoints) + qualified.Sum(r => r.Offcut.PowderPoints) + leftovers.Sum() == 50);
        Check(records.Select(r => r.Shaft.Add(r.Offcut)).Aggregate((a, b) => a.Add(b)) == initial);
        var spareRuns = leftovers.Length == 0 ? "none" : string.Join("/", leftovers);
        var offcuts = qualified.Select(r => r.Offcut).Aggregate((a, b) => a.Add(b));
        Console.WriteLine($"Shaft comparison [{route}]: 50-point tempered 67/20/5/4/4; cut {string.Join("/", expectedLengths)}; "
            + $"all-turned shaft masses {string.Join("/", records.Select(r => r.Shaft.PowderPoints))}; "
            + $"{qualified.Length} qualified; if turning only qualifying lengths, keep short stock {spareRuns}, "
            + $"collect {offcuts.PowderPoints} points of offcuts [metal/silica/rare/conductive/residue in half-points: {string.Join("/", offcuts.Parts())}].");
    }

    private static GameItem Roll(int[] blend, RodProcess treatment = RodProcess.Cast)
    {
        var slot = new GameSlotInventory();
        var tray = new GameGridInventory(6, 4);
        var raw = slot.Put(Rod(blend, treatment));
        IndustrialWorkbench.Craft(RodMaterial.Strip, new[] { slot }, null, tray, new GameSlotInventory());
        var strip = Remove(tray.childItems.Single(item => Goods.IdOf(item) == RodMaterial.Strip));
        Check(raw.unitCount == 0 && RodMaterial.Read(strip).PowderPoints == 40);
        return strip;
    }

    private static GameItem Rod(int[] blend, RodProcess treatment = RodProcess.Temper)
    {
        var item = Goods.Make(SinteringRecipes.TrialRod);
        RodCondition.Evaluate(RodMaterial.ForOutput(blend, 2), treatment).WriteFormed(item);
        return item;
    }

    private sealed record TagData(bool Enabled, int Number, string Text);
    private static GameItem Reload(GameItem original)
    {
        var data = JsonSerializer.Serialize(original.Tags.ToDictionary(x => x.Key,
            x => new TagData(x.Value.IsEnabled(), x.Value.GetInt(), x.Value.GetString())));
        var item = Goods.Make(LowerFoundry.Insert);
        item.uniqueId = original.GetUniqueID();
        foreach (var (key, tag) in JsonSerializer.Deserialize<Dictionary<string, TagData>>(data))
            item.ModifyTag(key, saved =>
            {
                if (tag.Enabled) saved.Enable();
                saved.SetInt(tag.Number).SetString(tag.Text);
            });
        original.Destroy();
        return item;
    }

    private static GameItem Remove(GameItem item)
    {
        item.parentInventory?.Expel(item);
        return item;
    }

    private static GameItem Put(GameSlotInventory slot, GameItem item)
    {
        Check(GraphUtils.CanAccept(slot, item));
        return slot.Put(item);
    }

    private static void Check(bool condition, [CallerArgumentExpression(nameof(condition))] string expression = null)
    {
        if (!condition) throw new InvalidOperationException("Layup check failed: " + expression);
    }
}
#endif
