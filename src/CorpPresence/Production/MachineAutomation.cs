using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace CorpPresence;

internal static class MachineAutomation
{
    internal const string Key = "automation_retrofit";
    internal const string ItemId = "corp_presence_" + Key;
    internal const int Price = 300;
    private const string Installed = "CORP_AUTO_INSTALLED";
    private const string Mode = "CORP_AUTO_MODE";
    private const string Night = "CORP_AUTO_NIGHT";

    private sealed record Operation(Action Run, Func<string> Label, Action Prepare);
    private static readonly ConditionalWeakTable<GameItem, Dictionary<string, Operation>> Operations = new();

    internal static Goods.Def Definition() => new()
    {
        Name = "自动化改装器", NameEn = "Automation Retrofit",
        Desc = "拖到手动生产机器上安装，每台消耗一个。安装后保留按钮加工，最后选择的档位每晚自动加工一次，也可用涡轮加速。",
        DescEn = "Use on a manual production machine. Consumes one kit per machine. Buttons still process immediately and select the mode for overnight production and turbo boosting.",
        Company = "jackson_private", Value = Price, Art = CargoWarehouse.ControllerKey,
        Fallback = "portable_water_purifier", W = 1, H = 2, Shape = "#|#", Types = new[] { "TOOL" }, Shell = Tool
    };

    private static GameItem Tool()
    {
        var tool = ItemDirectory.CreateEmptyItem();
        AudioHelper.InitSolidMetal(tool);
        tool.maySelectSlotItemFunc = (item, _, _) => GeneralHelper.IsItemOwned(item);
        tool.canSelectSlotItemFunc = tool.maySelectSlotItemFunc;
        tool.mayThisTargetItemFunc = CanInstall;
        tool.canThisTargetItemFunc = CanInstall;
        tool.onThisTargetItemFunc = (source, machine) => WorkshopCycle.Run(machine, () =>
        {
            if (!CanInstall(source, machine)) return;
            // Mark first so an inventory callback cannot consume two kits for one machine.
            int count = source.unitCount;
            machine.ModifyTag(Installed, tag => tag.Enable().SetBool(true), skipValidate: true);
            machine.SyncModifiedState();
            try
            {
                if (count > 1) source.SetUnitCount(count - 1);
                else source.Destroy();
            }
            catch
            {
                if (source.unitCount == count && !StorePlacement.Destroyed(source)) machine.DisableTag(Installed);
                throw;
            }
            Goods.Relabel(machine, Goods.IdOf(machine));
            StoreUIManager.Instance?.Notify(Status(machine).Trim());
        });
        return tool;
    }

    internal static string SelectedKey(GameItem machine) => machine.GetTagReadonly(Mode).GetString();

    internal static bool IsInstalled(GameItem machine) => machine != null && machine.IsTag(Installed);

    private static bool CanInstall(GameItem source, GameItem machine) =>
        source?.identifier == ItemId && source.unitCount > 0 && !StorePlacement.Destroyed(source)
        && machine != null && Operations.TryGetValue(machine, out _) && !machine.IsTag(Installed)
        && GeneralHelper.IsItemOwned(source, machine) && ShopInventory.Contains(machine);

    internal static void Register(GameItem machine, string mode, Action run, Func<string> label = null, Action prepare = null) =>
        Operations.GetOrCreateValue(machine).Add(mode, new Operation(run, label ?? (() => mode), prepare));

    internal static void Bind(GameItem machine, MachineryButton button, string mode, Action run)
    {
        Register(machine, mode, run, () => button.text);
        button.SetCallback(() => Choose(machine, mode));
    }

    internal static void Choose(GameItem machine, string mode)
    {
        if (!Operations.TryGetValue(machine, out var choices) || !choices.TryGetValue(mode, out var op)) return;
        if (!machine.IsTag(Installed))
        {
            ProductionStaging.Fill(machine);
            op.Run();
            return;
        }
        var session = StoreSession.Capture();
        bool selected = false;
        WorkshopCycle.Run(machine, () =>
        {
            selected = true;
            machine.ModifyTag(Mode, tag => tag.Enable().SetString(mode));
            Goods.Relabel(machine, Goods.IdOf(machine));
            StoreUIManager.Instance?.Notify(Status(machine).Trim());
        });
        if (selected && session.IsCurrent && ShopInventory.Contains(machine))
        {
            op.Prepare?.Invoke();
            ProductionStaging.Fill(machine);
            if (session.IsCurrent && ShopInventory.Contains(machine)) op.Run();
        }
    }

    private static Operation Selected(GameItem machine, Dictionary<string, Operation> choices)
    {
        string key = SelectedKey(machine);
        if (!string.IsNullOrEmpty(key)) return choices.TryGetValue(key, out var op) ? op : null;
        return choices.Count == 1 ? choices.Values.First() : null;
    }

    internal static string Status(GameItem machine)
    {
        if (!machine.IsTag(Installed) || !Operations.TryGetValue(machine, out var choices)) return "";
        var op = Selected(machine, choices);
        return "\n" + (op == null ? L.K("production.automation.choose", "已切换为过夜工作 · 按按钮加工并选择档位", "Overnight enabled · press a button to process and select a mode")
            : L.K("production.automation.once", "已切换为过夜工作 · ", "Overnight enabled · ") + op.Label());
    }

    private static bool CanBoost(GameItem machine) => machine != null
        && machine.identifier?.StartsWith("corp_presence_", StringComparison.Ordinal) == true
        && IsInstalled(machine) && Operations.TryGetValue(machine, out var choices)
        && Selected(machine, choices) != null;

    internal static void AfterBoostEligible(GameItem gameItem, ref bool __result)
    {
        if (CanBoost(gameItem)) __result = true;
    }

    internal static void AfterBoost(GameItem machine)
    {
        if (!CanBoost(machine) || StoreSession.CompanyProgressPaused || !ShopInventory.Contains(machine)
            || !SaveSlot.CanWrite("CorpPresence") || !StoreSession.Capture().IsCurrent) return;
        var session = StoreSession.Capture();
        HookGuard.Run("自动化涡轮加工", () => {
            var op = Selected(machine, Operations.GetOrCreateValue(machine));
            op.Prepare?.Invoke();
            ProductionStaging.Fill(machine);
            if (session.IsCurrent && ShopInventory.Contains(machine)) op.Run();
        });
    }
    internal static void RunNight(int day, Func<bool> current)
    {
        foreach (var machine in SaveSlot.CurrentStore.FindAllItem())
        {
            if (!current()) return;
            if (machine is null || !Operations.TryGetValue(machine, out var choices)
                || !machine.IsTag(Installed) || !ShopInventory.Contains(machine)
                || machine.GetTagReadonly(Night).GetLong() == (long)day + 1
                || Selected(machine, choices) is not { } op) continue;
            HookGuard.Run("自动化夜班", () =>
            {
                machine.ModifyTag(Night, tag => tag.Enable().SetLong((long)day + 1), skipValidate: true);
                machine.SyncModifiedState();
                op.Prepare?.Invoke();
                ProductionStaging.Fill(machine);
                if (current() && ShopInventory.Contains(machine)) op.Run();
            });
        }
    }
}
