using System;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Models;

namespace AutoMake.Core.Engine;

public class RetryPolicy
{
	public static async Task<StepResult> ExecuteWithRetryAsync(WorkflowStep step, Func<Task<StepResult>> action, Action<string>? onRetry = null, CancellationToken ct = default(CancellationToken))
	{
		StepResult lastResult = null;
		int maxAttempts = step.RetryCount + 1;
		for (int attempt = 1; attempt <= maxAttempts; attempt++)
		{
			ct.ThrowIfCancellationRequested();
			lastResult = await action();
			if (lastResult.Success)
			{
				return lastResult;
			}
			if (attempt < maxAttempts)
			{
				onRetry?.Invoke($"Retry {attempt}/{step.RetryCount}: {lastResult.ErrorMessage}");
				await Task.Delay(step.RetryDelayMs, ct);
			}
		}
		return lastResult;
	}
}
