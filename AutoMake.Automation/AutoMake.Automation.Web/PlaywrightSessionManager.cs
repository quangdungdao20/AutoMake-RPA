using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Microsoft.Playwright;
using AutoMake.Abstractions.Enums;

namespace AutoMake.Automation.Web;

public static class PlaywrightSessionManager
{
	private static readonly Dictionary<string, PlaywrightSession> _sessions;

	private static readonly object _gate;

	private const string DefaultCdpEndpoint = "http://localhost:9222";

	static PlaywrightSessionManager()
	{
		_sessions = new Dictionary<string, PlaywrightSession>();
		_gate = new object();
		Environment.SetEnvironmentVariable("NODE_OPTIONS", null);
	}

	public static async Task<PlaywrightSession> GetOrCreateAsync(string jobId, AutoMake.Abstractions.Enums.BrowserType browser, bool headless)
	{
		lock (_gate)
		{
			if (_sessions.TryGetValue(jobId, out PlaywrightSession value))
			{
				return value;
			}
		}
		KillOrphanedBrowsers(browser.ToString());
		IPlaywright playwright = await Playwright.CreateAsync();
		if (browser == AutoMake.Abstractions.Enums.BrowserType.Firefox)
		{
			IBrowser firefox = await playwright.Firefox.LaunchAsync(new BrowserTypeLaunchOptions
			{
				Headless = headless
			});
			IBrowserContext fxContext = await firefox.NewContextAsync(new BrowserNewContextOptions
			{
				ViewportSize = ViewportSize.NoViewport
			});
			IPage currentPage = await fxContext.NewPageAsync();
			PlaywrightSession playwrightSession = new PlaywrightSession
			{
				Playwright = playwright,
				Browser = firefox,
				Context = fxContext,
				CurrentPage = currentPage
			};
			lock (_gate)
			{
				_sessions[jobId] = playwrightSession;
			}
			return playwrightSession;
		}
		int freeTcpPort = GetFreeTcpPort();
		string exePath = ResolveBrowserExecutable(browser);
		string text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AutoMake", "BrowserProfiles", browser.ToString());
		Directory.CreateDirectory(text);
		string text2 = $"--remote-debugging-port={freeTcpPort} --no-first-run --no-default-browser-check --user-data-dir=\"{text}\"";
		if (headless)
		{
			text2 += " --headless=new";
		}
		Process process = Process.Start(new ProcessStartInfo
		{
			FileName = exePath,
			Arguments = text2,
			UseShellExecute = false
		}) ?? throw new InvalidOperationException("Không khởi động được trình duyệt: " + exePath);
		IBrowser browserInstance = null;
		string cdpEndpoint = $"http://localhost:{freeTcpPort}";
		DateTime deadline = DateTime.UtcNow.AddSeconds(15.0);
		Exception lastConnectError;
		do
		{
			try
			{
				browserInstance = await playwright.Chromium.ConnectOverCDPAsync(cdpEndpoint);
				lastConnectError = null;
			}
			catch (Exception ex)
			{
				lastConnectError = ex;
				if (process.HasExited)
				{
					throw new InvalidOperationException("Trình duyệt đã thoát trước khi mở CDP: " + exePath, ex);
				}
				await Task.Delay(250);
				continue;
			}
			break;
		}
		while (DateTime.UtcNow < deadline);
		if (lastConnectError != null || browserInstance == null)
		{
			throw new InvalidOperationException("Không kết nối được CDP tại " + cdpEndpoint + " sau 15 giây.", lastConnectError);
		}
		IBrowserContext browserContext = ((browserInstance.Contexts.Count <= 0) ? (await browserInstance.NewContextAsync(new BrowserNewContextOptions
		{
			ViewportSize = ViewportSize.NoViewport
		})) : browserInstance.Contexts[0]);
		IBrowserContext context = browserContext;
		IPage page = ((context.Pages.Count <= 0) ? (await context.NewPageAsync()) : context.Pages[0]);
		IPage page2 = page;
		string expectedTitleFragment = ((browser == AutoMake.Abstractions.Enums.BrowserType.Edge) ? "Edge" : "Chrome");
		DateTime windowDeadline = DateTime.UtcNow.AddSeconds(8.0);
		while (DateTime.UtcNow < windowDeadline)
		{
			process.Refresh();
			if (process.MainWindowHandle != IntPtr.Zero && process.MainWindowTitle.Contains(expectedTitleFragment, StringComparison.OrdinalIgnoreCase))
			{
				break;
			}
			await Task.Delay(150);
		}
		PlaywrightSession playwrightSession2 = new PlaywrightSession
		{
			Playwright = playwright,
			Browser = browserInstance,
			Context = context,
			CurrentPage = page2,
			OwnedProcess = process
		};
		lock (_gate)
		{
			_sessions[jobId] = playwrightSession2;
		}
		return playwrightSession2;
	}

	private static int GetFreeTcpPort()
	{
		TcpListener tcpListener = new TcpListener(IPAddress.Loopback, 0);
		tcpListener.Start();
		int port = ((IPEndPoint)tcpListener.LocalEndpoint).Port;
		tcpListener.Stop();
		return port;
	}

	private static string ResolveBrowserExecutable(AutoMake.Abstractions.Enums.BrowserType browser)
	{
		return Array.Find((browser != AutoMake.Abstractions.Enums.BrowserType.Edge) ? new string[3]
		{
			"C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe",
			"C:\\Program Files (x86)\\Google\\Chrome\\Application\\chrome.exe",
			Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Google\\Chrome\\Application\\chrome.exe")
		} : new string[2] { "C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe", "C:\\Program Files\\Microsoft\\Edge\\Application\\msedge.exe" }, File.Exists) ?? throw new FileNotFoundException("Không tìm thấy " + ((browser == AutoMake.Abstractions.Enums.BrowserType.Edge) ? "Edge" : "Chrome") + " đã cài trên máy.");
	}

	public static async Task<PlaywrightSession> AttachOverCdpAsync(string jobId, string endpoint)
	{
		lock (_gate)
		{
			if (_sessions.TryGetValue(jobId, out PlaywrightSession value))
			{
				return value;
			}
		}
		IPlaywright playwright = await Playwright.CreateAsync();
		IBrowser browser = await playwright.Chromium.ConnectOverCDPAsync(endpoint);
		IBrowserContext browserContext = ((browser.Contexts.Count <= 0) ? (await browser.NewContextAsync()) : browser.Contexts[0]);
		IBrowserContext context = browserContext;
		IPage page = ((context.Pages.Count <= 0) ? (await context.NewPageAsync()) : context.Pages[0]);
		IPage currentPage = page;
		PlaywrightSession playwrightSession = new PlaywrightSession
		{
			Playwright = playwright,
			Browser = browser,
			Context = context,
			CurrentPage = currentPage,
			Attached = true
		};
		lock (_gate)
		{
			_sessions[jobId] = playwrightSession;
		}
		return playwrightSession;
	}

	public static async Task<PlaywrightSession> GetOrAttachAsync(string jobId, AutoMake.Abstractions.Enums.BrowserType browser, bool headless)
	{
		lock (_gate)
		{
			if (_sessions.TryGetValue(jobId, out PlaywrightSession value))
			{
				return value;
			}
		}
		try
		{
			return await AttachOverCdpAsync(jobId, "http://localhost:9222");
		}
		catch
		{
			return await GetOrCreateAsync(jobId, browser, headless);
		}
	}

	public static PlaywrightSession? Get(string jobId)
	{
		lock (_gate)
		{
			return _sessions.GetValueOrDefault(jobId);
		}
	}

	public static async Task DisposeAsync(string jobId)
	{
		PlaywrightSession session;
		lock (_gate)
		{
			if (!_sessions.Remove(jobId, out session))
			{
				return;
			}
		}
		if (session.NetworkCapture != null)
		{
			await session.NetworkCapture.StopAsync();
			session.NetworkCapture = null;
		}
		if (!session.Attached)
		{
			try
			{
				await session.Context.CloseAsync();
			}
			catch
			{
			}
		}
		try
		{
			await session.Browser.CloseAsync();
		}
		catch
		{
		}
		session.Playwright.Dispose();
		Process ownedProcess = session.OwnedProcess;
		if (ownedProcess == null)
		{
			return;
		}
		try
		{
			if (!ownedProcess.HasExited)
			{
				ownedProcess.Kill(entireProcessTree: true);
			}
		}
		catch
		{
		}
	}

	private static void KillOrphanedBrowsers(string browserName)
	{
		try
		{
			string text = ((browserName == "Edge") ? "msedge.exe" : "chrome.exe");
			using Process process = Process.Start(new ProcessStartInfo
			{
				FileName = "powershell.exe",
				Arguments = "-NoProfile -Command \"Get-CimInstance Win32_Process -Filter \\\"Name = '" + text + "'\\\" | Where-Object { $_.CommandLine -like '*BrowserProfiles*' } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force }\"",
				CreateNoWindow = true,
				WindowStyle = ProcessWindowStyle.Hidden,
				UseShellExecute = false
			});
			process?.WaitForExit(3000);
		}
		catch
		{
		}
	}

	public static async Task DisposeAllAsync()
	{
		List<string> list;
		lock (_gate)
		{
			list = _sessions.Keys.ToList();
		}
		foreach (string item in list)
		{
			await DisposeAsync(item);
		}
	}
}
