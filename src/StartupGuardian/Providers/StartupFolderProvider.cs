using HectorBravo.StartupGuardian.Models;

namespace HectorBravo.StartupGuardian.Providers;

/// <summary>Handles items in the user/common Windows Startup folders.</summary>
public sealed class StartupFolderProvider : IStartupProvider
{
    private static readonly string UserFolder = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
    private static readonly string CommonFolder = Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup);

    public IEnumerable<StartupItem> Scan()
    {
        foreach (var item in ScanFolder(UserFolder, LocationKind.StartupFolderUser, "Startup Folder (User)")) yield return item;
        foreach (var item in ScanFolder(CommonFolder, LocationKind.StartupFolderCommon, "Startup Folder (Common)")) yield return item;
    }

    private static IEnumerable<StartupItem> ScanFolder(string folder, LocationKind kind, string display)
    {
        var results = new List<StartupItem>();
        try
        {
            if (!Directory.Exists(folder)) return results;
            foreach (var file in Directory.GetFiles(folder))
            {
                var fileName = Path.GetFileName(file);
                // (f) Shell bookkeeping files are not startup items — listing them
                // produced bogus "Programa de descargas..." entries pointing at
                // desktop.ini (a hidden/system file that does exist).
                if (fileName.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase) ||
                    fileName.Equals("Thumbs.db", StringComparison.OrdinalIgnoreCase) ||
                    fileName.Equals("favicon.ico", StringComparison.OrdinalIgnoreCase))
                    continue;
                bool isDisabled = fileName.StartsWith("!", StringComparison.Ordinal);
                var displayName = isDisabled ? fileName[1..] : fileName;

                results.Add(new StartupItem
                {
                    Name = Path.GetFileNameWithoutExtension(displayName),
                    Command = file,
                    Location = kind,
                    LocationDisplay = display,
                    IsEnabled = !isDisabled,
                    IsFolder = true,
                    FilePath = file,
                });
            }
        }
        catch { }
        return results;
    }

    public void Disable(StartupItem item)
    {
        if (!item.IsFolder || item.FilePath == null) return;
        var dir = Path.GetDirectoryName(item.FilePath)!;
        var name = Path.GetFileName(item.FilePath);
        if (name.StartsWith("!")) return;
        var newPath = Path.Combine(dir, "!" + name);
        File.Move(item.FilePath, newPath);
        item.IsEnabled = false;
        item.FilePath = newPath;
    }

    public void Enable(StartupItem item)
    {
        if (!item.IsFolder || item.FilePath == null) return;
        var dir = Path.GetDirectoryName(item.FilePath)!;
        var name = Path.GetFileName(item.FilePath);
        if (!name.StartsWith("!")) return;
        var newPath = Path.Combine(dir, name[1..]);
        File.Move(item.FilePath, newPath);
        item.IsEnabled = true;
        item.FilePath = newPath;
    }

    public void Delete(StartupItem item)
    {
        if (!item.IsFolder || item.FilePath == null) return;
        if (File.Exists(item.FilePath)) File.Delete(item.FilePath);
    }

    public void Add(string name, string command, string comment, LocationKind location)
    {
        var folder = location == LocationKind.StartupFolderUser ? UserFolder : CommonFolder;
        var ext = Path.GetExtension(command);
        if (string.IsNullOrEmpty(ext)) ext = ".lnk";
        var target = Path.Combine(folder, name + ext);

        if (File.Exists(command))
        {
            // Copy or create shortcut
            if (ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase))
                CreateShortcut(target, command);
            else
                File.Copy(command, target, overwrite: true);
        }
    }

    private static void CreateShortcut(string shortcutPath, string targetPath)
    {
        // Use WScript.Shell COM to create a .lnk
        try
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
            dynamic sc = shell.CreateShortcut(shortcutPath);
            sc.TargetPath = targetPath;
            sc.WorkingDirectory = Path.GetDirectoryName(targetPath);
            sc.Save();
            System.Runtime.InteropServices.Marshal.ReleaseComObject(sc);
            System.Runtime.InteropServices.Marshal.ReleaseComObject(shell);
        }
        catch { /* non-critical */ }
    }
}
