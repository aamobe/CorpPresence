namespace CorpPresence;

internal sealed class DeliveryChecks
{
    private const string Sample = "quality_sample";
    private readonly Company company;
    private CompanyState state;
    private readonly PlayerStore store = new() { Cash = 340 };
    private readonly GameGridInventory counter = new();
    private readonly List<GameItem> made = new();

    internal static void Run(Action<string, Action> check)
    {
        try
        {
            check("six paid units survive partial delivery, replay and two reloads", PaidBundle);
            check("rejected packed crate leaves the entire shipment due", RejectedCrate);
            check("factory failure preserves duplicate ids in order", FactoryFailure);
            check("placement exception after attachment commits live goods once", PlacedThenThrew);
            check("rebate reaches the wallet once across replay and reload", () => Rebate());
            check("failed wallet credit retries only the unpaid rebate", () => Rebate(failBefore: true));
            check("register audio exception cannot repeat a rebate", () => Rebate(failAudio: true));
            check("opened mod box retains duplicate contents without rerolling", PartialBox);
            check("empty roll retains the voucher and commits ordinary goods", EmptyBox);
            check("second roll throwing preserves the entire unexpanded order", ThrowingBox);
            ObserveUncertainCredit();
        }
        finally
        {
            SpacerCo.Roll = null;
            NegociationUIManager.Instance = null;
            EmporiumEntry.Instance = null;
        }
    }

    private DeliveryChecks(Order order, params string[] rolledIds)
    {
        Crates.Reset();
        PlayerStore.Placed.Clear();
        SaveSlot.CurrentStore = store;
        StoreStation.Day = 21;
        GraphUtils.Capacity = 10;
        EmporiumEntry.Instance = new EmporiumEntry { frontInvinvElement = counter };
        NegociationUIManager.Instance = null;
        SpacerCo.Rolls = 0;
        SpacerCo.Roll = null;
        company = order.Items.Contains("@modbox") ? new SpacerCo { Id = "spacer" } : new Company();
        company.Catalog = order.Items.Concat(rolledIds).Distinct().Select(id =>
            new CatalogEntry { Id = id, Factory = Make }).ToList();
        Bind([order]);
    }

    private GameItem Make(string id)
    {
        var item = new GameItem { identifier = id };
        made.Add(item);
        return item;
    }

    private void Bind(List<Order> orders)
    {
        StoreSession.Invalidate();
        CorpState.Current = new CorpState(store);
        state = new CompanyState { Orders = orders };
        CorpState.Current.Companies[company.Id] = state;
    }

    // Rebuild saved order fields only. Keep the wallet and counter as independent witnesses.
    private void Reload() => Bind(state.Orders.Select(o => new Order
    {
        Day = o.Day, Kind = o.Kind, Cash = o.Cash, Items = [.. o.Items]
    }).ToList());

    private void Receive()
    {
        var receipt = CompanyVisitors.Receipt(company, state, [.. state.Orders]);
        receipt();
        // 重放前恢复空位，避免柜台已满掩盖重复发货。
        counter.HasSpace = true;
        store.AfterPlacement = null;
        int attempts = store.PlacementAttempts.Count, created = made.Count, rolls = SpacerCo.Rolls;
        receipt();
        Require(attempts == store.PlacementAttempts.Count && created == made.Count && rolls == SpacerCo.Rolls);
    }

    private void Retry()
    {
        Reload();
        StoreStation.Day++;
        Receive();
    }

    private static void Require(bool condition, [System.Runtime.CompilerServices.CallerArgumentExpression("condition")] string detail = "")
    {
        if (!condition) throw new Exception(detail);
    }

    private void Trace(string stage)
    {
        string pending = string.Join(" ", state.Orders.Select(o => $"{o.Day}/{o.Kind}/{o.Cash}/[{string.Join(",", o.Items)}]"));
        var delivered = PlayerStore.Placed.SelectMany(crate => crate.Inner.childItems).Select(i => i.identifier);
        int packed = store.PlacementAttempts.Sum(attempt => attempt.Packed.Length);
        Console.WriteLine($"A4 {stage} day={StoreStation.Day} orders={(pending.Length == 0 ? "[]" : pending)} " +
            $"made={made.Count} packed={packed} delivered=[{string.Join(",", delivered)}] " +
            $"wallet={store.Cash} attempts={store.CreditAttempts} credited={store.Credits} rolls={SpacerCo.Rolls}");
    }

    private void ExpectGoods(string stage, string[] delivered, string[] remaining, int rolls = 0, int due = 22)
    {
        Trace(stage);
        var placed = PlayerStore.Placed;
        Require(placed.All(crate => crate.parentInventory != null && crate.DestroyCount == 0));
        Require(placed.All(crate => crate.Inner.childItems.All(i => i.parentInventory == crate.Inner && i.DestroyCount == 0)));
        var ids = placed.SelectMany(crate => crate.Inner.childItems)
            .SelectMany(item => Enumerable.Repeat(item.identifier, item.unitCount));
        Require(ids.SequenceEqual(delivered));
        Require(state.Orders.Count == (remaining.Length == 0 ? 0 : 1));
        if (remaining.Length != 0)
        {
            var order = state.Orders.Single();
            Require(order.Day == due && order.Kind == "delivery" && order.Cash == 0 && order.Items.SequenceEqual(remaining));
        }
        Require(store.Cash == 340 && store.CreditAttempts == 0 && SpacerCo.Rolls == rolls);
    }

    private static void PaidBundle()
    {
        string[] paid = [Sample, Sample, Sample, Sample, Sample, Sample];
        var run = new DeliveryChecks(new Order { Day = 21, Kind = "delivery", Cash = 0, Items = [.. paid] });
        run.ExpectGoods("input", [], paid, due: 21);
        GraphUtils.Capacity = 2;
        run.store.AfterPlacement = () => run.counter.HasSpace = false;
        run.Receive();
        run.ExpectGoods("partial", [Sample, Sample], [Sample, Sample, Sample, Sample]);
        run.Reload();
        run.ExpectGoods("restored", [Sample, Sample], [Sample, Sample, Sample, Sample]);
        StoreStation.Day++;
        run.Receive();
        run.ExpectGoods("retry", paid, []);
        run.Reload();
        run.ExpectGoods("restored-again", paid, []);
        Require(run.made.All(i => i.parentInventory != null || i.DestroyCount == 1));
    }

    private static void RejectedCrate()
    {
        var run = new DeliveryChecks(new Order { Day = 21, Items = ["a", "b"] });
        run.store.RefusePlacement = true;
        run.Receive();
        run.ExpectGoods("rejected", [], ["a", "b"]);
        var rejected = run.store.PlacementAttempts.Single();
        Require(rejected.Crate.DestroyCount == 1 && rejected.Packed.SequenceEqual(["a", "b"]) && run.made.Count == 2);
        run.store.RefusePlacement = false;
        run.Retry();
        run.ExpectGoods("accepted", ["a", "b"], []);
    }

    private static void FactoryFailure()
    {
        var run = new DeliveryChecks(new Order { Day = 21, Items = ["a", "b", "c", "a", "d"] });
        var catalog = run.company.Catalog;
        run.company.Catalog = catalog.Select(entry => new CatalogEntry
        {
            Id = entry.Id,
            Factory = id => id switch
            {
                "a" => null,
                "c" => throw new InvalidOperationException("factory"),
                _ => run.Make(id)
            }
        }).ToList();
        run.Receive();
        run.ExpectGoods("factory-failed", ["b", "d"], ["a", "c", "a"]);
        Require(run.made.Count == 2);
        run.company.Catalog = catalog;
        run.Retry();
        run.ExpectGoods("factory-retry", ["b", "d", "a", "c", "a"], []);
    }

    private static void PlacedThenThrew()
    {
        var run = new DeliveryChecks(new Order { Day = 21, Items = ["a", "a"] });
        int attempts = 0;
        run.store.AfterPlacement = () => { attempts++; throw new InvalidOperationException("attached"); };
        run.Receive();
        Require(attempts == 1 && run.made.Count == 2);
        run.Retry();
        run.ExpectGoods("post-placement-exception", ["a", "a"], []);
    }

    private static void Rebate(bool failBefore = false, bool failAudio = false)
    {
        var order = new Order { Day = 21, Kind = "rebate", Cash = 37 };
        var run = new DeliveryChecks(order);
        var wallet = run.store;
        if (failBefore) wallet.BeforeCredit = () => throw new InvalidOperationException("before credit");
        int plays = 0, pendingAtSound = -1;
        if (failAudio)
        {
            var sound = new RegisterAudio();
            NegociationUIManager.Instance = new() { audioSourceCashRegister = sound };
            sound.OnPlay = () =>
            {
                plays++;
                pendingAtSound = order.Cash;
                throw new InvalidOperationException("audio");
            };
        }
        run.Trace("rebate-input");
        run.Receive();
        if (failBefore)
        {
            run.Trace("credit-refused");
            Require(wallet.Cash == 340 && wallet.CreditAttempts == 1 && wallet.Credits == 0);
            Require(run.state.Orders.Single() == order && order.Cash == 37 && order.Day == 22);
            wallet.BeforeCredit = null;
            run.Reload();
            order = run.state.Orders.Single();
            StoreStation.Day++;
            run.Receive();
        }
        if (failAudio) Require(plays == 1 && pendingAtSound == 0);
        Require(order.Cash == 0 && run.state.Orders.Count == 0);
        run.Retry();
        run.Trace(failAudio ? "audio-exception" : "rebate-restored");
        Require(wallet.Cash == 377 && wallet.Credits == 1 && wallet.CreditAttempts == (failBefore ? 2 : 1));
        Require(run.state.Orders.Count == 0 && PlayerStore.Placed.Count == 0);
    }

    // Deliberate fault inside the wallet API. Report actual consequences separately from successful checks.
    private static void ObserveUncertainCredit()
    {
        var run = new DeliveryChecks(new Order { Day = 21, Kind = "rebate", Cash = 37 });
        run.store.AfterCredit = () => throw new InvalidOperationException("wallet changed");
        run.Receive();
        run.Trace("OBSERVE/UNKNOWN-after-credit");
        run.store.AfterCredit = null;
        run.Retry();
        run.Trace("OBSERVE/UNKNOWN-after-retry");
        Console.WriteLine($"A4 OBSERVATION ONLY injected wallet fault: expected net=37 actual net={run.store.Cash - 340} " +
            $"credits={run.store.Credits} duplicate={run.store.Credits > 1} (outside pass count)");
    }

    private static void PartialBox()
    {
        var run = new DeliveryChecks(new Order { Day = 21, Items = ["@modbox", "tail"] }, "a", "b");
        SpacerCo.Roll = () => ["a", "b", "a"];
        GraphUtils.Capacity = 1;
        run.store.AfterPlacement = () => run.counter.HasSpace = false;
        run.Receive();
        run.ExpectGoods("box-opened", ["a"], ["b", "a", "tail"], rolls: 1);
        run.Retry();
        run.Reload();
        run.ExpectGoods("box-restored", ["a", "b", "a", "tail"], [], rolls: 1);
    }

    private static void EmptyBox()
    {
        var run = new DeliveryChecks(new Order { Day = 21, Items = ["@modbox", "tail"] }, "a");
        SpacerCo.Roll = () => [];
        run.Receive();
        run.ExpectGoods("empty-roll", ["tail"], ["@modbox"], rolls: 1);
        SpacerCo.Roll = () => ["a"];
        run.Retry();
        run.ExpectGoods("voucher-retry", ["tail", "a"], [], rolls: 2);
    }

    private static void ThrowingBox()
    {
        string[] original = ["@modbox", "tail", "@modbox"];
        var run = new DeliveryChecks(new Order { Day = 21, Items = [.. original] }, "a");
        SpacerCo.Roll = () => SpacerCo.Rolls == 1 ? ["a"] : throw new InvalidOperationException("roll");
        run.Receive();
        run.Reload();
        run.ExpectGoods("roll-exception", [], original, rolls: 2);
        Require(run.made.Count == 0);
    }
}
