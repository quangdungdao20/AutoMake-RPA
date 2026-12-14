using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Automation.Detection;

namespace AutoMake.Automation.Actions;

public sealed class WaitForUiElementDisappearExecutor(UIAutomationDetector detector, IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.WaitForUiElementDisappear;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		int pollingMs = Math.Clamp(UiControlActionHelper.IntParameter(step, variables, "pollingInterval", 300), 50, 5000);
		int timeoutMs = Math.Max(1, step.TimeoutMs);
		UIAutomationTarget target = UiControlActionHelper.BuildTarget(step, variables);
		if (!UiControlActionHelper.HasSelector(step, variables))
		{
			return StepResult.Fail(step.Id, step.Name, "Cần nhập ít nhất một selector: AutomationId, Element Name hoặc ClassName");
		}
		while (sw.ElapsedMilliseconds < timeoutMs)
		{
			ct.ThrowIfCancellationRequested();
			if (!(await detector.FindAsync(target, Math.Min(pollingMs, 500), ct)).Found)
			{
				return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
			}
			await Task.Delay(pollingMs, ct);
		}
		return StepResult.Fail(step.Id, step.Name, $"Phần tử vẫn còn sau {timeoutMs} ms");
	}
}
