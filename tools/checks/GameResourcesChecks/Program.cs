using CorpPresence;
using UnityEngine.Localization.Settings;

foreach (var code in new[] { "en", "zh", "ru", "de", "ja", "fr", "es", "pl", "ko" }) {
    GameResources.Begin();
    LocHelper.Startup = code;
    LocalizationSettings.SelectedLocale = new() { Identifier = new(code) };
    LocalizationSettings.StringDatabase.Requests = 0;
    if (!GameResources.Poll() || !GameResources.Ready) throw new Exception("Startup remains blocked for " + code);
    if (LocalizationSettings.StringDatabase.LastLocale != code) throw new Exception("Wrong table locale: " + code);
    Console.WriteLine("PASS startup completes with matching Mechanic table: " + code);
}
GameResources.Begin();
LocHelper.Startup = "ko";
LocalizationSettings.SelectedLocale = new() { Identifier = new("en") };
LocalizationSettings.StringDatabase.Requests = 0;
if (GameResources.Poll() || LocalizationSettings.StringDatabase.Requests != 0) throw new Exception("Requested a table before the game applied its selected language");
LocalizationSettings.SelectedLocale = new() { Identifier = new("ko") };
if (!GameResources.Poll()) throw new Exception("Startup did not resume after Korean selection completed");
Console.WriteLine("PASS startup waits for language selection then resumes for Korean");

var database = LocalizationSettings.StringDatabase;
database.MissingWater = true;
GameResources.Begin();
if (GameResources.Poll() || GameResources.Poll() || database.Pending.Count != 1)
    throw new Exception("Korean lookup must wait without starting duplicate requests");
database.Finish("ko", null);
if (GameResources.Poll()) throw new Exception("Startup advanced before English fallback completed");
database.Finish("en", "Pure water");
if (!GameResources.Poll()) throw new Exception("English fallback did not unblock Korean startup");
Console.WriteLine("PASS missing Korean entry waits for English fallback");

GameResources.Begin();
if (GameResources.Poll()) throw new Exception("Previous lookup leaked into new session");
database.Finish("ko", "물");
if (!GameResources.Poll() || database.Pending.Count != 0) throw new Exception("Unnecessary English fallback");
Console.WriteLine("PASS resolved Korean lookup needs no English request");

GameResources.Begin();
GameResources.Poll();
database.Finish("ko", null);
GameResources.Poll();
database.Finish("en", "  ");
ExpectFailure();
GameResources.Begin();
LocHelper.Startup = "fr";
LocalizationSettings.SelectedLocale = new() { Identifier = new("fr") };
ExpectFailure();
Console.WriteLine("PASS empty fallback and missing non-Korean entries remain errors");

void ExpectFailure()
{
    try { GameResources.Poll(); }
    catch (InvalidOperationException) when (!GameResources.Ready && database.Pending.Count == 0) { return; }
    throw new Exception("Expected an unavailable water entry to block startup");
}

internal static class LocHelper { internal static string Startup = "en"; public static string ResolveStartupLocale() => Startup; }
namespace UnityEngine.Localization
{
    public readonly record struct LocaleIdentifier(string Code);
    public sealed class Locale { public LocaleIdentifier Identifier; }
}
namespace UnityEngine.ResourceManagement.AsyncOperations
{
    public enum AsyncOperationStatus { None, Succeeded, Failed }
    public sealed class AsyncOperationHandle<T>
    {
        public T Result;
        public event Action<AsyncOperationHandle<T>> Completed;
        public void Finish(T result) { Result = result; Completed?.Invoke(this); }
        public bool IsDone => true;
        public bool IsValid() => Result != null;
        public AsyncOperationStatus Status => AsyncOperationStatus.Succeeded;
        public Exception OperationException => null;
    }
}
namespace UnityEngine.Localization.Tables
{
    public sealed class StringTable
    {
        public UnityEngine.Localization.LocaleIdentifier LocaleIdentifier;
        public bool MissingWater;
        public object GetEntry(string key) => !MissingWater && key == "mech_condition_pure_water" ? new object() : null;
    }
}
namespace UnityEngine.Localization.Settings
{
    using UnityEngine.ResourceManagement.AsyncOperations;
    using UnityEngine.Localization.Tables;
    public static class LocalizationSettings
    {
        public static AsyncOperationHandle<object> InitializationOperation => new() { Result = new() };
        public static UnityEngine.Localization.Locale SelectedLocale;
        public static readonly TableDatabase StringDatabase = new();
        public static readonly LocaleList AvailableLocales = new();
    }
    public sealed class LocaleList { public List<Locale> Locales = new() { new() { Identifier = new("en") } }; }
    public record EntryValue(string Value);
    public record LookupResult(EntryValue Entry);
    public sealed class TableDatabase
    {
        public bool MissingWater;
        public readonly Queue<(string Code, AsyncOperationHandle<LookupResult> Handle)> Pending = new();
        public AsyncOperationHandle<LookupResult> GetTableEntryAsync(string table, string key, Locale locale)
        {
            if (table != "Mechanic" || key != "mech_condition_pure_water") throw new Exception("Unexpected entry");
            var handle = new AsyncOperationHandle<LookupResult>();
            Pending.Enqueue((locale.Identifier.Code, handle));
            return handle;
        }
        public void Finish(string code, string value)
        {
            var request = Pending.Dequeue();
            if (request.Code != code) throw new Exception("Unexpected locale " + request.Code);
            request.Handle.Finish(new(value == null ? null : new(value)));
        }
        public int Requests;
        public string LastLocale;
        public AsyncOperationHandle<StringTable> GetTableAsync(string table, UnityEngine.Localization.Locale locale)
        {
            Requests++; LastLocale = locale.Identifier.Code;
            if (table != "Mechanic") throw new Exception("Unexpected table");
            return new() { Result = new() { LocaleIdentifier = locale.Identifier, MissingWater = MissingWater } };
        }
    }
}
