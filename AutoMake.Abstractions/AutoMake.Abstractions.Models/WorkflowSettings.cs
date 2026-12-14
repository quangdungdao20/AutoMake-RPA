namespace AutoMake.Abstractions.Models;

public class WorkflowSettings
{
	public int DefaultTimeoutMs { get; set; } = 30000;

	public int DefaultRetryCount { get; set; } = 3;

	public int DefaultRetryDelayMs { get; set; } = 1000;

	public bool StopOnFirstError { get; set; } = true;

	public bool ScreenshotOnError { get; set; } = true;

	public bool NotifyOnComplete { get; set; }

	public bool NotifyOnFailure { get; set; }

	public string NotifyEmail { get; set; } = string.Empty;
}
