#if LOWER_FOUNDRY_PREVIEW
using CorpPresence;
using System.Runtime.CompilerServices;
using System.Text.Json;

internal static class LowerFoundryInsertSales
{
    internal static void Run(GameInventory counter)
    {
        var root = CorpState.Current;
        var standard = WorkshopSaleOffer.StandardInsert;
        var precision = WorkshopSaleOffer.PrecisionInsert;
        var core = RodCondition.Evaluate(RodMaterial.ForOutput(TrialAlloy.MechanicalBlend(), 2), RodProcess.Temper);
        var surface = RodMaterial.ForOutput(new[] { 66, 12, 18, 3, 1 }, 2);
        var thick = RodCondition.WithJacket(core, new RodJacket(AlloyForms.TakePercent(surface, 40), surface, RodProcess.Cast));
        var thin = RodCondition.WithJacket(core, new RodJacket(AlloyForms.TakePercent(surface, 20), surface, RodProcess.Cast));
        GameItem Forge(RodCondition stock)
        {
            var source = new GameSlotInventory();
            var rod = source.Put(Goods.Make(stock.Jacket == null ? SinteringRecipes.TrialRod : RodMaterial.CladRod));
            stock.WriteFormed(rod);
            var power = new GameSlotInventory();
            power.Put(new GameItem("energy_credit") { Charge = LowerFoundry.FormCharge });
            var output = new GameGridInventory(6, 4);
            Check(LowerFoundry.Form(source, power, output, LowerFoundry.Insert) == MineralStop.Ready);
            var tool = output.childItems.Single();
            output.Expel(tool);
            return counter.Put(tool);
        }
        var first = Forge(core);
        var other = Forge(core);
        var high = Forge(thick);
        var light = Forge(thin);
        Check(LowerFoundry.Remaining(first) == 12 && LowerFoundry.Remaining(high) == 16 && LowerFoundry.Remaining(light) == 14);
        Check(!WorkshopSaleQuote.Eligible(light, precision) && !WorkshopSaleQuote.Eligible(high, standard)
            && !WorkshopSaleQuote.Eligible(first, precision));
        var repair = root.Workshop.PumpRepair;
        root.Workshop.PumpRepair = null;
        Check(WorkshopSaleQuote.Unlocked(standard, root) && !WorkshopSaleQuote.Unlocked(precision, root));
        root.Workshop.PumpRepair = repair;
        StoreStation.Day++;
        var cash = SaveSlot.CurrentStore.GetCash();
        Check(new WorkshopSaleQuote(standard).Submit() == SaleStatus.Short);
        var moved = new WorkshopSaleQuote(standard, first);
        counter.Expel(first);
        Check(moved.Submit() == SaleStatus.Changed && other.unitCount == 1 && SaveSlot.CurrentStore.GetCash() == cash);
        counter.Put(first);
        var worn = new WorkshopSaleQuote(standard, first);
        LowerFoundry.SetRemaining(first, 11);
        Check(worn.Submit() == SaleStatus.Changed && !WorkshopSaleQuote.Eligible(first, standard));
        var single = new WorkshopSaleQuote(standard, other);
        Check(single.Amount == 150 && single.Submit() == SaleStatus.Paid && other.unitCount == 0
            && first.unitCount == 1 && SaveSlot.CurrentStore.GetCash() == cash + 150);
        var expired = new WorkshopSaleQuote(precision, high);
        Check(expired.Check() == SaleStatus.DailyLimit);
        StoreStation.Day++;
        Check(expired.Submit() == SaleStatus.Unavailable && high.unitCount == 1);
        var premium = new WorkshopSaleQuote(precision, high);
        Check(premium.Amount == 230 && premium.Submit() == SaleStatus.Paid && high.unitCount == 0);
        var saved = JsonSerializer.Deserialize<WorkshopState>(JsonSerializer.Serialize(root.Workshop));
        Check(saved.Valid() && saved.Sales.Rods.Offer == precision.Id && saved.Sales.Rods.Paid == 230);
        root.Workshop = saved;
        Check(premium.Submit() == SaleStatus.Unavailable && new WorkshopSaleQuote(precision).Submit() == SaleStatus.DailyLimit
            && SaveSlot.CurrentStore.GetCash() == cash + 380 && light.unitCount == 1 && first.unitCount == 1);
        Console.WriteLine("PASS preview counter insert orders: 150 and 230 actually paid on separate days; selected stock, wear, tier gates and receipt reload verified.");
        VerifyMatchedHeat(counter);
    }

    private static void VerifyMatchedHeat(GameInventory counter)
    {
        var material = RodMaterial.ForOutput(new[] { 64, 18, 12, 6, 0 }, 2);
        var main = new GameSlotInventory();
        var facing = new GameSlotInventory();
        var tray = new GameGridInventory(6, 4);
        var battery = new GameSlotInventory();
        var cell = battery.Put(new GameItem("energy_credit") { Charge = 12 });
        void Shape(RodProcess process, string recipe)
        {
            var rod = main.Put(Goods.Make(SinteringRecipes.TrialRod));
            RodCondition.Evaluate(material, process).WriteFormed(rod);
            AlloyForms.Craft(recipe, new[] { main }, tray, null);
            Check(rod.unitCount == 0);
        }
        GameItem Take(string key)
        {
            var product = tray.childItems.First(item => Goods.IdOf(item) == key);
            tray.Expel(product);
            return product;
        }
        Shape(RodProcess.Temper, RodMaterial.ShortRod);
        var first = Take(RodMaterial.ShortRod);
        var second = Take(RodMaterial.ShortRod);
        Check(RodMaterial.Read(first) == RodMaterial.Read(second) && RodMaterial.Read(first).PowderPoints == 25);
        Shape(RodProcess.Cast, RodMaterial.Strip);
        var strip = Take(RodMaterial.Strip);
        var offcut = Take(RodMaterial.Offcut);
        Check(RodMaterial.Read(strip).PowderPoints == 40 && RodMaterial.Read(offcut).PowderPoints == 10);
        main.Put(first);
        facing.Put(strip);
        Check(FoundryLayup.Form(FoundryLayup.Kind.Plain, main, facing, battery, tray, LowerFoundry.Insert) == MineralStop.Ready);
        var ordinary = counter.Put(Take(LowerFoundry.Insert));
        Check(facing.childItem == strip && cell.Charge == 6 && LowerFoundry.Remaining(ordinary) == 12);
        main.Put(second);
        Check(FoundryLayup.Form(FoundryLayup.Kind.ThreeLayer, main, facing, battery, tray, LowerFoundry.Insert) == MineralStop.Ready);
        var premium = counter.Put(Take(LowerFoundry.Insert));
        Check(cell.Charge == 0 && strip.unitCount == 0 && LowerFoundry.Remaining(premium) == 16);
        Check(RodMaterial.Read(ordinary).Add(RodMaterial.Read(premium)).Add(RodMaterial.Read(offcut)) == material.Add(material));
        var cash = SaveSlot.CurrentStore.GetCash();
        StoreStation.Day++;
        Check(new WorkshopSaleQuote(WorkshopSaleOffer.StandardInsert, ordinary).Submit() == SaleStatus.Paid);
        Check(SaveSlot.CurrentStore.GetCash() == cash + 150
            && new WorkshopSaleQuote(WorkshopSaleOffer.PrecisionInsert, premium).Check() == SaleStatus.DailyLimit);
        StoreStation.Day++;
        Check(new WorkshopSaleQuote(WorkshopSaleOffer.PrecisionInsert, premium).Submit() == SaleStatus.Paid);
        Check(SaveSlot.CurrentStore.GetCash() == cash + 380 && offcut.unitCount == 1);
        Console.WriteLine("PASS matched heat economics: equivalent 25-point cores, 40-point facing consumed once, 10-point offcut, 6 charge per forming operation and separate 150/230 receipts.");
    }

    private static void Check(bool result, [CallerArgumentExpression(nameof(result))] string expression = null)
    {
        if (!result) throw new InvalidOperationException("Foundry insert sale: " + expression);
    }
}
#endif
