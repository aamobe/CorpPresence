namespace CorpPresence;

internal static class OrderSaveChecks
{
    private enum Probe { Cash, Extension, RepeatSave, Switch, Refused, Uncertain, Reenter }

    // 在执行保存的时刻复制明细。替身只观察当前钱包和公司状态，不执行游戏存档 IO。
    private readonly record struct Snapshot(int Cash, int Debits, int Day, string Orders, string Limits,
        int Coop, double Fraction, int GainDay, double Gain)
    {
        internal static Snapshot Read(PlayerStore wallet, CompanyState state) => new(
            wallet.Cash, wallet.Calls, state.LastOrderDay,
            string.Join("|", state.Orders.Select(o => $"{o.Day}/{o.Kind}/{o.Cash}/[{string.Join(",", o.Items)}]")),
            string.Join(",", state.LimitedBought.Select(pair => $"{pair.Key}={pair.Value}")),
            state.Coop, state.CoopFraction, state.CoopGainDay, state.CoopGainToday);

        public override string ToString() => $"cash={Cash} debits={Debits} last={Day} orders=[{Orders}] " +
            $"limits=[{Limits}] coop={Coop}+{Fraction:0.######} gain={GainDay}/{Gain}";
    }

    internal static void Run()
    {
        var saved = (PlayerStore.Instance, Companies.State, Services.Day, Malice.Malice.Handler,
            Settings.MaliceMode, Settings.CoopDailyCap, Settings.OrderMarkup, Malice.Envoy.Factor);
        try
        {
            Settings.CoopDailyCap = true;
            Settings.OrderMarkup = 1.10;
            Malice.Envoy.Factor = 1;
            Console.WriteLine("OBS A3 D20 cash=1000 coop=20 cap=on quality_sample 3x2 quota=5/7d unit=220 " +
                "Cash=normal others=injected extension (wallet and session stubs)");
            foreach (var probe in Enum.GetValues<Probe>())
            {
                Check(new TestCompany(), probe);
                Check(new MeridianCo(), probe);
            }
            Console.WriteLine("PASS A3 debit, order, quota, cooperation, reentry and save dispatch checks");
        }
        finally
        {
            (PlayerStore.Instance, Companies.State, Services.Day, Malice.Malice.Handler,
                Settings.MaliceMode, Settings.CoopDailyCap, Settings.OrderMarkup, Malice.Envoy.Factor) = saved;
        }
    }

    private static void Check(TestCompany company, Probe probe)
    {
        string name = $"A3 {company.GetType().Name}/{probe}";
        void Require(bool ok, string field) { if (!ok) throw new Exception($"{name} {field}"); }
        Services.Day = 20;
        Settings.MaliceMode = probe != Probe.Cash;
        var wallet = PlayerStore.Instance = new PlayerStore { Cash = 1000, runID = "A" };
        var state = Companies.State = new CompanyState { Coop = 20 };
        var otherWallet = new PlayerStore { Cash = 500, runID = "B" };
        var otherState = new CompanyState { Coop = 30 };
        var before = Snapshot.Read(wallet, state);
        var otherBefore = Snapshot.Read(otherWallet, otherState);
        var entry = new CatalogEntry { Id = "quality_sample", FixedValue = 200, Bundle = 2, Quota = 5, WindowDays = 7 };
        company.TestCatalog.Add(entry);
        string Submit(int quantity = 3) => Services.PlaceOrder(company, new() { [entry] = quantity }, _ => 220);

        int attempts = 0, quotedAmount = 0, requests = 0, deferred = 0;
        bool paying = false, nestedRefused = false;
        var samples = new List<(bool Paying, Snapshot State)>();
        void Sample() => samples.Add((paying, Snapshot.Read(SaveSlot.CurrentStore, Companies.State)));
        void Request()
        {
            requests++;
            if (CompanyTransaction.DeferSave(wallet, Sample)) deferred++;
            else Sample();
        }

        // Services.Payment 所用的同一付款替身，保留真实传入金额。空串代表扩展已结账。
        Services.Payment = null;
        if (probe != Probe.Cash)
            Malice.Malice.Handler = (_, amount, _) =>
            {
                if (++attempts > 1) return "duplicate";
                quotedAmount = amount;
                paying = true;
                try
                {
                    if (probe == Probe.Refused) { Request(); return "refused"; }
                    wallet.PayMoney(amount, false);
                    if (probe != Probe.Extension) Request();
                    if (probe == Probe.RepeatSave) Request();
                    if (probe == Probe.Reenter) nestedRefused = Submit() != null;
                    if (probe == Probe.Switch) (PlayerStore.Instance, Companies.State) = (otherWallet, otherState);
                    if (probe == Probe.Uncertain) throw new InvalidOperationException("after debit");
                    return "";
                }
                finally { paying = false; }
            };

        MaintenanceDiagnostics.LastFault = null;
        string result = Submit();
        string fault = MaintenanceDiagnostics.LastFault;
        var after = Snapshot.Read(wallet, state);
        bool switched = probe == Probe.Switch;
        bool accepted = probe is not (Probe.Refused or Probe.Uncertain);
        int intermediate = accepted ? samples.Count(s => s.State != after) : 0;
        Console.WriteLine($"OBS {name} result={result ?? "ok"} extension={attempts}/{quotedAmount} requests={requests} " +
            $"fault={fault ?? "none"} deferred={deferred} saves={samples.Count} intermediate={intermediate} final A {after}");
        foreach (var sample in samples)
            Console.WriteLine($"OBS {name} save={(sample.Paying ? "payment" : "exit")} {sample.State}");
        if (switched) Console.WriteLine($"OBS {name} final B {Snapshot.Read(otherWallet, otherState)}");

        Require(probe == Probe.Cash || (attempts == 1 && quotedAmount == 660), "payment callback");
        Require((result == null) == accepted && (probe != Probe.Refused || result == "refused"), "payment result");
        if (probe == Probe.Uncertain) Require(fault == "services/payment.extension:uncertain", "unknown payment outcome");
        if (probe == Probe.Refused) Require(fault == "services/payment.extension:refused", "payment refusal");
        var paid = before with { Cash = 340, Debits = 1 };
        if (!accepted)
            Require(after == (probe == Probe.Refused ? before : paid), "refused or uncertain ledger");
        else
        {
            Require(after.Cash == 340 && after.Debits == 1 && after.Day == 20 && after.Limits == "quality_sample@d20=3"
                && after.Orders == $"21/delivery/0/[{string.Join(",", Enumerable.Repeat("quality_sample", 6))}]", "order ledger");
            Require(after.Coop == (switched ? 20 : 26) && Math.Abs(after.Fraction - (switched ? 0 : 0.6)) < 1e-9
                && after.GainDay == (switched ? -1 : 20) && Math.Abs(after.Gain - (switched ? 0 : 6.6)) < 1e-9, "cooperation");
        }
        Require(Snapshot.Read(otherWallet, otherState) == otherBefore && (!switched ||
            (PlayerStore.Instance == otherWallet && Companies.State == otherState)), "other slot changed");
        int expected = probe switch { Probe.Cash or Probe.Extension => 0, Probe.RepeatSave => 2, _ => 1 };
        // 锁定 1.4.3 的保存时机，改动策略时需单独复核中间快照。
        Require(requests == expected && deferred == (company is MeridianCo ? requests : 0), "save requests");
        Require(samples.Count(s => s.Paying) == requests - deferred &&
            samples.Count(s => !s.Paying) == (switched || deferred == 0 ? 0 : 1), "save timing");
        // 普通订单付款中看到的中间状态只作观察。延后执行的保存必须看到最终记录。
        Require(samples.All(s => s.State == after || (s.Paying && s.State == paid)), "save contents");
        if (probe == Probe.Reenter)
        {
            Require(nestedRefused, "nested order accepted");
            int saves = samples.Count;
            Services.Payment = null;
            Services.Day++;
            string next = Submit(1);
            Console.WriteLine($"OBS {name} nestedRefused={nestedRefused} next D21 {Snapshot.Read(wallet, state)}");
            Require(next == null && wallet.Cash == 120 && wallet.Calls == 2 && state.LastOrderDay == 21 &&
                state.Orders.Count == 2 && Services.LimitedUsed(state, entry) == 4 && samples.Count == saves, "next order");
        }
    }
}
