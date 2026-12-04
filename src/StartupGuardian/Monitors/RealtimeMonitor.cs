using HectorBravo.StartupGuardian.Models;
using HectorBravo.StartupGuardian.Providers;

namespace HectorBravo.StartupGuardian.Monitors;

/// <summary>
/// Periodically rescans all startup locations and fires an event when new items appear.
/// Uses a System.Threading.Timer with proper disposal — no handle leaks.
/// </summary>
public sealed class RealtimeMonitor : IDisposable
{
    private readonly System.Threading.Timer _timer;
    private HashSet<string> _baseline = new();
    private readonly List<IStartupProvider> _providers;
    private readonly object _lock = new();
    private bool _disposed;

    /// <summary>Fired on the thread pool when a new startup item is detected.</summary>
    public event Action<StartupItem>? NewItemDetected;

    public bool IsRunning { get; private set; }

    public RealtimeMonitor(IEnumerable<IStartupProvider> providers)
    {
        _providers = providers.ToList();
        _timer = new System.Threading.Timer(ScanCallback, null, Timeout.Infinite, Timeout.Infinite);
    }

    public void Start()
    {
        lock (_lock)
        {
            _baseline = BuildSnapshot();
            IsRunning = true;
            _timer.Change(TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(3));
        }
    }

    public void Stop()
    {
        lock (_lock)
        {
            IsRunning = false;
            _timer.Change(Timeout.Infinite, Timeout.Infinite);
        }
    }

    /// <summary>Update the baseline after user explicitly allows a change.</summary>
    public void UpdateBaseline()
    {
        lock (_lock) { _baseline = BuildSnapshot(); }
    }

    private HashSet<string> BuildSnapshot()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var provider in _providers)
        {
            try
            {
                foreach (var item in provider.Scan())
                    set.Add(item.Key);
            }
            catch { }
        }
        return set;
    }

    private void ScanCallback(object? state)
    {
        if (_disposed) return;
        try
        {
            var current = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var newItems = new List<StartupItem>();

            foreach (var provider in _providers)
            {
                try
                {
                    foreach (var item in provider.Scan())
                    {
                        current.Add(item.Key);
                        if (!_baseline.Contains(item.Key))
                            newItems.Add(item);
                    }
                }
                catch { }
            }

            if (newItems.Count == 0) return;

            lock (_lock)
            {
                foreach (var item in newItems)
                    _baseline.Add(item.Key); // don't re-alert
            }

            foreach (var item in newItems)
                NewItemDetected?.Invoke(item);
        }
        catch { }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _timer.Change(Timeout.Infinite, Timeout.Infinite);
        _timer.Dispose();
    }
}
