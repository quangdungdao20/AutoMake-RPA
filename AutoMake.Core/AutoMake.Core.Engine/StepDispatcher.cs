using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Core.Engine;

public class StepDispatcher
{
	private readonly Dictionary<StepType, IStepExecutor> _executors;

	public StepDispatcher(IEnumerable<IStepExecutor> executors)
	{
		_executors = executors.ToDictionary((IStepExecutor e) => e.SupportedType);
	}

	public async Task<StepResult> DispatchAsync(WorkflowStep step, JobContext context, CancellationToken ct)
	{
		if (!_executors.TryGetValue(step.Type, out IStepExecutor value))
		{
			return StepResult.Fail(step.Id, step.Name, $"No executor registered for step type: {step.Type}");
		}
		Stopwatch sw = Stopwatch.StartNew();
		try
		{
			StepResult result = await value.ExecuteAsync(step, context, ct);
			result.StepId = step.Id;
			result.StepName = step.Name;
			result.Duration = sw.Elapsed;
			if (!result.Outputs.ContainsKey("_delayHandled") && step.Parameters.TryGetValue("_delayAfterMs", out object value2) && int.TryParse(value2?.ToString(), out var result2) && result2 > 0)
			{
				await Task.Delay(result2, ct);
			}
			return result;
		}
		catch (OperationCanceledException)
		{
			return StepResult.Fail(step.Id, step.Name, "Step cancelled");
		}
		catch (Exception ex2)
		{
			return StepResult.Fail(step.Id, step.Name, ex2.Message, ex2);
		}
	}
}
