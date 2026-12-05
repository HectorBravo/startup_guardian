using HectorBravo.StartupGuardian.Models;
using HectorBravo.StartupGuardian.Providers;

namespace HectorBravo.StartupGuardian.Monitors;

/// <summary>Kind of startup change the monitor detected.</summary>
public enum MonitorChange { New, Enabled, Disabled, Modified }

/// <summary>
/// Periodically rescans all startup locations and raises an event when an item appears
/// (New) or flips between enabled/disabled. Uses a System.Threading.Timer with proper
/// disposal (no handle leaks) and a Key -> IsEnabled baseline.
/// </summary>
public sealed class RealtimeMonitor : IDisposable
{
    private readonly System.Threading.Timer _timer;
    private Dictionary<string, BaseEntry> _baseline = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<IStartupProvider> _providers;
    private readonly object _lock = new();
    private bool _disposed;
    private int _scanning; // re-entrancy guard (task d): a slow scan must not overlap the next tick

    /// <summary>Baseline snapshot entry: enabled state + change signature + command
    /// (the command is carried so Modified alerts can show the previous value, task f).</summary>
    private sealed record BaseEntry(bool Enabled, string Sig, string Command);

    /// <summary>Raised on the thread pool when a new/enabled/disabled/modified item is detected.
    /// The third argument is the previous command for Modified changes (null otherwise).</summary>
    public event Action<StartupItem, MonitorChange, string?>? ItemChanged;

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

    private Dictionary<string, BaseEntry> BuildSnapshot()
    {
        var map = new Dictionary<string, BaseEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var provider in _providers)
        {
            try { foreach (var item in provider.Scan()) map[item.Key] = new BaseEntry(item.IsEnabled, item.ChangeSig, item.Command); }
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
            var current = new Dictionary<string, BaseEntry>(StringComparer.OrdinalIgnoreCase);
            var changes = new List<(StartupItem item, MonitorChange kind, string? prevCommand)>();
            foreach (var provider in _providers)
            {
                try
                {
                    foreach (var item in provider.Scan())
                    {
                        current[item.Key] = new BaseEntry(item.IsEnabled, item.ChangeSig, item.Command);
                        lock (_lock)
                        {
                            if (!_baseline.TryGetValue(item.Key, out var prev))
                                changes.Add((item, MonitorChange.New, null));
                            else if (prev.Enabled != item.IsEnabled)
                                changes.Add((item, item.IsEnabled ? MonitorChange.Enabled : MonitorChange.Disabled, null));
                            else if (prev.Sig != item.ChangeSig)
                                changes.Add((item, MonitorChange.Modified, prev.Command));
                        }
                    }
                }
                catch { }
            }

            if (changes.Count == 0) return;

            lock (_lock)
                foreach (var (item, _, _) in changes)
                    _baseline[item.Key] = new BaseEntry(item.IsEnabled, item.ChangeSig, item.Command);

            foreach (var (item, kind, prev) in changes)
            {
                ItemChanged?.Invoke(item, kind, prev);
            }
        }
        catch { /* monitor must never throw across the timer */ }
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