using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using CorpPresence.Malice;

namespace CorpPresence;

internal static class Crates
{
	public const int InnerW = 12;

	public const int InnerH = 10;
	private const string NoResaleTag = "NOT_FOR_RESALE";

	private const int CleanupPerTick = 8;
	private static readonly Queue<(GameItem Item, StoreSession Session, CleanupBinding Binding)> PendingDestroy = new();
	private static bool _cleaning;
	private static long _cleanupGeneration;

	private static readonly ConditionalWeakTable<GameItem, GameInventory> Inner = new ConditionalWeakTable<GameItem, GameInventory>();
	private static readonly ConditionalWeakTable<GameItem, CleanupBinding> CleanupBindings = new ConditionalWeakTable<GameItem, CleanupBinding>();

	private sealed class CleanupBinding
	{
		public StoreSession Session;
		public long Generation;
		public long QueuedGeneration = -1;
		public GameInventory Inventory;
		public Action<GameItem, GameInventory, SlotMarker> Callback;
	}

	public static string GoodsKey(Company c)
	{
		if (c is not (RebelCo or WorkshopContact))
		{
			return "crate_" + c.Id;
		}
		return "crate_spacer";
	}

	public static GameItem CreateShell()
	{
		(PixelWindow, GameInventory) tuple = DirectoryUtils.CreateInventoryWindow(12, 10);
		PixelWindow item = tuple.Item1;
		GameInventory item2 = tuple.Item2;
		GameItem item3 = ItemDirectory.CreateEmptyItem().SetContentWindow(item);
		item3.EnableTag("IMPORTANT_TAG");
		item3.EnableTag("CONTAINER_TAG");
		item3.EnableTag(NoResaleTag);
		Inner.AddOrUpdate(item3, item2);
		item2.mayInventoryAddItemFunc = (GameItem _, GameInventory _) => CrateFillGate.Allows(item2);
		BindCleanup(item3, item2, StoreSession.Capture());
		return item3;
	}

	private static void BindCleanup(GameItem crate, GameInventory inventory, StoreSession session)
	{
		if (!CleanupBindings.TryGetValue(crate, out var binding))
		{
			binding = new CleanupBinding();
			CleanupBindings.Add(crate, binding);
		}
		if (!ReferenceEquals(binding.Inventory, inventory))
		{
			if (binding.Inventory != null && binding.Callback != null)
				binding.Inventory.onSlotRemoveItemEndFunc -= binding.Callback;
			binding.Inventory = inventory;
			binding.Callback = (GameItem _, GameInventory box, SlotMarker _) =>
			{
				try
				{
					if (binding.Generation == _cleanupGeneration && binding.Session.IsCurrent
						&& ReferenceEquals(box, binding.Inventory) && box.childItems.Count == 0
						&& binding.QueuedGeneration != _cleanupGeneration)
					{
						PendingDestroy.Enqueue((crate, binding.Session, binding));
						binding.QueuedGeneration = _cleanupGeneration;
					}
				}
				catch { }
			};
			inventory.onSlotRemoveItemEndFunc += binding.Callback;
		}
		binding.Session = session;
		binding.Generation = _cleanupGeneration;
	}

	// Once after native load: only items present in this store's owned inventory
	// graphs may acquire the fresh session. Includes the back counter and afterhours.
	public static void RebindLoaded()
	{
		StoreSession session = StoreSession.Capture();
		var emporium = EmporiumEntry.Instance;
		if (!session.IsCurrent || emporium == null) return;
		var items = emporium.GetAllOwnedItems();
		if (items == null) return;
		foreach (GameItem crate in items)
		{
			if (!session.IsCurrent || !ReferenceEquals(emporium, EmporiumEntry.Instance)) return;
			if (crate == null || crate.parentInventory == null || StorePlacement.Destroyed(crate)) continue;
			string key = Goods.IdOf(crate);
			if (key == null || !key.StartsWith("crate_", StringComparison.Ordinal)) continue;
			crate.EnableTag(NoResaleTag);
			GameInventory inventory = InnerOf(crate);
			if (inventory == null || !session.IsCurrent) continue;
			Inner.AddOrUpdate(crate, inventory);
			BindCleanup(crate, inventory, session);
		}
	}

	public static GameInventory InnerOf(GameItem crate)
	{
		if (crate == null)
		{
			return null;
		}
		if (Inner.TryGetValue(crate, out var value))
		{
			return value;
		}
		try
		{
			using List<GameInventory>.Enumerator enumerator = GraphUtils.FindChildrenType<GameInventory>(Compat.Cast<GraphNodeStorage>(crate)).GetEnumerator();
			if (enumerator.MoveNext())
			{
				return enumerator.Current;
			}
		}
		catch
		{
		}
		return null;
	}

	private static int Count(GameItem crate)
	{
		try
		{
			return GraphUtils.FindAllChildrenType<GameItem>(Compat.Cast<GraphNodeStorage>(crate)).Count;
		}
		catch
		{
			return InnerOf(crate)?.childItems.Count ?? 0;
		}
	}

	private static long Units(GameItem crate, string identifier)
	{
		long units = 0;
		foreach (GameItem child in GraphUtils.FindAllChildrenType<GameItem>(Compat.Cast<GraphNodeStorage>(crate)))
			if (child != null && string.Equals(child.identifier, identifier, StringComparison.Ordinal))
				units += Math.Max(0, child.unitCount);
		return units;
	}

	private static bool Absorbed(GameItem item)
	{
		try
		{
			return item is GameItemElement gameItemElement && gameItemElement.IsDestroyed();
		}
		catch
		{
			return false;
		}
	}

	public static bool Put(GameItem crate, GameItem item)
	{
		GameInventory gameInventory = InnerOf(crate);
		if (gameInventory == null)
		{
			ModLog.Warn("送货箱找不到箱内格子");
			return false;
		}
		if (item == null)
		{
			return false;
		}
		try
		{
			GeneralHelper.SetItemOwned(crate);
			GeneralHelper.SetItemOwned(item);
		}
		catch
		{
		}
		int expected = item.unitCount;
		if (expected <= 0) return false;
		string identifier = item.identifier;
		long before = Units(crate, identifier);
		object previousFill = CrateFillGate.Enter(gameInventory);
		try
		{
			GraphUtils.TryAcceptAll(gameInventory, item);
		}
		catch (Exception ex)
		{
			ModLog.Warn("送货箱装货失败：" + ex.Message);
		}
		finally
		{
			CrateFillGate.Restore(previousFill);
		}
		// A merge transfers units without parenting or destroying the source.
		// Count the goods actually received, including when a UI callback threw
		// after native acceptance. Never treat destruction alone as delivery.
		long received = Units(crate, identifier) - before;
		if (received == expected)
		{
			// Native stacking can leave the newly supplied source alive at zero units.
			// Delivery has already succeeded even if its destruction callback throws.
			if (item.unitCount == 0 && item.parentInventory == null && !Absorbed(item))
			{
				try { item.Destroy(); }
				catch (Exception error) { try { ModLog.Warn("回收已并堆的空物品失败：" + error.Message); } catch { } }
			}
			return true;
		}
		ModLog.Warn($"送货箱数量核验失败：{identifier}，应入箱 {expected}，实增 {received}，源剩余 {item.unitCount}（箱内对象 {Count(crate)}）");
		return false;
	}

	public static GameItem MakeFilled(string crateKey, params string[] goods)
	{
		GameItem gameItem = Goods.Make(crateKey);
		if (gameItem == null)
		{
			return null;
		}
		for (int i = 0; i < goods.Length; i++)
		{
			GameItem gameItem2 = Goods.Make(goods[i]);
			if (gameItem2 != null && !Put(gameItem, gameItem2))
			{
				try
				{
					gameItem2.Destroy();
				}
				catch
				{
				}
			}
		}
		return gameItem;
	}

	public static void Reset()
	{
		PendingDestroy.Clear();
		unchecked { _cleanupGeneration++; }
	}

	public static void Tick()
	{
		if (_cleaning || PendingDestroy.Count == 0)
		{
			return;
		}
		try
		{
			if (ItemMouseDragHandler.current != null && ItemMouseDragHandler.current.IsDraggingItem)
			{
				return;
			}
		}
		catch
		{
			return;
		}
		long generation = _cleanupGeneration;
		_cleaning = true;
		try
		{
			int remaining = Math.Min(PendingDestroy.Count, CleanupPerTick);
			while (remaining-- > 0 && generation == _cleanupGeneration && PendingDestroy.Count > 0)
			{
				var entry = PendingDestroy.Dequeue();
				entry.Binding.QueuedGeneration = -1;
				try
				{
					if (!entry.Session.IsCurrent || entry.Item == null || Absorbed(entry.Item)) continue;
					GameInventory inventory = InnerOf(entry.Item);
					if (inventory != null && inventory.childItems.Count == 0 && generation == _cleanupGeneration && entry.Session.IsCurrent)
						entry.Item.Destroy();
				}
				catch (Exception error)
				{
					try { ModLog.Warn("配送空箱清理失败，保留物品：" + error.Message); } catch { }
				}
			}
		}
		finally { _cleaning = false; }
	}
}
