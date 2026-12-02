using CorpPresence;

internal static class ShellForecastChecks
{
    internal static void Run()
    {
        var first = new GameSlotInventory();
        var second = new GameSlotInventory();
        var slots = new[] { first, second };
        var output = new GameGridInventory(6, 6);
        var fixture = new GameSlotInventory();
        string Preview(string key) => AlloyForms.Status(key, slots, output, fixture);
        void Require(bool condition, string reason)
        {
            if (!condition) throw new Exception("Shell forecast: " + reason);
        }
        void Expect(string text, int load, int corrosion, int porosity, bool standard, bool phase)
        {
            string Mark(bool pass) => pass ? "pass" : "fail";
            Require(text.Contains($"Core load {load} · Surface corrosion {corrosion} · Porosity {porosity}")
                && text.Contains($"Standard shell: {Mark(standard)} (≥50/≥35/≤3)")
                && text.Contains($"Phase shell: {Mark(phase)} (≥50/≥45/≤3)"), text);
        }
        var empty = Preview(RodMaterial.Strip);
        var original = DirectoryMaster.Item("corp_presence_" + SinteringRecipes.TrialRod, true);
        first.Put(original);
        Require(Preview(RodMaterial.Strip) == empty && !empty.Contains("Core load"), "unidentified rod changed the recipe hint");
        var nativeBlend = new RodMaterial(56, 13, 12, 17, 2);
        nativeBlend.Write(original);
        Expect(Preview(RodMaterial.Strip), 54, 45, 6, false, false);
        RodCondition.Preview(original, RodProcess.Densify).WriteProcess(original);
        Expect(Preview(RodMaterial.Strip), 54, 45, 2, true, true);
        Require(first.childItem == original && RodMaterial.Read(original) == nativeBlend && output.childItems.Count == 0,
            "rolling previews consumed or changed the charge");
        AlloyForms.Craft(RodMaterial.Strip, slots, output, fixture);
        var strip = output.childItems.Single(item => Goods.IdOf(item) == RodMaterial.Strip);
        output.Expel(strip);
        var weak = DirectoryMaster.Item("corp_presence_" + RodMaterial.Strip, true);
        RodCondition.Evaluate(nativeBlend, RodProcess.Temper).WriteFormed(weak);
        first.Put(weak);
        Expect(Preview(RodMaterial.PressureShell), 50, 45, 6, false, false);
        second.Put(strip);
        Expect(Preview(RodMaterial.PressureShell), 54, 45, 2, true, true);
        Require(first.childItem == weak && second.childItem == strip && output.childItems.Count == 1, "shell preview consumed stock");
        AlloyForms.Craft(RodMaterial.PressureShell, slots, output, fixture);
        var shell = output.childItems.Single(item => Goods.IdOf(item) == RodMaterial.PressureShell);
        Require(first.childItem == weak && second.childItem == null
            && PhaseRecoveryStation.Qualifies(PhaseRecoveryStation.Key, RodMaterial.PressureShell, shell),
            "forecast diverged from the strip selected by crafting or phase assembly");
        var generalBlend = new RodMaterial(62, 22, 7, 8, 1);
        first.Expel(weak);
        var generalStrip = DirectoryMaster.Item("corp_presence_" + RodMaterial.Strip, true);
        RodCondition.Evaluate(generalBlend, RodProcess.Cast).WriteFormed(generalStrip);
        first.Put(generalStrip);
        Expect(Preview(RodMaterial.PressureShell), 55, 41, 3, true, false);
        AlloyForms.Craft(RodMaterial.PressureShell, slots, output, fixture);
        var basicShell = output.childItems.Last(item => Goods.IdOf(item) == RodMaterial.PressureShell);
        Require(IndustrialPump.PressureStock(RodCondition.Read(basicShell))
            && !PhaseRecoveryStation.Qualifies(PhaseRecoveryStation.Key, RodMaterial.PressureShell, basicShell),
            "ordinary shell must retain its own grade in phase assembly");
        Console.WriteLine("PASS shell forecast: raw vs densified material, actual rolled strip and shell, both acceptance grades, source selection, and read-only preview.");
    }
}
