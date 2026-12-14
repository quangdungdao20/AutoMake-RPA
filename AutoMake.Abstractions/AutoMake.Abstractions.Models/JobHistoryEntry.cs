using System;
using System.Collections.Generic;
using AutoMake.Abstractions.Enums;

namespace AutoMake.Abstractions.Models;

public class JobHistoryEntry
{
	public string JobId { get; set; } = "";

	public string WorkflowName { get; set; } = "";

	public DateTime StartTime { get; set; }

	public DateTime? EndTime { get; set; }

	public JobStatus Status { get; set; }

	public int TotalSteps { get; set; }

	public int FailedSteps { get; set; }

	public string? TriggerSource { get; set; }

	public string? FirstError { get; set; }

	public List<JobHistoryStepEntry> Steps { get; set; } = new List<JobHistoryStepEntry>();

	public TimeSpan Duration
	{
		get
		{
			if (!EndTime.HasValue)
			{
				return TimeSpan.Zero;
			}
			return EndTime.Value - StartTime;
		}
	}
}
