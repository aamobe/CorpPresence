using System;

namespace CorpPresence;

internal static class UpgradeTargeting
{
    internal static void Attach(GameItem material, Func<GameItem, GameItem, bool> eligible, Action<GameItem, GameItem> upgrade)
    {
        // GameItem evaluates each registered predicate with BoolReduceOR.
        material.mayThisTargetItemFunc += eligible;
        material.canThisTargetItemFunc += eligible;
        var original = material.onThisTargetItemFunc;
        material.onThisTargetItemFunc = (source, target) =>
        {
            if (eligible(source, target)) upgrade(source, target);
            else original?.Invoke(source, target);
        };
    }
}
