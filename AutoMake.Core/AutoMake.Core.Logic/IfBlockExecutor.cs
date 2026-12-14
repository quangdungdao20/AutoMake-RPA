using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Core.Engine;

namespace AutoMake.Core.Logic;

public class IfBlockExecutor(ExpressionEvaluator evaluator, Lazy<WorkflowEngine> engine) : IStepExecutor
{
	public StepType SupportedType => StepType.If;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		object value;
		string condition = ((!step.Parameters.TryGetValue("condition", out value)) ? "" : (value?.ToString() ?? ""));
		List<WorkflowStep> list = (evaluator.Evaluate(condition) ? step.ThenSteps : step.ElseSteps);
		if (list.Count > 0)
		{
			await engine.Value.RunStepsAsync(list, context, ct);
		}
		return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
	}
}
