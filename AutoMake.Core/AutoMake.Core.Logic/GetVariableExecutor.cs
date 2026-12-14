using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Core.Logic;

public class GetVariableExecutor(IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.GetVariable;

	public Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		object value;
		string text = ((!step.Parameters.TryGetValue("variableName", out value)) ? "" : (value?.ToString() ?? ""));
		object value2;
		string text2 = ((!step.Parameters.TryGetValue("outputVariable", out value2)) ? text : (value2?.ToString() ?? text));
		if (string.IsNullOrEmpty(text))
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, "variableName is required"));
		}
		string value3 = variables.Resolve("{{" + text + "}}");
		if (!string.IsNullOrEmpty(text2) && text2 != text)
		{
			variables.Set(text2, value3);
		}
		StepResult stepResult = StepResult.Ok(step.Id, step.Name, stopwatch.Elapsed);
		stepResult.Outputs[text2] = value3;
		return Task.FromResult(stepResult);
	}
}
