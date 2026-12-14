using System;
using System.Collections.Generic;

namespace AutoMake.Abstractions.Models;

public class WorkflowDefinition
{
	public string Id { get; set; } = Guid.NewGuid().ToString();

	public string Name { get; set; } = "New Workflow";

	public string Description { get; set; } = string.Empty;

	public string Version { get; set; } = "1.0.0";

	public string Author { get; set; } = string.Empty;

	public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

	public DateTime ModifiedAt { get; set; } = DateTime.UtcNow;

	public List<string> Tags { get; set; } = new List<string>();

	public WorkflowSettings Settings { get; set; } = new WorkflowSettings();

	public List<WorkflowVariable> Variables { get; set; } = new List<WorkflowVariable>();

	public List<WorkflowStep> Steps { get; set; } = new List<WorkflowStep>();
}
