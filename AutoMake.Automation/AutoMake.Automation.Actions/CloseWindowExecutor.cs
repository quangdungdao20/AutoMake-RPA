using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Automation.Native;

namespace AutoMake.Automation.Actions;

public class CloseWindowExecutor(IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.CloseWindow;

	public Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		object value;
		string text = variables.Resolve((!step.Parameters.TryGetValue("windowTitle", out value)) ? "" : (value?.ToString() ?? ""));
		if (string.IsNullOrWhiteSpace(text))
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Cần nhập tiêu đề cửa sổ cần đóng"));
		}
		nint num = _003CWindowActionExecutor_003EF59F2F696D03C6FE0DBB516677C9A43A1180DB1DBAEFEEEE06829AC1A4E492B8B__WindowHelper.FindByTitle(text);
		if (num == IntPtr.Zero)
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Không tìm thấy cửa sổ: '" + text + "'"));
		}
		Win32Api.PostMessage(num, 16u, IntPtr.Zero, IntPtr.Zero);
		return Task.FromResult(StepResult.Ok(step.Id, step.Name, stopwatch.Elapsed));
	}
}
