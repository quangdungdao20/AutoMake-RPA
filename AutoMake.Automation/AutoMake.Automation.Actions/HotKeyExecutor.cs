using System;
using System.Collections.Generic;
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

public class HotKeyExecutor : IStepExecutor
{
	private static readonly InputSimulator Sim = new InputSimulator();

	public StepType SupportedType => StepType.HotKey;

	public Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		object value;
		string text = ((!step.Parameters.TryGetValue("modifiers", out value)) ? "" : (value?.ToString() ?? ""));
		object value2;
		string text2 = ((!step.Parameters.TryGetValue("key", out value2)) ? "" : (value2?.ToString() ?? ""));
		if (!VirtualKeyCodeParser.TryParse(text2, out VirtualKeyCode keyCode))
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Invalid key: " + text2));
		}
		RuntimeClickIndicator.ShowAtCursor();
		List<VirtualKeyCode> list = new List<VirtualKeyCode>();
		if (text.Contains("ctrl", StringComparison.OrdinalIgnoreCase))
		{
			list.Add(VirtualKeyCode.CONTROL);
		}
		if (text.Contains("alt", StringComparison.OrdinalIgnoreCase))
		{
			list.Add(VirtualKeyCode.MENU);
		}
		if (text.Contains("shift", StringComparison.OrdinalIgnoreCase))
		{
			list.Add(VirtualKeyCode.SHIFT);
		}
		if (text.Contains("win", StringComparison.OrdinalIgnoreCase))
		{
			list.Add(VirtualKeyCode.LWIN);
		}
		if (list.Count > 0)
		{
			Sim.Keyboard.ModifiedKeyStroke(list, keyCode);
		}
		else
		{
			Sim.Keyboard.KeyPress(keyCode);
		}
		return Task.FromResult(StepResult.Ok(step.Id, step.Name, stopwatch.Elapsed));
	}
}
