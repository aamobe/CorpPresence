namespace CorpPresence;

internal static class FoundryPreview
{
    internal static System.Func<bool> CurrentRoute { private get; set; }

    internal static bool Enabled =>
#if LOWER_FOUNDRY_PREVIEW
        CurrentRoute?.Invoke() == true;
#else
        false;
#endif
}
