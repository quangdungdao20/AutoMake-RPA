using AutoMake.Abstractions.Models;

namespace AutoMake.Core.Project;

public class WorkflowTemplate
{
	public string Name { get; set; } = "";

	public string Description { get; set; } = "";

	public string Icon { get; set; } = "FileOutline";

	public string Category { get; set; } = "General";

	public WorkflowDefinition Workflow { get; set; } = new WorkflowDefinition();
}
