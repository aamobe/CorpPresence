namespace CorpPresence;

internal static class OrderQuoteChecks
{
    private enum Case { Normal, Frozen, Live, ChangeBeforeRead, ChangeAfterRead, Switch, Reenter }

    internal static void Run()
    {
        var previous = (Companies.State, PlayerStore.Instance, Services.Day, Settings.OrderMarkup,
            Settings.CoopDailyCap, Settings.MaliceMode, Malice.Envoy.Factor, Malice.Malice.Handler, CargoWarehouse.IsUnlocked);
        try
        {
            Services.Day = 20;
            Settings.OrderMarkup = 1.10;
            Settings.CoopDailyCap = true;
            Settings.MaliceMode = false;
            Malice.Envoy.Factor = 1;
            Services.Payment = null;
            Amounts();
            foreach (Case scenario in Enum.GetValues<Case>()) Checkout(scenario);
            Equipment();
        }
        finally
        {
            (Companies.State, PlayerStore.Instance, Services.Day, Settings.OrderMarkup,
                Settings.CoopDailyCap, Settings.MaliceMode, Malice.Envoy.Factor, Malice.Malice.Handler, CargoWarehouse.IsUnlocked) = previous;
        }
    }

    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("Order quote: " + message);
    }

    private static void Amounts()
    {
        var company = new TestCompany();
        var state = new CompanyState { Coop = 20 };
        // CatalogEntry is a substitute here. The linked company supplies the ordinary tier rate.
        foreach (var (list, price) in new[] { (5, 6), (15, 16) })
            Require(company.OrderUnitPrice(new() { FixedValue = list }, state) == price, $"round {list}");

        int total = int.MaxValue - 660;
        Require(OrderAmounts.TryAdd(ref total, 220, 3, 2, out int count) && total == int.MaxValue && count == 6, "maximum total");
        Require(!OrderAmounts.TryAdd(ref total, 1, 1, 1, out count) && total == int.MaxValue && count == 0, "total overflow");
        total = 0;
        Require(OrderAmounts.TryAdd(ref total, 1, 1, int.MaxValue, out count) && total == 1 && count == int.MaxValue, "maximum quantity");
        Require(!OrderAmounts.TryAdd(ref total, 1, 2, int.MaxValue, out count) && total == 1 && count == 0, "quantity overflow");
    }

    private static void Checkout(Case scenario)
    {
        var state = Companies.State = new() { Coop = 20 };
        var wallet = PlayerStore.Instance = new() { Cash = 1000 };
        var company = new TestCompany();
        // FixedValue carries the whole bundle ListValue measured in State checks.
        var entry = new CatalogEntry { Id = "quality_sample", FixedValue = 200, Bundle = 2, WindowDays = 7, Quota = 5 };
        company.TestCatalog.Add(entry);
        var cart = new Dictionary<CatalogEntry, int> { [entry] = 3 };
        int displayed = company.OrderUnitPrice(entry, state);
        int total = 0;
        Require(company.CatalogTier(state) == 1 && displayed == 220, "first tier price");
        Require(OrderAmounts.TryAdd(ref total, displayed, cart[entry], entry.Bundle, out int count)
            && total == 660 && count == 6, "bundle units");

        if (scenario is Case.Frozen or Case.Live) entry.FixedValue = 240;
        int calls = 0, quoted = 0;
        int? recheck = null;
        string error = Services.PlaceOrder(company, cart, item =>
        {
            calls++;
            if (scenario == Case.ChangeBeforeRead) item.FixedValue = 240;
            quoted = scenario == Case.Frozen ? displayed : company.OrderUnitPrice(item, state);
            if (scenario == Case.ChangeAfterRead) item.FixedValue = 240;
            if (scenario == Case.Switch)
            {
                Companies.State = new() { Coop = 20 };
                PlayerStore.Instance = new() { Cash = 1000 };
            }
            if (scenario == Case.Reenter)
            {
                var other = new TestCompany { TestId = "other", SeparateState = new() { Coop = 20 } };
                other.TestCatalog.Add(item);
                Require(Services.PlaceOrder(other, cart, e => other.OrderUnitPrice(e, other.SeparateState)) != null,
                    "nested order accepted");
                Unchanged(other.SeparateState, wallet, scenario);
            }
            // Observe the backend's Quote only after the UI delegate and any nested attempt.
            item.Quoted = price => recheck = price;
            return quoted;
        });

        bool liveChange = scenario is Case.Live or Case.ChangeBeforeRead;
        bool mismatch = scenario is Case.Frozen or Case.ChangeAfterRead;
        int paid = 1000 - wallet.Cash;
        int quota = state.LimitedBought.GetValueOrDefault("quality_sample@d20");
        string coop = FormattableString.Invariant($"{state.Coop + state.CoopFraction:0.##}");
        Console.WriteLine($"QUOTE {scenario} displayed={displayed} total={total} callback={quoted} backend={recheck?.ToString() ?? "none"} " +
            $"accepted={error == null} paid={paid} orders={state.Orders.Count} day={state.LastOrderDay} quota={quota} coop={coop}");
        Require(calls == 1 && quoted == (liveChange ? 264 : 220)
            && (recheck == (liveChange || mismatch ? 264 : 220) || scenario == Case.Switch && recheck == null), $"{scenario} quote");
        if (mismatch || scenario == Case.Switch) Require(error != null, $"{scenario} accepted");
        if (scenario is Case.Normal or Case.Reenter) Require(error == null, $"{scenario} rejected: {error}");
        // With a live change, record the decision. Only the accounting and consistency are mandatory.
        if (error != null)
        {
            Unchanged(state, wallet, scenario);
            if (scenario == Case.Switch) Unchanged(Companies.State, PlayerStore.Instance, scenario);
            return;
        }

        Require(paid == (liveChange ? 792 : 660) && wallet.Calls == 1, $"{scenario} payment");
        Require(state.LastOrderDay == 20 && state.LimitedBought.Count == 1 && quota == 3
            && Services.Left(state, entry) == 2, $"{scenario} day or quota");
        double gain = liveChange ? 7.92 : 6.60;
        Require(state.CoopGainDay == 20 && Math.Abs(state.CoopGainToday - gain) < 1e-9
            && state.Coop == (liveChange ? 27 : 26) && Math.Abs(state.CoopFraction - (liveChange ? .92 : .60)) < 1e-9,
            $"{scenario} cooperation");
        var order = state.Orders.Single();
        Require(order.Day == 21 && order.Kind == "delivery" && order.Cash == 0
            && order.Items.SequenceEqual(Enumerable.Repeat("quality_sample", 6)), $"{scenario} delivery");
        if (scenario == Case.Normal)
            Console.WriteLine($"ORDER {entry.Id} list={entry.FixedValue} bundle={entry.Bundle} quantity={cart[entry]} unit={displayed} paid={paid} " +
                $"day={state.LastOrderDay} due={order.Day} kind={order.Kind} cash={order.Cash} items={string.Join(",", order.Items)}");
    }

    private static void Unchanged(CompanyState state, PlayerStore wallet, Case scenario)
    {
        Require(wallet.Cash == 1000 && wallet.Calls == 0 && state.Orders.Count == 0
            && state.LastOrderDay == -1 && state.LimitedBought.Count == 0 && state.Coop == 20
            && state.CoopFraction == 0 && state.CoopGainToday == 0 && state.CoopGainDay == -1, $"{scenario} side effects");
    }

    private static void Equipment()
    {
        CargoWarehouse.IsUnlocked = true;
        var state = Companies.State = new() { Coop = 20 };
        var wallet = PlayerStore.Instance = new() { Cash = CargoWarehouse.WarehousePrice };
        var seller = new JacksonContact();
        var entry = new CatalogEntry { Id = CargoWarehouse.OrderId };
        seller.TestCatalog.Add(entry);
        int displayed = seller.OrderUnitPrice(entry, state);
        int calls = 0;
        string error = Services.PlaceOrder(seller, new() { [entry] = 1 }, _ => ++calls);
        Require(error == null && calls == 0 && displayed == CargoWarehouse.WarehousePrice
            && wallet.Cash == 0 && wallet.Calls == 1, "equipment fixed payment");
        Console.WriteLine($"QUOTE equipment displayed={displayed} callbackCalls={calls} paid={CargoWarehouse.WarehousePrice - wallet.Cash}");
    }
}
