using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Playwright;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Automation.Web;

public class WebActionExecutor(IVariableService variables) : IStepExecutor
{
	private static readonly string[] CommonCloseTexts = new string[21]
	{
		"Accept all", "Accept All", "Accept", "Allow all", "Allow", "I agree", "I Agree", "I understand", "Got it", "OK",
		"Close", "No thanks", "Skip", "Dismiss", "Đồng ý", "Chấp nhận tất cả", "Chấp nhận", "Đóng", "Bỏ qua", "Không, cảm ơn",
		"Tôi đồng ý"
	};

	private static readonly string[] CommonCloseSelectors = new string[8] { "#onetrust-accept-btn-handler", ".cc-dismiss", ".fc-cta-consent", "[aria-label='Close' i]", "[aria-label='Dismiss' i]", "button[class*='close' i]", ".modal-close", ".popup-close" };

	public StepType SupportedType => StepType.OpenBrowser;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		try
		{
			if (step.Type == StepType.ReadNetworkCapture)
			{
				string path = variables.Resolve(step.Parameters.GetValueOrDefault("path")?.ToString() ?? "");
				if (string.IsNullOrWhiteSpace(path)) return StepResult.Fail(step.Id, step.Name, "Capture file path is required.");
				string json = await NetworkCapture.ReadAsync(path);
				string variableName = step.Parameters.GetValueOrDefault("variableName")?.ToString() ?? "networkCaptureJson";
				if (!string.IsNullOrWhiteSpace(variableName)) variables.Set(variableName, json);
				StepResult result = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
				result.Outputs["requestCount"] = JsonDocument.Parse(json).RootElement.GetProperty("Entries").GetArrayLength();
				return result;
			}
			if (step.Type == StepType.StartNetworkCapture)
			{
				PlaywrightSession captureSession = await PlaywrightSessionManager.GetOrAttachAsync(context.JobId, DetectRunningBrowser(), headless: false);
				if (captureSession.NetworkCapture != null)
					return StepResult.Fail(step.Id, step.Name, "Network capture is already running for this job.");
				string configuredPath = variables.Resolve(step.Parameters.GetValueOrDefault("path")?.ToString() ?? "");
				string path = string.IsNullOrWhiteSpace(configuredPath)
					? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AutoMake", "NetworkCaptures", $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.amcapture")
					: configuredPath;
				int maxBody = int.TryParse(step.Parameters.GetValueOrDefault("maxBodyBytes")?.ToString(), out int bodyLimit) ? Math.Clamp(bodyLimit, 0, 10_000_000) : 1_000_000;
				int maxEntries = int.TryParse(step.Parameters.GetValueOrDefault("maxEntries")?.ToString(), out int entryLimit) ? Math.Clamp(entryLimit, 1, 100_000) : 10_000;
				captureSession.NetworkCapture = new NetworkCapture(captureSession.Context, path, maxBody, maxEntries);
				return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
			}
			if (step.Type == StepType.StopNetworkCapture)
			{
				PlaywrightSession? captureSession = PlaywrightSessionManager.Get(context.JobId);
				if (captureSession?.NetworkCapture == null)
					return StepResult.Fail(step.Id, step.Name, "No network capture is running for this job.");
				NetworkCapture capture = captureSession.NetworkCapture;
				int count = await capture.StopAsync();
				captureSession.NetworkCapture = null;
				string variableName = step.Parameters.GetValueOrDefault("variableName")?.ToString() ?? "networkCapturePath";
				if (!string.IsNullOrWhiteSpace(variableName)) variables.Set(variableName, capture.Path);
				StepResult result = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
				result.Outputs["path"] = capture.Path;
				result.Outputs["requestCount"] = count;
				return result;
			}
			if (step.Type == StepType.OpenBrowser)
			{
				object value;
				string url = variables.Resolve((!step.Parameters.TryGetValue("url", out value)) ? "" : (value?.ToString() ?? ""));
				Enum.TryParse<AutoMake.Abstractions.Enums.BrowserType>((!step.Parameters.TryGetValue("browserType", out object value2)) ? "Chrome" : (value2?.ToString() ?? "Chrome"), out var result);
				object value3;
				bool headless = step.Parameters.TryGetValue("headless", out value3) && Convert.ToBoolean(value3 ?? ((object)false));
				PlaywrightSession playwrightSession = await PlaywrightSessionManager.GetOrAttachAsync(context.JobId, result, headless);
				if (!string.IsNullOrEmpty(url))
				{
					await playwrightSession.CurrentPage.GotoAsync(url);
				}
				return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
			}
			if (step.Type == StepType.CloseBrowser)
			{
				await PlaywrightSessionManager.DisposeAsync(context.JobId);
				return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
			}
			PlaywrightSession session = await PlaywrightSessionManager.GetOrAttachAsync(context.JobId, DetectRunningBrowser(), headless: false);
			return step.Type switch
			{
				StepType.NavigateTo => await HandleNavigate(session, step, sw), 
				StepType.WebClick => await HandleClick(session, step, sw, Microsoft.Playwright.MouseButton.Left, dbl: false), 
				StepType.WebDoubleClick => await HandleClick(session, step, sw, Microsoft.Playwright.MouseButton.Left, dbl: true), 
				StepType.WebRightClick => await HandleClick(session, step, sw, Microsoft.Playwright.MouseButton.Right, dbl: false), 
				StepType.WebType => await HandleType(session, step, sw), 
				StepType.WebGetText => await HandleGetText(session, step, sw), 
				StepType.WebGetAttribute => await HandleGetAttribute(session, step, sw), 
				StepType.WebWaitForElement => await HandleWaitFor(session, step, sw), 
				StepType.WebRunScript => await HandleScript(session, step, sw), 
				StepType.WebTakeScreenshot => await HandleScreenshot(session, step, sw), 
				StepType.WebSwitchFrame => HandleSwitchFrame(session, step, sw), 
				StepType.WebSwitchTab => HandleSwitchTab(session, step, sw), 
				StepType.WebDismissPopup => await HandleDismissPopup(session, step, sw), 
				StepType.WebHover => await HandleHover(session, step, sw),
				StepType.WebSelectOption => await HandleSelectOption(session, step, sw),
				StepType.WebSetChecked => await HandleSetChecked(session, step, sw),
				StepType.WebPressKey => await HandlePressKey(session, step, sw),
				StepType.WebUploadFile => await HandleUploadFile(session, step, sw),
				StepType.WebDownload => await HandleDownload(session, step, sw),
				StepType.WebGetPageInfo => await HandleGetPageInfo(session, step, sw),
				StepType.WebWaitForUrl => await HandleWaitForUrl(session, step, sw),
				StepType.WebScroll => await HandleScroll(session, step, sw),
				StepType.WebDragDrop => await HandleDragDrop(session, step, sw),
				StepType.WebExtractTable => await HandleExtractTable(session, step, sw),
				StepType.WebGetElementCount => await HandleGetElementCount(session, step, sw),
				_ => StepResult.Fail(step.Id, step.Name, $"Unhandled web step: {step.Type}"), 
			};
		}
		catch (Exception ex)
		{
			return StepResult.Fail(step.Id, step.Name, ex.Message, ex);
		}
	}

	private static async Task<StepResult> HandleHover(PlaywrightSession session, WorkflowStep s, Stopwatch sw)
	{
		await ResolveLocator(session, s).HoverAsync(new LocatorHoverOptions { Timeout = Timeout(s) });
		return StepResult.Ok(s.Id, s.Name, sw.Elapsed);
	}

	private async Task<StepResult> HandleSelectOption(PlaywrightSession session, WorkflowStep s, Stopwatch sw)
	{
		string option = variables.Resolve(Parameter(s, "option", ""));
		await ResolveLocator(session, s).SelectOptionAsync(option, new LocatorSelectOptionOptions { Timeout = Timeout(s) });
		return StepResult.Ok(s.Id, s.Name, sw.Elapsed);
	}

	private static async Task<StepResult> HandleSetChecked(PlaywrightSession session, WorkflowStep s, Stopwatch sw)
	{
		bool isChecked = bool.TryParse(Parameter(s, "checked", "true"), out var parsed) && parsed;
		await ResolveLocator(session, s).SetCheckedAsync(isChecked, new LocatorSetCheckedOptions { Timeout = Timeout(s) });
		return StepResult.Ok(s.Id, s.Name, sw.Elapsed);
	}

	private async Task<StepResult> HandlePressKey(PlaywrightSession session, WorkflowStep s, Stopwatch sw)
	{
		string key = variables.Resolve(Parameter(s, "key", "Enter"));
		await ResolveLocator(session, s).PressAsync(key, new LocatorPressOptions { Timeout = Timeout(s) });
		return StepResult.Ok(s.Id, s.Name, sw.Elapsed);
	}

	private async Task<StepResult> HandleUploadFile(PlaywrightSession session, WorkflowStep s, Stopwatch sw)
	{
		string path = variables.Resolve(Parameter(s, "path", ""));
		await ResolveLocator(session, s).SetInputFilesAsync(path, new LocatorSetInputFilesOptions { Timeout = Timeout(s) });
		return StepResult.Ok(s.Id, s.Name, sw.Elapsed);
	}

	private async Task<StepResult> HandleDownload(PlaywrightSession session, WorkflowStep s, Stopwatch sw)
	{
		string folder = variables.Resolve(Parameter(s, "folder", ""));
		if (string.IsNullOrWhiteSpace(folder))
		{
			folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
		}
		Directory.CreateDirectory(folder);
		var download = await session.CurrentPage.RunAndWaitForDownloadAsync(
			async () => await ResolveLocator(session, s).ClickAsync(new LocatorClickOptions { Timeout = Timeout(s) }));
		string path = Path.Combine(folder, download.SuggestedFilename);
		await download.SaveAsAsync(path);
		string variableName = Parameter(s, "variableName", "downloadPath");
		variables.Set(variableName, path);
		var result = StepResult.Ok(s.Id, s.Name, sw.Elapsed);
		result.Outputs[variableName] = path;
		return result;
	}

	private async Task<StepResult> HandleGetPageInfo(PlaywrightSession session, WorkflowStep s, Stopwatch sw)
	{
		string urlVariable = Parameter(s, "urlVariable", "pageUrl");
		string titleVariable = Parameter(s, "titleVariable", "pageTitle");
		string title = await session.CurrentPage.TitleAsync();
		variables.Set(urlVariable, session.CurrentPage.Url);
		variables.Set(titleVariable, title);
		var result = StepResult.Ok(s.Id, s.Name, sw.Elapsed);
		result.Outputs[urlVariable] = session.CurrentPage.Url;
		result.Outputs[titleVariable] = title;
		return result;
	}

	private async Task<StepResult> HandleWaitForUrl(PlaywrightSession session, WorkflowStep s, Stopwatch sw)
	{
		string url = variables.Resolve(Parameter(s, "url", "**"));
		await session.CurrentPage.WaitForURLAsync(url, new PageWaitForURLOptions { Timeout = Timeout(s) });
		return StepResult.Ok(s.Id, s.Name, sw.Elapsed);
	}

	private async Task<StepResult> HandleScroll(PlaywrightSession session, WorkflowStep s, Stopwatch sw)
	{
		string selector = variables.Resolve(Parameter(s, "selector", ""));
		if (!string.IsNullOrWhiteSpace(selector))
		{
			await ResolveLocator(session, s).ScrollIntoViewIfNeededAsync(new LocatorScrollIntoViewIfNeededOptions { Timeout = Timeout(s) });
		}
		else
		{
			int.TryParse(variables.Resolve(Parameter(s, "deltaX", "0")), out var deltaX);
			int.TryParse(variables.Resolve(Parameter(s, "deltaY", "600")), out var deltaY);
			await session.CurrentPage.EvaluateAsync("([x,y]) => window.scrollBy(x,y)", new[] { deltaX, deltaY });
		}
		return StepResult.Ok(s.Id, s.Name, sw.Elapsed);
	}

	private async Task<StepResult> HandleDragDrop(PlaywrightSession session, WorkflowStep s, Stopwatch sw)
	{
		var targetStep = new WorkflowStep { Parameters = new Dictionary<string, object>(s.Parameters) };
		targetStep.Parameters["selector"] = variables.Resolve(Parameter(s, "targetSelector", ""));
		await ResolveLocator(session, s).DragToAsync(ResolveLocator(session, targetStep), new LocatorDragToOptions { Timeout = Timeout(s) });
		return StepResult.Ok(s.Id, s.Name, sw.Elapsed);
	}

	private async Task<StepResult> HandleExtractTable(PlaywrightSession session, WorkflowStep s, Stopwatch sw)
	{
		var rows = ResolveLocator(session, s).Locator(Parameter(s, "rowSelector", "tr"));
		string cellSelector = Parameter(s, "cellSelector", "th,td");
		var lines = new List<string>();
		for (var index = 0; index < await rows.CountAsync(); index++)
		{
			var cells = await rows.Nth(index).Locator(cellSelector).AllInnerTextsAsync();
			lines.Add(string.Join("\t", cells.Select(value => value.Replace('\t', ' ').Replace("\r", " ").Replace("\n", " "))));
		}
		string output = string.Join(Environment.NewLine, lines);
		string variableName = Parameter(s, "variableName", "webTable");
		variables.Set(variableName, output);
		var result = StepResult.Ok(s.Id, s.Name, sw.Elapsed);
		result.Outputs[variableName] = output;
		return result;
	}

	private async Task<StepResult> HandleGetElementCount(PlaywrightSession session, WorkflowStep s, Stopwatch sw)
	{
		int count = await ResolveLocator(session, s).CountAsync();
		string variableName = Parameter(s, "variableName", "elementCount");
		variables.Set(variableName, count);
		var result = StepResult.Ok(s.Id, s.Name, sw.Elapsed);
		result.Outputs[variableName] = count;
		return result;
	}

	private static float Timeout(WorkflowStep step) => step.TimeoutMs > 0 ? step.TimeoutMs : 10000;

	private static string Parameter(WorkflowStep step, string name, string defaultValue)
	{
		return step.Parameters.TryGetValue(name, out var value) ? value?.ToString() ?? defaultValue : defaultValue;
	}

	private static AutoMake.Abstractions.Enums.BrowserType DetectRunningBrowser()
	{
		try
		{
			using HttpClient httpClient = new HttpClient
			{
				Timeout = TimeSpan.FromMilliseconds(500.0)
			};
			string result = httpClient.GetStringAsync("http://localhost:9222/json/version").GetAwaiter().GetResult();
			if (result.Contains("Microsoft Edge", StringComparison.OrdinalIgnoreCase) || result.Contains("Edg/", StringComparison.OrdinalIgnoreCase))
			{
				return AutoMake.Abstractions.Enums.BrowserType.Edge;
			}
			if (result.Contains("Chrome", StringComparison.OrdinalIgnoreCase))
			{
				return AutoMake.Abstractions.Enums.BrowserType.Chrome;
			}
		}
		catch
		{
		}
		if (Process.GetProcessesByName("chrome").Length != 0)
		{
			return AutoMake.Abstractions.Enums.BrowserType.Chrome;
		}
		if (Process.GetProcessesByName("msedge").Length != 0)
		{
			return AutoMake.Abstractions.Enums.BrowserType.Edge;
		}
		return AutoMake.Abstractions.Enums.BrowserType.Chrome;
	}

	private async Task<StepResult> HandleNavigate(PlaywrightSession session, WorkflowStep s, Stopwatch sw)
	{
		object value;
		string url = variables.Resolve((!s.Parameters.TryGetValue("url", out value)) ? "" : (value?.ToString() ?? ""));
		await session.CurrentPage.GotoAsync(url);
		return StepResult.Ok(s.Id, s.Name, sw.Elapsed);
	}

	private static async Task<StepResult> HandleClick(PlaywrightSession session, WorkflowStep s, Stopwatch sw, Microsoft.Playwright.MouseButton button, bool dbl)
	{
		ILocator locator = ResolveLocator(session, s);
		int num = ((s.TimeoutMs > 0) ? s.TimeoutMs : 10000);
		if (!dbl)
		{
			await locator.ClickAsync(new LocatorClickOptions
			{
				Button = button,
				Timeout = num
			});
		}
		else
		{
			await locator.DblClickAsync(new LocatorDblClickOptions
			{
				Timeout = num
			});
		}
		return StepResult.Ok(s.Id, s.Name, sw.Elapsed);
	}

	private async Task<StepResult> HandleType(PlaywrightSession session, WorkflowStep s, Stopwatch sw)
	{
		ILocator locator = ResolveLocator(session, s);
		object value;
		string text = variables.Resolve((!s.Parameters.TryGetValue("text", out value)) ? "" : (value?.ToString() ?? ""));
		object value2;
		bool num = s.Parameters.TryGetValue("clearFirst", out value2) && Convert.ToBoolean(value2 ?? ((object)false));
		object value3;
		bool pressEnter = s.Parameters.TryGetValue("pressEnterAfter", out value3) && Convert.ToBoolean(value3 ?? ((object)false));
		int timeout = ((s.TimeoutMs > 0) ? s.TimeoutMs : 10000);
		if (!num)
		{
			await locator.PressSequentiallyAsync(text, new LocatorPressSequentiallyOptions
			{
				Timeout = timeout
			});
		}
		else
		{
			await locator.FillAsync(text, new LocatorFillOptions
			{
				Timeout = timeout
			});
		}
		if (pressEnter)
		{
			await locator.PressAsync("Enter", new LocatorPressOptions
			{
				Timeout = timeout
			});
		}
		return StepResult.Ok(s.Id, s.Name, sw.Elapsed);
	}

	private async Task<StepResult> HandleGetText(PlaywrightSession session, WorkflowStep s, Stopwatch sw)
	{
		ILocator locator = ResolveLocator(session, s);
		object value;
		string varName = ((!s.Parameters.TryGetValue("variableName", out value)) ? "webText" : (value?.ToString() ?? "webText"));
		int num = ((s.TimeoutMs > 0) ? s.TimeoutMs : 10000);
		string text = await locator.InnerTextAsync(new LocatorInnerTextOptions
		{
			Timeout = num
		});
		if (string.IsNullOrEmpty(text))
		{
			try
			{
				text = await locator.InputValueAsync(new LocatorInputValueOptions
				{
					Timeout = 1000f
				});
			}
			catch
			{
			}
		}
		if (string.IsNullOrEmpty(text))
		{
			try
			{
				text = (await locator.TextContentAsync(new LocatorTextContentOptions
				{
					Timeout = 1000f
				}))?.Trim() ?? "";
			}
			catch
			{
			}
		}
		variables.Set(varName, text);
		StepResult stepResult = StepResult.Ok(s.Id, s.Name, sw.Elapsed);
		stepResult.Outputs[varName] = text;
		stepResult.Outputs["message"] = varName + " = " + text;
		return stepResult;
	}

	private async Task<StepResult> HandleGetAttribute(PlaywrightSession session, WorkflowStep s, Stopwatch sw)
	{
		ILocator locator = ResolveLocator(session, s);
		object value;
		string name = ((!s.Parameters.TryGetValue("attribute", out value)) ? "" : (value?.ToString() ?? ""));
		object value2;
		string varName = ((!s.Parameters.TryGetValue("variableName", out value2)) ? "attrValue" : (value2?.ToString() ?? "attrValue"));
		int num = ((s.TimeoutMs > 0) ? s.TimeoutMs : 10000);
		string value3 = (await locator.GetAttributeAsync(name, new LocatorGetAttributeOptions
		{
			Timeout = num
		})) ?? "";
		variables.Set(varName, value3);
		StepResult stepResult = StepResult.Ok(s.Id, s.Name, sw.Elapsed);
		stepResult.Outputs[varName] = value3;
		return stepResult;
	}

	private static async Task<StepResult> HandleWaitFor(PlaywrightSession session, WorkflowStep s, Stopwatch sw)
	{
		ILocator locator = ResolveLocator(session, s);
		int num = ((s.TimeoutMs > 0) ? s.TimeoutMs : 10000);
		await locator.WaitForAsync(new LocatorWaitForOptions
		{
			Timeout = num
		});
		return StepResult.Ok(s.Id, s.Name, sw.Elapsed);
	}

	private async Task<StepResult> HandleScript(PlaywrightSession session, WorkflowStep s, Stopwatch sw)
	{
		object value;
		string text = variables.Resolve((!s.Parameters.TryGetValue("script", out value)) ? "" : (value?.ToString() ?? ""));
		object value2;
		string varName = ((!s.Parameters.TryGetValue("variableName", out value2)) ? null : value2?.ToString());
		JsonElement? jsonElement = await session.CurrentPage.EvaluateAsync("() => { " + text + " }");
		if (!string.IsNullOrWhiteSpace(varName))
		{
			variables.Set(varName, jsonElement?.ToString());
		}
		return StepResult.Ok(s.Id, s.Name, sw.Elapsed);
	}

	private async Task<StepResult> HandleScreenshot(PlaywrightSession session, WorkflowStep s, Stopwatch sw)
	{
		object value;
		string path = variables.Resolve((!s.Parameters.TryGetValue("path", out value)) ? "" : (value?.ToString() ?? ""));
		if (string.IsNullOrWhiteSpace(path))
		{
			path = Path.Combine(Path.GetTempPath(), $"web_{Guid.NewGuid():N}.png");
		}
		string directoryName = Path.GetDirectoryName(path);
		if (!string.IsNullOrWhiteSpace(directoryName))
		{
			Directory.CreateDirectory(directoryName);
		}
		await session.CurrentPage.ScreenshotAsync(new PageScreenshotOptions
		{
			Path = path
		});
		variables.Set("webScreenshotPath", path);
		StepResult stepResult = StepResult.Ok(s.Id, s.Name, sw.Elapsed);
		stepResult.Outputs["webScreenshotPath"] = path;
		return stepResult;
	}

	private static StepResult HandleSwitchFrame(PlaywrightSession session, WorkflowStep s, Stopwatch sw)
	{
		object value;
		string text = ((!s.Parameters.TryGetValue("selector", out value)) ? "" : (value?.ToString() ?? ""));
		session.CurrentFrame = (string.IsNullOrWhiteSpace(text) ? null : session.CurrentPage.FrameLocator(text));
		return StepResult.Ok(s.Id, s.Name, sw.Elapsed);
	}

	private static StepResult HandleSwitchTab(PlaywrightSession session, WorkflowStep s, Stopwatch sw)
	{
		object value;
		string? s2 = ((!s.Parameters.TryGetValue("index", out value)) ? null : value?.ToString());
		IReadOnlyList<IPage> pages = session.Context.Pages;
		int result;
		int num = (int.TryParse(s2, out result) ? result : (pages.Count - 1));
		if (num < 0 || num >= pages.Count)
		{
			return StepResult.Fail(s.Id, s.Name, $"Tab index {num} không hợp lệ (đang có {pages.Count} tab)");
		}
		session.CurrentPage = pages[num];
		session.CurrentFrame = null;
		return StepResult.Ok(s.Id, s.Name, sw.Elapsed);
	}

	private async Task<StepResult> HandleDismissPopup(PlaywrightSession session, WorkflowStep s, Stopwatch sw)
	{
		object value;
		bool handleDialogs = !s.Parameters.TryGetValue("handleDialogs", out value) || Convert.ToBoolean(value ?? ((object)true));
		object value2;
		bool closeNewTabs = !s.Parameters.TryGetValue("closeNewTabs", out value2) || Convert.ToBoolean(value2 ?? ((object)true));
		object value3;
		bool closeOverlay = !s.Parameters.TryGetValue("closeOverlay", out value3) || Convert.ToBoolean(value3 ?? ((object)true));
		object value4;
		string[] extraTexts = variables.Resolve((!s.Parameters.TryGetValue("extraCloseTexts", out value4)) ? "" : (value4?.ToString() ?? "")).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		try
		{
			foreach (IPage item in session.Context.Pages.ToList())
			{
				if (item != session.CurrentPage)
				{
					try
					{
						await item.CloseAsync();
					}
					catch
					{
					}
				}
			}
		}
		catch (Exception)
		{
		}
		if (handleDialogs && !session.DialogAutoHandled)
		{
			try
			{
				session.DialogAutoHandled = true;
				foreach (IPage page in session.Context.Pages)
				{
					HookDialogAutoAccept(page);
				}
				session.Context.Page += delegate(object? _, IPage page)
				{
					HookDialogAutoAccept(page);
				};
			}
			catch (Exception)
			{
			}
		}
		if (closeNewTabs && !session.AutoCloseNewTabsEnabled)
		{
			try
			{
				session.AutoCloseNewTabsEnabled = true;
				try
				{
					await session.Context.AddInitScriptAsync("window.open = () => null;");
				}
				catch
				{
				}
				try
				{
					await session.CurrentPage.EvaluateAsync("window.open = () => null;");
				}
				catch
				{
				}
				session.Context.Page += async delegate(object? _, IPage page)
				{
					if (page == session.CurrentPage)
					{
						return;
					}
					try
					{
						await page.CloseAsync();
					}
					catch
					{
					}
				};
			}
			catch (Exception)
			{
			}
		}
		if (closeOverlay && !session.OverlayAutoCloseEnabled)
		{
			try
			{
				session.OverlayAutoCloseEnabled = true;
				string script = BuildOverlayAutoCloseScript(CommonCloseTexts.Concat(extraTexts));
				try
				{
					await session.Context.AddInitScriptAsync(script);
				}
				catch
				{
				}
				try
				{
					await session.CurrentPage.EvaluateAsync(script);
				}
				catch
				{
				}
			}
			catch (Exception)
			{
			}
		}
		return StepResult.Ok(s.Id, s.Name, sw.Elapsed);
	}

	private static void HookDialogAutoAccept(IPage page)
	{
		page.Dialog += async delegate(object? _, IDialog dialog)
		{
			try
			{
				await dialog.AcceptAsync();
			}
			catch
			{
			}
		};
	}

	private static string BuildOverlayAutoCloseScript(IEnumerable<string> texts)
	{
		string value = JsonSerializer.Serialize(texts.ToArray());
		string value2 = JsonSerializer.Serialize(CommonCloseSelectors);
		return $"(() => {{\n  if (window.__rpaPopupCloserInstalled) return;\n  window.__rpaPopupCloserInstalled = true;\n  const texts = {value};\n  const selectors = {value2};\n  const isVisible = (el) => {{\n    const r = el.getBoundingClientRect();\n    if (r.width === 0 || r.height === 0) return false;\n    const style = getComputedStyle(el);\n    return style.visibility !== 'hidden' && style.display !== 'none';\n  }};\n  const safeClick = (el) => {{ try {{ el.click(); }} catch (e) {{}} }};\n  const scan = () => {{\n    try {{\n      for (const sel of selectors)\n        document.querySelectorAll(sel).forEach(el => {{ if (isVisible(el)) safeClick(el); }});\n      document.querySelectorAll('button, a, [role=\"button\"]').forEach(el => {{\n        const t = (el.innerText || el.textContent || '').trim().toLowerCase();\n        if (t && texts.some(x => t === x.toLowerCase()) && isVisible(el)) safeClick(el);\n      }});\n    }} catch (e) {{}}\n  }};\n  scan();\n  new MutationObserver(scan).observe(document.documentElement, {{ childList: true, subtree: true }});\n}})();";
	}

	private static ILocator ResolveLocator(PlaywrightSession session, WorkflowStep s)
	{
		object value;
		string text = ((!s.Parameters.TryGetValue("selectorType", out value)) ? null : value?.ToString()) ?? "CssSelector";
		object value2;
		string text2 = ((!s.Parameters.TryGetValue("selector", out value2)) ? "" : (value2?.ToString() ?? ""));
		if (text.Equals("Text", StringComparison.OrdinalIgnoreCase) || text.Equals("LinkText", StringComparison.OrdinalIgnoreCase))
		{
			return ResolveByAccessibleText(session, text2);
		}
		string text3;
		switch (text.ToLowerInvariant())
		{
		case "id":
			text3 = "#" + text2;
			break;
		case "name":
			text3 = "[name='" + text2 + "']";
			break;
		case "xpath":
			text3 = "xpath=" + text2;
			break;
		case "class":
		case "classname":
			text3 = "." + text2;
			break;
		case "tagname":
		case "tag":
			text3 = text2;
			break;
		default:
			text3 = text2;
			break;
		}
		string text4 = text3;
		return ((session.CurrentFrame != null) ? session.CurrentFrame.Locator(text4) : session.CurrentPage.Locator(text4)).First;
	}

	private static ILocator ResolveByAccessibleText(PlaywrightSession session, string value)
	{
		if (session.CurrentFrame != null)
		{
			IFrameLocator currentFrame = session.CurrentFrame;
			return currentFrame.GetByText(value).Or(currentFrame.GetByPlaceholder(value)).Or(currentFrame.GetByLabel(value))
				.First;
		}
		IPage currentPage = session.CurrentPage;
		return currentPage.GetByText(value).Or(currentPage.GetByPlaceholder(value)).Or(currentPage.GetByLabel(value))
			.First;
	}
}
