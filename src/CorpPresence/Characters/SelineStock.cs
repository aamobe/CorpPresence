using System;

namespace CorpPresence;

internal static class SelineStock
{
    internal const int CandleChapter = 2;
    internal const int EssenceChapter = 3;

    internal static string[] Daily(int chapter, string[] perfumes)
    {
        if (chapter < CandleChapter) return perfumes;
        int featured = chapter >= EssenceChapter ? 2 : 1;
        var stock = new string[featured + perfumes.Length];
        stock[0] = "@candle";
        if (featured == 2) stock[1] = "@elixir";
        Array.Copy(perfumes, 0, stock, featured, perfumes.Length);
        return stock;
    }
}
