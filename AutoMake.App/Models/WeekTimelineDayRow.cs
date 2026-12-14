using System;
using System.Collections.Generic;

namespace AutoMake.App.Models;

public class WeekTimelineDayRow
{
	public string DayName { get; set; } = string.Empty;

	public DateTime Date { get; set; }

	public bool IsToday { get; set; }

	public List<WeekHourCellItem> Hours { get; set; } = new List<WeekHourCellItem>();
}
