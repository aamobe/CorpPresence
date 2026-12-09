namespace CorpPresence;
internal sealed class EmporiumEntry { internal static readonly EmporiumEntry Instance = new(); internal GameGridInventory frontInvinvElement = new(100,100); }
internal static class ShopInventory { internal static bool Contains(GameItem i) => i?.parentInventory != null && !StorePlacement.Destroyed(i); }
internal static class StorePlacement { internal static bool Destroyed(GameItem i) => i.unitCount == 0; }
internal static class WorkshopCycle { internal static void Run(GameItem i, Action f) { if (GeneralHelper.IsItemOwned(i) && !StoreSession.CompanyProgressPaused) f(); } }
internal static class HookGuard { internal static void Run(string reason, Action f) => f(); }
internal static class ProductionOutput { internal static bool TryAdd(GameInventory inv, GameItem item, bool manufactured = true) { if (!GraphUtils.CanAccept(inv,item)) return false; GraphUtils.TryAcceptAll(inv,item); return true; } }
internal sealed class SlotMarker {}
internal sealed class PlayerStore { internal IEnumerable<GameItem> FindAllItem() => EmporiumEntry.Instance.frontInvinvElement.childItems.ToArray(); }

internal static class PowerHelper { internal static bool DrawPowerSource(GameItem i, int amount) { if (i.Charge < amount) return false; i.Charge -= amount; return true; } }
internal sealed class StoreUIManager { internal static readonly StoreUIManager Instance = new(); internal void Notify(string message) {} }
