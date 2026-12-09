using CorpPresence;
using Newtonsoft.Json;

int checks = 0;
void Check(bool ok, string name) { if (!ok) throw new Exception(name); checks++; }
void Reset() { Companies.State = new() { Coop = 100 }; Services.Today = 8; Services.Blocked = false; SaveSlot.Writable = true; SaveSlot.CurrentStore = new(); StoreSession.CompanyProgressPaused = false; }
Reset();
Services.AutoClaimSolanaGift();
Check(Companies.State.Orders.Count == 0 && SaveSlot.CurrentStore.Cash == 100, "default off");
Check(Services.SetAutoGift(Companies.Solana, true) == null, "enable");
Check(SaveSlot.CurrentStore.Cash == 100, "toggle does not charge");
Services.AutoClaimSolanaGift();
Check(SaveSlot.CurrentStore.Cash == 50 && Companies.State.GiftWeek == 1, "one fixed debit");
Check(Companies.State.Orders.Single().Day == 9 && Companies.State.Orders[0].Items.SequenceEqual(new[] { "pheromone_perfume" }), "one bottle tomorrow");
Services.AutoClaimSolanaGift();
Check(SaveSlot.CurrentStore.Cash == 50 && Companies.State.Orders.Count == 1, "repeat no charge");
Check(Services.ClaimGift(Companies.Solana) != null && Companies.State.Orders.Count == 1, "manual after auto blocked");
Companies.State = JsonConvert.DeserializeObject<CompanyState>(JsonConvert.SerializeObject(Companies.State));
Services.AutoClaimSolanaGift();
Check(Companies.State.AutoGift && SaveSlot.CurrentStore.Cash == 50 && Companies.State.Orders.Count == 1, "reload idempotent");
Services.Today = 15;
Services.AutoClaimSolanaGift();
Check(SaveSlot.CurrentStore.Cash == 0 && Companies.State.Orders.Count == 2, "next week");
Reset(); Companies.State.AutoGift = true;
Check(Services.ClaimGift(Companies.Solana) == null, "manual free");
Services.AutoClaimSolanaGift();
Check(SaveSlot.CurrentStore.Cash == 100 && Companies.State.Orders.Count == 1, "manual before auto");
Reset(); Companies.State.AutoGift = true; SaveSlot.CurrentStore.Cash = 49;
Services.AutoClaimSolanaGift();
Check(SaveSlot.CurrentStore.Cash == 49 && Companies.State.GiftWeek == -1 && Companies.State.Orders.Count == 0, "insufficient untouched");
SaveSlot.CurrentStore.Cash = 50; Services.Today++;
Services.AutoClaimSolanaGift();
Check(SaveSlot.CurrentStore.Cash == 0 && Companies.State.Orders.Count == 1, "retry when funded");
foreach (var reason in new[] { "tier", "blocked", "paused", "protected" }) {
 Reset(); Companies.State.AutoGift = true;
 if (reason == "tier") Companies.State.Coop = 50;
 if (reason == "blocked") Services.Blocked = true;
 if (reason == "paused") StoreSession.CompanyProgressPaused = true;
 if (reason == "protected") SaveSlot.Writable = false;
 Services.AutoClaimSolanaGift();
 Check(SaveSlot.CurrentStore.Cash == 100 && Companies.State.Orders.Count == 0 && Companies.State.GiftWeek == -1, reason);
}
Reset(); Companies.State.AutoGift = true;
Check(Services.SetAutoGift(Companies.Solana, false) == null, "disable");
Services.AutoClaimSolanaGift();
Check(Companies.State.Orders.Count == 0, "disabled no order");
Check(!JsonConvert.DeserializeObject<CompanyState>("{}").AutoGift, "old save opt out");
Reset(); Companies.State.AutoGift = true;
bool savedConsistently = false;
string nestedError = null;
CompanyMoney.OnPay = () => {
 nestedError = Services.ClaimGift(Companies.Solana);
 CompanyTransaction.DeferSave(SaveSlot.CurrentStore, () => savedConsistently = SaveSlot.CurrentStore.Cash == 50 && Companies.State.Orders.Count == 1 && Companies.State.GiftWeek == 1);
};
Services.AutoClaimSolanaGift();
CompanyMoney.OnPay = null;
Check(nestedError != null && Companies.State.Orders.Count == 1 && SaveSlot.CurrentStore.Cash == 50, "payment callback cannot reenter");
Check(savedConsistently, "save callback sees debit and order together");
Console.WriteLine($"PASS {checks} Solana gift checks");
