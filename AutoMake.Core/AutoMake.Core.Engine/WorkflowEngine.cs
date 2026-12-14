using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Core.Engine;

public class WorkflowEngine(StepDispatcher dispatcher, IVariableService variables, BreakpointManager breakpoints, IScreenRecordingService screenRecording) : IWorkflowEngine
{
	private readonly SemaphoreSlim _pauseGate = new SemaphoreSlim(1, 1);

	private volatile bool _paused;

	public event EventHandler<StepStartedEventArgs>? StepStarted;

	public event EventHandler<StepCompletedEventArgs>? StepCompleted;

	public event EventHandler<LogEntryEventArgs>? LogEmitted;

	public event EventHandler<JobStatusChangedEventArgs>? JobStatusChanged;

	public event EventHandler<BreakpointHitEventArgs>? BreakpointHit;

	public async Task<bool> RunAsync(JobContext context, CancellationToken ct = default(CancellationToken))
	{
		if (_paused || _pauseGate.CurrentCount == 0)
		{
			_paused = false;
			try
			{
				_pauseGate.Release();
			}
			catch
			{
			}
		}
		context.Status = JobStatus.Running;
		context.StartTime = DateTime.UtcNow;
		try
		{
			this.JobStatusChanged?.Invoke(this, new JobStatusChangedEventArgs(context));
		}
		catch
		{
		}
		bool result;
		try
		{
			variables.Initialize(context);
			Log(context, AutoMakeLogLevel.Info, "Starting workflow: " + context.WorkflowName);
			bool flag = await RunStepsAsync(context.Workflow.Steps, context, ct);
			context.Status = (flag ? JobStatus.Completed : JobStatus.Failed);
			context.EndTime = DateTime.UtcNow;
			Log(context, flag ? AutoMakeLogLevel.Success : AutoMakeLogLevel.Error, $"Workflow {(flag ? "completed" : "failed")} in {context.Elapsed.TotalSeconds:F1}s");
			try
			{
				this.JobStatusChanged?.Invoke(this, new JobStatusChangedEventArgs(context));
			}
			catch
			{
			}
			result = flag;
		}
		catch (OperationCanceledException)
		{
			context.Status = JobStatus.Cancelled;
			context.EndTime = DateTime.UtcNow;
			Log(context, AutoMakeLogLevel.Warning, "Workflow cancelled");
			try
			{
				this.JobStatusChanged?.Invoke(this, new JobStatusChangedEventArgs(context));
			}
			catch
			{
			}
			result = false;
		}
		catch (Exception ex2)
		{
			context.Status = JobStatus.Failed;
			context.EndTime = DateTime.UtcNow;
			Log(context, AutoMakeLogLevel.Error, "Workflow error: " + ex2.Message);
			try
			{
				this.JobStatusChanged?.Invoke(this, new JobStatusChangedEventArgs(context));
			}
			catch
			{
			}
			result = false;
		}
		finally
		{
			await screenRecording.StopAsync(context.JobId);
		}
		return result;
	}

	public async Task<bool> RunStepsAsync(List<WorkflowStep> steps, JobContext context, CancellationToken ct)
	{
		steps = FlatBlockNester.Nest(steps);
		for (int stepIndex = 0; stepIndex < steps.Count; stepIndex++)
		{
			if (context.WorkflowEndRequested)
			{
				return true;
			}
			WorkflowStep step = steps[stepIndex];
			ct.ThrowIfCancellationRequested();
			if (!step.Enabled)
			{
				continue;
			}
			await _pauseGate.WaitAsync(ct);
			_pauseGate.Release();
			if (step.Breakpoint)
			{
				Log(context, AutoMakeLogLevel.Debug, "⏸ Breakpoint: " + step.Name);
				this.BreakpointHit?.Invoke(this, new BreakpointHitEventArgs(context, step));
				await breakpoints.WaitAtBreakpointAsync(step.Id, ct);
			}
			StepResult stepResult = await RunSingleStepAsync(context, step, ct);
			if (!stepResult.Success && !step.ContinueOnError && context.Workflow.Settings.StopOnFirstError)
			{
				return false;
			}
			object value;
			bool flag = stepResult.Outputs.TryGetValue("_stopWorkflow", out value);
			bool flag2;
			if (flag)
			{
				if (value is bool)
				{
					if (!(bool)value)
					{
						goto IL_02c3;
					}
				}
				else
				{
					switch (value as string)
					{
					case "true":
					case "True":
						break;
					default:
						goto IL_02c3;
					}
				}
				flag2 = true;
				goto IL_02c6;
			}
			goto IL_02ca;
			IL_02c6:
			flag = flag2;
			goto IL_02ca;
			IL_02c3:
			flag2 = false;
			goto IL_02c6;
			IL_02ca:
			if (flag)
			{
				context.WorkflowEndRequested = true;
				Log(context, AutoMakeLogLevel.Info, "Step '" + step.Name + "' triggered End. Workflow finished successfully.");
				return true;
			}
			if (stepResult.Outputs.TryGetValue("_jumpToStepNumber", out object value2) && int.TryParse(value2?.ToString(), out var result))
			{
				context.PendingJumpStepNumber = result;
			}
			if (context.PendingJumpStepNumber.HasValue)
			{
				int value3 = context.PendingJumpStepNumber.Value;
				if (value3 >= 1 && value3 <= context.Workflow.Steps.Count)
				{
					WorkflowStep target = context.Workflow.Steps[value3 - 1];
					int num = FindStepIndex(steps, target);
					if (num >= 0)
					{
						context.PendingJumpStepNumber = null;
						Log(context, AutoMakeLogLevel.Info, $"Jumping to step {value3} inside current execution block.");
						stepIndex = num - 1;
						continue;
					}
					Log(context, AutoMakeLogLevel.Info, $"Step {value3} is outside current execution block. Unwinding block stack...");
					return true;
				}
			}
			if (context.WorkflowEndRequested)
			{
				return true;
			}
			if (context.LoopBreakRequested)
			{
				return true;
			}
		}
		return true;
	}

	public async Task<StepResult> RunSingleStepAsync(JobContext context, WorkflowStep step, CancellationToken ct = default(CancellationToken))
	{
		ct.ThrowIfCancellationRequested();
		try
		{
			this.StepStarted?.Invoke(this, new StepStartedEventArgs(context, step));
		}
		catch
		{
		}
		Log(context, AutoMakeLogLevel.Debug, "→ " + step.Name, step.Id, step.Name);
		context.LiveLog = delegate(string msg2)
		{
			Log(context, AutoMakeLogLevel.Info, msg2, step.Id, step.Name);
		};
		StepResult result = await RetryPolicy.ExecuteWithRetryAsync(step, () => dispatcher.DispatchAsync(step, context, ct), delegate(string msg2)
		{
			Log(context, AutoMakeLogLevel.Warning, msg2, step.Id, step.Name);
		}, ct);
		context.StepResults.Add(result);
		try
		{
			this.StepCompleted?.Invoke(this, new StepCompletedEventArgs(context, step, result));
		}
		catch
		{
		}
		await screenRecording.NotifyStepCompletedAsync(context.JobId, step.Id);
		IReadOnlyList<string> tableColumns;
		IReadOnlyList<IReadOnlyList<string>> tableRows;
		bool flag = TryGetTablePreview(result, out tableColumns, out tableRows);
		if (result.Success)
		{
			string value = "";
			if (result.Outputs.TryGetValue("message", out object value2) && value2 is string { Length: >0 } text)
			{
				value = ((step.Type == StepType.ReadScreenText) ? (":" + Environment.NewLine + text) : (": " + text));
			}
			Log(context, AutoMakeLogLevel.Info, $"✓ {step.Name} ({result.Duration.TotalMilliseconds:F0}ms){value}", step.Id, step.Name, flag ? tableColumns : null, flag ? tableRows : null);
			if (result.Outputs.TryGetValue("_debug", out object value3) && value3 is string msg)
			{
				Log(context, AutoMakeLogLevel.Debug, msg, step.Id, step.Name);
			}
		}
		else
		{
			Log(context, AutoMakeLogLevel.Error, "✗ " + step.Name + ": " + result.ErrorMessage, step.Id, step.Name);
		}
		return result;
	}

	public async Task PauseAsync(string jobId)
	{
		if (!_paused)
		{
			_paused = true;
			await _pauseGate.WaitAsync();
		}
	}

	public Task ResumeAsync(string jobId)
	{
		if (_paused)
		{
			_paused = false;
			_pauseGate.Release();
		}
		breakpoints.ContinueAll();
		return Task.CompletedTask;
	}

	public Task StopAsync(string jobId)
	{
		return Task.CompletedTask;
	}

	private static bool TryGetTablePreview(StepResult result, out IReadOnlyList<string>? tableColumns, out IReadOnlyList<IReadOnlyList<string>>? tableRows)
	{
		tableColumns = null;
		tableRows = null;
		if (!result.Outputs.TryGetValue("logTableColumns", out object value) || !(value is IEnumerable<string> source))
		{
			return false;
		}
		List<string> list = source.Select((string column, int index) => string.IsNullOrWhiteSpace(column) ? $"Column {index + 1}" : column).ToList();
		if (list.Count == 0)
		{
			return false;
		}
		object value2;
		List<IReadOnlyList<string>> list2 = ((result.Outputs.TryGetValue("logTableRows", out value2) && value2 is IEnumerable<IEnumerable<string>> source2) ? source2.Select((Func<IEnumerable<string>, IReadOnlyList<string>>)((IEnumerable<string> row) => row.Select((string cell) => cell ?? string.Empty).ToList())).ToList() : new List<IReadOnlyList<string>>());
		tableColumns = list;
		tableRows = list2;
		return true;
	}

	private void Log(JobContext ctx, AutoMakeLogLevel level, string msg, string? stepId = null, string? stepName = null, IReadOnlyList<string>? tableColumns = null, IReadOnlyList<IReadOnlyList<string>>? tableRows = null)
	{
		this.LogEmitted?.Invoke(this, new LogEntryEventArgs(new LogEntry
		{
			Level = level,
			Message = msg,
			JobId = ctx.JobId,
			StepId = stepId,
			StepName = stepName,
			TableColumns = tableColumns,
			TableRows = tableRows
		}));
	}

	private static int FindStepIndex(List<WorkflowStep> list, WorkflowStep target)
	{
		for (int i = 0; i < list.Count; i++)
		{
			WorkflowStep workflowStep = list[i];
			if (workflowStep == target || workflowStep.Id == target.Id)
			{
				return i;
			}
			if (workflowStep.ThenSteps != null && ContainsStep(workflowStep.ThenSteps, target))
			{
				return i;
			}
			if (workflowStep.ElseSteps != null && ContainsStep(workflowStep.ElseSteps, target))
			{
				return i;
			}
			if (workflowStep.LoopSteps != null && ContainsStep(workflowStep.LoopSteps, target))
			{
				return i;
			}
		}
		return -1;
	}

	private static bool ContainsStep(List<WorkflowStep> list, WorkflowStep target)
	{
		foreach (WorkflowStep item in list)
		{
			if (item == target || item.Id == target.Id)
			{
				return true;
			}
			if (item.ThenSteps != null && ContainsStep(item.ThenSteps, target))
			{
				return true;
			}
			if (item.ElseSteps != null && ContainsStep(item.ElseSteps, target))
			{
				return true;
			}
			if (item.LoopSteps != null && ContainsStep(item.LoopSteps, target))
			{
				return true;
			}
		}
		return false;
	}
}
