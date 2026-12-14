using System;

namespace AutoMake.App.ViewModels;

public class ActiveScheduleTimelineItem
{
	public string JobName { get; set; } = string.Empty;

	public string Type { get; set; } = string.Empty;

	public string FormattedTime { get; set; } = string.Empty;

	public string SummaryText { get; set; } = string.Empty;

	public DateTime NextRunDateTime { get; set; }
}
