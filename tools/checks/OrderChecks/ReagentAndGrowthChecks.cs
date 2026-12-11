namespace CorpPresence;

internal static class ItemRegistry
{
    internal static GameItem Create(string id) => new() { identifier = id, Capacity = id == "med_bottle_small_pink" ? 150000 : 250000 };
}
internal static class Liquid { internal static string GetCurrentPartFromId(string id) => id; }
internal static class WaterHelper
{
    internal static int GetCurrentCapacityUL(GameItem item) => item.Parts.Values.Sum();
    internal static void AddMaxLiquid(GameItem item, string id) => item.Parts[id] = item.Capacity;
}
internal static class CompanyVisitors { internal static void DiscardUnshipped(GameItem item) { } }

internal static class ReagentAndGrowthChecks
{
    internal static void Run()
    {
        void Require(bool ok) { if (!ok) throw new Exception("Reagent or cooperation regression"); }
        var other = new TestCompany();
        foreach (bool malice in new[] { false, true })
        {
            Settings.MaliceMode = malice;
            foreach (var (bottle, liquid) in new[] { ("mini_bottle", "alcohol"), ("med_bottle_red", "acid"),
                ("med_bottle_blue", "base"), ("med_bottle_small_pink", "lipobond_agent"), ("med_bottle_orange", "reducing_agent") })
            {
                var entry = PureReagents.Bottle("page", 2, bottle, liquid, "key", "zh", "en");
                var sample = entry.Factory(entry.Id);
                var delivery = entry.Factory(entry.Id);
                Require(!ReferenceEquals(sample, delivery) && delivery.identifier == bottle && delivery.Parts.Count == 1
                    && delivery.Parts[liquid] == (liquid == "lipobond_agent" ? 150000 : 250000));
                var seller = new TestCompany();
                seller.TestCatalog.Add(entry);
                foreach (int coop in new[] { 50, 100 })
                {
                    Companies.State = new() { Coop = coop };
                    Require(seller.OrderUnitPrice(entry, Companies.State) == 130);
                    int before = PlayerStore.Instance.Cash;
                    Require(Services.PlaceOrder(seller, new() { [entry] = 1 }, _ => 130) == null);
                    Require(before - PlayerStore.Instance.Cash == 130 && Companies.State.Orders.Single().Items.Single() == "@pure_" + liquid);
                }
            }
            foreach (Company seller in new Company[] { new DavreCo(), other })
            {
                int cap = seller is DavreCo ? 18 : 10;
                Companies.State = new() { Coop = 0 };
                Settings.CoopDailyCap = true;
                Services.AddCoop(seller, 2.5, "trade");
                Require(Math.Abs(Companies.State.Coop + Companies.State.CoopFraction - cap / 4.0) < 0.000001);
                Services.AddCoop(seller, 20, "trade");
                Require(Companies.State.Coop == cap && Companies.State.CoopGainToday == cap);
                Services.AddCoop(seller, 5, Services.StoryReason);
                Require(Companies.State.Coop == cap + cap / 2);
                Services.Day++;
                Services.AddCoop(seller, 5, "order");
                Require(Companies.State.Coop == 2 * cap && Companies.State.CoopGainToday == cap / 2.0);
                Settings.CoopDailyCap = false;
                Services.AddCoop(seller, 20, "subscription");
                Require(Companies.State.Coop == 4 * cap);
                Services.AddCoop(seller, 100, "order");
                Require(Companies.State.Coop == 100);
            }
        }
        Settings.MaliceMode = false;
        Settings.CoopDailyCap = true;
        Services.Day = 20;
        Companies.State = new();
        Services.Charges = 0;
        Console.WriteLine("PASS pure reagent fill, quote and checkout, Davre gain, fractions, daily limits, story and both modes");
    }
}
