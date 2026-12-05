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

/// <summary>Which tab an item belongs to.</summary>
public enum ItemCategory { Apps, Services, Tasks }

/// <summary>Publisher verification state — drives row color (Autoruns scheme).</summary>
public enum PublisherKind { Unknown, Microsoft, Other, NotVerified, FileNotFound }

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
    public ItemCategory Category { get; init; } = ItemCategory.Apps;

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

    // ---- Autoruns-style enrichment (S1) ----
    /// <summary>Executable image path, split from arguments.</summary>
    public string ImagePath { get; set; } = "";
    /// <summary>Command-line arguments (everything after the image path).</summary>
    public string Arguments { get; set; } = "";
    /// <summary>Description from the file's version info (or task/service description).</summary>
    public string Description { get; set; } = "";
    /// <summary>Publisher name (certificate org or CompanyName).</summary>
    public string Publisher { get; set; } = "";
    /// <true> if the image has a valid digital signature.</true>
    public bool IsVerified { get; set; }
    /// <summary>Verification classification for row coloring.</summary>
    public PublisherKind Kind { get; set; } = PublisherKind.Unknown;
    private string _fileHash = "";
    /// <summary>SHA256 of the image (empty if file missing). Drives VT cache + change reset.
    /// Assigning a hash also refreshes VtReportUrl so the UI can deep-link to the report.</summary>
    public string FileHash
    {
        get => _fileHash;
        set
        {
            _fileHash = value;
            if (!string.IsNullOrEmpty(value))
                VtReportUrl = "https://www.virustotal.com/gui/file/" + value;
        }
    }
    /// <summary>Direct VirusTotal report URL for the item's SHA256.
    /// Set automatically whenever a SHA256 is computed for this item.</summary>
    public string VtReportUrl { get; set; } = "";
    /// <summary>Service start mode: 'Automatic', 'Manual', 'Disabled', 'Automatic Delayed Start',
    /// 'Boot Start' or 'System Start'. Empty for tasks and registry items.</summary>
    public string StartMode { get; set; } = "";
    /// <summary>Account the service logs on as (services tab only).</summary>
    public string LogOnUser { get; set; } = "";
    /// <summary>True when the referenced image file does not exist.</summary>
    public bool FileNotFound { get; set; }
    /// <summary>True when the image path contains spaces but the command left it unquoted (fix candidate).</summary>
    public bool NeedsQuotes { get; set; }
    /// <summary>Path to load the display icon from.</summary>
    public string? IconPath { get; set; }
    /// <summary>When the item's command/hash last changed (from persisted state; display only).</summary>
    public DateTime? LastChange { get; set; }
    /// <summary>VirusTotal score e.g. "1/70"; "" if unchecked, "N/A" if no key, "…" if checking.</summary>
    public string VtScore { get; set; } = "";
    /// <summary>True when the user whitelisted this task/service: change alerts are suppressed (task j).</summary>
    public bool Whitelisted { get; set; }

    /// <summary>Last task run time (Scheduled Tasks tab).</summary>
    public string LastTaskRun { get; set; } = "";
    /// <summary>Last task result (Scheduled Tasks tab).</summary>
    public string LastTaskResult { get; set; } = "";

    /// <summary>Unique key for change detection. The '!' disable-prefix (registry values and
    /// startup-folder files) is stripped so enable/disable flips keep the SAME key (otherwise
    /// a disabled item looks like a brand-new one and the monitor never reports them).</summary>
    public string Key => IsRegistry
        ? $"REG|{RegistryPath}|{ValueName?.TrimStart('!')}"
        : IsFolder
            ? $"FOLD|{StripBang(FilePath)}"
            : IsTask
                ? $"TASK|{TaskPath}"
                : $"SVC|{ServiceName}";

    private static string? StripBang(string? path)
    {
        if (string.IsNullOrEmpty(path)) return path;
        var name = Path.GetFileName(path);
        if (name.Length == 0 || name[0] != '!') return path;
        return path[..(path.Length - name.Length)] + name[1..];
    }

    /// <summary>Signature used to detect that an item's definition changed. The enabled
    /// state is part of it so a Task-Manager-style disable (StartupApproved) — where the
    /// command string itself never changes — still raises an alert (b/s).</summary>
    public string ChangeSig => $"{(IsEnabled ? "E" : "D")}|{Command}|{(!string.IsNullOrEmpty(FileHash) ? FileHash : "")}";
}

