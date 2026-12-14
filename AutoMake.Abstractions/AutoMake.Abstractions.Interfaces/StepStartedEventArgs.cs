using System;
using AutoMake.Abstractions.Models;

namespace AutoMake.Abstractions.Interfaces;

public class StepStartedEventArgs(JobContext context, WorkflowStep step) : EventArgs()
{
	public JobContext Context { get; } = context;

	public WorkflowStep Step { get; } = step;
}
