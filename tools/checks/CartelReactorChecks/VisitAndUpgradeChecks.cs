using CorpPresence;

internal static class VisitAndUpgradeChecks
{
    internal static void Run()
    {
        foreach (string material in new[] { "common_electronic", "metal_ingot" })
        {
            var tool = new GameItem(material);
            var native = new GameItem("native");
            var other = new GameItem("other");
            var company = new GameItem("company");
            int original = 0, upgrades = 0;
            tool.mayThisTargetItemFunc = (_, t) => t == native;
            tool.mayThisTargetItemFunc += (_, t) => t == other;
            tool.canThisTargetItemFunc = tool.mayThisTargetItemFunc;
            tool.onThisTargetItemFunc = (_, _) => original++;
            UpgradeTargeting.Attach(tool, (_, t) => t == company, (_, _) => upgrades++);
            foreach (var target in new[] { native, other, company })
            {
                if (!ServiceToolChecks.Allows(tool.mayThisTargetItemFunc, tool, target)
                    || !ServiceToolChecks.Allows(tool.canThisTargetItemFunc, tool, target))
                    throw new Exception("Lost target for " + material);
                tool.onThisTargetItemFunc(tool, target);
            }
            if (original != 2 || upgrades != 1 || ServiceToolChecks.Allows(tool.canThisTargetItemFunc, tool, new GameItem("invalid")))
                throw new Exception("Upgrade routing did not preserve target ownership");
        }
        string[] perfumes = { "pheromone_perfume", "neuroactive_perfume" };
        string[][] featured = { Array.Empty<string>(), new[] { "@candle" }, new[] { "@candle", "@elixir" } };
        for (int chapter = 1; chapter <= 3; chapter++)
            if (!SelineStock.Daily(chapter, perfumes).SequenceEqual(featured[chapter - 1].Concat(perfumes)))
                throw new Exception("Incorrect daily stock for chapter " + chapter);
        Console.WriteLine("PASS native and company upgrade targeting, single dispatch and Seline chapter stock");
    }
}
