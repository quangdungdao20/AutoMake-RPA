using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Core.Engine;

namespace AutoMake.Core.Logic;

public sealed class MonitorUntilExecutor(ExpressionEvaluator evaluator, Lazy<WorkflowEngine> engine, IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.MonitorUntil;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		string condition = Parameter(step, "condition", "").Trim();
		if (string.IsNullOrWhiteSpace(condition))
		{
			return StepResult.Fail(step.Id, step.Name, "Monitor Until requires a stop condition.");
		}
		int pollingMs = IntParameter(step, "pollingInterval", 500);
		int maxIterations = IntParameter(step, "maxIterations", 10000);
		string iterVar = Parameter(step, "iterationVariable", "i");
		int timeoutMs = ((step.TimeoutMs > 0) ? step.TimeoutMs : 30000);
		using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
		timeout.CancelAfter(timeoutMs);
		try
		{
			for (int i = 1; i <= maxIterations; i++)
			{
				timeout.Token.ThrowIfCancellationRequested();
				variables.Set(iterVar, i);
				bool flag = await engine.Value.RunStepsAsync(step.LoopSteps, context, timeout.Token);
				if (context.WorkflowEndRequested)
				{
					return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
				}
				if (context.LoopBreakRequested)
				{
					context.LoopBreakRequested = false;
					return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
				}
				if (context.PendingJumpStepNumber.HasValue)
				{
					return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
				}
				if (!flag && context.Workflow.Settings.StopOnFirstError)
				{
					return StepResult.Fail(step.Id, step.Name, "Monitor Until body failed.");
				}
				if (evaluator.Evaluate(condition))
				{
					return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
				}
				await Task.Delay(pollingMs, timeout.Token);
			}
		}
		catch (OperationCanceledException) when (!ct.IsCancellationRequested)
		{
			return StepResult.Fail(step.Id, step.Name, $"Monitor Until timeout after {timeoutMs}ms.");
		}
		return StepResult.Fail(step.Id, step.Name, $"Monitor Until reached max iterations: {maxIterations}.");
	}

	private static string Parameter(WorkflowStep step, string name, string fallback)
	{
		if (!step.Parameters.TryGetValue(name, out object value))
		{
			return fallback;
		}
		return value?.ToString() ?? fallback;
	}

	private static int IntParameter(WorkflowStep step, string name, int fallback)
	{
		if (!int.TryParse(Parameter(step, name, fallback.ToString()), out var result) || result <= 0)
		{
			return fallback;
		}
		return result;
	}
}
