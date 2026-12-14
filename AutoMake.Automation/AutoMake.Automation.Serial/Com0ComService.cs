using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace AutoMake.Automation.Serial;

public sealed class Com0ComService
{
	private static string EmbeddedDir => Path.Combine(AppContext.BaseDirectory, "Assets", "com0com");

	private static string ExtractDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AutoMake", "com0com");

	public string? EmbeddedInstallerZip
	{
		get
		{
			if (!Directory.Exists(EmbeddedDir))
			{
				return null;
			}
			return Directory.EnumerateFiles(EmbeddedDir, "*.zip").FirstOrDefault();
		}
	}

	public bool HasEmbeddedInstaller => EmbeddedInstallerZip != null;

	public bool IsDriverInstalled()
	{
		if (FindSetupc() != null)
		{
			return true;
		}
		try
		{
			using RegistryKey registryKey = Registry.LocalMachine.OpenSubKey("SYSTEM\\CurrentControlSet\\Services\\com0com");
			return registryKey != null;
		}
		catch
		{
			return false;
		}
	}

	public string? FindSetupc()
	{
		return new string[3]
		{
			Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "com0com", "setupc.exe"),
			Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "com0com", "setupc.exe"),
			Path.Combine(ExtractDir, "setupc.exe")
		}.FirstOrDefault(File.Exists);
	}

	public async Task<(bool Ok, string Log)> InstallDriverAsync()
	{
		string embeddedInstallerZip = EmbeddedInstallerZip;
		if (embeddedInstallerZip == null)
		{
			return (Ok: false, Log: "com0com installer not found in Assets/com0com/. Put com0com-*-signed.zip there.");
		}
		try
		{
			Directory.CreateDirectory(ExtractDir);
			foreach (string item in Directory.EnumerateFiles(ExtractDir))
			{
				try
				{
					File.Delete(item);
				}
				catch
				{
				}
			}
			ZipFile.ExtractToDirectory(embeddedInstallerZip, ExtractDir, overwriteFiles: true);
		}
		catch (Exception ex)
		{
			return (Ok: false, Log: "Extract failed: " + ex.Message);
		}
		string text = FindInstaller();
		if (text == null)
		{
			return (Ok: false, Log: "com0com installer (Setup_com0com_*.exe) not found in the package.");
		}
		return await RunElevatedAsync(text, "/S").ConfigureAwait(continueOnCapturedContext: false);
	}

	private static string? FindInstaller()
	{
		List<string> list = Directory.EnumerateFiles(ExtractDir, "Setup_com0com*.exe", SearchOption.AllDirectories).ToList();
		if (list.Count == 0)
		{
			list = Directory.EnumerateFiles(ExtractDir, "*.exe", SearchOption.AllDirectories).ToList();
		}
		string arch = (Environment.Is64BitOperatingSystem ? "x64" : "x86");
		return list.FirstOrDefault((string f) => Path.GetFileName(f).Contains(arch, StringComparison.OrdinalIgnoreCase)) ?? list.FirstOrDefault();
	}

	public async Task<IReadOnlyList<VirtualComPair>> ListPairsAsync()
	{
		string text = FindSetupc();
		if (text == null)
		{
			return Array.Empty<VirtualComPair>();
		}
		return (await RunSetupcAsync(text, null).ConfigureAwait(continueOnCapturedContext: false)).Item3;
	}

	public async Task<(bool Ok, string Log, IReadOnlyList<VirtualComPair> Pairs)> CreatePairAsync(string portA, string portB)
	{
		string text = FindSetupc();
		if (text == null)
		{
			return (Ok: false, Log: "com0com driver is not installed.", Pairs: Array.Empty<VirtualComPair>());
		}
		(bool, string, List<VirtualComPair>) obj = await RunSetupcAsync(text, "install PortName=" + portA + " PortName=" + portB).ConfigureAwait(continueOnCapturedContext: false);
		string item = obj.Item2;
		List<VirtualComPair> item2 = obj.Item3;
		bool flag = item2.Any((VirtualComPair p) => p.PortA.Equals(portA, StringComparison.OrdinalIgnoreCase) && p.PortB.Equals(portB, StringComparison.OrdinalIgnoreCase));
		return (Ok: flag, Log: flag ? "" : item, Pairs: item2);
	}

	public async Task<(bool Ok, string Log, IReadOnlyList<VirtualComPair> Pairs)> RemovePairAsync(int number)
	{
		string text = FindSetupc();
		if (text == null)
		{
			return (Ok: false, Log: "com0com driver is not installed.", Pairs: Array.Empty<VirtualComPair>());
		}
		(bool, string, List<VirtualComPair>) obj = await RunSetupcAsync(text, $"remove {number}").ConfigureAwait(continueOnCapturedContext: false);
		string item = obj.Item2;
		List<VirtualComPair> item2 = obj.Item3;
		bool flag = item2.All((VirtualComPair p) => p.Number != number);
		return (Ok: flag, Log: flag ? "" : item, Pairs: item2);
	}

	public static List<VirtualComPair> ParseList(string output)
	{
		Dictionary<int, string> dictionary = new Dictionary<int, string>();
		Dictionary<int, string> dictionary2 = new Dictionary<int, string>();
		foreach (Match item in new Regex("CNC([AB])(\\d+)\\s+PortName=([^,\\s]+)", RegexOptions.IgnoreCase).Matches(output ?? ""))
		{
			char c = char.ToUpperInvariant(item.Groups[1].Value[0]);
			int key = int.Parse(item.Groups[2].Value);
			string value = item.Groups[3].Value;
			((c == 'A') ? dictionary : dictionary2)[key] = value;
		}
		return Combine(dictionary, dictionary2);
	}

	private static List<VirtualComPair> Combine(Dictionary<int, string> a, Dictionary<int, string> b)
	{
		return (from n in a.Keys.Union(b.Keys)
			orderby n
			select new VirtualComPair(n, a.GetValueOrDefault(n, "?"), b.GetValueOrDefault(n, "?"))).ToList();
	}

	private static async Task<(bool Ok, string Output)> RunCaptureAsync(string exe, string args)
	{
		_ = 2;
		try
		{
			ProcessStartInfo startInfo = new ProcessStartInfo(exe, args)
			{
				UseShellExecute = false,
				CreateNoWindow = true,
				RedirectStandardOutput = true,
				RedirectStandardError = true,
				WorkingDirectory = (Path.GetDirectoryName(exe) ?? "")
			};
			using Process p = Process.Start(startInfo);
			string stdout = await p.StandardOutput.ReadToEndAsync().ConfigureAwait(continueOnCapturedContext: false);
			string stderr = await p.StandardError.ReadToEndAsync().ConfigureAwait(continueOnCapturedContext: false);
			await p.WaitForExitAsync().ConfigureAwait(continueOnCapturedContext: false);
			return (Ok: p.ExitCode == 0, Output: stdout + stderr);
		}
		catch (Exception ex)
		{
			return (Ok: false, Output: ex.Message);
		}
	}

	private static async Task<(bool Ok, string Log)> RunElevatedAsync(string exe, string args)
	{
		try
		{
			ProcessStartInfo startInfo = new ProcessStartInfo(exe, args)
			{
				Verb = "runas",
				UseShellExecute = true,
				WindowStyle = ProcessWindowStyle.Hidden,
				WorkingDirectory = (Path.GetDirectoryName(exe) ?? "")
			};
			using Process p = Process.Start(startInfo);
			await p.WaitForExitAsync().ConfigureAwait(continueOnCapturedContext: false);
			return (Ok: p.ExitCode == 0, Log: (p.ExitCode == 0) ? "OK" : $"Exit code {p.ExitCode}");
		}
		catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
		{
			return (Ok: false, Log: "Admin permission (UAC) was declined.");
		}
		catch (Exception ex2)
		{
			return (Ok: false, Log: ex2.Message);
		}
	}

	private static async Task<(bool Ok, string Log, List<VirtualComPair> Pairs)> RunSetupcAsync(string setupc, string? action)
	{
		string value = Path.GetDirectoryName(setupc) ?? "";
		string tmp = Path.Combine(Path.GetTempPath(), $"automake_com0com_{Guid.NewGuid():N}.txt");
		try
		{
			string value2 = (string.IsNullOrEmpty(action) ? "" : $"& '{setupc}' {action} 2>&1 | Out-File -Encoding utf8 -LiteralPath '{tmp}'; ");
			string text = $"Set-Location -LiteralPath '{value}'; {value2}'#LIST#' | Add-Content -LiteralPath '{tmp}'; & '{setupc}' list 2>&1 | Add-Content -Encoding utf8 -LiteralPath '{tmp}'";
			ProcessStartInfo startInfo = new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -Command \"" + text + "\"")
			{
				Verb = "runas",
				UseShellExecute = true,
				WindowStyle = ProcessWindowStyle.Hidden
			};
			using Process p = Process.Start(startInfo);
			await p.WaitForExitAsync().ConfigureAwait(continueOnCapturedContext: false);
			string text2 = ((!File.Exists(tmp)) ? "" : (await File.ReadAllTextAsync(tmp).ConfigureAwait(continueOnCapturedContext: false)));
			string text3 = text2;
			int num = text3.IndexOf("#LIST#", StringComparison.Ordinal);
			string item = ((num >= 0) ? text3.Substring(0, num).Trim() : text3.Trim());
			string output = ((num >= 0) ? text3.Substring(num + 6) : text3);
			return (Ok: p.ExitCode == 0, Log: item, Pairs: ParseList(output));
		}
		catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
		{
			return (Ok: false, Log: "Admin permission (UAC) was declined.", Pairs: new List<VirtualComPair>());
		}
		catch (Exception ex2)
		{
			return (Ok: false, Log: ex2.Message, Pairs: new List<VirtualComPair>());
		}
		finally
		{
			try
			{
				if (File.Exists(tmp))
				{
					File.Delete(tmp);
				}
			}
			catch
			{
			}
		}
	}
}
