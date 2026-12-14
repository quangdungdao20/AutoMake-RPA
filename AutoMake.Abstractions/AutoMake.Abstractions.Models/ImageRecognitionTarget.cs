namespace AutoMake.Abstractions.Models;

public class ImageRecognitionTarget
{
	public string TemplateImagePath { get; set; } = string.Empty;

	public double ConfidenceThreshold { get; set; } = 0.85;

	public SearchRegion? SearchRegion { get; set; }
}
