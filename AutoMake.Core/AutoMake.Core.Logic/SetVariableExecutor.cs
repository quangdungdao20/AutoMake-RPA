using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Core.Logic;

public class SetVariableExecutor(IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.SetVariable;

	public Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		object value;
		string text = ((!step.Parameters.TryGetValue("variableName", out value)) ? "" : (value?.ToString() ?? ""));
		object value3;
		string value2 = (step.Parameters.TryGetValue("value", out value3) ? variables.Resolve(value3?.ToString() ?? "") : "");
		if (string.IsNullOrEmpty(text))
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Variable name is required"));
		}
		variables.Set(text, value2);
		return Task.FromResult(StepResult.Ok(step.Id, step.Name, stopwatch.Elapsed));
	}
}
