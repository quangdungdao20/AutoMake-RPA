using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using FlaUI.Core.AutomationElements;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Automation.Actions;

public sealed class SetUiValueExecutor(IDetectionEngine detection, IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.SetUiValue;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		(AutomationElement, string) tuple = await UiControlActionHelper.FindAsync(detection, variables, step, ct);
		if (tuple.Item2 != null)
		{
			return StepResult.Fail(step.Id, step.Name, tuple.Item2);
		}
		string value = variables.Resolve(UiControlActionHelper.Parameter(step, "value", ""));
		var valuePattern = tuple.Item1.Patterns.Value.PatternOrDefault;
		if (valuePattern == null)
		{
			return StepResult.Fail(step.Id, step.Name, "Control không hỗ trợ ValuePattern");
		}
		try
		{
			valuePattern.SetValue(value);
			return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
		}
		catch (InvalidOperationException ex)
		{
			return StepResult.Fail(step.Id, step.Name, "Không thể đặt giá trị control: " + ex.Message, ex);
		}
	}
}
