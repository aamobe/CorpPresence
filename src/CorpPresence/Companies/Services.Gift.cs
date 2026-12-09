using System.Collections.Generic;

namespace CorpPresence;

internal static partial class Services
{
    public const int AutoGiftFee = 50;

    public static bool GiftReady(CompanyState s) => s != null && s.GiftWeek != PeriodIndex("gift", 7);

    private static string GiftAccess(Company c, CompanyState state)
    {
        if (c?.Id != "solana" || state?.Orders == null || StoreSession.CompanyProgressPaused)
            return L.K("companies.services.special.claimGift.saveNotReady", "存档未就绪", "Save not ready");
        if (c.Tier(state) < 3)
            return L.K("companies.services.gift.blackGoldRequired", "仅限黑金会员。", "Black Gold membership required.");
        return OrderBlocked(c) ?? Pay(c, 0, "gift");
    }

    public static string SetAutoGift(Company c, bool enabled)
    {
        CompanyState state = Companies.StateOf(c);
        string error = enabled ? GiftAccess(c, state) : Pay(c, 0, "gift");
        if (error != null) return error;
        if (c?.Id != "solana" || state == null)
            return L.K("companies.services.special.claimGift.saveNotReady", "存档未就绪", "Save not ready");
        state.AutoGift = enabled;
        return null;
    }

    public static void AutoClaimSolanaGift()
    {
        if (StoreSession.CompanyProgressPaused) return;
        Company c = Companies.Find("solana");
        CompanyState state = c == null ? null : Companies.StateOf(c);
        if (state?.AutoGift != true || !GiftReady(state)) return;
        ClaimGift(c, automatic: true);
    }

    public static string ClaimGift(Company c) => ClaimGift(c, automatic: false);

    private static string ClaimGift(Company c, bool automatic)
    {
        if (!CompanyTransaction.TryEnter(SaveSlot.CurrentStore))
            return L.K("companies.services.special.claimGift.giftNotReady", "赠礼暂未就绪", "Gift not ready");
        try
        {
            CompanyState state = Companies.StateOf(c);
            StoreSession session = StoreSession.Capture();
            string error = GiftAccess(c, state);
            if (error != null) return error;
            int period = PeriodIndex("gift", 7);
            if (state.GiftWeek == period)
                return L.K("companies.services.special.claimGift.alreadyClaimedThisPeriod", "这一期已经领过了", "Already claimed for this period");
            var store = SaveSlot.CurrentStore;
            if (automatic && !store.CanPay(AutoGiftFee))
                return L.K("companies.services.pay.notEnoughCash", "现金不够", "Not enough cash");
            var order = new Order { Day = Day + 1, Kind = "gift", Items = new List<string> { "pheromone_perfume" } };
            // Allocate before debiting; the transaction defers native save callbacks until bookkeeping finishes.
            if (state.Orders.Count == state.Orders.Capacity) state.Orders.Capacity = state.Orders.Count + 1;
            if (!session.IsCurrent)
                return L.K("companies.services.special.claimGift.saveNotReady", "存档未就绪", "Save not ready");
            // Fixed cash service fee: no company price multiplier, vouchers or credit borrowing.
            if (automatic) CompanyMoney.Pay(store, AutoGiftFee);
            state.Orders.Add(order);
            state.GiftWeek = period;
            if (automatic)
                try { ModLog.Info($"索拉纳香水自动代领：已付 {AutoGiftFee}₵，第 {order.Day} 天配送 1 瓶。"); } catch { }
            return null;
        }
        finally { CompanyTransaction.Exit(); }
    }
}
