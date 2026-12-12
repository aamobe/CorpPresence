using CorpPresence;

internal static class UpgradeTargetingChecks
{
    internal static void Run()
    {
        static void Require(bool value, string field)
        {
            if (!value) throw new Exception("Metal ingot targeting: " + field);
        }

        foreach (bool wrap in new[] { false, true })
        {
            var metal = new GameItem("metal_ingot");
            var tank = new GameItem("water_tank");
            var vending = new GameItem("vending_machine_core");
            var company = new GameItem("corp_presence_production_work_bay");
            var other = new GameItem("other");
            var full = new GameItem("full");
            int native = 0, mod = 0, previous = 0;
            string calls = "";
            metal.mayThisTargetItemFunc = (_, target) => { calls += "M"; return target == tank || target == vending; };
            metal.canThisTargetItemFunc = (_, target) => { calls += "C"; return target == tank || target == vending; };
            metal.mayThisTargetItemFunc += (_, target) => { calls += "m"; return target == other || target == full; };
            metal.canThisTargetItemFunc += (_, target) => { calls += "c"; return target == other; };
            metal.onThisTargetItemFunc = (_, _) => native++;
            metal.onThisTargetItemFunc += (_, _) => previous++;
            UpgradeTargeting.Attach(metal, (_, t) => { calls += "+"; return t == company; }, (_, _) => mod++, isIngot: true);

            // Another extension can capture and invoke the previous predicate as one function.
            if (wrap)
            {
                var may = metal.mayThisTargetItemFunc;
                var can = metal.canThisTargetItemFunc;
                metal.mayThisTargetItemFunc = (s, t) => may(s, t);
                metal.canThisTargetItemFunc = (s, t) => can(s, t);
            }

            void Drop(GameItem target, bool may, bool can)
            {
                calls = "";
                bool Evaluate(Func<GameItem, GameItem, bool> handlers)
                {
                    bool result = false;
                    foreach (Func<GameItem, GameItem, bool> rule in handlers.GetInvocationList())
                        result |= rule(metal, target);
                    return result;
                }
                var allowed = Evaluate(metal.mayThisTargetItemFunc);
                var usable = Evaluate(metal.canThisTargetItemFunc);
                Require(allowed == may && usable == can, $"{target.identifier} wrapper={wrap}");
                Require(calls == "Mm+Cc+", "order or call count");
                if (allowed && usable) metal.onThisTargetItemFunc(metal, target);
            }

            Drop(tank, true, true);
            Drop(vending, true, true);
            Drop(other, true, true);
            Drop(full, true, false);
            Drop(new GameItem("unrelated"), false, false);
            Drop(company, true, true);
            Require(native == 3 && previous == 3 && mod == 1, "action dispatch");
        }

        var bare = new GameItem("metal_ingot");
        var bay = new GameItem("corp_presence_production_work_bay");
        UpgradeTargeting.Attach(bare, (_, t) => t == bay, (_, _) => { }, isIngot: true);
        Require(bare.mayThisTargetItemFunc(bare, bay) && bare.canThisTargetItemFunc(bare, bay),
            "company targeting without previous callbacks");

        var part = new GameItem("common_electronic");
        Func<GameItem, GameItem, bool> original = (_, _) => true;
        part.mayThisTargetItemFunc = part.canThisTargetItemFunc = original;
        UpgradeTargeting.Attach(part, (_, t) => t == bay, (_, _) => { }, isIngot: false);
        part.mayThisTargetItemFunc -= original;
        part.canThisTargetItemFunc -= original;
        Require(!part.mayThisTargetItemFunc(part, part) && !part.canThisTargetItemFunc(part, part)
            && part.mayThisTargetItemFunc(part, bay) && part.canThisTargetItemFunc(part, bay),
            "removing native electronics rules by identity");
        Console.WriteLine("PASS upgrade targeting: native, wrapped, rejection, single action, no prior rule, removable electronics");
    }
}
