using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Automation.Native;

namespace AutoMake.Automation.Actions;

public class MinimizeEdgeExecutor : IStepExecutor
{
	public StepType SupportedType => StepType.MinimizeEdge;

	public Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		List<nint> list = (from h in Win32Api.GetAllWindows()
			where Win32Api.GetWindowTitle(h).Contains("Edge", StringComparison.OrdinalIgnoreCase)
			select h).ToList();
		if (list.Count == 0)
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Không tìm thấy cửa sổ Edge nào đang mở"));
		}
		foreach (nint item in list)
		{
			Win32Api.ShowWindow(item, 6);
		}
		return Task.FromResult(StepResult.Ok(step.Id, step.Name, stopwatch.Elapsed));
	}
}
