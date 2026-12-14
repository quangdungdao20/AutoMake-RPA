using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Core.Engine;
using AutoMake.Core.Project;

namespace AutoMake.Core.Logic;

public sealed class TryCatchFinallyExecutor(Lazy<WorkflowEngine> engine, IVariableService variables, Func<string> getJobsFolder) : IStepExecutor
{
	private sealed record ChildJobResult(bool Success, string? Error, string? FailedStep);

	public StepType SupportedType => StepType.TryCatchFinally;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		string tryJob = ResolveParameter(step, "tryJob");
		string catchJob = ResolveParameter(step, "catchJob");
		string finallyJob = ResolveParameter(step, "finallyJob");
		string errorVariable = Parameter(step, "errorVariable", "lastError");
		string failedStepVariable = Parameter(step, "failedStepVariable", "failedStep");
		string successVariable = Parameter(step, "successVariable", "trySucceeded");
		if (string.IsNullOrWhiteSpace(tryJob))
		{
			return StepResult.Fail(step.Id, step.Name, "Try Job không được để trống");
		}
		ChildJobResult catchResult = null;
		ChildJobResult finallyResult = null;
		ChildJobResult tryResult;
		try
		{
			tryResult = await RunChildJobAsync(tryJob, context, ct);
			variables.Set(successVariable, tryResult.Success);
			if (!tryResult.Success)
			{
				variables.Set(errorVariable, tryResult.Error ?? "Lỗi không xác định");
				variables.Set(failedStepVariable, tryResult.FailedStep ?? "");
				if (!string.IsNullOrWhiteSpace(catchJob))
				{
					catchResult = await RunChildJobAsync(catchJob, context, ct);
				}
			}
		}
		finally
		{
			if (!string.IsNullOrWhiteSpace(finallyJob))
			{
				finallyResult = await RunChildJobAsync(finallyJob, context, ct);
			}
		}
		if ((object)finallyResult != null && !finallyResult.Success)
		{
			return StepResult.Fail(step.Id, step.Name, "Finally Job '" + finallyJob + "' thất bại: " + finallyResult.Error);
		}
		if (!tryResult.Success && string.IsNullOrWhiteSpace(catchJob))
		{
			return StepResult.Fail(step.Id, step.Name, tryResult.Error ?? ("Try Job '" + tryJob + "' thất bại"));
		}
		if ((object)catchResult != null && !catchResult.Success)
		{
			return StepResult.Fail(step.Id, step.Name, "Catch Job '" + catchJob + "' thất bại: " + catchResult.Error);
		}
		StepResult stepResult = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
		stepResult.Outputs["message"] = (tryResult.Success ? ("Try Job '" + tryJob + "' hoàn thành") : ("Đã xử lý lỗi của Try Job '" + tryJob + "'"));
		return stepResult;
	}

	private async Task<ChildJobResult> RunChildJobAsync(string jobName, JobContext context, CancellationToken ct)
	{
		string text = FindJobFile(getJobsFolder(), jobName);
		if (text == null)
		{
			return new ChildJobResult(Success: false, "Không tìm thấy Job '" + jobName + "'", null);
		}
		WorkflowDefinition workflowDefinition;
		try
		{
			workflowDefinition = await WorkflowSerializer.LoadAsync(text);
		}
		catch (Exception ex)
		{
			return new ChildJobResult(Success: false, "Không thể tải Job '" + jobName + "': " + ex.Message, null);
		}
		if (workflowDefinition == null)
		{
			return new ChildJobResult(Success: false, "Job '" + jobName + "' không hợp lệ", null);
		}
		int resultStart = context.StepResults.Count;
		await engine.Value.RunStepsAsync(workflowDefinition.Steps, context, ct);
		StepResult stepResult = context.StepResults.Skip(resultStart).LastOrDefault((StepResult result) => !result.Success);
		if (stepResult == null)
		{
			return new ChildJobResult(Success: true, null, null);
		}
		return new ChildJobResult(Success: false, stepResult?.ErrorMessage ?? ("Job '" + jobName + "' thất bại"), stepResult?.StepName);
	}

	private string ResolveParameter(WorkflowStep step, string name)
	{
		return variables.Resolve(Parameter(step, name, ""));
	}

	private static string Parameter(WorkflowStep step, string name, string defaultValue)
	{
		if (!step.Parameters.TryGetValue(name, out object value))
		{
			return defaultValue;
		}
		return value?.ToString() ?? defaultValue;
	}

	private static string? FindJobFile(string folder, string jobName)
	{
		if (!Directory.Exists(folder))
		{
			return null;
		}
		string text = Path.Combine(folder, jobName + ".json");
		if (File.Exists(text))
		{
			return text;
		}
		return Directory.GetFiles(folder, "*.json", SearchOption.TopDirectoryOnly).FirstOrDefault((string file) => Path.GetFileNameWithoutExtension(file).Equals(jobName, StringComparison.OrdinalIgnoreCase));
	}
}
