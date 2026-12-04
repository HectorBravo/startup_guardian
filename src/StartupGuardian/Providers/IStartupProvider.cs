using HectorBravo.StartupGuardian.Models;

namespace HectorBravo.StartupGuardian.Providers;

/// <summary>Interface for providers that enumerate/modify startup items.</summary>
public interface IStartupProvider
{
    /// <summary>Scan and return all current items from this provider's locations.</summary>
    IEnumerable<StartupItem> Scan();

    /// <summary>Disable a specific item.</summary>
    void Disable(StartupItem item);

    /// <summary>Enable (re-enable) a specific item.</summary>
    void Enable(StartupItem item);

    /// <summary>Delete a specific item permanently.</summary>
    void Delete(StartupItem item);

    /// <summary>Add a new item with the given data.</summary>
    void Add(string name, string command, string comment, LocationKind location);
}
