using System.Reflection;
using System.Runtime.CompilerServices;

internal static class RecoverySlotChecks
{
    // 只在离线检查进程搭建原版库存图，跳过依赖 Unity 渲染器的构造器。
    private sealed class GridSlot() : GameGridInventory(10, 8) { public override void Validate() { } }
    private sealed class ScrollSlot() : GameGridScrollableInventory(32, 8, 64) { public override void Validate() { } }
    private sealed class StoredItem() : GameItem("previous")
    {
        public override void Validate() { }
        public override void Destroy() => throw new InvalidOperationException("Restored item destroyed");
    }

    private static T Blank<T>() => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));

    private static void Set(object target, string name, object value)
    {
        var type = target is GridSlot or ScrollSlot ? target.GetType().BaseType! : target.GetType();
        var field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        if (field != null) field.SetValue(target, value);
        else type.GetProperty(name)!.SetValue(target, value);
    }

    private static GameGridInventory Grid()
    {
        var grid = Blank<GridSlot>();
        Set(grid, "items", new List<GameItem>());
        Set(grid, "inventoryShape", new GridShapeBuilder(10, 8).SetDataFill(0).SetDataOutside(1).Build());
        return grid;
    }

    private static MachineryPanel Panel(GameInventory slot, bool hidden)
    {
        var intake = Blank<MachineryIntake>();
        Set(intake, "content", slot);
        var panel = Blank<MachineryPanel>();
        Set(panel, "content", intake);
        Set(panel, "isHidden", hidden);
        return panel;
    }

    private static GameItem Item(string id)
    {
        var item = Blank<StoredItem>();
        item.identifier = id;
        item.state = item.modifiedState = new TagSystem().EnableTag("IS_OWNED_TAG");
        item.modifiedShape = item.shape = new GridShapeBuilder(1, 1).SetDataFill(1).Build();
        item.unitCount = 1;
        return item;
    }

    internal static void Run(Type retirement, Action<bool, string> check)
    {
        var previous = UISettings.current;
        try
        {
            UISettings.current = Blank<UISettings>();
            UISettings.current.gridSize = 16;
            var machine = Item("corp_presence_forge_anvil");
            var window = Blank<PixelWindow>();
            var row = Blank<MachineryPanelRow>();
            row.searchUsingPriority = true;
            Set(machine, "contentWindow", window);
            Set(window, "childElement", row);
            var visible = Grid();
            var left = Grid();
            var right = Grid();
            var a = Panel(left, true);
            var b = Panel(right, true);
            Set(row, "panels", new List<MachineryPanel> { Panel(visible, false), a, b });
            var probe = Item("sample");
            visible.mayInventoryAddItemFunc = (_, _) => false;

            // 对照原版：面板隐藏后，库存仍在自动寻槽范围内。
            var before = machine.TryFindOneValidInventorySlot(probe);
            check(GeneralHelper.MayPlayerInsertInto(machine) && before?.numTransfer == 1
                && (before.inventory == left || before.inventory == right), "Hidden-slot control not reproduced");

            var bind = retirement.GetMethod("BindRecoveryPanels", BindingFlags.Static | BindingFlags.NonPublic)
                ?? throw new MissingMethodException(retirement.FullName, "BindRecoveryPanels");
            void Bind(params (MachineryPanel, GameInventory)[] slots) =>
                bind.Invoke(null, new object[] { machine, slots });
            Bind((a, left), (b, right));
            foreach (bool priority in new[] { true, false })
            {
                row.searchUsingPriority = priority;
                check(!machine.MayHaveValidInventorySlot(probe) && machine.TryFindOneValidInventorySlot(probe) == null,
                    "Rejected drop entered a hidden anvil recovery slot");
                visible.mayInventoryAddItemFunc = (_, _) => true;
                check(machine.TryFindOneValidInventorySlot(probe)?.inventory == visible, "Visible slot lost priority");
                visible.mayInventoryAddItemFunc = (_, _) => false;
            }

            visible.mayInventoryAddItemFunc = (_, _) => true;
            var cover = Item("occupies_entire_grid");
            cover.modifiedShape = cover.shape = new GridShapeBuilder(10, 8).SetDataFill(1).Build();
            check(visible.UncheckedAccept(cover) && machine.TryFindOneValidInventorySlot(probe) == null,
                "Full input spilled into a recovery slot");
            var coil = Blank<GameSlotInventory>();
            var scroll = Blank<ScrollSlot>();
            Set(scroll, "items", new List<GameItem>());
            Bind((Panel(coil, true), coil), (Panel(scroll, true), scroll));
            foreach (var slot in new GameInventory[] { left, right, coil, scroll })
            {
                check(slot.IsInsertLocked() && !slot.IsRemoveLocked() && !slot.MayHaveValidInventorySlot(probe),
                    "Recovery inventory accepts new items or locks existing contents");
                var old = Item("previous");
                if (slot == coil)
                {
                    // 单槽的 UncheckedAccept 依赖 Unity 原生 UI，仅验证恢复后的取出资格。
                    old.parentInventory = slot;
                    Set(coil, "currentItem", old);
                }
                else check(slot.UncheckedAccept(old), "Native grid restore refused a saved item");
                check(old.parentInventory == slot && slot.childItems.Single() == old,
                    "Restored item changed parents");
                check(old.MayRemove() && old.MaxNumRemove() == 1,
                    "Restored item cannot be removed");
                slot.UnlockInv();
                check(slot.mayInventoryAddItemFunc?.Invoke(probe, slot) == false, "Ordinary drop allowed after unlock");
            }
        }
        finally { UISettings.current = previous; }
    }
}
