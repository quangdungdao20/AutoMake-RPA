namespace AutoMake.Abstractions.Models;

public class JobHistoryStepEntry
{
	public int StepIndex { get; set; }

	public string StepName { get; set; } = "";

	public bool Success { get; set; }

	public double DurationMs { get; set; }

	public string? ErrorMessage { get; set; }
}
