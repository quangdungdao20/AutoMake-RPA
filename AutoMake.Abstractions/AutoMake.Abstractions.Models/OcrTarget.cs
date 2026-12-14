namespace AutoMake.Abstractions.Models;

public class OcrTarget
{
	public string SearchText { get; set; } = string.Empty;

	public string MatchMode { get; set; } = "Contains";

	public string Language { get; set; } = "eng";
}
