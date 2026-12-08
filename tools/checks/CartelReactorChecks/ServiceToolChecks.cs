using CorpPresence;

internal static class ServiceToolChecks
{
    // GameItem.MayTarget and CanTarget OR the individual predicates on a tool.
    internal static bool Allows(Func<GameItem, GameItem, bool> rules, GameItem tool, GameItem target) =>
        rules != null && rules.GetInvocationList().Cast<Func<GameItem, GameItem, bool>>().Any(rule => rule(tool, target));

    internal static void Run()
    {
        var counter = EmporiumEntry.Instance.frontInvinvElement;
        bool unlocked = true;
        int opens = 0;
        var machine = counter.Put(new GameItem("company_service_target") { contentWindow = new PixelWindow() });
        MachineService.Register(machine, () => unlocked, open => { if (open) opens++; });
        var tool = new GameItem(null);
        var ruined = new GameItem("ruined_machine_small");
        var loose = new GameItem("common_electronic");
        int nativeUses = 0;
        tool.mayThisTargetItemFunc = (_, item) => item == ruined;
        tool.mayThisTargetItemFunc += (_, item) => item == loose;
        tool.canThisTargetItemFunc = tool.mayThisTargetItemFunc;
        tool.onThisTargetItemFunc = (_, _) => nativeUses++;
        ScrewdriverService.AfterCreatePackingTool("parts_organizer", tool);
        tool.identifier = "parts_organizer";
        Check(Allowed(machine), "Parts Organizer should target an unlocked company service cover");
        tool.onThisTargetItemFunc(tool, machine);
        Check(opens == 1 && nativeUses == 0, "A service click opens exactly once without sorting or dismantling");

        foreach (var target in new[] { ruined, loose })
        {
            Check(Allowed(target), "Original tool targeting should still accept " + target.identifier);
            tool.onThisTargetItemFunc(tool, target);
        }
        Check(opens == 1 && nativeUses == 2, "Ruined machines and loose parts keep their native action");
        tool.Owned = false;
        Check(!Allowed(machine), "Unowned organizer");
        tool.Owned = true;
        machine.Owned = false;
        Check(!Allowed(machine), "Unowned company machine");
        machine.Owned = true;
        unlocked = false;
        Check(!Allowed(machine), "Locked service cover");
        unlocked = true;
        machine.EnableTag("BROKEN_MACHINE_TAG");
        Check(!Allowed(machine), "Broken company machine");
        machine.DisableTag("BROKEN_MACHINE_TAG");
        counter.Expel(machine);
        Check(!Allowed(machine), "Machine outside the physical shop");
        var spooler = new GameItem("wire_spooler");
        ScrewdriverService.AfterCreatePackingTool("wire_spooler", spooler);
        Check(spooler.onThisTargetItemFunc == null, "Other tools retain their callbacks unchanged");
        Console.WriteLine("PASS Parts Organizer service checks, original packing/dismantling and eligibility boundaries.");

        bool Allowed(GameItem target) => Allows(tool.mayThisTargetItemFunc, tool, target)
            && Allows(tool.canThisTargetItemFunc, tool, target);
        static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
    }
}
