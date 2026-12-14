using System;

namespace AutoMake.Abstractions.Interfaces;

public class TriggerResultEventArgs(string file, bool success, string message) : EventArgs()
{
	public string File { get; } = file;

	public bool Success { get; } = success;

	public string Message { get; } = message;
}
