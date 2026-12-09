namespace CorpPresence;
internal class Company { public string Id => "solana"; public int Tier(CompanyState s) => s.Coop >= 80 ? 3 : 2; }
internal static class Companies { internal static Company Solana = new(); internal static CompanyState State = new(); public static Company Find(string id) => Solana; public static CompanyState StateOf(Company c) => State; }
internal class PlayerStore { public int Cash = 100; public bool CanPay(int value) => Cash >= value; }
internal static class SaveSlot { public static bool Writable = true; public static PlayerStore CurrentStore = new(); }
internal struct StoreSession { public static bool CompanyProgressPaused; public bool IsCurrent => true; public static StoreSession Capture() => new(); }
internal static class CompanyMoney { public static Action OnPay; public static void Pay(PlayerStore store, int amount) { store.Cash -= amount; OnPay?.Invoke(); } }
internal static class L { public static string K(string key, string zh, string en) => en; }
internal static class ModLog { public static void Info(string message) {} }
internal static partial class Services {
 public static int Today; public static bool Blocked;
 private static int Day => Today;
 private static int PeriodIndex(string key, int fallback) => Today / fallback;
 public static string OrderBlocked(Company c) => Blocked ? "blocked" : null;
 public static string Pay(Company c, int amount, string what) => SaveSlot.Writable ? null : "protected";
}
