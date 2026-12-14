using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Core.Engine;

namespace AutoMake.Core.Logic;

public class SwitchBlockExecutor(Lazy<WorkflowEngine> engine, IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.Switch;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		object value;
		string text = ((!step.Parameters.TryGetValue("expression", out value)) ? "" : (value?.ToString() ?? ""));
		string text2 = variables.Resolve(text)?.Trim() ?? "";
		if (!text.Contains("{{") && variables.Exists(text.Trim()))
		{
			object obj = variables.Get(text.Trim());
			if (obj != null)
			{
				text2 = obj.ToString()?.Trim() ?? "";
			}
		}
		string a = text2.Trim('\'', '"');
		WorkflowStep workflowStep = null;
		WorkflowStep workflowStep2 = null;
		foreach (WorkflowStep thenStep in step.ThenSteps)
		{
			if (thenStep.Type == StepType.Case)
			{
				object value2;
				string text3 = ((!thenStep.Parameters.TryGetValue("caseValue", out value2)) ? "" : (value2?.ToString() ?? ""));
				string text4 = variables.Resolve(text3)?.Trim() ?? "";
				if (!text3.Contains("{{") && variables.Exists(text3.Trim()))
				{
					object obj2 = variables.Get(text3.Trim());
					if (obj2 != null)
					{
						text4 = obj2.ToString()?.Trim() ?? "";
					}
				}
				string b = text4.Trim('\'', '"');
				if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase))
				{
					workflowStep = thenStep;
					break;
				}
			}
			else if (thenStep.Type == StepType.Default)
			{
				workflowStep2 = thenStep;
			}
		}
		WorkflowStep workflowStep3 = workflowStep ?? workflowStep2;
		if (workflowStep3 != null && workflowStep3.ThenSteps.Count > 0)
		{
			await engine.Value.RunStepsAsync(workflowStep3.ThenSteps, context, ct);
		}
		return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
	}
}
