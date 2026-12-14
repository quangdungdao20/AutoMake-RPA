using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using AutoMake.Abstractions.Models;

namespace AutoMake.App.Services;

public static class UpdateService
{
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(30) };
    private static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AutoMake", "Updates");
    private static string Pending => Path.Combine(Root, "pending.json");
    private static string Result => Path.Combine(Root, "result.txt");
    private const string AssetName = "AutoMake-win-x64.zip";

    public static string CurrentVersion => typeof(UpdateService).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "1.0.0";

    public static bool StartPendingUpdate()
    {
        if (!File.Exists(Pending)) return false;
        string updater = Path.Combine(AppContext.BaseDirectory, "AutoMake.Updater.dll");
        string runtime = Path.Combine(AppContext.BaseDirectory, "AutoMake.Updater.runtimeconfig.json");
        if (!File.Exists(updater) || !File.Exists(runtime)) return false;
        Directory.CreateDirectory(Root);
        string copy = Path.Combine(Root, "AutoMake.Updater.dll");
        File.Copy(updater, copy, true);
        File.Copy(runtime, Path.Combine(Root, "AutoMake.Updater.runtimeconfig.json"), true);
        var psi = new ProcessStartInfo("dotnet") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Root };
        psi.ArgumentList.Add(copy);
        psi.ArgumentList.Add(Pending);
        psi.ArgumentList.Add(Environment.ProcessId.ToString());
        Process.Start(psi);
        return true;
    }

    public static string? ReadLastResult()
    {
        if (!File.Exists(Result)) return null;
        string message = File.ReadAllText(Result);
        File.Delete(Result);
        return message;
    }

    public static async Task<string> CheckAndPrepareAsync(AppSettings settings)
    {
        if (settings.UpdateSource == "Off") return "Auto update is disabled.";
        if (File.Exists(Pending)) return "An update is ready. Close and reopen AutoMake to install it.";
        (Version version, string location, string checksum)? release = settings.UpdateSource switch
        {
            "Folder" => await CheckFolderAsync(settings.UpdateFolder),
            "GitHub" => await CheckGitHubAsync(settings.UpdateRepository),
            _ => throw new InvalidOperationException("Unknown update source.")
        };
        if (release == null) return "No update package found.";
        if (!Version.TryParse(CurrentVersion, out var current)) throw new InvalidOperationException("Current application version is invalid.");
        if (release.Value.version <= current) return $"AutoMake is up to date ({CurrentVersion}).";
        if (MessageBox.Show($"AutoMake {release.Value.version} is available. Download now and install when you open the app next time?", "AutoMake update", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return "Update postponed.";
        Directory.CreateDirectory(Root);
        string archive = Path.Combine(Root, "package.zip");
        if (settings.UpdateSource == "Folder") File.Copy(release.Value.location, archive, true);
        else await DownloadAsync(release.Value.location, archive);
        string actual = Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(archive)));
        if (!actual.Equals(release.Value.checksum, StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(archive);
            throw new InvalidDataException("Update checksum does not match.");
        }
        await File.WriteAllTextAsync(Pending, JsonSerializer.Serialize(new
        {
            installPath = AppContext.BaseDirectory,
            archivePath = archive,
            sha256 = actual
        }));
        return $"AutoMake {release.Value.version} downloaded. It will install when you open the app next time.";
    }

    private static async Task<(Version, string, string)?> CheckFolderAsync(string folder)
    {
        if (!Directory.Exists(folder)) throw new DirectoryNotFoundException("Update folder not found: " + folder);
        var candidates = Directory.EnumerateFiles(folder, "AutoMake-v*-win-x64.zip")
            .Select(path => (Path: path, Match: Regex.Match(Path.GetFileName(path), @"^AutoMake-v(\d+\.\d+\.\d+)-win-x64\.zip$", RegexOptions.IgnoreCase)))
            .Where(item => item.Match.Success)
            .Select(item => (item.Path, Version: Version.Parse(item.Match.Groups[1].Value)))
            .OrderByDescending(item => item.Version);
        var newest = candidates.FirstOrDefault();
        if (newest.Path == null) return null;
        string hashFile = newest.Path + ".sha256";
        if (!File.Exists(hashFile)) throw new FileNotFoundException("Missing SHA-256 file", hashFile);
        return (newest.Version, newest.Path, ReadHash(await File.ReadAllTextAsync(hashFile)));
    }

    private static async Task<(Version, string, string)?> CheckGitHubAsync(string repo)
    {
        if (!Regex.IsMatch(repo, @"^[\w.-]+/[\w.-]+$")) throw new ArgumentException("Repository must be owner/name.");
        using var request = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{repo}/releases/latest");
        request.Headers.UserAgent.ParseAdd("AutoMake-Updater/1.0");
        using var response = await Client.SendAsync(request);
        if ((int)response.StatusCode == 404) return null;
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        string tag = json.RootElement.GetProperty("tag_name").GetString()!.TrimStart('v', 'V');
        if (!Version.TryParse(tag, out var version)) throw new InvalidDataException("Release tag must be vX.Y.Z.");
        var assets = json.RootElement.GetProperty("assets").EnumerateArray().ToArray();
        var zip = assets.FirstOrDefault(a => a.GetProperty("name").GetString() == AssetName);
        var hash = assets.FirstOrDefault(a => a.GetProperty("name").GetString() == AssetName + ".sha256");
        if (zip.ValueKind == JsonValueKind.Undefined || hash.ValueKind == JsonValueKind.Undefined) throw new InvalidDataException("Release needs AutoMake-win-x64.zip and its .sha256 file.");
        return (version, zip.GetProperty("browser_download_url").GetString()!, ReadHash(await Client.GetStringAsync(hash.GetProperty("browser_download_url").GetString()!)));
    }

    private static string ReadHash(string value)
    {
        string hash = value.Trim().Split(' ', '\t', '\r', '\n')[0];
        if (!Regex.IsMatch(hash, "^[0-9a-fA-F]{64}$")) throw new InvalidDataException("Invalid SHA-256 file.");
        return hash;
    }

    private static async Task DownloadAsync(string url, string path)
    {
        using var response = await Client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();
        await using var input = await response.Content.ReadAsStreamAsync();
        await using var output = File.Create(path);
        await input.CopyToAsync(output);
    }
}
