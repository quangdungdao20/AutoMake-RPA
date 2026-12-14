using System;
using AutoMake.Abstractions.Models;

namespace AutoMake.Abstractions.Interfaces;

public class JobStatusChangedEventArgs(JobContext context) : EventArgs()
{
	public JobContext Context { get; } = context;
}
