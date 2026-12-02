#if LOWER_FOUNDRY_PREVIEW
using CorpPresence;
using System.Runtime.CompilerServices;

internal static class LowerFoundryDieChecks
{
    internal static void Run(GameItem bench, GameItem strip)
    {
        var originalDay = StoreStation.Day;
        var kiln = SinteringStation.Definition.Shell();
        kiln.identifier = "corp_presence_" + SinteringStation.Key;
        EmporiumEntry.Instance.frontInvinvElement.Put(kiln);
        try
        {
            Check(IndustrialWorkbench.Learned(RodMaterial.CastingDie));
            var feed = (GameSlotInventory)bench.Slot("input");
            var tray = (GameGridInventory)bench.Slot("output");
            var tabs = (MachineryTabs)bench.contentWindow.childElement.GetPanel("control").Content;
            tabs.SelectTab(2);
            var upper = tabs.Panels[2].Items;
            var buttons = upper.OfType<MachineryButton>().ToArray();
            string expected = IndustrialWorkbench.Status(RodMaterial.CastingDie, new[] { feed }, null, tray, new GameSlotInventory());
            for (int i = 0; i < LowerFoundry.UpperRecipes.Length && upper.OfType<MachineryText>().Single().Text != expected; i++)
                buttons[0].Click();
            Check(upper.OfType<MachineryText>().Single().Text == expected);
            Check(GraphUtils.CanAccept(feed, strip));
            feed.Put(strip);
            buttons[1].Click();
            var die = tray.childItems.Single(item => Goods.IdOf(item) == RodMaterial.CastingDie);
            var offcut = tray.childItems.Single(item => Goods.IdOf(item) == RodMaterial.Offcut);
            var material = RodMaterial.Read(die);
            Check(strip.unitCount == 0 && material.PowderPoints == 34 && RodMaterial.Read(offcut).PowderPoints == 6
                && material.Add(RodMaterial.Read(offcut)) == RodMaterial.Read(strip) && SinteringStation.DieStock(RodCondition.Read(die)));
            tray.Expel(die);
            tray.Expel(offcut);
            tabs.SelectTab(0);

            var demand = new[] { 64, 18, 8, 8, 2 };
            TrialAlloy.Save(kiln, demand);
            var menu = (MachineryTabs)kiln.contentWindow.childElement.GetPanel("control").Content;
            menu.Panels[1].Items.OfType<MachineryButton>().Last().Click();
            var input = ((GameSlotInventory[])kiln.contentWindow.childElement.GetPanel("input").Content)[0];
            var bin = input.Put(Goods.Make(PowderBox.Key));
            var battery = kiln.Slot("power").Put(new GameItem("energy_credit") { Charge = 24 });
            var output = kiln.Slot("output");
            foreach (bool fitted in new[] { false, true })
            {
                if (fitted)
                {
                    Check(MachineService.TryOpen(new GameItem("screwdriver"), kiln));
                    var socket = kiln.Slot("service_die");
                    Check(!kiln.contentWindow.childElement.GetPanel("service_die").Hidden && GraphUtils.CanAccept(socket, die));
                    socket.Put(die);
                    MachineService.Close(kiln);
                }
                bin.Parts = new[] { 64, 18, 8, 8, 10 };
                StoreStation.Day++;
                kiln.Night();
                Check(bin.Parts.SequenceEqual(new[] { 0, 0, 0, 0, fitted ? 5 : 0 }) && battery.Charge == (fitted ? 0 : 12));
                Check(output.childItems.Count == 2 && output.childItems.All(rod => RodMaterial.Read(rod) == RodMaterial.ForOutput(demand, 2)));
                foreach (var rod in output.childItems.ToArray()) rod.Destroy();
            }
            Console.WriteLine("PASS preview dense trial die: upper-tier workbench made a 34-point die; fitting it to the starting kiln retained five extra points with the same rods and charge.");
        }
        finally
        {
            StoreStation.Day = originalDay;
            kiln.Destroy();
        }
    }

    private static void Check(bool condition, [CallerArgumentExpression(nameof(condition))] string expression = null)
    {
        if (!condition) throw new InvalidOperationException("Foundry die retrofit: " + expression);
    }
}
#endif
