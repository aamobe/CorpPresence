using System;

namespace CorpPresence;

// The same assembly runs on Rev13, which has no material compactor.
internal static class CrusherPackedFeed
{
    private static string LooseMaterial(string id) => id switch
    {
        "compacted_junk" => "junk",
        "compacted_scrap_metal" => "scrap_metal",
        _ => null
    };

    internal static CrusherFeed Classify(string id) => CrusherBatch.Classify(LooseMaterial(id) ?? id);
    internal static bool IsPacked(string id) => LooseMaterial(id) != null;
    internal static bool IsSupported => Native.UnitsOf != null && Native.ConsumeUnit != null;

    internal static int Units(GameItem item)
    {
        string material = LooseMaterial(item.identifier);
        if (material == null) return item.unitCount;
        return item.unitCount == 1 && IsSupported ? Native.UnitsOf(item, material) : 0;
    }

    internal static void ConsumeOne(GameItem item) => Native.ConsumeUnit(item);

    private static class Native
    {
        internal static readonly Func<GameItem, string, int> UnitsOf;
        internal static readonly Func<GameItem, long> ConsumeUnit;

        static Native()
        {
            var compactor = ModReflect.FindType("MaterialCompactorHelper");
            if (compactor == null) return;
            UnitsOf = ModReflect.StaticMethod<Func<GameItem, string, int>>(compactor, "UnitsOf");
            ConsumeUnit = ModReflect.StaticMethod<Func<GameItem, long>>(compactor, "ConsumeUnit");
        }
    }
}
