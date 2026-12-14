using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using FlaUI.Core.AutomationElements;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Automation.Actions;

public sealed class GetUiValueExecutor(IDetectionEngine detection, IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.GetUiValue;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		(AutomationElement, string) tuple = await UiControlActionHelper.FindAsync(detection, variables, step, ct);
		if (tuple.Item2 != null)
		{
			return StepResult.Fail(step.Id, step.Name, tuple.Item2);
		}
		string value = UiControlActionHelper.ReadValue(tuple.Item1);
		string text = UiControlActionHelper.Parameter(step, "outputVariable", "uiValue");
		variables.Set(text, value);
		StepResult stepResult = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
		stepResult.Outputs[text] = value;
		return stepResult;
	}
}
