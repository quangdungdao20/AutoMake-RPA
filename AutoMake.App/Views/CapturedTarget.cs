using System.Drawing;

namespace AutoMake.App.Views;

public class CapturedTarget
{
	public int X { get; set; }

	public int Y { get; set; }

	public int Width { get; set; }

	public int Height { get; set; }

	public int ScrollDelta { get; set; }

	public string AutomationId { get; set; } = "";

	public string ElementName { get; set; } = "";

	public string ControlType { get; set; } = "";

	public string ClassName { get; set; } = "";

	public int ProcessId { get; set; }

	public string WindowTitle { get; set; } = "";

	public string FrameworkId { get; set; } = "";

	public string ImageData { get; set; } = "";

	public bool HasUiaIdentity { get; set; }

	public Rectangle BoundingRect { get; set; }

	public string Value { get; set; } = "";

	public string CellReference { get; set; } = "";

	public string HoverName { get; set; } = "";
}
