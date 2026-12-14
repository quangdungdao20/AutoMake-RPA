using System;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Models;

namespace AutoMake.Abstractions.Interfaces;

public interface IWorkflowEngine
{
	event EventHandler<StepStartedEventArgs>? StepStarted;

	event EventHandler<StepCompletedEventArgs>? StepCompleted;

	event EventHandler<LogEntryEventArgs>? LogEmitted;

	event EventHandler<JobStatusChangedEventArgs>? JobStatusChanged;

	event EventHandler<BreakpointHitEventArgs>? BreakpointHit;

	Task<bool> RunAsync(JobContext context, CancellationToken ct = default(CancellationToken));

	Task<StepResult> RunSingleStepAsync(JobContext context, WorkflowStep step, CancellationToken ct = default(CancellationToken));

	Task PauseAsync(string jobId);

	Task ResumeAsync(string jobId);

	Task StopAsync(string jobId);
}
