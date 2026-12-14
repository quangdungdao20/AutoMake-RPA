using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Automation.Native;

namespace AutoMake.Automation.Actions;

public class MinimizeWindowExecutor(IVariableService variables) : IStepExecutor
{
	private const uint WM_SYSCOMMAND = 274u;

	private const int SC_MINIMIZE = 61472;

	public StepType SupportedType => StepType.MinimizeWindow;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		object value;
		string title = variables.Resolve((!step.Parameters.TryGetValue("windowTitle", out value)) ? "" : (value?.ToString() ?? ""));
		int timeoutMs = ((step.TimeoutMs > 0) ? step.TimeoutMs : 10000);
		if (string.IsNullOrWhiteSpace(title))
		{
			return StepResult.Fail(step.Id, step.Name, "Cần nhập tiêu đề cửa sổ cần thu nhỏ");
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
		if (Win32Api.IsIconic(hwnd) || !Win32Api.IsWindowVisible(hwnd))
		{
			return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
		}
		Win32Api.ShowWindowAsync(hwnd, 6);
		Win32Api.PostMessage(hwnd, 274u, new IntPtr(61472), IntPtr.Zero);
		DateTime minimizeDeadline = DateTime.UtcNow.AddSeconds(3.0);
		while (DateTime.UtcNow < minimizeDeadline)
		{
			ct.ThrowIfCancellationRequested();
			if (Win32Api.IsIconic(hwnd) || !Win32Api.IsWindowVisible(hwnd))
			{
				return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
			}
			await Task.Delay(100, ct);
		}
		Win32Api.ShowWindow(hwnd, 6);
		await Task.Delay(300, ct);
		return (Win32Api.IsIconic(hwnd) || !Win32Api.IsWindowVisible(hwnd)) ? StepResult.Ok(step.Id, step.Name, sw.Elapsed) : StepResult.Fail(step.Id, step.Name, "Cửa sổ '" + title + "' không phản hồi lệnh thu nhỏ");
	}
}
