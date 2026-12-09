using System.Collections.Generic;
using CorpPresence.Malice;

namespace CorpPresence;

internal sealed class GuideProgress
{
    internal int Chapter;
    internal bool Complete;
    internal string Title;
    internal readonly List<(bool? Met, string Text)> Rows = new();

    internal void Check(bool met, string text) => Rows.Add((met, text));
    internal void Note(string text) { if (!string.IsNullOrEmpty(text)) Rows.Add((null, text)); }
}

internal static partial class StoryGuide
{
    private static string CompleteLabel => L.K("ui.storyGuide.complete", "全部已完成", "All stages complete");

    internal static GuideProgress Progress(Company company)
    {
        var store = SaveSlot.CurrentStore;
        var root = CorpState.Get();
        var view = new GuideProgress { Title = L.K("ui.storyGuide.noStore", "进入店铺后可查看此存档的进度。", "Enter the shop to see progress for this save.") };
        if (store == null || root == null) return view;
        int chapter = CurrentChapter(company);
        view.Chapter = chapter;
        view.Title = chapter > 0 ? L.F("ui.storyGuide.objective", "接下来关注第 {0} 章", "Next objective: chapter {0}", chapter) : L.K("ui.storyGuide.noChapter", "当前没有待推进的剧情章节。可返回电话继续使用公司服务。", "No story chapter is pending. Company services remain available by phone.");
        if (company.Id is "envoy" or "rebel")
        {
            FactionProgress(view, company.Id, store.GetCash(), store.IsPropertyPaid);
            return view;
        }

        var character = Engine.Find(company.CharacterId);
        if (character == null) return view;
        root.Characters.TryGetValue(character.Id, out var state);
        state ??= (character.Id == "seline" ? root.Seline : null) ?? new CharacterState();
        if (chapter > 0 && chapter <= character.Chapters)
            VisitConditions(view, character, state, store.GetCash(), root);
        else if (character.Chapters > 0)
        {
            bool finished = true;
            for (int i = 1; i <= character.Chapters; i++)
                finished &= character.IsSide(i) ? state.SideDone.Contains(i) : state.Chapter >= i;
            if (finished) Finish(view);
        }

        if (state.PendingKind == "daily" && state.PendingDay >= 0) view.Note(L.F("ui.storyGuide.dailyDay", "日常来访已预约在第 {0} 天。", "Routine visit booked for day {0}.", state.PendingDay));
        if (company is SolanaCo) view.Note(L.F("ui.storyGuide.selineDisplay", "瑟琳日常来访带货：完成第 {0} 章后带香薰蜡烛，完成第 {1} 章后再带名流精华。请给柜台留出空位。", "On routine visits Seline brings a scented candle after chapter {0} and adds Socialite Essence after chapter {1}. Leave room on the counter.", SelineStock.CandleChapter, SelineStock.EssenceChapter));
        return view;
    }

    private static void Finish(GuideProgress view)
    {
        view.Complete = true;
        view.Title = CompleteLabel;
    }

    private static void VisitConditions(GuideProgress view, Character character, CharacterState state, int cash, CorpState root)
    {
        int chapter = view.Chapter;
        if (state.PendingKind == "ch" + chapter && state.PendingDay >= 0 && Engine.CanQueue(character, state, root))
        {
            view.Check(true, L.F("ui.storyGuide.booked", "剧情来访已预约在第 {0} 天。", "Story visit booked for day {0}.", state.PendingDay));
            return;
        }
        int prior = character.IsSide(chapter) ? character.SideAfter(chapter) : character.PrevMain(chapter);
        if (prior > 0) view.Check(state.Chapter >= prior, L.F("ui.storyGuide.prereq", "前置章节：第 {0} 章", "Prior chapter: {0}", prior));
        int threshold = character.Thresholds[chapter - 1];
        if (threshold != int.MinValue)
        {
            int rep = character.Rep();
            view.Check(rep >= threshold, L.F("ui.storyGuide.repNow", "{0}声望：当前 {1}，需要 {2}。", "{0} reputation: {1} now, {2} required.", Faction(character), rep, threshold));
        }
        string extra = Extra(character.Id, chapter);
                {
            if (character.IsBuyChapter(chapter))
            {
                int held = character.BuyGoodsHeld();
                view.Check(held >= character.BuyGoodsNeeded, L.F("ui.storyGuide.goodsNow", "可收购物品：店内 {0} 件，需要 {1} 件。", "Eligible goods in the shop: {0} of {1}.", held, character.BuyGoodsNeeded));
            }
            else
            {
                int required = character.CashFor(chapter);
                if (required != int.MinValue) view.Check(cash > required, L.F("ui.storyGuide.cashNow", "现金：当前 {0} 元，需超过 {1} 元。", "Cash: {0} now, must exceed {1}.", cash, required));
            }
            if (character.IsSide(chapter) && extra.Length != 0)
            {
                int previousRows = view.Rows.Count;
                bool allowed = character.SideAllowed(chapter, view.Check);
                if (view.Rows.Count == previousRows) view.Check(allowed, extra);
            }
            else view.Note(extra);
        }
        if (state.LastStoryDay >= 0)
        {
            long earliest = (long)state.LastStoryDay + Settings.StoryGap(character);
            view.Check(StoreStation.GetDayCounter() + 1L >= earliest, L.F("ui.storyGuide.gapDay", "按当前剧情间隔，下次剧情来访最早在第 {0} 天。", "With the current story interval, the next story visit is possible from day {0}.", earliest));
        }
        view.Note(L.K("ui.storyGuide.bookingTime", "关店时检查条件，满足后安排来访；每日人数上限可能让来访顺延。", "Visits are checked at closing. The daily visitor limit may delay a booking."));
    }


}
