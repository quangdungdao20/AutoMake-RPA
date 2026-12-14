using System.Collections.Generic;

namespace AutoMake.App.Models;

public class DayTimelineJobRow
{
	public string JobName { get; set; } = string.Empty;

	public string ProcessName { get; set; } = string.Empty;

	public string JobFilePath { get; set; } = string.Empty;

	public List<TimelineBlockItem> Blocks { get; set; } = new List<TimelineBlockItem>();
}
