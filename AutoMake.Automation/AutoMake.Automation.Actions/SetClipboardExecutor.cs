using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Automation.Actions;

public class SetClipboardExecutor(IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.SetClipboard;

	public Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		object value;
		string text = variables.Resolve((!step.Parameters.TryGetValue("text", out value)) ? "" : (value?.ToString() ?? ""));
		TaskCompletionSource<bool> tcs = new TaskCompletionSource<bool>();
		Thread thread = new Thread((ThreadStart)delegate
		{
			try
			{
				if (string.IsNullOrEmpty(text))
				{
					Clipboard.Clear();
				}
				else
				{
					Clipboard.SetText(text);
				}
				tcs.SetResult(result: true);
			}
			catch (Exception exception)
			{
				tcs.SetException(exception);
			}
		});
		thread.SetApartmentState(ApartmentState.STA);
		thread.Start();
		tcs.Task.Wait(ct);
		return Task.FromResult(StepResult.Ok(step.Id, step.Name, stopwatch.Elapsed));
	}
}
