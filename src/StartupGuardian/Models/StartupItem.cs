namespace HectorBravo.StartupGuardian.Models;

/// <summary>Describes a startup location type.</summary>
public enum LocationKind
{
    RegistryUserRun,
    RegistryUserRunOnce,
    RegistryMachineRun,
    RegistryMachineRunOnce,
    RegistryMachineRunOnce32,
    RegistryWinlogonUserinit,
    RegistryWinlogonShell,
    RegistryAppInitDlls,
    StartupFolderUser,
    StartupFolderCommon,
    ScheduledTask,
    Service
}

/// <summary>A single startup item found by scanning the system.</summary>
public sealed class StartupItem
{
    public required string Name { get; init; }
    public required string Command { get; init; }
    public required LocationKind Location { get; set; }
    public string LocationDisplay { get; init; } = "";
    public string Comment { get; set; } = "";
    public bool IsEnabled { get; set; }
    public bool IsRegistry { get; init; }
    public bool IsFolder { get; init; }
    public bool IsTask { get; init; }
    public bool IsService { get; init; }

    /// <summary>Registry path (for HKCU/HKLM items).</summary>
    public string? RegistryPath { get; set; }
    /// <summary>Registry value name.</summary>
    public string? ValueName { get; set; }
    /// <summary>File path (for startup folder items).</summary>
    public string? FilePath { get; set; }
    /// <summary>Task path for scheduled tasks.</summary>
    public string? TaskPath { get; init; }
    /// <summary>Service name.</summary>
    public string? ServiceName { get; init; }
    /// <summary>Original start type for services (for restore on enable).</summary>
    public string? OriginalServiceStartType { get; init; }

    /// <summary>Unique key for change detection.</summary>
    public string Key => IsRegistry
        ? $"REG|{RegistryPath}|{ValueName}"
        : IsFolder
            ? $"FOLD|{FilePath}"
            : IsTask
                ? $"TASK|{TaskPath}"
                : $"SVC|{ServiceName}";
}
