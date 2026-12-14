using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using AutoMake.Abstractions.Enums;

namespace AutoMake.Abstractions.Models;

public class JobContext
{
	public string JobId { get; set; } = Guid.NewGuid().ToString();

	public string WorkflowId { get; set; } = string.Empty;

	public string WorkflowName { get; set; } = string.Empty;

	public WorkflowDefinition Workflow { get; set; } = new WorkflowDefinition();

	public Dictionary<string, object?> Variables { get; set; } = new Dictionary<string, object>();

	public JobStatus Status { get; set; }

	public DateTime StartTime { get; set; }

	public DateTime? EndTime { get; set; }

	public List<StepResult> StepResults { get; set; } = new List<StepResult>();

	public string? TriggerSource { get; set; }

	public string? TriggerContent { get; set; }

	public string? TriggerTitle { get; set; }

	public List<string>? TriggerColumns { get; set; }

	public List<List<string?>>? TriggerRows { get; set; }

	public Dictionary<string, CellSpan?>? TriggerTableSpans { get; set; }

	public int Priority { get; set; }

	public string ProjectPath { get; set; } = string.Empty;

	public DateTime? ScheduledTime { get; set; }

	public int? CustomOverdueMinutes { get; set; }

	public bool IsOverdue
	{
		get
		{
			if (TriggerSource == "Scheduler" && ScheduledTime.HasValue)
			{
				return ScheduledTime.Value < DateTime.Now;
			}
			return false;
		}
	}

	[JsonIgnore]
	public Action<string>? LiveLog { get; set; }

	[JsonIgnore]
	public bool LoopBreakRequested { get; set; }

	[JsonIgnore]
	public int? PendingJumpStepNumber { get; set; }

	[JsonIgnore]
	public bool WorkflowEndRequested { get; set; }

	public TimeSpan Elapsed
	{
		get
		{
			if (!EndTime.HasValue)
			{
				return DateTime.UtcNow - StartTime;
			}
			return EndTime.Value - StartTime;
		}
	}
}
