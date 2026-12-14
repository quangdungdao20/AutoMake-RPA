namespace AutoMake.Automation.Actions;

public sealed class ClipboardTableResult
{
	public OcrTableLayout? Layout { get; }

	public string Text { get; }

	public string Source { get; }

	public string? Error { get; }

	public bool IsSuccess
	{
		get
		{
			if (Layout != null)
			{
				return string.IsNullOrWhiteSpace(Error);
			}
			return false;
		}
	}

	private ClipboardTableResult(OcrTableLayout? layout, string text, string source, string? error)
	{
		Layout = layout;
		Text = text;
		Source = source;
		Error = error;
	}

	public static ClipboardTableResult Success(OcrTableLayout layout, string text, string source)
	{
		return new ClipboardTableResult(layout, text, source, null);
	}

	public static ClipboardTableResult Failure(string error)
	{
		return new ClipboardTableResult(null, string.Empty, string.Empty, error);
	}
}
