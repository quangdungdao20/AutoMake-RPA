using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using InputSimulatorStandard;
using InputSimulatorStandard.Native;
using FlaUI.Core.AutomationElements;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Automation.Native;

namespace AutoMake.Automation.Actions;

public class TypeTextExecutor(IDetectionEngine detection, IVariableService variables) : IStepExecutor
{
	private static readonly InputSimulator Sim = new InputSimulator();

	public StepType SupportedType => StepType.TypeText;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		object value;
		string template = ((!step.Parameters.TryGetValue("text", out value)) ? "" : (value?.ToString() ?? ""));
		string text = variables.Resolve(template);
		object value2;
		int delay = (step.Parameters.TryGetValue("typingDelay", out value2) ? Convert.ToInt32(value2 ?? ((object)20)) : 20);
		object value3;
		bool num = step.Parameters.TryGetValue("clearFirst", out value3) && Convert.ToBoolean(value3 ?? ((object)false));
		object value4;
		bool pressEnter = step.Parameters.TryGetValue("pressEnter", out value4) && Convert.ToBoolean(value4 ?? ((object)false));
		object value5;
		string text2 = ((!step.Parameters.TryGetValue("inputMethod", out value5)) ? "Auto" : (value5?.ToString() ?? "Auto"));
		if (!string.IsNullOrEmpty(text))
		{
			if (text.Contains("\\r\\n") || text.Contains("\\n") || text.Contains("\\r"))
			{
				text = text.Replace("\\r\\n", "\r\n").Replace("\\n", "\r\n").Replace("\\r", "\r\n");
			}
			text = text.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", "\r\n");
		}
		bool flag = text.Contains("\r\n");
		bool useUiAutomation = text2.Equals("UIAutomation", StringComparison.OrdinalIgnoreCase) ||
			(text2.Equals("Auto", StringComparison.OrdinalIgnoreCase) &&
			 UiControlActionHelper.Parameter(step, "selectorType", "Coordinate").Equals("UIAutomation", StringComparison.OrdinalIgnoreCase));
		if (useUiAutomation)
		{
			(AutomationElement? element, string? error) = await UiControlActionHelper.FindAsync(detection, variables, step, ct);
			if (element != null)
			{
				var valuePattern = element.Patterns.Value.PatternOrDefault;
				if (valuePattern != null && !valuePattern.IsReadOnly)
				{
					string newValue = num ? text : valuePattern.Value + text;
					valuePattern.SetValue(newValue);
					element.Focus();
					context.LiveLog?.Invoke($"[FlaUI] Text set with ValuePattern on '{element.Name}'.");
					if (pressEnter)
					{
						await Task.Delay(80, ct);
						Sim.Keyboard.KeyPress(VirtualKeyCode.RETURN);
					}
					return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
				}
				error = "Control does not expose a writable ValuePattern";
			}

			if (text2.Equals("UIAutomation", StringComparison.OrdinalIgnoreCase))
			{
				return StepResult.Fail(step.Id, step.Name, error ?? "Unable to set text with UI Automation");
			}
			context.LiveLog?.Invoke($"[FlaUI→Keyboard] {error}. Falling back to keyboard input.");
		}
		bool shouldPaste = text2.Equals("Paste", StringComparison.OrdinalIgnoreCase) || (text2.Equals("Auto", StringComparison.OrdinalIgnoreCase) && (flag || delay <= 0));
		if (num || pressEnter || !string.IsNullOrEmpty(text))
		{
			RuntimeClickIndicator.ShowAtCursor();
		}
		if (num)
		{
			Sim.Keyboard.ModifiedKeyStroke(VirtualKeyCode.CONTROL, VirtualKeyCode.VK_A);
			await Task.Delay(50, ct);
			Sim.Keyboard.KeyPress(VirtualKeyCode.BACK);
			await Task.Delay(50, ct);
		}
		if (shouldPaste)
		{
			if (!string.IsNullOrEmpty(text))
			{
				Win32Api.SetUnicodeClipboard(text);
				await Task.Delay(50, ct);
				Sim.Keyboard.ModifiedKeyStroke(VirtualKeyCode.CONTROL, VirtualKeyCode.VK_V);
				await Task.Delay((delay > 0) ? Math.Max(delay, 50) : 50, ct);
			}
		}
		else
		{
			int index = 0;
			while (index < text.Length)
			{
				ct.ThrowIfCancellationRequested();
				char character = text[index];
				Sim.Keyboard.TextEntry(character);
				index++;
				if (delay > 0)
				{
					await Task.Delay(delay, ct);
				}
			}
		}
		if (pressEnter)
		{
			await Task.Delay(80, ct);
			Sim.Keyboard.KeyPress(VirtualKeyCode.RETURN);
			await Task.Delay(50, ct);
		}
		return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
	}
}
