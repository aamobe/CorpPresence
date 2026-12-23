namespace CorpPresence;

// Native inventory, wallet and UI callbacks can call back synchronously into another service.
internal static class CompanyTransaction
{
    [System.ThreadStatic] private static bool _busy;
    [System.ThreadStatic] private static PlayerStore _saveStore;
    [System.ThreadStatic] private static StoreSession _saveSession;
    [System.ThreadStatic] private static System.Action _deferredSave;
    [System.ThreadStatic] private static System.Action _deferredDaytimeSave;

    internal static bool TryEnter(PlayerStore saveStore = null)
    {
        if (_busy) return false;
        _busy = true;
        try
        {
            if (saveStore != null)
            {
                _saveSession = StoreSession.Capture();
                _saveStore = saveStore;
            }
            return true;
        }
        catch { Exit(); throw; }
    }

    internal static bool DeferSave(PlayerStore store, System.Action save,
        System.Func<PlayerStore, System.Action> captureDaytime = null)
    {
        if (store == null || !ReferenceEquals(store, _saveStore) || !_saveSession.IsCurrent) return false;
        // A full save takes precedence over a daytime checkpoint in either request order.
        if (_deferredSave == null)
        {
            var daytime = captureDaytime?.Invoke(store);
            if (daytime == null) _deferredSave = save;
            else _deferredDaytimeSave ??= daytime;
        }
        return true;
    }

    internal static void Exit()
    {
        var save = _deferredSave ?? _deferredDaytimeSave;
        var session = _saveSession;
        _deferredSave = _deferredDaytimeSave = null;
        _saveStore = null;
        _saveSession = default;
        _busy = false;
        if (save != null && session.IsCurrent) save();
    }
}
