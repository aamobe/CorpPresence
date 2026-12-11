using CorpPresence;

namespace UnityEngine
{
    internal static class Time { public static float unscaledTime => 1f; }
}

namespace CorpPresence
{
    internal static class DirectoryMaster { public static bool Has<T>(string id) => id != "missing"; }
    internal static class HiddenStashHelper
    {
        internal static List<GameItem> Parked = new();
        internal static List<GameItem> GetParkedItems() => Parked;
    }
    internal class EmporiumEntry
    {
        internal static EmporiumEntry Instance = new();
        internal List<GameItem> Owned = new();
        internal List<GameItem> GetAllOwnedItems() => Owned;
    }
    internal static class ModuleProgrammerHelper { public static bool CanProgram(GameItem item) => item.identifier == "test_module"; }
    internal static class StoreClientListSpec
    {
        internal static int Permit;
        public static int GetGunPermitLevel() => Permit;
    }
    internal static class NetworkUpgrade
    {
        internal static bool Jackson1, Jackson2, Chemist, Wine, Aqua;
        internal static int Ruined;
        public static bool IsJackson1Unlocked() => Jackson1;
        public static bool IsJackson2Unlocked() => Jackson2;
        public static int GetRuinedMachineTier() => Ruined;
        public static bool IsRetiredChemistUnlocked() => Chemist;
        public static bool IsWinemakerUnlocked() => Wine;
        public static bool IsAquacultureUnlocked() => Aqua;
    }
    internal static class RetailAccessChecks
    {
        internal static void Run()
        {
            Companies.State = new();
            var inventory = EmporiumEntry.Instance.Owned;
            var stash = HiddenStashHelper.Parked;
            void Check(RetailGate gate, bool allowed, string id = "stock", bool checkout = true)
            {
                var entry = RetailStock.Item(id, "page", 0, 100, gate);
                if ((entry.Access(Companies.State, checkout) == null) != allowed)
                    throw new Exception($"Unexpected access for {gate}/{id} allowed={allowed}");
            }
            Check(RetailGate.Any, false, "missing");
            foreach (var gate in Enum.GetValues<RetailGate>().Where(g => g != RetailGate.Any))
                Check(gate, false);
            NetworkUpgrade.Ruined = 1;
            Check(RetailGate.Workshop, true);
            Check(RetailGate.Packaging, false);
            PlayerStore.Instance.Fence = true;
            Check(RetailGate.Packaging, true);
            NetworkUpgrade.Ruined = 0;
            PlayerStore.Instance.Fence = false;
            NetworkUpgrade.Jackson2 = true;
            Check(RetailGate.Workshop, true);
            Check(RetailGate.Packaging, true);
            NetworkUpgrade.Jackson2 = false;
            NetworkUpgrade.Jackson1 = true;
            Check(RetailGate.Workshop, true);
            PlayerStore.Instance.Chemist = true;
            Check(RetailGate.Chemist, true);
            PlayerStore.Instance.Chemist = false;
            NetworkUpgrade.Chemist = true;
            Check(RetailGate.Manual, true, "chemistry_guide_adv");
            stash.Add(new() { identifier = "chemistry_guide_adv" });
            Check(RetailGate.Manual, false, "chemistry_guide_adv");
            stash.Clear();
            Companies.State.Orders.Add(new Order { Items = { "chemistry_guide_adv" } });
            Check(RetailGate.Manual, false, "chemistry_guide_adv");
            Companies.State.Orders.Clear();
            Check(RetailGate.Manual, true, "chemistry_guide_adv");
            foreach (var id in new[] { "printer", "water_purifier", "test_module", "parts_organizer", "wire_spooler", "scrap_compactor" })
                inventory.Add(new() { identifier = id });
            foreach (var gate in new[] { RetailGate.Printer, RetailGate.Module, RetailGate.Organizer, RetailGate.Spooler, RetailGate.Compactor })
                Check(gate, true);
            Check(RetailGate.Wine, false);
            Check(RetailGate.Water, false);
            NetworkUpgrade.Wine = NetworkUpgrade.Aqua = true;
            Check(RetailGate.Wine, true);
            Check(RetailGate.Water, true);
            inventory.Clear();
            Check(RetailGate.Printer, false);
            Check(RetailGate.Wine, false);
            Check(RetailGate.Water, false);
            for (int permit = 0; permit <= 3; permit++)
            {
                StoreClientListSpec.Permit = permit;
                Check(RetailGate.Permit1, permit >= 1);
                Check(RetailGate.Permit2, permit >= 2);
                Check(RetailGate.Permit3, permit >= 3);
            }
            Console.WriteLine("PASS native-stock access rules, hidden inventory, orders in transit and permit boundaries");
        }
    }
}
