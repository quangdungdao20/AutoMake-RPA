using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

if (args.Length != 2) return 2;
string pendingPath = args[0];
if (!File.Exists(pendingPath)) return 2;
using JsonDocument document = JsonDocument.Parse(File.ReadAllText(pendingPath));
string install = Path.GetFullPath(document.RootElement.GetProperty("installPath").GetString()!);
string archive = Path.GetFullPath(document.RootElement.GetProperty("archivePath").GetString()!);
string digest = document.RootElement.GetProperty("sha256").GetString()!;
int oldPid = int.Parse(args[1]);
string updates = Path.GetDirectoryName(pendingPath)!;
string runId = Guid.NewGuid().ToString("N");
string extract = Path.Combine(updates, "extract-" + runId);
string backup = Path.Combine(updates, "backup-" + runId);
string resultPath = Path.Combine(updates, "result.txt");
try
{
    try { Process.GetProcessById(oldPid).WaitForExit(30000); } catch (ArgumentException) { }
    if (Process.GetProcessesByName("AutoMake.App").Length > 0)
        throw new InvalidOperationException("Close all AutoMake windows before updating.");
    if (!string.Equals(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(archive))), digest, StringComparison.OrdinalIgnoreCase))
        throw new InvalidDataException("Update checksum does not match.");
    Directory.CreateDirectory(extract);
    Directory.CreateDirectory(backup);
    using ZipArchive zip = ZipFile.OpenRead(archive);
    string prefix = Path.GetFullPath(extract) + Path.DirectorySeparatorChar;
    foreach (ZipArchiveEntry entry in zip.Entries)
    {
        string target = Path.GetFullPath(Path.Combine(extract, entry.FullName));
        if (!target.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Unsafe ZIP path.");
        if (entry.Name.Length == 0) continue;
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        entry.ExtractToFile(target, true);
    }
    if (!File.Exists(Path.Combine(extract, "AutoMake.App.exe"))) throw new InvalidDataException("Update package does not contain AutoMake.App.exe.");
    var applied = new List<(string Target, string? Backup)>();
    try
    {
        foreach (string source in Directory.EnumerateFiles(extract, "*", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(extract, source);
            string target = Path.Combine(install, relative);
            string? saved = null;
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            if (File.Exists(target))
            {
                saved = Path.Combine(backup, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(saved)!);
                File.Copy(target, saved, true);
            }
            applied.Add((target, saved));
            File.Copy(source, target, true);
        }
    }
    catch
    {
        foreach (var item in applied.AsEnumerable().Reverse())
        {
            if (item.Backup != null) File.Copy(item.Backup, item.Target, true);
            else File.Delete(item.Target);
        }
        throw;
    }
    File.Delete(pendingPath);
    File.WriteAllText(resultPath, "Update installed successfully.");
    Process.Start(new ProcessStartInfo(Path.Combine(install, "AutoMake.App.exe")) { UseShellExecute = true });
    return 0;
}
catch (Exception ex)
{
    try { File.Delete(pendingPath); } catch { }
    File.WriteAllText(resultPath, "Update failed: " + ex.Message);
    return 1;
}
