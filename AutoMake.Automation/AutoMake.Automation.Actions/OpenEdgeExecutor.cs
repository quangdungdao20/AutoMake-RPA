using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Automation.Native;

namespace AutoMake.Automation.Actions;

public class OpenEdgeExecutor(IVariableService variables) : IStepExecutor
{
	private struct WINDOWPLACEMENT
	{
		public int length;

		public int flags;

		public int showCmd;

		public int minX;

		public int minY;

		public int maxX;

		public int maxY;

		public int normalLeft;

		public int normalTop;

		public int normalRight;

		public int normalBottom;
	}

	public StepType SupportedType => StepType.OpenEdge;

	[DllImport("user32.dll")]
	private static extern bool GetWindowPlacement(nint hWnd, ref WINDOWPLACEMENT lpwndpl);

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		object value;
		string url = variables.Resolve((!step.Parameters.TryGetValue("url", out value)) ? "" : (value?.ToString() ?? ""));
		object value2;
		bool num = step.Parameters.TryGetValue("killExisting", out value2) && value2 != null && value2.ToString()?.Equals("true", StringComparison.OrdinalIgnoreCase) == true;
		if (!string.IsNullOrWhiteSpace(url))
		{
			url = url.Trim();
			if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) && !url.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
			{
				url = "http://" + url;
			}
		}
		if (num)
		{
			Process[] processesByName = Process.GetProcessesByName("msedge");
			foreach (Process process in processesByName)
			{
				try
				{
					process.Kill();
				}
				catch
				{
				}
				process.Dispose();
			}
			await Task.Delay(800, ct);
		}
		object value4;
		string value3 = ((!step.Parameters.TryGetValue("profileDirectory", out value4)) ? "" : (value4?.ToString() ?? ""));
		if (string.IsNullOrWhiteSpace(value3))
		{
			value3 = "Default";
		}
		ProcessStartInfo processStartInfo = new ProcessStartInfo
		{
			FileName = "msedge",
			UseShellExecute = true
		};
		if (!string.IsNullOrWhiteSpace(url))
		{
			processStartInfo.Arguments = $"--profile-directory=\"{value3}\" \"{url}\"";
		}
		Process.Start(processStartInfo);
		nint hwnd = IntPtr.Zero;
		DateTime deadline = DateTime.UtcNow.AddSeconds(10.0);
		while (DateTime.UtcNow < deadline)
		{
			ct.ThrowIfCancellationRequested();
			Process process2 = (from p in Process.GetProcessesByName("msedge")
				where !string.IsNullOrEmpty(p.MainWindowTitle) && p.MainWindowHandle != IntPtr.Zero
				select p).MaxBy((Process p) => p.MainWindowTitle.Length);
			if (process2 != null)
			{
				hwnd = process2.MainWindowHandle;
				break;
			}
			await Task.Delay(400, ct);
		}
		if (hwnd == IntPtr.Zero)
		{
			return StepResult.Fail(step.Id, step.Name, "Không tìm thấy cửa sổ Edge sau 10 giây");
		}
		WINDOWPLACEMENT lpwndpl = new WINDOWPLACEMENT
		{
			length = Marshal.SizeOf<WINDOWPLACEMENT>()
		};
		GetWindowPlacement(hwnd, ref lpwndpl);
		if (lpwndpl.showCmd != 3)
		{
			Win32Api.ShowWindow(hwnd, 1);
			await Task.Delay(100, ct);
			Win32Api.ShowWindow(hwnd, 3);
		}
		Win32Api.BringWindowToTop(hwnd);
		Win32Api.SetForegroundWindow(hwnd);
		int millisecondsDelay = 2500;
		if (step.Parameters.TryGetValue("_delayAfterMs", out object value5) && int.TryParse(value5?.ToString(), out var result))
		{
			millisecondsDelay = Math.Max(1000, Math.Min(result, 6000));
		}
		await Task.Delay(millisecondsDelay, ct);
		return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
	}
}
