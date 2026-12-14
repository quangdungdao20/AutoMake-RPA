using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Core.Engine;

namespace AutoMake.Core.Logic;

public class LoopBlockExecutor(ExpressionEvaluator evaluator, Lazy<WorkflowEngine> engine, IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.Loop;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		object value;
		string text = ((!step.Parameters.TryGetValue("loopType", out value)) ? "Count" : value?.ToString());
		object value2;
		string iterVar = ((!step.Parameters.TryGetValue("iterationVariable", out value2)) ? "i" : (value2?.ToString() ?? "i"));
		if (text == "Count")
		{
			if (!int.TryParse(step.Parameters.TryGetValue("count", out object value3) ? variables.Resolve(value3?.ToString() ?? "1") : "1", out var count))
			{
				count = 1;
			}
			for (int i = 0; i < count; i++)
			{
				ct.ThrowIfCancellationRequested();
				variables.Set(iterVar, i);
				bool flag = await engine.Value.RunStepsAsync(step.LoopSteps, context, ct);
				if (context.WorkflowEndRequested)
				{
					break;
				}
				if (context.LoopBreakRequested)
				{
					context.LoopBreakRequested = false;
					break;
				}
				if (context.PendingJumpStepNumber.HasValue || (!flag && context.Workflow.Settings.StopOnFirstError))
				{
					break;
				}
			}
		}
		else if (text == "WhileCondition")
		{
			object value4;
			string condition = ((!step.Parameters.TryGetValue("condition", out value4)) ? "false" : (value4?.ToString() ?? "false"));
			int count = 10000;
			int i = 0;
			while (evaluator.Evaluate(condition) && i++ < count)
			{
				ct.ThrowIfCancellationRequested();
				variables.Set(iterVar, i);
				bool flag2 = await engine.Value.RunStepsAsync(step.LoopSteps, context, ct);
				if (context.WorkflowEndRequested)
				{
					break;
				}
				if (context.LoopBreakRequested)
				{
					context.LoopBreakRequested = false;
					break;
				}
				if (context.PendingJumpStepNumber.HasValue || (!flag2 && context.Workflow.Settings.StopOnFirstError))
				{
					break;
				}
			}
		}
		return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
	}
}
