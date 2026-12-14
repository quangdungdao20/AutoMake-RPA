using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Automation.Native;

namespace AutoMake.Automation.Actions;

public class OpenAppExecutor(IVariableService variables) : IStepExecutor
{
	private sealed record TrackedProcess(int ProcessId, DateTime StartedUtc);

	private static readonly ConcurrentDictionary<string, TrackedProcess> StartedProcesses = new ConcurrentDictionary<string, TrackedProcess>(StringComparer.OrdinalIgnoreCase);

	public StepType SupportedType => StepType.OpenApp;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		object value;
		string path = variables.Resolve((!step.Parameters.TryGetValue("path", out value)) ? "" : (value?.ToString() ?? ""));
		object value2;
		string arguments = variables.Resolve((!step.Parameters.TryGetValue("arguments", out value2)) ? "" : (value2?.ToString() ?? ""));
		object value3;
		bool flag = step.Parameters.TryGetValue("waitForExit", out value3) && (value3?.ToString() ?? "").Equals("true", StringComparison.OrdinalIgnoreCase);
		object value4;
		int result;
		object value5;
		int result2;
		int waitMs = ((step.Parameters.TryGetValue("_delayAfterMs", out value4) && int.TryParse(value4?.ToString(), out result)) ? result : ((step.Parameters.TryGetValue("waitAfterMs", out value5) && int.TryParse(value5?.ToString(), out result2)) ? result2 : 100));
		int num = ((step.TimeoutMs > 0) ? step.TimeoutMs : 15000);
		if (string.IsNullOrEmpty(path))
		{
			return StepResult.Fail(step.Id, step.Name, "Application path is required");
		}
		object value6;
		object value7;
		string outputPidVar = variables.Resolve((step.Parameters.TryGetValue("outputPidVariable", out value6) && !string.IsNullOrWhiteSpace(value6?.ToString())) ? value6.ToString() : ((step.Parameters.TryGetValue("pidVariable", out value7) && !string.IsNullOrWhiteSpace(value7?.ToString())) ? value7.ToString() : "appPid")).Trim();
		string launchKey = GetLaunchKey(path);
		string duplicateProcessName = GetDuplicateProcessName(path, "");
		if (TryActivateExisting("", duplicateProcessName, launchKey, out var existingPid, out var existingHwnd))
		{
			if (waitMs > 0)
			{
				await Task.Delay(Math.Min(waitMs, 500), ct);
			}
			StepResult stepResult = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
			stepResult.Outputs["alreadyRunning"] = true;
			stepResult.Outputs["message"] = "Application is already running; skipped duplicate launch";
			stepResult.Outputs["processId"] = existingPid;
			stepResult.Outputs["pid"] = existingPid;
			stepResult.Outputs["_delayHandled"] = true;
			if (existingPid > 0 && !string.IsNullOrWhiteSpace(outputPidVar))
			{
				string value8 = ((existingHwnd != IntPtr.Zero) ? Win32Api.GetWindowTitle(existingHwnd) : "");
				variables.Set(outputPidVar, existingPid.ToString());
				variables.Set(outputPidVar + "_Hwnd", ((IntPtr)existingHwnd).ToString());
				variables.Set(outputPidVar + "_Title", value8);
				context.Variables[outputPidVar] = existingPid.ToString();
				context.Variables[outputPidVar + "_Hwnd"] = ((IntPtr)existingHwnd).ToString();
				context.Variables[outputPidVar + "_Title"] = value8;
			}
			context.LiveLog?.Invoke($"[OpenApp] Application is already running (PID: {existingPid}); activated window.");
			return stepResult;
		}
		Process proc;
		try
		{
			proc = Process.Start(new ProcessStartInfo
			{
				FileName = path,
				Arguments = arguments,
				UseShellExecute = true,
				WindowStyle = ProcessWindowStyle.Normal
			});
		}
		catch (Exception ex)
		{
			return StepResult.Fail(step.Id, step.Name, "Không thể khởi động: " + ex.Message);
		}
		int resolvedPid = proc?.Id ?? 0;
		if (resolvedPid > 0 && !string.IsNullOrWhiteSpace(outputPidVar))
		{
			variables.Set(outputPidVar, resolvedPid.ToString());
			context.Variables[outputPidVar] = resolvedPid.ToString();
			context.LiveLog?.Invoke($"[OpenApp] Application launched with PID: {resolvedPid}");
		}
		if (proc != null)
		{
			TrackStartedProcess(launchKey, proc);
		}
		if (flag && proc != null)
		{
			await proc.WaitForExitAsync(ct);
			StartedProcesses.TryRemove(launchKey, out TrackedProcess _);
			StepResult stepResult2 = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
			stepResult2.Outputs["processId"] = resolvedPid;
			stepResult2.Outputs["pid"] = resolvedPid;
			return stepResult2;
		}
		DateTime deadline = DateTime.UtcNow.AddMilliseconds(num);
		bool focused = false;
		nint focusedHwnd = IntPtr.Zero;
		while (!focused && DateTime.UtcNow < deadline)
		{
			ct.ThrowIfCancellationRequested();
			if (!string.IsNullOrWhiteSpace(""))
			{
				foreach (nint allWindow in Win32Api.GetAllWindows())
				{
					if (Win32Api.GetWindowTitle(allWindow).Contains("", StringComparison.OrdinalIgnoreCase))
					{
						Win32Api.FocusWindowForce(allWindow);
						focused = true;
						focusedHwnd = allWindow;
						break;
					}
				}
			}
			else
			{
				try
				{
					proc?.Refresh();
					nint num2 = proc?.MainWindowHandle ?? IntPtr.Zero;
					if (num2 != IntPtr.Zero)
					{
						Win32Api.FocusWindowForce(num2);
						focused = true;
						focusedHwnd = num2;
					}
				}
				catch
				{
				}
				if (!focused)
				{
					string? fileNameWithoutExtension = Path.GetFileNameWithoutExtension(path);
					HashSet<uint> hashSet = new HashSet<uint>();
					Process[] processesByName = Process.GetProcessesByName(fileNameWithoutExtension);
					foreach (Process process in processesByName)
					{
						try
						{
							hashSet.Add((uint)process.Id);
						}
						catch
						{
						}
						finally
						{
							process.Dispose();
						}
					}
					foreach (nint item in Win32Api.GetAllWindowsIncludingHidden())
					{
						if (hashSet.Contains(Win32Api.GetProcessId(item)) && Win32Api.IsRealAppWindow(item))
						{
							Win32Api.FocusWindowForce(item);
							focused = true;
							focusedHwnd = item;
							break;
						}
					}
					if (!focused)
					{
						string fileNameWithoutExtension2 = Path.GetFileNameWithoutExtension(path);
						foreach (nint item2 in Win32Api.GetAllWindowsIncludingHidden())
						{
							if (Win32Api.IsRealAppWindow(item2) && Win32Api.GetWindowTitle(item2).Contains(fileNameWithoutExtension2, StringComparison.OrdinalIgnoreCase))
							{
								Win32Api.FocusWindowForce(item2);
								focused = true;
								focusedHwnd = item2;
								break;
							}
						}
					}
				}
			}
			if (!focused)
			{
				await Task.Delay(200, ct);
			}
		}
		if (focused && focusedHwnd != IntPtr.Zero)
		{
			int processId = (int)Win32Api.GetProcessId(focusedHwnd);
			if (processId > 0)
			{
				resolvedPid = processId;
			}
			string windowTitle = Win32Api.GetWindowTitle(focusedHwnd);
			if (!string.IsNullOrWhiteSpace(outputPidVar))
			{
				variables.Set(outputPidVar, resolvedPid.ToString());
				variables.Set(outputPidVar + "_Hwnd", ((IntPtr)focusedHwnd).ToString());
				variables.Set(outputPidVar + "_Title", windowTitle);
				context.Variables[outputPidVar] = resolvedPid.ToString();
				context.Variables[outputPidVar + "_Hwnd"] = ((IntPtr)focusedHwnd).ToString();
				context.Variables[outputPidVar + "_Title"] = windowTitle;
			}
			context.LiveLog?.Invoke($"[OpenApp] Application window identified: PID {resolvedPid}, Title '{windowTitle}' (bound to '{outputPidVar}')");
		}
		if (focused && waitMs < 800)
		{
			waitMs = 800;
		}
		if (waitMs > 0)
		{
			await Task.Delay(waitMs, ct);
		}
		StepResult stepResult3 = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
		stepResult3.Outputs["alreadyRunning"] = false;
		stepResult3.Outputs["processId"] = resolvedPid;
		stepResult3.Outputs["pid"] = resolvedPid;
		stepResult3.Outputs["_delayHandled"] = true;
		return stepResult3;
	}

	private static bool TryActivateExisting(string windowTitle, string processName, string launchKey, out int existingPid, out nint existingHwnd)
	{
		existingPid = 0;
		existingHwnd = IntPtr.Zero;
		if (!string.IsNullOrWhiteSpace(windowTitle))
		{
			foreach (nint item in Win32Api.GetAllWindowsIncludingHidden())
			{
				if (Win32Api.GetWindowTitle(item).Contains(windowTitle, StringComparison.OrdinalIgnoreCase))
				{
					Win32Api.FocusWindowForce(item);
					existingPid = (int)Win32Api.GetProcessId(item);
					existingHwnd = item;
					return true;
				}
			}
		}
		if (!string.IsNullOrWhiteSpace(processName))
		{
			Process[] processesByName = Process.GetProcessesByName(processName);
			try
			{
				if (processesByName.Length == 0)
				{
					return TryActivateTrackedProcess(launchKey, out existingPid, out existingHwnd);
				}
				if (FocusFirstProcessWindow(processesByName.Select((Process process) => (uint)process.Id).ToHashSet(), out var focusedPid, out var focusedHwnd))
				{
					existingPid = (int)focusedPid;
					existingHwnd = focusedHwnd;
					return true;
				}
				return TryActivateTrackedProcess(launchKey, out existingPid, out existingHwnd);
			}
			finally
			{
				Process[] array = processesByName;
				for (int num = 0; num < array.Length; num++)
				{
					array[num].Dispose();
				}
			}
		}
		return TryActivateTrackedProcess(launchKey, out existingPid, out existingHwnd);
	}

	private static bool TryActivateTrackedProcess(string launchKey, out int trackedPid, out nint trackedHwnd)
	{
		trackedPid = 0;
		trackedHwnd = IntPtr.Zero;
		if (!StartedProcesses.TryGetValue(launchKey, out TrackedProcess value))
		{
			return false;
		}
		TrackedProcess value2;
		try
		{
			using Process process = Process.GetProcessById(value.ProcessId);
			if (process.HasExited || process.StartTime.ToUniversalTime() != value.StartedUtc)
			{
				StartedProcesses.TryRemove(launchKey, out value2);
				return false;
			}
			if (FocusFirstProcessWindow(new HashSet<uint> { (uint)process.Id }, out var focusedPid, out var focusedHwnd))
			{
				trackedPid = (int)focusedPid;
				trackedHwnd = focusedHwnd;
				return true;
			}
			return false;
		}
		catch (ArgumentException)
		{
			StartedProcesses.TryRemove(launchKey, out value2);
			return false;
		}
		catch (InvalidOperationException)
		{
			StartedProcesses.TryRemove(launchKey, out value2);
			return false;
		}
	}

	private static bool FocusFirstProcessWindow(HashSet<uint> processIds, out uint focusedPid, out nint focusedHwnd)
	{
		focusedPid = 0u;
		focusedHwnd = IntPtr.Zero;
		foreach (nint item in Win32Api.GetAllWindowsIncludingHidden())
		{
			uint processId = Win32Api.GetProcessId(item);
			if (processIds.Contains(processId) && Win32Api.IsRealAppWindow(item))
			{
				Win32Api.FocusWindowForce(item);
				focusedPid = processId;
				focusedHwnd = item;
				return true;
			}
		}
		return false;
	}

	private static void TrackStartedProcess(string launchKey, Process process)
	{
		try
		{
			StartedProcesses[launchKey] = new TrackedProcess(process.Id, process.StartTime.ToUniversalTime());
		}
		catch (InvalidOperationException)
		{
			StartedProcesses.TryRemove(launchKey, out TrackedProcess _);
		}
	}

	private static string GetDuplicateProcessName(string path, string configuredName)
	{
		if (!string.IsNullOrWhiteSpace(configuredName))
		{
			return Path.GetFileNameWithoutExtension(configuredName.Trim());
		}
		if (Path.GetExtension(path).Equals(".exe", StringComparison.OrdinalIgnoreCase))
		{
			return Path.GetFileNameWithoutExtension(path);
		}
		if (!Path.GetExtension(path).Equals(".bat", StringComparison.OrdinalIgnoreCase) && !Path.GetExtension(path).Equals(".cmd", StringComparison.OrdinalIgnoreCase))
		{
			return string.Empty;
		}
		try
		{
			Match match = Regex.Match(File.ReadAllText(Environment.ExpandEnvironmentVariables(path)), "(?:\"(?<path>[^\"]+\\.exe)\"|(?<path>[^\\s\"]+\\.exe))", RegexOptions.IgnoreCase);
			return match.Success ? Path.GetFileNameWithoutExtension(match.Groups["path"].Value) : string.Empty;
		}
		catch (IOException)
		{
			return string.Empty;
		}
		catch (UnauthorizedAccessException)
		{
			return string.Empty;
		}
	}

	private static string GetLaunchKey(string path)
	{
		string text = Environment.ExpandEnvironmentVariables(path.Trim());
		try
		{
			return Path.GetFullPath(text);
		}
		catch (Exception) when (text.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
		{
			return text;
		}
	}
}
