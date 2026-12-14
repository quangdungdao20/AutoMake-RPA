namespace AutoMake.Automation.Actions;

public sealed class OcrTableCell
{
	public int Column { get; set; }

	public string Text { get; set; } = "";

	public int Colspan { get; set; } = 1;

	public int Rowspan { get; set; } = 1;
}
