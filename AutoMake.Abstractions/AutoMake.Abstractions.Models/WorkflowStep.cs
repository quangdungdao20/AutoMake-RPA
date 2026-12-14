using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using AutoMake.Abstractions.Enums;

namespace AutoMake.Abstractions.Models;

public class WorkflowStep
{
	public string Id { get; set; } = Guid.NewGuid().ToString();

	public string Name { get; set; } = string.Empty;

	public StepType Type { get; set; }

	public bool Enabled { get; set; } = true;

	public bool Breakpoint { get; set; }

	public bool ContinueOnError { get; set; }

	public int TimeoutMs { get; set; } = 30000;

	public int RetryCount { get; set; }

	public int RetryDelayMs { get; set; } = 1000;

	public string? Comment { get; set; }

	public double CanvasX { get; set; }

	public double CanvasY { get; set; }

	[JsonExtensionData]
	public Dictionary<string, JsonElement>? ExtensionData { get; set; }

	public Dictionary<string, object?> Parameters { get; set; } = new Dictionary<string, object>();

	public List<WorkflowStep> ThenSteps { get; set; } = new List<WorkflowStep>();

	public List<WorkflowStep> ElseSteps { get; set; } = new List<WorkflowStep>();

	public List<WorkflowStep> LoopSteps { get; set; } = new List<WorkflowStep>();

	public WorkflowStep ShallowClone()
	{
		return (WorkflowStep)MemberwiseClone();
	}
}
