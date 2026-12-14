using System;
using System.Windows.Media;

namespace AutoMake.App.Models;

public class TimelineBlockItem
{
	public string Title { get; set; } = string.Empty;

	public string TimeRange { get; set; } = string.Empty;

	public int StartMinute { get; set; }

	public int DurationMinutes { get; set; }

	public double LeftPx => (double)StartMinute * 1.0;

	public double WidthPx => Math.Max(12.0, (double)DurationMinutes * 1.0);

	public bool IsAvailable { get; set; }

	public bool IsConflict { get; set; }

	public bool IsRunning { get; set; }

	public Brush BackgroundBrush { get; set; } = Brushes.Transparent;

	public Brush BorderBrush { get; set; } = Brushes.Transparent;

	public Brush ForegroundBrush { get; set; } = Brushes.White;

	public Brush TimeForegroundBrush { get; set; } = Brushes.LightGray;

	public string BorderThickness { get; set; } = "1";

	public string TooltipText { get; set; } = string.Empty;
}
