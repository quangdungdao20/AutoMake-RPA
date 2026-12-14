using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Core.Project;

namespace AutoMake.Core.Logic;

public class CallJobExecutor(Lazy<IWorkflowEngine> engine, IVariableService variables, Func<string> getJobsFolder) : IStepExecutor
{
	public StepType SupportedType => StepType.CallJob;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		object value;
		string jobName = variables.Resolve((!step.Parameters.TryGetValue("jobName", out value)) ? "" : (value?.ToString() ?? ""));
		if (string.IsNullOrWhiteSpace(jobName))
		{
			return StepResult.Fail(step.Id, step.Name, "Tên Job không được để trống");
		}
		string text = getJobsFolder();
		string text2 = FindJobFile(text, jobName);
		if (text2 == null)
		{
			return StepResult.Fail(step.Id, step.Name, $"Không tìm thấy job '{jobName}' trong thư viện ({text})");
		}
		WorkflowDefinition workflowDefinition;
		try
		{
			workflowDefinition = await WorkflowSerializer.LoadAsync(text2);
		}
		catch (Exception ex)
		{
			return StepResult.Fail(step.Id, step.Name, "Không thể tải job: " + ex.Message);
		}
		if (workflowDefinition == null)
		{
			return StepResult.Fail(step.Id, step.Name, "Job file rỗng hoặc không hợp lệ");
		}
		JobContext subContext = new JobContext
		{
			WorkflowId = workflowDefinition.Id,
			WorkflowName = workflowDefinition.Name,
			Workflow = workflowDefinition,
			TriggerSource = "CallJob từ [" + context.WorkflowName + "]"
		};
		await engine.Value.RunAsync(subContext, ct);
		if (subContext.Status == JobStatus.Failed)
		{
			string text3 = subContext.StepResults.LastOrDefault((StepResult r) => !r.Success)?.ErrorMessage ?? "không rõ lỗi";
			return StepResult.Fail(step.Id, step.Name, "Job '" + jobName + "' thất bại: " + text3);
		}
		if (subContext.Status == JobStatus.Cancelled)
		{
			return StepResult.Fail(step.Id, step.Name, "Job '" + jobName + "' bị huỷ");
		}
		StepResult stepResult = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
		stepResult.Outputs["message"] = $"Xong '{jobName}' ({subContext.StepResults.Count} bước)";
		return stepResult;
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
		return Directory.GetFiles(folder, "*.json", SearchOption.TopDirectoryOnly).FirstOrDefault((string f) => Path.GetFileNameWithoutExtension(f).Equals(jobName, StringComparison.OrdinalIgnoreCase));
	}
}
