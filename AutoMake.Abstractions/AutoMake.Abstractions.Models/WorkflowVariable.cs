namespace AutoMake.Abstractions.Models;

public class WorkflowVariable
{
	public string Name { get; set; } = string.Empty;

	public string Type { get; set; } = "string";

	public object? DefaultValue { get; set; }

	public string Description { get; set; } = string.Empty;
}
