namespace AutoMake.App.ViewModels;

public class TriggerLogEntry(string message, bool isError)
{
	public string Message { get; } = message;

	public bool IsError { get; } = isError;

	public string Color
	{
		get
		{
			if (!IsError)
			{
				return "#90A4AE";
			}
			return "#F44336";
		}
	}
}
