using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using InputSimulatorStandard;
using InputSimulatorStandard.Native;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Automation.Native;

namespace AutoMake.Automation.Actions;

public class KeyPressExecutor : IStepExecutor
{
	private static readonly InputSimulator Sim = new InputSimulator();

	public StepType SupportedType => StepType.KeyPress;

	public Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		if (VirtualKeyCodeParser.TryParse((!step.Parameters.TryGetValue("key", out object value)) ? "" : (value?.ToString() ?? ""), out VirtualKeyCode keyCode))
		{
			RuntimeClickIndicator.ShowAtCursor();
			Sim.Keyboard.KeyPress(keyCode);
		}
		return Task.FromResult(StepResult.Ok(step.Id, step.Name, stopwatch.Elapsed));
	}
}
