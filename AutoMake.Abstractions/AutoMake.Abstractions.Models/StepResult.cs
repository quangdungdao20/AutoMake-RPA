using System;
using System.Collections.Generic;

namespace AutoMake.Abstractions.Models;

public class StepResult
{
	public string StepId { get; set; } = string.Empty;

	public string StepName { get; set; } = string.Empty;

	public bool Success { get; set; }

	public string? ErrorMessage { get; set; }

	public Exception? Exception { get; set; }

	public TimeSpan Duration { get; set; }

	public Dictionary<string, object?> Outputs { get; set; } = new Dictionary<string, object>();

	public int RetryCount { get; set; }

	public static StepResult Ok(string id, string name, TimeSpan duration)
	{
		return new StepResult
		{
			StepId = id,
			StepName = name,
			Success = true,
			Duration = duration
		};
	}

	public static StepResult Fail(string id, string name, string error, Exception? ex = null)
	{
		return new StepResult
		{
			StepId = id,
			StepName = name,
			Success = false,
			ErrorMessage = error,
			Exception = ex
		};
	}
}
