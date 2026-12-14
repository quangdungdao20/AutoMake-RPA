using System;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Core.Logic;

public class CommentExecutor : IStepExecutor
{
	public StepType SupportedType => StepType.Comment;

	public Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		return Task.FromResult(StepResult.Ok(step.Id, step.Name, TimeSpan.Zero));
	}
}
