using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Automation.Native;

namespace AutoMake.Automation.Actions;

public class CloseAppExecutor(IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.CloseApp;

	public Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		string template = ((step.Parameters.TryGetValue("ProcessName", out object value) && value != null) ? value.ToString().Trim() : ((step.Parameters.TryGetValue("processName", out object value2) && value2 != null) ? value2.ToString().Trim() : ""));
		template = variables.Resolve(template)?.Trim() ?? "";
		int result = 0;
		nint num = IntPtr.Zero;
		string text = "";
		object value3 = null;
		if (step.Parameters.TryGetValue("ProcessId", out value3) || step.Parameters.TryGetValue("processId", out value3) || step.Parameters.TryGetValue("pid", out value3) || step.Parameters.TryGetValue("PID", out value3))
		{
			string text2 = value3?.ToString()?.Trim() ?? "";
			string text3 = "";
			int result2;
			if (text2.StartsWith("{{") && text2.EndsWith("}}"))
			{
				text3 = text2.Substring(2, text2.Length - 4).Trim();
			}
			else if (!int.TryParse(text2, out result2))
			{
				text3 = text2;
			}
			if (!string.IsNullOrEmpty(text3))
			{
				string text4 = variables.Get(text3 + "_Hwnd")?.ToString()?.Trim();
				if (string.IsNullOrEmpty(text4) && context.Variables.TryGetValue(text3 + "_Hwnd", out object value4))
				{
					text4 = value4?.ToString()?.Trim();
				}
				if (!string.IsNullOrEmpty(text4) && long.TryParse(text4, out var result3))
				{
					nint num2 = new IntPtr(result3);
					if (Win32Api.IsWindow(num2))
					{
						num = num2;
					}
				}
				string text5 = variables.Get(text3 + "_Title")?.ToString()?.Trim();
				if (string.IsNullOrEmpty(text5) && context.Variables.TryGetValue(text3 + "_Title", out object value5))
				{
					text5 = value5?.ToString()?.Trim();
				}
				if (!string.IsNullOrEmpty(text5))
				{
					text = text5;
				}
			}
			if (!int.TryParse(variables.Resolve(text2).Trim(), out result))
			{
				string text6 = variables.Get(text2)?.ToString()?.Trim();
				if (string.IsNullOrEmpty(text6) && context.Variables.TryGetValue(text2, out object value6))
				{
					text6 = value6?.ToString()?.Trim();
				}
				if (!string.IsNullOrEmpty(text6))
				{
					int.TryParse(text6, out result);
				}
			}
		}
		string template2 = ((step.Parameters.TryGetValue("WindowTitle", out object value7) && value7 != null) ? value7.ToString().Trim() : ((step.Parameters.TryGetValue("windowTitle", out object value8) && value8 != null) ? value8.ToString().Trim() : ""));
		template2 = variables.Resolve(template2)?.Trim() ?? "";
		if (string.IsNullOrWhiteSpace(template) && result <= 0 && string.IsNullOrWhiteSpace(template2) && num == IntPtr.Zero)
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Cần cung cấp ít nhất ProcessName, ProcessId (PID) hoặc WindowTitle."));
		}
		bool result4 = false;
		if (step.Parameters.TryGetValue("ForceKill", out object value9))
		{
			bool.TryParse(variables.Resolve(value9?.ToString() ?? ""), out result4);
		}
		bool result5 = false;
		if (step.Parameters.TryGetValue("KillProcessTree", out object value10))
		{
			bool.TryParse(variables.Resolve(value10?.ToString() ?? ""), out result5);
		}
		int num3 = 5000;
		if (step.Parameters.TryGetValue("Timeout", out object value11) && int.TryParse(variables.Resolve(value11?.ToString() ?? ""), out var result6) && result6 > 0)
		{
			num3 = result6;
		}
		try
		{
			if (!result4)
			{
				if (num != IntPtr.Zero && Win32Api.IsWindow(num))
				{
					string windowTitle = Win32Api.GetWindowTitle(num);
					context.LiveLog?.Invoke($"[CloseApp] Closing target window '{windowTitle}' (Handle: {num}) via WM_CLOSE...");
					Win32Api.PostMessage(num, 16u, IntPtr.Zero, IntPtr.Zero);
					context.LiveLog?.Invoke("[CloseApp] Sent WM_CLOSE to window. Specific file closed without affecting other instances.");
					return Task.FromResult(StepResult.Ok(step.Id, step.Name, stopwatch.Elapsed));
				}
				string text7 = ((!string.IsNullOrWhiteSpace(template2)) ? template2 : text);
				List<nint> list = new List<nint>();
				if (result > 0)
				{
					foreach (nint item in Win32Api.GetAllWindowsIncludingHidden())
					{
						if (Win32Api.GetProcessId(item) != result || !Win32Api.IsRealAppWindow(item))
						{
							continue;
						}
						if (!string.IsNullOrWhiteSpace(text7))
						{
							if (Win32Api.GetWindowTitle(item).Contains(text7, StringComparison.OrdinalIgnoreCase))
							{
								list.Add(item);
							}
						}
						else
						{
							list.Add(item);
						}
					}
				}
				else if (!string.IsNullOrWhiteSpace(template))
				{
					string processName;
					if (!template.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
					{
						processName = template;
					}
					else
					{
						string text8 = template;
						processName = text8.Substring(0, text8.Length - 4);
					}
					HashSet<uint> hashSet = (from p in Process.GetProcessesByName(processName)
						select (uint)p.Id).ToHashSet();
					foreach (nint item2 in Win32Api.GetAllWindowsIncludingHidden())
					{
						if (!hashSet.Contains(Win32Api.GetProcessId(item2)) || !Win32Api.IsRealAppWindow(item2))
						{
							continue;
						}
						if (!string.IsNullOrWhiteSpace(text7))
						{
							if (Win32Api.GetWindowTitle(item2).Contains(text7, StringComparison.OrdinalIgnoreCase))
							{
								list.Add(item2);
							}
						}
						else
						{
							list.Add(item2);
						}
					}
				}
				else if (!string.IsNullOrWhiteSpace(text7))
				{
					foreach (nint item3 in Win32Api.GetAllWindowsIncludingHidden())
					{
						if (Win32Api.IsRealAppWindow(item3) && Win32Api.GetWindowTitle(item3).Contains(text7, StringComparison.OrdinalIgnoreCase))
						{
							list.Add(item3);
						}
					}
				}
				if (list.Count > 0)
				{
					context.LiveLog?.Invoke($"[CloseApp] Closing {list.Count} window(s) gracefully via WM_CLOSE...");
					foreach (nint item4 in list)
					{
						Win32Api.PostMessage(item4, 16u, IntPtr.Zero, IntPtr.Zero);
					}
					if (!string.IsNullOrWhiteSpace(text7))
					{
						context.LiveLog?.Invoke("[CloseApp] Sent WM_CLOSE to window matching '" + text7 + "'. File closed without affecting other instances.");
						return Task.FromResult(StepResult.Ok(step.Id, step.Name, stopwatch.Elapsed));
					}
					DateTime dateTime = DateTime.UtcNow.AddMilliseconds(Math.Min(num3, 2000));
					while (DateTime.UtcNow < dateTime && !list.All((nint h) => !Win32Api.IsWindow(h)))
					{
						Thread.Sleep(150);
					}
					if (list.All((nint h) => !Win32Api.IsWindow(h)))
					{
						context.LiveLog?.Invoke("[CloseApp] Window(s) closed successfully via WM_CLOSE.");
						return Task.FromResult(StepResult.Ok(step.Id, step.Name, stopwatch.Elapsed));
					}
				}
			}
			if (result > 0)
			{
				context.LiveLog?.Invoke($"[CloseApp] Terminating process PID: {result} (ForceKill: {result4})...");
				TerminateProcessByPid(result, result4, result5, num3);
				return Task.FromResult(StepResult.Ok(step.Id, step.Name, stopwatch.Elapsed));
			}
			if (!string.IsNullOrWhiteSpace(template))
			{
				string processName2;
				if (!template.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
				{
					processName2 = template;
				}
				else
				{
					string text8 = template;
					processName2 = text8.Substring(0, text8.Length - 4);
				}
				foreach (Process item5 in Process.GetProcessesByName(processName2).ToList())
				{
					try
					{
						if (result4 || result5)
						{
							item5.Kill(result5);
						}
						else if (item5.MainWindowHandle != IntPtr.Zero)
						{
							item5.CloseMainWindow();
						}
						else
						{
							item5.Kill();
						}
					}
					catch
					{
					}
					finally
					{
						item5.Dispose();
					}
				}
			}
			return Task.FromResult(StepResult.Ok(step.Id, step.Name, stopwatch.Elapsed));
		}
		catch (Exception ex)
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Lỗi khi đóng ứng dụng: " + ex.Message));
		}
	}

	private static void TerminateProcessByPid(int pid, bool force, bool killTree, int timeoutMs)
	{
		try
		{
			using Process process = Process.GetProcessById(pid);
			if (!process.HasExited)
			{
				if (force || killTree)
				{
					try
					{
						process.Kill(entireProcessTree: true);
					}
					catch
					{
					}
				}
				else if (process.MainWindowHandle != IntPtr.Zero)
				{
					process.CloseMainWindow();
				}
				else
				{
					try
					{
						process.Kill(entireProcessTree: true);
					}
					catch
					{
					}
				}
				process.WaitForExit(Math.Min(timeoutMs, 2000));
				if (!process.HasExited)
				{
					try
					{
						process.Kill(entireProcessTree: true);
					}
					catch
					{
					}
					process.WaitForExit(1000);
				}
			}
		}
		catch (ArgumentException)
		{
			return;
		}
		catch
		{
		}
		try
		{
			bool flag = false;
			try
			{
				using Process process2 = Process.GetProcessById(pid);
				flag = !process2.HasExited;
			}
			catch
			{
				flag = false;
			}
			if (flag)
			{
				using (Process process3 = Process.Start(new ProcessStartInfo
				{
					FileName = "taskkill",
					Arguments = $"/PID {pid} /T /F",
					CreateNoWindow = true,
					UseShellExecute = false
				}))
				{
					process3?.WaitForExit(2000);
					return;
				}
			}
		}
		catch
		{
		}
	}
}
