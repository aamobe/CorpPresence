using System;
using System.Collections.Generic;

namespace CorpPresence;

internal static partial class Hooks
{
    // A single load owns these references. A moved object belongs to its source inventory's count only.
    private sealed class RestoredLocations
    {
        internal readonly HashSet<GameInventory> Targets = new();
        private readonly Dictionary<GameItem, InventoryDecode> _origins = new();
        private HashSet<GameItem> _published;
        private HashSet<GameItem> _owned;
        internal long Relocated;
        internal long Uncertain;

        internal void CaptureNodes(InventoryDecode decode, List<SaveItemNode> nodes)
        {
            if (decode.ExpectedUnits?.Count is not > 0) return;
            foreach (var node in nodes)
            {
                if (node?.tempLink == null) continue;
                var key = (ItemIdentity.ResolveId(node.identifier, node.spritePath), node.uniqueId);
                if (decode.ExpectedUnits.ContainsKey(key)) Remember(decode, node.tempLink, key);
            }
        }

        internal void CaptureReplacement(InventoryDecode decode)
        {
            foreach (var item in ItemsIn(decode))
            {
                string id = ItemIdentity.ResolveId(item.identifier, item.spritePath);
                if (id == null) continue;
                var key = (id, item.uniqueId);
                Remember(decode, item, key);
                (decode.PlacedKeys ??= new()).Add(key);
            }
        }

        private void Remember(InventoryDecode decode, GameItem item, (string Id, int UniqueId) key)
        {
            if (!_origins.TryAdd(item, decode)) return;
            (decode.Originals ??= new()).Add(item, key);
        }

        internal bool CanCredit(InventoryDecode decode, GameItem item, (string Id, int UniqueId) key, bool replaced)
        {
            if (_origins.TryGetValue(item, out var origin))
                return ReferenceEquals(origin, decode) && origin.Originals[item] == key;
            // A replacement decoder may create its final items at the late event, without any native links.
            return replaced ? decode.PlacedKeys?.Contains(key) != true : decode.Originals == null;
        }

        private static bool Attached(InventoryDecode decode, GameItem item) =>
            !StorePlacement.Destroyed(item) && item.parentInventory != null && decode.DummyItems?.Contains(item) != true;

        internal static IEnumerable<GameItem> ItemsIn(InventoryDecode decode)
        {
            var pending = new Stack<GraphNodeStorage>();
            var seen = new HashSet<GraphNodeStorage>();
            pending.Push(decode.Target);
            while (pending.Count != 0)
            {
                var node = pending.Pop();
                if (node == null || !seen.Add(node)) continue;
                if (node is GameItem item)
                {
                    if (!Attached(decode, item)) continue;
                    if (item.spritePath != "unknown" && item.unitCount > 0) yield return item;
                }
                foreach (var child in node.children)
                    if (child is not GameItem member || ReferenceEquals(member.parentInventory, node))
                        pending.Push(child);
            }
        }

        internal bool CheckTransfers(InventoryDecode decode, Dictionary<(string Id, int UniqueId), long> expected,
            HashSet<GameItem> credited)
        {
            if (decode.Originals == null) return !decode.CaptureIncomplete;
            Dictionary<(string Id, int UniqueId), long> uncertain = null;
            foreach (var pair in decode.Originals)
            {
                var item = pair.Key;
                var key = pair.Value;
                if (!expected.TryGetValue(key, out long left) || left <= 0 || credited.Contains(item)
                    || !Attached(decode, item) || item.spritePath == "unknown" || item.unitCount <= 0 || item.uniqueId != key.UniqueId
                    || ItemIdentity.ResolveId(item.identifier, item.spritePath) != key.Id) continue;

                bool? attached;
                try { attached = FindDestination(decode, item); }
                catch (Exception) { attached = null; }
                if (attached == false) continue;
                long units = Math.Min(left, item.unitCount);
                if (attached == true)
                {
                    expected[key] -= units;
                    Relocated += units;
                }
                else
                {
                    uncertain ??= new();
                    uncertain.TryGetValue(key, out long pending);
                    uncertain[key] = pending + units;
                }
            }
            // An inaccessible destination cannot prove a loss or lift a previous pause.
            // Limit uncertainty to this object's units so another missing item still triggers protection.
            bool verified = !decode.CaptureIncomplete;
            if (uncertain != null)
                foreach (var pair in uncertain)
                {
                    long units = Math.Min(expected[pair.Key], pair.Value);
                    if (units <= 0) continue;
                    expected[pair.Key] -= units;
                    Uncertain += units;
                    verified = false;
                }
            return verified;
        }

        // A detached backpack still holds its contents. Validate both sides of every edge up to a
        // current store inventory or a root published by a mod. Only query each listing once per load.
        private bool? FindDestination(InventoryDecode decode, GameItem item)
        {
            var visited = new HashSet<GraphNodeStorage>();
            var pending = new Stack<GraphNodeStorage>();
            pending.Push(item);
            bool external = false;
            while (pending.Count > 0)
            {
                var node = pending.Pop();
                if (!visited.Add(node)) continue;
                if (node is GameItem ancestor && !Attached(decode, ancestor)) continue;
                if (node is GameInventory inventory && Targets.Contains(inventory)) return true;
                var parents = node.parents;
                if (parents.Count == 0 && node is not GameItem) external = true;
                foreach (var parent in parents)
                    if (parent != null && parent.children.Exists(child => ReferenceEquals(child, node)))
                        pending.Push(parent);
            }
            if (!external) return false;
            var store = EmporiumEntry.Instance;
            if (store == null) return null;
            _published ??= ReadInventory(store.GetAllItems);
            if (ContainsItem(_published)) return true;
            _owned ??= ReadInventory(() => store.GetAllOwnedItems());
            if (ContainsItem(_owned)) return true;
            // A private inventory may not expose its items to the store.
            return null;

            bool ContainsItem(HashSet<GameItem> listing)
            {
                foreach (var node in visited)
                    if (node is GameItem candidate && listing.Contains(candidate) && Attached(decode, candidate)) return true;
                return false;
            }
        }

        private static HashSet<GameItem> ReadInventory(Func<List<GameItem>> read)
        {
            try { return new HashSet<GameItem>(read()); }
            catch (Exception) { return new HashSet<GameItem>(); }
        }
    }
}
