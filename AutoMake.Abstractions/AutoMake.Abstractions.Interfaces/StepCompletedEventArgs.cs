using System;
using AutoMake.Abstractions.Models;

namespace AutoMake.Abstractions.Interfaces;

public class StepCompletedEventArgs(JobContext context, WorkflowStep step, StepResult result) : EventArgs()
{
	public JobContext Context { get; } = context;

	public WorkflowStep Step { get; } = step;

	public StepResult Result { get; } = result;
}
