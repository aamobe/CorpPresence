using System;
using System.Collections.Generic;
using System.Linq;

namespace CorpPresence;

// Only migration remains. No retired machine, recipe, NPC or feature switch is registered.
internal static partial class IndustrialRetirement
{
    internal const string RecoveryKey = "industrial_recovery";
    internal const string RecoveryId = "corp_presence_" + RecoveryKey;
    private const string AnvilMarker = "CORP_RETIRED_ANVIL_LAYOUT";
    internal static void MigrateNodes(List<SaveItemNode> nodes, bool previewAnvil)
    {
        if (nodes == null) return;
        foreach (var node in nodes)
            if (node != null && Retired(node.identifier) && node.childItemInventoryNode?.Any(i => i < 2 || i >= 34) == true)
                throw new InvalidOperationException("退役工业容器槽位超出迁移范围，保留原档");
        foreach (var node in nodes)
        {
            if (node == null || !(Retired(node.identifier) || node.identifier == "corp_presence_forge_anvil" && previewAnvil && node.itemState?.IsTag(AnvilMarker) != true)) continue;
            if (node.childItems == null || node.childItemInventoryNode == null || node.childItems.Count != node.childItemInventoryNode.Count)
                throw new InvalidOperationException("存档子物品与槽位数量不符，保留原档");
            if (node.identifier == "corp_presence_forge_anvil" && previewAnvil && node.itemState?.IsTag(AnvilMarker) != true
                && node.childItemInventoryNode.Any(i => i < 2 || i > 6))
                throw new InvalidOperationException("旧锻台槽位不符合发布布局，保留原档");
        }
        var removedIds = new HashSet<long>();
        bool changed;
        do
        {
            changed = false;
            foreach (var node in nodes)
                if (node != null && Retired(node.identifier) && !removedIds.Contains(node.uuid)
                    && (node.childItems == null || node.childItems.All(removedIds.Contains)))
                    changed |= removedIds.Add(node.uuid);
        } while (changed);
        foreach (var parent in nodes)
            if (parent?.childItems != null)
                for (int i = parent.childItems.Count - 1; i >= 0; i--)
                    if (removedIds.Contains(parent.childItems[i]))
                    {
                        parent.childItems.RemoveAt(i);
                        if (parent.childItemInventoryNode?.Count > i) parent.childItemInventoryNode.RemoveAt(i);
                    }
        nodes.RemoveAll(n => n != null && removedIds.Contains(n.uuid));
        // A shell keeps every original child inventory index and position. Never flatten occupied slots.
        foreach (var node in nodes)
        {
            if (node == null) continue;
            if (Retired(node.identifier))
            {
                if (node.childItemInventoryNode?.Any(i => i < 2 || i >= 34) == true)
                    throw new InvalidOperationException("退役工业容器槽位超出迁移范围，保留原档");
                node.identifier = RecoveryId;
                node.name = "回收箱";
                node.shortDescription = "旧工业设备中保留的物品";
                node.flavorText = "";
                node.spriteAtlasPath = "Items";
                node.spritePath = "ammo_box";
                node.unitValue = node.unitBaseValue = node.lateUnitValue = node.backupUnitValue = 0;
                bool owned = node.itemState?.IsTag("IS_OWNED_TAG") == true;
                node.itemState = new TagSystem().EnableTag("CONTAINER_TAG");
                if (owned) node.itemState.EnableTag("IS_OWNED_TAG");
                node.itemTypes?.Clear();
            }
            if (node.identifier == "corp_presence_forge_anvil" && previewAnvil && node.itemState?.IsTag(AnvilMarker) != true)
            {
                // Published preview: power, rod, output, strip, reserve.
                // Retained anvil: power, billet, water, output, note, reserve, old rod, old strip.
                int[] map = { -1, -1, 2, 8, 5, 9, 7 };
                if (node.childItemInventoryNode?.Any(i => i < 2 || i >= map.Length) == true)
                    throw new InvalidOperationException("旧锻台槽位不符合发布布局，保留原档");
                if (node.childItemInventoryNode != null)
                    for (int i = 0; i < node.childItemInventoryNode.Count; i++) node.childItemInventoryNode[i] = map[node.childItemInventoryNode[i]];
                node.itemState ??= new TagSystem();
                node.itemState.EnableTag(AnvilMarker);
                if (node.itemState.IsTag("CORP_AUTO_INSTALLED")) node.itemState.GetTag("CORP_AUTO_MODE").Enable().SetString("forge");
            }
            if (node.itemState != null)
                foreach (var component in new[] { "corp_cartel_moss", "corp_cartel_crystal", "corp_cartel_salt", "corp_cartel_ice_active" })
                {
                    node.itemState.dict.Remove("PART_" + component.ToUpperInvariant());
                    node.itemState.dict.Remove("CURRENT_PART_" + component.ToUpperInvariant());
                }
        }
    }

    // 隐藏面板仍参与原版寻槽。只锁新放入，读档按原索引恢复，已有物品仍能取出。
    internal static void BindRecoveryPanels(GameItem item, params (MachineryPanel Panel, GameInventory Slot)[] bays)
    {
        foreach (var (_, slot) in bays)
        {
            slot.overrideLockInsert = true;
            slot.mayInventoryAddItemFunc = (_, _) => false;
        }

        void Refresh()
        {
            foreach (var (panel, slot) in bays)
            {
                bool empty = slot.childItems.Count == 0;
                if (panel.isHidden != empty) panel.SetHidden(empty);
            }
        }

        // 不在拖出回调中重排窗口，以免改变当前鼠标落点。
        item.onLoaded += _ => Refresh();
        item.contentWindow.openCallback += Refresh;
        Refresh();
    }

    internal static GameItem RecoveryShell()
    {
        var bays = new (MachineryPanel Panel, GameInventory Slot)[32];
        for (int i = 0; i < bays.Length; i++)
        {
            var storage = new GameGridScrollableInventory(32, 8, 64);
            bays[i] = (MachineHelper.Panel((i + 1).ToString(), storage, "recovery_" + i).SetHidden(true), storage);
        }
        var item = ItemDirectory.CreateEmptyItem().SetContentWindow(
            MachineHelper.CreateMachineryWindow(true, bays.Select(b => b.Panel).ToArray()));
        item.EnableTag("CONTAINER_TAG");
        BindRecoveryPanels(item, bays);
        item.onLoaded += _ => item.SetName(Goods.NameOf(RecoveryKey));
        return item;
    }

    internal static void AppendAnvilSlots(GameItem machine)
    {
        ProductionStaging.Attach(machine, "forge_anvil");
        var row = (MachineryPanelRow)machine.contentWindow.childElement;
        var bays = new (MachineryPanel Panel, GameInventory Slot)[2];
        for (int i = 0; i < bays.Length; i++)
        {
            var slot = new GameGridInventory(ProductionTraySize.Width, ProductionTraySize.Height);
            var panel = MachineHelper.Panel("回收物品", slot, "legacy_" + i).SetHidden(true);
            row.Add(panel);
            bays[i] = (panel, slot);
        }
        BindRecoveryPanels(machine, bays);
        // New anvils in old preview saves must never be remapped on their next load.
        machine.EnableTag(AnvilMarker);
    }

    internal static void CleanupLoaded()
    {
        if (StoreSession.CompanyProgressPaused || !SaveSlot.CanWrite("CorpPresence") || !StoreSession.Capture().IsCurrent) return;
        var store = SaveSlot.CurrentStore;
        var session = StoreSession.Capture();
        var all = store.FindAllItem(isOwn: false).ToArray();
        int removed = 0;
        // Children are removed before parents; retry until only containers holding ordinary items remain.
        for (int pass = 0; pass < all.Length; pass++)
        {
            bool changed = false;
            foreach (var item in all)
            {
                if (!session.IsCurrent) return;
                if (item?.identifier != RecoveryId || StorePlacement.Destroyed(item)) continue;
                if (GraphUtils.FindChildrenType<GameItem>(Compat.Cast<GraphNodeStorage>(item)).Count != 0) continue;
                item.Destroy(); removed++; changed = true;
            }
            if (!changed) break;
        }
        var phones = store.PhoneClientDict;
        if (phones != null)
            foreach (var phone in phones.Where(p => p.Value?.locID is "corp_phone_lower_mutual" or "corp_phone_cartel_supplies").ToArray()) phones.Remove(phone.Key);
        if (removed > 0) ModLog.Info("[维护信息] 工业线移除：已清理 " + removed + " 个空回收箱；普通内容保留在回收箱中。这是版本迁移，不是故障报告。");
    }
}
