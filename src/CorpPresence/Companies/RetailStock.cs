using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CorpPresence;

internal enum RetailGate
{
    Any, Workshop, Packaging, Chemist, Manual, Printer, Wine, Water, Module,
    Organizer, Compactor, Spooler, Permit1, Permit2, Permit3
}

internal static class RetailStock
{
    internal static CatalogEntry Item(string id, string page, int tier, int price, RetailGate gate = RetailGate.Any,
        Func<string, GameItem> factory = null) => new()
    {
        Id = id, Page = page, MinTier = tier, FixedListValue = price, Factory = factory,
        MaxPerOrder = gate == RetailGate.Manual ? 1 : int.MaxValue,
        Access = (state, checkout) => !DirectoryMaster.Has<GameItem>(id) || SaveSlot.CurrentStore == null
            ? L.K("ui.davre.orders.unavailable", "暂不可用", "Unavailable") : Error(gate, id, state, checkout)
    };

    private static readonly HashSet<string> Owned = new(StringComparer.Ordinal);
    private static WeakReference<PlayerStore> cachedStore;
    private static string cachedRun;
    private static float expiresAt;
    private static bool programmable;

    private static void RefreshOwned(bool checkout)
    {
        var store = SaveSlot.CurrentStore;
        float now = Time.unscaledTime;
        if (!checkout && now < expiresAt && cachedRun == store.runID &&
            cachedStore != null && cachedStore.TryGetTarget(out var old) && ReferenceEquals(old, store)) return;
        Owned.Clear();
        programmable = false;
        void Collect(List<GameItem> items)
        {
            if (items == null) return;
            foreach (var item in items)
            {
                if (item == null) continue;
                Owned.Add(item.identifier);
                if (!programmable && ModuleProgrammerHelper.CanProgram(item)) programmable = true;
            }
        }
        Collect(EmporiumEntry.Instance?.GetAllOwnedItems());
        Collect(HiddenStashHelper.GetParkedItems());
        expiresAt = now + 0.5f;
        cachedRun = store.runID;
        if (cachedStore == null) cachedStore = new WeakReference<PlayerStore>(store);
        else cachedStore.SetTarget(store);
    }

    private static bool JacksonEquipment() => NetworkUpgrade.IsJackson1Unlocked() || NetworkUpgrade.IsJackson2Unlocked();

    private static string Error(RetailGate gate, string id, CompanyState state, bool checkout)
    {
        switch (gate)
        {
            case RetailGate.Any: return null;
            case RetailGate.Workshop: return JacksonEquipment() || NetworkUpgrade.GetRuinedMachineTier() >= 1 ? null : L.K("companies.retail.workshop", "需杰克逊设备线或报废机器一级", "Unlock Jackson equipment or ruined machines I.");
            case RetailGate.Packaging: return JacksonEquipment() || SaveSlot.CurrentStore.IsFenceStart() ? null : L.K("companies.retail.packaging", "需杰克逊设备线或销赃商开局", "Requires Jackson equipment or the Fence start.");
            case RetailGate.Permit1: return StoreClientListSpec.GetGunPermitLevel() >= 1 ? null : L.K("companies.retail.permit1", "需 1 级枪械许可", "Requires gun permit 1.");
            case RetailGate.Permit2: return StoreClientListSpec.GetGunPermitLevel() >= 2 ? null : L.K("companies.retail.permit2", "需 2 级枪械许可", "Requires gun permit 2.");
            case RetailGate.Permit3: return StoreClientListSpec.GetGunPermitLevel() >= 3 ? null : L.K("companies.retail.permit3", "需 3 级枪械许可", "Requires gun permit 3.");
            case RetailGate.Chemist:
            case RetailGate.Manual:
                if (!SaveSlot.CurrentStore.IsChemistStart() && !NetworkUpgrade.IsRetiredChemistUnlocked()) return L.K("companies.retail.chemist", "需化学家开局或退休化学家", "Requires the Chemist start or retired chemist.");
                if (gate == RetailGate.Chemist) return null;
                break;
        }
        RefreshOwned(checkout);
        if (gate == RetailGate.Manual)
        {
            if (Owned.Contains(id) || state.Orders?.Any(o => o?.Items?.Contains(id) == true) == true) return L.K("companies.retail.held", "已持有或已订购", "Already owned or on order.");
            return null;
        }
        return gate switch
        {
            RetailGate.Printer => Owned.Contains("printer") ? null : L.K("companies.retail.printer", "需持有原版 3D 打印机", "Requires a 3D printer."),
            RetailGate.Wine => Owned.Contains("printer") && NetworkUpgrade.IsWinemakerUnlocked() ? null : L.K("companies.retail.wine", "需打印机及酿酒路线", "Requires a printer and the winemaking route."),
            RetailGate.Water => Owned.Contains("water_purifier") && NetworkUpgrade.IsAquacultureUnlocked() ? null : L.K("companies.retail.water", "需净水器及水产养殖", "Requires a water purifier and aquaculture."),
            RetailGate.Module => programmable ? null : L.K("companies.retail.module", "需持有可编程模组", "Requires a programmable module."),
            RetailGate.Organizer => Owned.Contains("parts_organizer") ? null : L.K("companies.retail.organizer", "需持有零件整理器", "Requires a parts organizer."),
            RetailGate.Compactor => Owned.Contains("scrap_compactor") ? null : L.K("companies.retail.compactor", "需持有废料压块机", "Requires a scrap compactor."),
            RetailGate.Spooler => Owned.Contains("wire_spooler") ? null : L.K("companies.retail.spooler", "需持有绕线器", "Requires a wire spooler."),
            _ => throw new ArgumentOutOfRangeException(nameof(gate))
        };
    }
}
