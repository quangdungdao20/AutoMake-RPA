using System.Collections.Generic;

namespace AutoMake.Automation.Actions;

public sealed class OcrTableRow
{
	public List<OcrTableCell> Cells { get; } = new List<OcrTableCell>();
}
