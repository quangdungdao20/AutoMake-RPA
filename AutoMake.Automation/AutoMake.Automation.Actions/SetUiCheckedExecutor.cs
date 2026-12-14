using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Automation.Actions;

public sealed class SetUiCheckedExecutor(IDetectionEngine detection, IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.SetUiChecked;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		(AutomationElement, string) tuple = await UiControlActionHelper.FindAsync(detection, variables, step, ct);
		if (tuple.Item2 != null)
		{
			return StepResult.Fail(step.Id, step.Name, tuple.Item2);
		}
		var togglePattern = tuple.Item1.Patterns.Toggle.PatternOrDefault;
		if (togglePattern == null)
		{
			return StepResult.Fail(step.Id, step.Name, "Control không hỗ trợ TogglePattern");
		}
		string text = UiControlActionHelper.Parameter(step, "state", "Checked");
		if (text.Equals("Toggle", StringComparison.OrdinalIgnoreCase))
		{
			togglePattern.Toggle();
		}
		else
		{
			ToggleState toggleState = (text.Equals("Checked", StringComparison.OrdinalIgnoreCase) ? ToggleState.On : ToggleState.Off);
			for (int i = 0; i < 2; i++)
			{
				if (togglePattern.ToggleState == toggleState)
				{
					break;
				}
				togglePattern.Toggle();
			}
		}
		return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
	}
}
