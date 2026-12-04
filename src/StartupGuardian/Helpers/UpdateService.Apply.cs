using System.Diagnostics;
using System.IO.Compression;

namespace HectorBravo.StartupGuardian.Helpers;

public sealed partial class UpdateService
{
    public async Task DownloadAndApplyAsync(UpdateInfo info, CancellationToken ct = default)
    {
        var tag = info.Tag.Replace('/', '_');
        var temp = Path.GetTempPath();
        var zipPath = Path.Combine(temp, $"startupguardian-update-{tag}.zip");
        var scriptPath = Path.Combine(temp, "startupguardian-update.ps1");

        using (var resp = await Http.GetAsync(info.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
        {
            resp.EnsureSuccessStatusCode();
            await using var src = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            await using var dst = new FileStream(zipPath, FileMode.Create, FileAccess.Write, FileShare.None);
            await src.CopyToAsync(dst, ct).ConfigureAwait(false);
        }

        using (var zip = ZipFile.OpenRead(zipPath))
        {
            bool hasExe = false;
            foreach (var entry in zip.Entries)
            {
                var name = entry.FullName;
                if (name.Contains("..", StringComparison.Ordinal) || Path.IsPathRooted(name) || name.Contains(':'))
                    throw new InvalidDataException($"Unsafe entry in update zip: {name}");
                if (string.Equals(Path.GetFileName(name), "StartupGuardian.exe", StringComparison.OrdinalIgnoreCase))
                    hasExe = true;
            }
            if (!hasExe) throw new InvalidDataException("Update zip does not contain StartupGuardian.exe.");
        }

        var appDir = Path.GetDirectoryName(AppExePath)!;
        var backupDir = Path.Combine(temp, $"startupguardian-backup-{tag}");
        var pid = Environment.ProcessId;

        static string Esc(string s) => s.Replace("'", "''");
        var script =
            "$ErrorActionPreference='Stop'\n" +
            $"$appPid={pid}\n$zip='{Esc(zipPath)}'\n$appDir='{Esc(appDir)}'\n$backup='{Esc(backupDir)}'\n" +
            "$deadline=(Get-Date).AddSeconds(60)\n" +
            "while((Get-Date) -lt $deadline){ if(-not (Get-Process -Id $appPid -ErrorAction SilentlyContinue)){break}; Start-Sleep -Milliseconds 500 }\n" +
            "Start-Sleep -Milliseconds 1000\n" +
            "New-Item -ItemType Directory -Force -Path $backup | Out-Null\n" +
            "Get-ChildItem -LiteralPath $appDir -Include *.exe,*.dll,*.json -File | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $backup -Force }\n" +
            "Expand-Archive -LiteralPath $zip -DestinationPath $appDir -Force\n" +
            "Start-Process -FilePath (Join-Path $appDir 'StartupGuardian.exe') -WorkingDirectory $appDir\n" +
            $"Remove-Item -LiteralPath '{Esc(scriptPath)}' -ErrorAction SilentlyContinue\n";
        await File.WriteAllTextAsync(scriptPath, script, ct).ConfigureAwait(false);

        var psi = new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = $"/c powershell -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\"",
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        if (Process.Start(psi) == null)
            throw new InvalidOperationException("Could not start the update helper.");

        System.Windows.Forms.Application.Exit();
    }
}
