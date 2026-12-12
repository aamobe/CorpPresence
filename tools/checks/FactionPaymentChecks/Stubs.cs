// Only the payment and modData boundaries are exercised. No game startup, Unity UI or disk saves.
namespace CorpPresence.UI { internal static class Phone { public static void Activate(Company _) => throw new NotSupportedException(); } }
namespace CorpPresence
{
    internal class Company(string id)
    {
        public string Id => id;
        public string Name => Id;
        public long PhoneNumber => 0;
        public string[] TierNames => throw new NotSupportedException();
        public CatalogEntry[] Catalog => throw new NotSupportedException();
        public int Tier(CompanyState _) => throw new NotSupportedException();
    }
    internal sealed class CatalogEntry { public string Id => ""; public int MinTier => 0; }
    internal sealed class SolanaCo() : Company("solana");
    internal static class Companies
    {
        static readonly Dictionary<Company, CompanyState> States = new();
        public static CompanyState StateOf(Company c) => States.TryGetValue(c, out var s) ? s : States[c] = new();
        public static Company Find(string id) => States.Keys.SingleOrDefault(c => c.Id == id);
    }
    internal static partial class Services
    {
        public static double CoopRequested;
        public static void AddCoop(Company c, double amount, string why) => CoopRequested += amount;
    }
    internal static class Settings
    {
        public static bool MaliceMode = true;
        public const double CoopCredits = 400;
        public static int VanillaBudget() => throw new NotSupportedException();
    }
    internal static class Notebook { public static void Refresh() => throw new NotSupportedException(); }
    internal static class Engine { public static int Reputation(string _) => throw new NotSupportedException(); }
    internal static class MaintenanceDiagnostics { public static void Record(string category, string stage, string code, Exception error) { } }
    internal static class Main { public const string DisplayName = "Check"; }
    internal static class StoreSession { public static bool CompanyProgressPaused => true; }
    internal static class ModLog { public static void Info(string _) { } public static void Warn(string _) { } }
    internal static class L { public static string K(string key, string zh, object en) => key; }
}
namespace CorpPresence.Malice
{
    internal sealed class RebelCo() : Company("rebel") { public static string[] Factions => throw new NotSupportedException(); }
    internal sealed class EnvoyCo() : Company("envoy");
    internal static partial class Malice
    {
        public static bool IsInstalled => true;
        internal static void RunDay() => OnDayStart();
    }
    internal static class Envoy
    {
        public static bool Punished = false, OrdersRefused = false, SubscriptionFree = false;
        public static bool Agent => false;
        public static void OnDayStart() => throw new NotSupportedException();
    }
    internal static class RebelStory
    {
        public static bool TokenHeld => false;
        public static void OnDayStart() => throw new NotSupportedException();
    }
}
