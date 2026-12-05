using HectorBravo.StartupGuardian.Models;
using HectorBravo.StartupGuardian.Providers;

namespace HectorBravo.StartupGuardian.Monitors;

/// <summary>Kind of startup change the monitor detected.</summary>
public enum MonitorChange { New, Enabled, Disabled }

/// <summary>
/// Periodically rescans all startup locations and raises an event when an item appears
/// (New) or flips between enabled/disabled. Uses a System.Threading.Timer with proper
/// disposal (no handle leaks) and a Key -> IsEnabled baseline.
/// </summary>
public sealed class RealtimeMonitor : IDisposable
{
    private readonly System.Threading.Timer _timer;
    private Dictionary<string, bool> _baseline = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<IStartupProvider> _providers;
    private readonly object _lock = new();
    private bool _disposed;
    private int _scanning; // re-entrancy guard (task d): a slow scan must not overlap the next tick

    /// <summary>Raised on the thread pool when a new/enabled/disabled item is detected.</summary>
    public event Action<StartupItem, MonitorChange>? ItemChanged;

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

    public void Stop() { lock (_lock) { IsRunning = false; _timer.Change(Timeout.Infinite, Timeout.Infinite); } }

    public void UpdateBaseline() { lock (_lock) { _baseline = BuildSnapshot(); } }

    private Dictionary<string, bool> BuildSnapshot()
    {
        var map = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        foreach (var provider in _providers)
        {
            try { foreach (var item in provider.Scan()) map[item.Key] = item.IsEnabled; }
            catch { }
        }
        return map;
    }

    private void ScanCallback(object? state)
    {
        if (_disposed) return;
        if (Interlocked.CompareExchange(ref _scanning, 1, 0) != 0) return; // previous scan still running
        try
        {
            var current = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            var changes = new List<(StartupItem item, MonitorChange kind)>();

            foreach (var provider in _providers)
            {
                try
                {
                    foreach (var item in provider.Scan())
                    {
                        current[item.Key] = item.IsEnabled;
                        lock (_lock)
                        {
                            if (!_baseline.ContainsKey(item.Key))
                                changes.Add((item, MonitorChange.New));
                            else if (_baseline[item.Key] != item.IsEnabled)
                                changes.Add((item, item.IsEnabled ? MonitorChange.Enabled : MonitorChange.Disabled));
                        }
                    }
                }
                catch { }
            }

            if (changes.Count == 0) return;

            lock (_lock)
                foreach (var (item, _) in changes)
                    _baseline[item.Key] = item.IsEnabled;

            foreach (var (item, kind) in changes)
                ItemChanged?.Invoke(item, kind);
        }
        catch { }
        finally { Volatile.Write(ref _scanning, 0); }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _timer.Change(Timeout.Infinite, Timeout.Infinite);
        _timer.Dispose();
    }
}