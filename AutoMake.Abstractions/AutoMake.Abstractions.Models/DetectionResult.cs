using System.Drawing;
using AutoMake.Abstractions.Enums;

namespace AutoMake.Abstractions.Models;

public class DetectionResult
{
	public bool Found { get; set; }

	public DetectionMethod UsedMethod { get; set; }

	public Rectangle? BoundingBox { get; set; }

	public Point? Center
	{
		get
		{
			if (!BoundingBox.HasValue)
			{
				return null;
			}
			return new Point(BoundingBox.Value.X + BoundingBox.Value.Width / 2, BoundingBox.Value.Y + BoundingBox.Value.Height / 2);
		}
	}

	public string? ExtractedText { get; set; }

	public object? NativeElement { get; set; }

	public string? ErrorMessage { get; set; }

	public static DetectionResult Success(DetectionMethod method, Rectangle box, object? element = null)
	{
		return new DetectionResult
		{
			Found = true,
			UsedMethod = method,
			BoundingBox = box,
			NativeElement = element
		};
	}

	public static DetectionResult Failure(string message)
	{
		return new DetectionResult
		{
			Found = false,
			ErrorMessage = message
		};
	}
}
