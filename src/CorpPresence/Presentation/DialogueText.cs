namespace CorpPresence;

internal static class DialogueText
{
    internal static System.Func<bool> ReadPreference { private get; set; }
    internal static bool Enabled => ReadPreference?.Invoke() == true;

    internal static string Action(string key, string zh, string en)
    {
        string action = L.K(key, zh, en);
        return L.En ? "<i>(" + action + ")</i>" : "<i>（" + action + "）</i>";
    }

    internal static string Prefix(string line, string key, string zh, string en) =>
        Enabled ? Action(key, zh, en) + (L.En ? " " : "") + line : line;
}
