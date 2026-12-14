using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Models;

namespace AutoMake.Abstractions.Interfaces;

public interface IStepExecutor
{
	StepType SupportedType { get; }

	Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken));
}
