using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Automation.Native;

namespace AutoMake.Automation.Actions;

public class FocusWindowExecutor(IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.FocusWindow;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		object value;
		string title = variables.Resolve((!step.Parameters.TryGetValue("windowTitle", out value)) ? "" : (value?.ToString() ?? ""));
		int num = ((step.TimeoutMs > 0) ? step.TimeoutMs : 10000);
		DateTime deadline = DateTime.UtcNow.AddMilliseconds(num);
		while (DateTime.UtcNow < deadline)
		{
			ct.ThrowIfCancellationRequested();
			nint num2 = Win32Api.FindWindow(null, title);
			if (num2 != IntPtr.Zero && Win32Api.IsWindow(num2))
			{
				Win32Api.FocusWindowForce(num2);
				return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
			}
			foreach (nint allWindow in Win32Api.GetAllWindows())
			{
				if (Win32Api.GetWindowTitle(allWindow).Contains(title, StringComparison.OrdinalIgnoreCase))
				{
					Win32Api.FocusWindowForce(allWindow);
					return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
				}
			}
			await Task.Delay(200, ct);
		}
		return StepResult.Fail(step.Id, step.Name, "Window '" + title + "' not found within timeout");
	}
}
