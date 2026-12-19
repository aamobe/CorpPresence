using System;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace CorpPresence;

internal static class GameResources
{
    // 韩语缺键回退按工坊 1.4.5 的 GameResources 恢复，来源见 docs/releases/1.4.5.md。
    private sealed class KoreanWaterLookup
    {
        public bool English;
        public bool Completed;
        public bool HasValue;
        public Exception Error;
    }
    private const string MechanicTable = "Mechanic";
    private const string PureWaterKey = "mech_condition_pure_water";
    private static AsyncOperationHandle<StringTable> _mechanic;
    private static KoreanWaterLookup _koreanWater;
    private static string _requestedLocale;
    private static long _generation;
    public static bool Ready { get; private set; }
    public static long Generation => _generation;

    public static void Begin() { unchecked { _generation++; } Reset(); }
    public static void Reset() { Ready = false; _requestedLocale = null; _mechanic = default; _koreanWater = null; }

    public static bool Poll()
    {
        if (Ready) return true;
        var initialization = LocalizationSettings.InitializationOperation;
        if (!initialization.IsValid() || !initialization.IsDone) return false;
        if (initialization.Status != AsyncOperationStatus.Succeeded)
            throw new InvalidOperationException("本地化系统初始化失败", initialization.OperationException);
        var locale = LocalizationSettings.SelectedLocale;
        if (locale == null) return false;
        // The main menu can save and apply a new language while this table is loading.
        string startupLocale = ResolveMenuStartupLocale();
        if (locale.Identifier.Code != startupLocale) return false;

        if (_requestedLocale != startupLocale)
        {
            // StringDatabase owns its cached handle. Never release a borrowed handle.
            _mechanic = LocalizationSettings.StringDatabase.GetTableAsync(MechanicTable, locale);
            _koreanWater = null;
            _requestedLocale = startupLocale;
        }
        if (!_mechanic.IsValid()) throw new InvalidOperationException("Mechanic 表句柄失效，停止公司初始化");
        if (!_mechanic.IsDone) return false;
        if (_mechanic.Status != AsyncOperationStatus.Succeeded || _mechanic.Result == null)
            throw new InvalidOperationException("Mechanic 表加载失败", _mechanic.OperationException);
        if (_mechanic.Result.LocaleIdentifier.Code != startupLocale)
            throw new InvalidOperationException("Mechanic 表语言与游戏启动语言不符");
        if (_mechanic.Result.GetEntry(PureWaterKey) == null)
        {
            if (startupLocale != "ko")
                throw new InvalidOperationException("Mechanic 表缺少 mech_condition_pure_water");
            _koreanWater ??= RequestWater(locale);
            if (!_koreanWater.Completed) return false;
            if (!_koreanWater.HasValue && !_koreanWater.English && _koreanWater.Error == null)
            {
                var english = LocalizationSettings.AvailableLocales?.Locales.Find(
                    candidate => candidate != null && candidate.Identifier.Code == "en");
                if (english != null)
                {
                    _koreanWater = RequestWater(english);
                    if (!_koreanWater.Completed) return false;
                }
            }
            if (!_koreanWater.HasValue)
                throw new InvalidOperationException("韩语 Mechanic 表缺少 mech_condition_pure_water，且游戏未提供可用的回退文本", _koreanWater.Error);
        }
        Ready = true;
        return true;
    }

    private static KoreanWaterLookup RequestWater(Locale locale)
    {
        var lookup = new KoreanWaterLookup { English = locale.Identifier.Code == "en" };
        var request = LocalizationSettings.StringDatabase.GetTableEntryAsync(MechanicTable, PureWaterKey, locale);
        request.Completed += result =>
        {
            lookup.HasValue = result.Status == AsyncOperationStatus.Succeeded &&
                !string.IsNullOrWhiteSpace(result.Result.Entry?.Value);
            lookup.Error = result.OperationException;
            lookup.Completed = true;
        };
        return lookup;
    }

    private static string ResolveMenuStartupLocale()
    {
        // Match the vanilla startup dropdown, which falls back to English for unknown codes.
        return LocHelper.ResolveStartupLocale() switch
        {
            "zh" => "zh", "ru" => "ru", "de" => "de", "ja" => "ja",
            "fr" => "fr", "es" => "es", "pl" => "pl", "ko" => "ko",
            _ => "en",
        };
    }
}
