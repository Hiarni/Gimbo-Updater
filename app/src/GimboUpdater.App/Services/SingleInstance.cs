namespace GimboUpdater.App.Services;

/// <summary>Ein zweiter Start holt das laufende Fenster nach vorn und beendet sich.</summary>
public sealed class SingleInstance : IDisposable
{
    private readonly Mutex _mutex;
    private EventWaitHandle? _show;
    private readonly bool _owner;
    private RegisteredWaitHandle? _wait;

    /// <param name="wait">Nach einem Update beendet sich die alte Instanz gerade noch.</param>
    public SingleInstance(TimeSpan wait = default, string name = "GimboUpdater")
    {
        var show = $@"Local\{name}.Anzeigen";
        _mutex = new Mutex(false, $@"Local\{name}.Instanz");
        _owner = Take(wait);
        try
        {
            // die andere hört nicht mehr zu: sie beendet sich gerade (Downloads abbrechen, speichern). Dann ablösen statt mit ihr zu verschwinden
            if (!_owner && !EventWaitHandle.TryOpenExisting(show, out _show)) _owner = Take(TimeSpan.FromSeconds(8));
            _show ??= new EventWaitHandle(false, EventResetMode.AutoReset, show);
        }
        catch
        {
            // ohne Benachrichtigung weiter
        }
    }

    private bool Take(TimeSpan wait)
    {
        try
        {
            return _mutex.WaitOne(wait);
        }
        catch (AbandonedMutexException)
        {
            return true;
        }
    }

    public bool IsFirst => _owner;

    public void SignalFirst()
    {
        try { _show?.Set(); } catch { }
    }

    public void OnShow(Action show)
    {
        if (_show != null) _wait = ThreadPool.RegisterWaitForSingleObject(_show, (_, _) => show(), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    /// <summary>Beim Beenden als Erstes: weitere Starts sehen daran, dass diese Instanz geht.</summary>
    public void StopListening()
    {
        _wait?.Unregister(null);
        _wait = null;
        _show?.Dispose();
        _show = null;
    }

    public void Dispose()
    {
        StopListening();
        if (_owner)
        {
            try { _mutex.ReleaseMutex(); } catch { }
        }
        _mutex.Dispose();
    }
}
