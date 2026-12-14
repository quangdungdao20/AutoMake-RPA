using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Core.Logic;

public sealed class ParseApiResponseExecutor(IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.ParseApiResponse;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		string text = Param(step, "input", "{{responseBody}}");
		string text2 = variables.Resolve(text);
		string text3 = Param(step, "parseMode", "AutoExtract");
		string outputVariable = Param(step, "outputVariable", "apiResult").Trim();
		string jsonPaths = Param(step, "jsonPaths", "");
		string fieldNames = Param(step, "fieldNames", "text, answer, result, content, output");
		string regexPattern = Param(step, "regexPattern", "");
		int result;
		int regexGroup = ((!int.TryParse(Param(step, "regexGroup", "1"), out result)) ? 1 : result);
		string code = Param(step, "pythonCode", "");
		string pythonExecutable = Param(step, "pythonExecutable", "python");
		int result2;
		int timeoutSeconds = (int.TryParse(Param(step, "pythonTimeoutSeconds", "30"), out result2) ? result2 : 30);
		if (string.IsNullOrWhiteSpace(text2))
		{
			return StepResult.Fail(step.Id, step.Name, "Input response is required");
		}
		if (text2 == text && text2.StartsWith("{{") && text2.EndsWith("}}"))
		{
			return StepResult.Fail(step.Id, step.Name, "Input variable was not found: " + text2);
		}
		if (string.IsNullOrWhiteSpace(outputVariable))
		{
			return StepResult.Fail(step.Id, step.Name, "Output variable is required");
		}
		string result3;
		string error;
		if (text3 == "Python")
		{
			(bool, string, string) tuple = await PythonResponseParser.ExecuteAsync(text2, code, pythonExecutable, timeoutSeconds, ct);
			if (!tuple.Item1)
			{
				return StepResult.Fail(step.Id, step.Name, tuple.Item3);
			}
			result3 = tuple.Item2;
		}
		else if (!ApiResponseParser.TryParse(text2, text3, jsonPaths, fieldNames, regexPattern, regexGroup, out result3, out error))
		{
			return StepResult.Fail(step.Id, step.Name, error);
		}
		variables.Set(outputVariable, result3);
		StepResult stepResult = StepResult.Ok(step.Id, step.Name, stopwatch.Elapsed);
		stepResult.Outputs[outputVariable] = result3;
		stepResult.Outputs["message"] = result3;
		return stepResult;
	}

	private static string Param(WorkflowStep step, string key, string defaultValue)
	{
		if (!step.Parameters.TryGetValue(key, out object value))
		{
			return defaultValue;
		}
		return value?.ToString() ?? defaultValue;
	}
}
