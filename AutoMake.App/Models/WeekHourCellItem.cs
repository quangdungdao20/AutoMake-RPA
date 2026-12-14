using System.Windows.Media;

namespace AutoMake.App.Models;

public class WeekHourCellItem
{
	public int HourIndex { get; set; }

	public string HourText { get; set; } = string.Empty;

	public int JobCount { get; set; }

	public string Label { get; set; } = string.Empty;

	public Brush StateBrush { get; set; } = Brushes.Transparent;

	public Brush ForegroundBrush { get; set; } = Brushes.White;

	public string TooltipText { get; set; } = string.Empty;
}
