using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Automation.Actions;

public class DelayActionExecutor(IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.Delay;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		if (!int.TryParse(variables.Resolve((!step.Parameters.TryGetValue("milliseconds", out object value)) ? "1000" : (value?.ToString() ?? "1000")), out var result))
		{
			result = 1000;
		}
		await Task.Delay(Math.Max(0, result), ct);
		return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
	}
}
