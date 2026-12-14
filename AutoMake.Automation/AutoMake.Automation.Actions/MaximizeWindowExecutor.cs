using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Automation.Native;

namespace AutoMake.Automation.Actions;

public class MaximizeWindowExecutor(IVariableService variables) : IStepExecutor
{
	private const uint WM_SYSCOMMAND = 274u;

	private const int SC_MAXIMIZE = 61488;

	public StepType SupportedType => StepType.MaximizeWindow;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		object value;
		string title = variables.Resolve((!step.Parameters.TryGetValue("windowTitle", out value)) ? "" : (value?.ToString() ?? ""));
		int timeoutMs = ((step.TimeoutMs > 0) ? step.TimeoutMs : 10000);
		if (string.IsNullOrWhiteSpace(title))
		{
			return StepResult.Fail(step.Id, step.Name, "Cần nhập tiêu đề cửa sổ cần phóng to");
		}
		nint hwnd = IntPtr.Zero;
		DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
		while (DateTime.UtcNow < deadline)
		{
			ct.ThrowIfCancellationRequested();
			hwnd = _003CWindowActionExecutor_003EF59F2F696D03C6FE0DBB516677C9A43A1180DB1DBAEFEEEE06829AC1A4E492B8B__WindowHelper.FindByTitle(title);
			if (hwnd != IntPtr.Zero)
			{
				break;
			}
			await Task.Delay(300, ct);
		}
		if (hwnd == IntPtr.Zero)
		{
			return StepResult.Fail(step.Id, step.Name, $"Không tìm thấy cửa sổ '{title}' sau {timeoutMs / 1000}s");
		}
		if (Win32Api.IsZoomed(hwnd))
		{
			BringToForeground(hwnd);
			return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
		}
		if (!Win32Api.IsWindowVisible(hwnd) || Win32Api.IsIconic(hwnd))
		{
			Win32Api.ShowWindowAsync(hwnd, 9);
			DateTime visDeadline = DateTime.UtcNow.AddSeconds(3.0);
			while (DateTime.UtcNow < visDeadline)
			{
				ct.ThrowIfCancellationRequested();
				if (Win32Api.IsWindowVisible(hwnd) && !Win32Api.IsIconic(hwnd))
				{
					break;
				}
				await Task.Delay(100, ct);
			}
			await Task.Delay(500, ct);
		}
		Win32Api.ShowWindowAsync(hwnd, 3);
		Win32Api.PostMessage(hwnd, 274u, new IntPtr(61488), IntPtr.Zero);
		DateTime maximizeDeadline = DateTime.UtcNow.AddSeconds(3.0);
		while (DateTime.UtcNow < maximizeDeadline)
		{
			ct.ThrowIfCancellationRequested();
			if (Win32Api.IsZoomed(hwnd))
			{
				BringToForeground(hwnd);
				return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
			}
			await Task.Delay(100, ct);
		}
		Win32Api.RECT pvParam = default(Win32Api.RECT);
		Win32Api.SystemParametersInfo(48u, 0u, ref pvParam, 0u);
		Win32Api.SetWindowPos(hwnd, Win32Api.HWND_TOP, pvParam.Left, pvParam.Top, pvParam.Right - pvParam.Left, pvParam.Bottom - pvParam.Top, 16448u);
		await Task.Delay(200, ct);
		Win32Api.SetForegroundWindow(hwnd);
		Win32Api.BringWindowToTop(hwnd);
		return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
	}

	private static void BringToForeground(nint hWnd)
	{
		uint lpdwProcessId;
		uint windowThreadProcessId = Win32Api.GetWindowThreadProcessId(Win32Api.GetForegroundWindow(), out lpdwProcessId);
		uint windowThreadProcessId2 = Win32Api.GetWindowThreadProcessId(hWnd, out lpdwProcessId);
		bool flag = windowThreadProcessId != windowThreadProcessId2 && Win32Api.AttachThreadInput(windowThreadProcessId, windowThreadProcessId2, fAttach: true);
		try
		{
			Win32Api.BringWindowToTop(hWnd);
			Win32Api.SetForegroundWindow(hWnd);
		}
		finally
		{
			if (flag)
			{
				Win32Api.AttachThreadInput(windowThreadProcessId, windowThreadProcessId2, fAttach: false);
			}
		}
	}
}
