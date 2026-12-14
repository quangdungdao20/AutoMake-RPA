using System;
using AutoMake.Abstractions.Models;

namespace AutoMake.Abstractions.Interfaces;

public class LogEntryEventArgs(LogEntry entry) : EventArgs()
{
	public LogEntry Entry { get; } = entry;
}
