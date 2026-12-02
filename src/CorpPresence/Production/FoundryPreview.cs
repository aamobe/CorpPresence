namespace CorpPresence;

internal static class FoundryPreview
{
    internal static bool Enabled =>
#if LOWER_FOUNDRY_PREVIEW
        true;
#else
        false;
#endif
}
