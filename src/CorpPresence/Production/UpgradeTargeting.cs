using System;

namespace CorpPresence;

internal static class UpgradeTargeting
{
    // Native GameItem ORs all callbacks. A later wrapper calling a multicast delegate directly
    // sees only its last result. Expose the same decision in both cases, in registration order.
    private static Func<GameItem, GameItem, bool> CombineIngotRules(
        Func<GameItem, GameItem, bool> existing, Func<GameItem, GameItem, bool> eligible)
    {
        if (existing == null) return eligible;
        var rules = existing.GetInvocationList();
        return (source, target) =>
        {
            bool allowed = false;
            foreach (Func<GameItem, GameItem, bool> rule in rules)
                allowed |= rule(source, target);
            return allowed | eligible(source, target);
        };
    }

    internal static void Attach(GameItem material, Func<GameItem, GameItem, bool> eligible,
        Action<GameItem, GameItem> upgrade, bool isIngot)
    {
        if (isIngot)
        {
            material.mayThisTargetItemFunc = CombineIngotRules(material.mayThisTargetItemFunc, eligible);
            material.canThisTargetItemFunc = CombineIngotRules(material.canThisTargetItemFunc, eligible);
        }
        else
        {
            // Native compacted electronics remove a specific delegate by identity.
            material.mayThisTargetItemFunc += eligible;
            material.canThisTargetItemFunc += eligible;
        }
        var original = material.onThisTargetItemFunc;
        material.onThisTargetItemFunc = (source, target) =>
        {
            if (eligible(source, target)) upgrade(source, target);
            else original?.Invoke(source, target);
        };
    }
}
