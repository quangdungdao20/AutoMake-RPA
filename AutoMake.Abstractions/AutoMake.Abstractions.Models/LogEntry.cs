using System;
using System.Collections.Generic;
using AutoMake.Abstractions.Enums;

namespace AutoMake.Abstractions.Models;

public class LogEntry
{
	public DateTime Timestamp { get; set; } = DateTime.Now;

	public AutoMakeLogLevel Level { get; set; }

	public string Message { get; set; } = string.Empty;

	public string? StepId { get; set; }

	public string? StepName { get; set; }

	public string? JobId { get; set; }

	public Exception? Exception { get; set; }

	public IReadOnlyList<string>? TableColumns { get; set; }

	public IReadOnlyList<IReadOnlyList<string>>? TableRows { get; set; }

	public string FormattedMessage => $"[{Timestamp:HH:mm:ss.fff}] [{Level.ToString().ToUpper(),-7}] {((StepName != null) ? ("[" + StepName + "] ") : "")}{Message}";
}
