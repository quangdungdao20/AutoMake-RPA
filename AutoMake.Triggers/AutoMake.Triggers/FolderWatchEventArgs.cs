using System;

namespace AutoMake.Triggers;

public class FolderWatchEventArgs(string file, string ruleName, bool success, string message) : EventArgs()
{
	public string File { get; } = file;

	public string RuleName { get; } = ruleName;

	public bool Success { get; } = success;

	public string Message { get; } = message;
}
