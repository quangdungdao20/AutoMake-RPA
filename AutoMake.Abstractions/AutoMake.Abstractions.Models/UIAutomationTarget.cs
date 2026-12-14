namespace AutoMake.Abstractions.Models;

public class UIAutomationTarget
{
	public string? AutomationId { get; set; }

	public string? ControlType { get; set; }

	public string? Name { get; set; }

	public string? ClassName { get; set; }

	public string? XPath { get; set; }

	public int? ProcessId { get; set; }

	public string? WindowTitle { get; set; }

	public string? FrameworkId { get; set; }

	public int? HintX { get; set; }

	public int? HintY { get; set; }
}
