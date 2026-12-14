namespace AutoMake.Abstractions.Models;

public class CoordinateTarget
{
	public int X { get; set; }

	public int Y { get; set; }

	public bool Relative { get; set; }

	public string? RelativeTo { get; set; }
}
