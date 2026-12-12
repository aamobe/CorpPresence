using System.Reflection;
using System.Runtime.CompilerServices;
using CorpPresence;
using CorpPresence.Malice;

// Set only in this standalone process. No native save manager or live game is involved.
const BindingFlags PrivateStatic = BindingFlags.Static | BindingFlags.NonPublic;
var station = (StoreStation)RuntimeHelpers.GetUninitializedObject(typeof(StoreStation));
typeof(StoreStation).GetField("instance", PrivateStatic)!.SetValue(null, station);
station.dayCounter = 20;
var playerField = typeof(PlayerStore).GetField("instance", PrivateStatic)!;
var store = (PlayerStore)RuntimeHelpers.GetUninitializedObject(typeof(PlayerStore));
playerField.SetValue(null, store);
store.runID = "faction-check";
store.modData = new();
var corp = new Company("pastel");
var union = new Company("spacer");
var rebel = new RebelCo();
var member = new SolanaCo();
int count = 0;
void Check(bool condition, string label)
{
    if (!condition) throw new Exception("Faction payment check failed: " + label);
    Console.WriteLine("PASS " + label);
    count++;
}

Check(StoreStation.GetDayCounter() == 20 && SaveSlot.CurrentStore == store, "isolated day and native wallet");
var state = MaliceState.Get();
var terms = state.Of(corp.Id);
store.playerCash = 1000;
Check(Malice.OrderBlocked(corp) != null && Malice.OrderBlocked(union) == null, "subscription required for corporation only");
Check(Malice.Subscribe(corp) == null && terms.Subscribed && terms.SubUntil == 27
    && store.GetCash() == 500 && terms.Vouchers == 25 && Services.CoopRequested == 1.25
    && Malice.OrderBlocked(corp) == null, "first week costs 500, earns 25 vouchers");
Check(Malice.Subscribe(corp) != null && terms.SubUntil == 27 && store.GetCash() == 500
    && terms.Vouchers == 25 && Services.CoopRequested == 1.25, "early renewal refused without side effects");

station.dayCounter = 27;
Check(Malice.OrderBlocked(corp) != null && Malice.SubscriptionPrice(corp) == 200, "expired on day 27");
Check(Malice.Subscribe(corp) == null && terms.SubUntil == 34 && store.GetCash() == 325
    && terms.Vouchers == 8 && Services.CoopRequested == 1.75, "renewal uses 25 vouchers + 175 cash, earns 8");
station.dayCounter = 40;
Check(Malice.SubscriptionPrice(corp) == 200, "six days lapsed");
station.dayCounter = 41;
Check(Malice.SubscriptionPrice(corp) == 300, "seven days lapsed");
Envoy.SubscriptionFree = true;
Check(Malice.Subscribe(corp) == null && terms.SubUntil == 34 && Malice.OrderBlocked(corp) == null
    && store.GetCash() == 325 && terms.Vouchers == 8 && Services.CoopRequested == 1.75, "waived term does not collect or extend");
Envoy.SubscriptionFree = false;
Check(Malice.Subscribe(corp) == null && terms.SubUntil == 48 && store.GetCash() == 33 && terms.Vouchers == 14,
    "reactivation uses 8 vouchers + 292 cash, earns 14");
Check(Services.Pay(member, 20, "order") != null && Malice.Subscribe(member) != null
    && !state.Of(member.Id).Subscribed && store.GetCash() == 33, "membership required and insufficient subscription cash");
store.playerCash = 1000;
Check(Malice.Subscribe(member) == null && store.GetCash() == 800 && state.Of(member.Id).Vouchers == 10,
    "membership costs 200, earns 10");

terms.Vouchers = 21;
Check(Malice.VoucherDeduction(corp, 100) == 21 && Services.Pay(corp, 100, "order") == null
    && store.GetCash() == 721 && terms.Vouchers == 3, "21 vouchers + 79 cash, earns 3");
terms.Vouchers = 110;
Check(Services.Pay(corp, 100, "order") == null && store.GetCash() == 721 && terms.Vouchers == 10,
    "fully covered purchase earns no vouchers");
Check(Services.Pay(corp, 732, "order") != null && store.GetCash() == 721 && terms.Vouchers == 10,
    "one credit short preserves vouchers and cash");
Envoy.OrdersRefused = true;
Check(Malice.OrderBlocked(corp) != null && Malice.OrderBlocked(union) == null, "corporate refusal spares merchant union");
Envoy.OrdersRefused = false;
Envoy.Punished = true;
Check(Services.Pay(union, 100, "order") != null && store.GetCash() == 721, "suspension blocks union");
Envoy.Punished = false;
Check(Services.Pay(union, 100, "order") == null && store.GetCash() == 621 && !state.Corps.ContainsKey(union.Id)
    && terms.Vouchers == 10 && state.RebelEarned == 0 && state.RebelPoints == 0, "merchant union cash only");
state.RebelPoints = 3;
state.RebelEarned = 12;
Check(Services.Pay(rebel, 99, "order") == null && store.GetCash() == 522
    && state.RebelPoints == 7 && state.RebelEarned == 16 && terms.Vouchers == 10, "resistance 99 cash earns 4 points");
Check(Services.Pay(rebel, 523, "order") != null && store.GetCash() == 522
    && state.RebelPoints == 7 && state.RebelEarned == 16, "refused order earns no points");
state.OdinArrested = true;
Check(Malice.OrderBlocked(rebel) != null, "arrest closes resistance ordering");
state.OdinArrested = false;
Settings.MaliceMode = false;
Check(Services.Pay(corp, 100, "order") == null && store.GetCash() == 422
    && terms.Vouchers == 10 && state.RebelPoints == 7, "normal mode ignores faction balances");
Settings.MaliceMode = true;
MaliceState.Save();
var saved = store.modData["CorpPresence.Malice"];
var second = (PlayerStore)RuntimeHelpers.GetUninitializedObject(typeof(PlayerStore));
second.runID = "separate-check";
second.modData = new();
playerField.SetValue(null, second);
Check(MaliceState.Get().RebelPoints == 0 && MaliceState.Get().Corps.Count == 0, "other slot has independent balances");
playerField.SetValue(null, store);
for (int i = 1; i <= 2; i++)
{
    MaliceState.Reset();
    var restored = MaliceState.Get();
    Check(restored.Corps[corp.Id].Vouchers == 10 && restored.Corps[corp.Id].SubUntil == 48
        && restored.Corps[member.Id].Vouchers == 10 && restored.RebelPoints == 7 && restored.RebelEarned == 16
        && store.GetCash() == 422 && saved == store.modData["CorpPresence.Malice"], "modData reload " + i);
}
var renewal = MaliceState.Get();
renewal.WasOn = true;
terms = renewal.Of(corp.Id);
terms.AutoRenew = true;
station.dayCounter = 48;
store.rentValue = 230;
store.temporaryRent = 3;
Malice.RunDay();
Check(store.GetCash() == 422 && terms.SubUntil == 48 && terms.Vouchers == 10, "do not renew one below rent");
store.temporaryRent = 2;
Malice.RunDay();
Check(store.GetCash() == 232 && terms.SubUntil == 55 && terms.Vouchers == 9, "auto-renew at exact rent reserve");
Malice.RunDay();
Check(store.GetCash() == 232 && terms.SubUntil == 55 && terms.Vouchers == 9, "same-day replay does not renew twice");
Console.WriteLine($"PASS {count} faction checks using an isolated native wallet and in-memory modData");
