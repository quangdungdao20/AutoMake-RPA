using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Core.Engine;

namespace AutoMake.Core.Logic;

public sealed class RetryBlockExecutor(Lazy<WorkflowEngine> engine, IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.RetryBlock;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default)
	{
		var sw = Stopwatch.StartNew();
		int attempts = Math.Max(1, IntParameter(step, "maxAttempts", 3));
		int delay = Math.Max(0, IntParameter(step, "delayMs", 1000));
		string attemptVariable = Parameter(step, "attemptVariable", "retryAttempt");
		string lastError = string.Empty;

		for (var attempt = 1; attempt <= attempts; attempt++)
		{
			ct.ThrowIfCancellationRequested();
			variables.Set(attemptVariable, attempt);
			int resultStart = context.StepResults.Count;
			bool completed = await engine.Value.RunStepsAsync(step.LoopSteps, context, ct);
			var failures = context.StepResults.Skip(resultStart).Where(result => !result.Success).ToList();
			if (completed && failures.Count == 0)
			{
				variables.Set(Parameter(step, "successVariable", "retrySucceeded"), true);
				return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
			}

			lastError = failures.LastOrDefault()?.ErrorMessage ?? "Retry block failed";
			context.LiveLog?.Invoke($"[Retry] Attempt {attempt}/{attempts} failed: {lastError}");
			if (attempt < attempts && delay > 0)
			{
				await Task.Delay(delay, ct);
			}
		}

		variables.Set(Parameter(step, "successVariable", "retrySucceeded"), false);
		variables.Set(Parameter(step, "errorVariable", "retryError"), lastError);
		return StepResult.Fail(step.Id, step.Name, $"Retry block exhausted all attempts: {lastError}");
	}

	private int IntParameter(WorkflowStep step, string name, int defaultValue)
	{
		return int.TryParse(variables.Resolve(Parameter(step, name, defaultValue.ToString())), out var value) ? value : defaultValue;
	}

	private static string Parameter(WorkflowStep step, string name, string defaultValue)
	{
		return step.Parameters.TryGetValue(name, out var value) ? value?.ToString() ?? defaultValue : defaultValue;
	}
}
