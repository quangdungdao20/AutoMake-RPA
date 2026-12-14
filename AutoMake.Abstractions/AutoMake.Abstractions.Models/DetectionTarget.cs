using System.Collections.Generic;
using AutoMake.Abstractions.Enums;

namespace AutoMake.Abstractions.Models;

public class DetectionTarget
{
	public DetectionMethod DetectionMethod { get; set; }

	public List<DetectionMethod> FallbackMethods { get; set; } = new List<DetectionMethod>();

	public UIAutomationTarget? UiAutomation { get; set; }

	public ImageRecognitionTarget? ImageRecognition { get; set; }

	public OcrTarget? Ocr { get; set; }

	public CoordinateTarget? Coordinate { get; set; }
}
