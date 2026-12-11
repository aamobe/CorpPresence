namespace CorpPresence;

internal static class PureReagents
{
    internal static CatalogEntry Bottle(string page, int tier, string bottleId, string liquidId,
        string labelKey, string zh, string en) => new()
    {
        Id = "@pure_" + liquidId, Page = page, MinTier = tier, FixedOrderRate = 1.3,
        LabelKey = labelKey, Label = zh, LabelEn = en,
        Factory = _ => FillBottle(bottleId, liquidId)
    };

    private static GameItem FillBottle(string bottleId, string liquidId)
    {
        var bottle = ItemRegistry.Create(bottleId);
        if (bottle == null) return null;
        bool ready = false;
        try
        {
            int capacity = bottle.ReadTagInt("LIQUID_CONTAINER_CAPACITY");
            if (capacity <= 0 || WaterHelper.GetCurrentCapacityUL(bottle) != 0) return null;
            WaterHelper.AddMaxLiquid(bottle, liquidId);
            ready = bottle.ReadTagInt(Liquid.GetCurrentPartFromId(liquidId)) == capacity
                && WaterHelper.GetCurrentCapacityUL(bottle) == capacity;
            return ready ? bottle : null;
        }
        finally
        {
            if (!ready) CompanyVisitors.DiscardUnshipped(bottle);
        }
    }
}
