using CorpPresence.Malice;

namespace CorpPresence;

internal static partial class StoryGuide
{
    private static void FactionProgress(GuideProgress view, string id, int cash, bool propertyPaid)
    {
        var ms = MaliceState.Get();
        int chapter = view.Chapter;
        if (ms == null) return;
        if (id == "envoy" && ms.Envoy?.Agent == true || id == "rebel" && ms.Rebel is { Done: >= 5, RepCert: true })
        {
            Finish(view);
            return;
        }
        if (id == "envoy" && ms.Envoy is { } ended && (ended.Gone || ended.Ch3 == "refused"))
        {
            view.Chapter = 0;
            view.Title = L.K("ui.storyGuide.ended", "此路线已结束", "This route has ended");
            return;
        }
        view.Check(Malice.Malice.On, L.K("ui.storyGuide.mode", "已开启恶意巨企模式", "Corporate Malice mode enabled"));
        if (chapter <= 0) return;
        if (id == "envoy" && ms.Envoy is { } e)
        {
            if (chapter == 1 && e.Aid == "")
            {
                view.Check(e.RichDay >= 0, L.K("ui.storyGuide.aidFunds", "已记录现金超过 3000 元", "Cash above 3000 recorded"));
                view.Check(Envoy.AidContactsReady(), L.K("ui.storyGuide.aidContacts", "已取得帕斯泰尔与卡迈克尔的有效名片", "Active Pastel and Carmicheal cards acquired"));
                view.Check(e.RichDay >= 0 && (cash < Envoy.PoorCash || StoreStation.GetDayCounter() >= e.RichDay + Envoy.RichWaitDays), L.K("ui.storyGuide.aidWait", "现金低于 2500 元，或达到 3000 元记录日后已过四天", "Cash below 2500 or four days since crossing 3000"));
            }
            else if (chapter == 2 && e.Ch2 == "" || chapter == 4 && e.Ch4 == "")
            {
                int required = chapter == 2 ? Envoy.Ch2Cash + 1 : Envoy.Ch4Cash;
                view.Check(cash >= required, L.F("ui.storyGuide.cashMinimum", "现金：{0} / {1} 元", "Cash: {0} / {1}", cash, required));
            }
            else if (chapter == 3) view.Check(propertyPaid, L.K("ui.storyGuide.property", "已付清店铺房款", "Shop mortgage paid off"));
            else if (chapter == 4 && e.Ch4 == "silent") view.Check(e.Coins.Count >= 5, L.F("ui.storyGuide.coins", "命运硬币：{0} / 5", "Fate Coins: {0} / 5", ms.Envoy.Coins.Count));
            else view.Check(true, L.K("ui.storyGuide.visitStage", "本章事件已启动", "Chapter event started"));
            view.Note(EnvoyPages()[chapter - 1]);
        }
        else if (id == "rebel" && ms.Rebel is { } r && chapter <= 5)
        {
            view.Check(ms.OdinMet && !Rebels.OdinUnavailable, L.K("ui.storyGuide.odin", "已结识奥丁，且可以联系", "Odin met and available"));
            if (r.Done > 0) view.Check(true, L.F("ui.storyGuide.chapterDone", "已完成第 {0} 章", "Chapter {0} complete", r.Done));
            int points = chapter switch { 1 => RebelStory.Ch1Points, 2 => RebelStory.Ch2Points, 3 => RebelStory.Ch3Points, _ => 0 };
            if (points > 0) view.Check(ms.RebelEarned >= points, L.F("ui.storyGuide.support", "累计助力点：{0} / {1}", "Lifetime support: {0} / {1}", ms.RebelEarned, points));
            if (chapter == 4) view.Check(ms.Envoy?.Ch3 == "refused", L.K("ui.storyGuide.refusal", "已拒绝撒该的招募", "Declined the envoy’s offer"));
            if (chapter == 5 && !r.Ch5)
            {
                int required = RebelStory.Ch5Cash;
                view.Check(cash >= required, L.F("ui.storyGuide.cashMinimum", "现金：{0} / {1} 元", "Cash: {0} / {1}", cash, required));
            }
            if (chapter == 5 && r.Ch5 && ms.Envoy != null) view.Check(ms.Envoy.Coins.Count >= 5, L.F("ui.storyGuide.coins", "命运硬币：{0} / 5", "Fate Coins: {0} / 5", ms.Envoy.Coins.Count));
            view.Note(RebelPages()[chapter - 1]);
        }
    }
}
