using System;
using System.Windows.Media;

namespace AutoMake.App.Models;

public class MonthTimelineDayItem
{
	public DateTime Date { get; set; }

	public int DayNumber { get; set; }

	public bool IsCurrentMonth { get; set; }

	public bool IsToday { get; set; }

	public double ScheduledHours { get; set; }

	public string ScheduledHoursText { get; set; } = string.Empty;

	public string AvailableHoursText { get; set; } = string.Empty;

	public int UtilizationPercent { get; set; }

	public string UtilizationText => $"{UtilizationPercent}% utilized";

	public Brush BorderBrush { get; set; } = Brushes.Transparent;
}
