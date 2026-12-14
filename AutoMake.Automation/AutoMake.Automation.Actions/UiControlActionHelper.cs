using System.Threading;
using System.Threading.Tasks;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Automation.Actions;

internal static class UiControlActionHelper
{
	public static async Task<(AutomationElement? Element, string? Error)> FindAsync(IDetectionEngine detection, IVariableService variables, WorkflowStep step, CancellationToken ct)
	{
		if (!HasSelector(step, variables))
		{
			return (Element: null, Error: "Cần nhập ít nhất một selector: AutomationId, Element Name hoặc ClassName");
		}
		DetectionResult detectionResult = await detection.FindElementAsync(new DetectionTarget
		{
			DetectionMethod = DetectionMethod.UIAutomation,
			UiAutomation = BuildTarget(step, variables)
		}, 5000, ct);
		if (!detectionResult.Found)
		{
			return (Element: null, Error: detectionResult.ErrorMessage ?? "Không tìm thấy phần tử UI");
		}
		if (detectionResult.NativeElement is not AutomationElement item)
		{
			return (Element: null, Error: "Phần tử tìm thấy không hỗ trợ UI Automation");
		}
		return (Element: item, Error: null);
	}

	public static bool HasSelector(WorkflowStep step, IVariableService variables)
	{
		UIAutomationTarget uIAutomationTarget = BuildTarget(step, variables);
		if (string.IsNullOrWhiteSpace(uIAutomationTarget.AutomationId) && string.IsNullOrWhiteSpace(uIAutomationTarget.Name))
		{
			return !string.IsNullOrWhiteSpace(uIAutomationTarget.ClassName);
		}
		return true;
	}

	public static UIAutomationTarget BuildTarget(WorkflowStep step, IVariableService variables)
	{
		return new UIAutomationTarget
		{
			AutomationId = variables.Resolve(Parameter(step, "automationId", "")),
			Name = variables.Resolve(Parameter(step, "elementName", "")),
			ControlType = Parameter(step, "controlType", ""),
			ClassName = variables.Resolve(Parameter(step, "className", "")),
			ProcessId = int.TryParse(variables.Resolve(Parameter(step, "processId", "")), out var processId) ? processId : null,
			WindowTitle = variables.Resolve(Parameter(step, "windowTitle", "")),
			FrameworkId = variables.Resolve(Parameter(step, "frameworkId", ""))
		};
	}

	public static bool TryInvokeDefaultAction(AutomationElement element, out string patternName)
	{
		patternName = string.Empty;
		try
		{
			var invoke = element.Patterns.Invoke.PatternOrDefault;
			if (invoke != null)
			{
				invoke.Invoke();
				patternName = "InvokePattern";
				return true;
			}

			var selection = element.Patterns.SelectionItem.PatternOrDefault;
			if (selection != null)
			{
				selection.Select();
				patternName = "SelectionItemPattern";
				return true;
			}

			var toggle = element.Patterns.Toggle.PatternOrDefault;
			if (toggle != null)
			{
				toggle.Toggle();
				patternName = "TogglePattern";
				return true;
			}

			var expandCollapse = element.Patterns.ExpandCollapse.PatternOrDefault;
			if (expandCollapse != null)
			{
				if (expandCollapse.ExpandCollapseState == ExpandCollapseState.Expanded)
				{
					expandCollapse.Collapse();
				}
				else
				{
					expandCollapse.Expand();
				}
				patternName = "ExpandCollapsePattern";
				return true;
			}
		}
		catch
		{
			// The caller falls back to a physical click when providers reject a pattern.
		}
		return false;
	}

	public static string ReadValue(AutomationElement element)
	{
		var valuePattern = element.Patterns.Value.PatternOrDefault;
		if (valuePattern != null)
		{
			return valuePattern.Value;
		}
		var textPattern = element.Patterns.Text.PatternOrDefault;
		if (textPattern != null)
		{
			return textPattern.DocumentRange.GetText(-1).TrimEnd('\r', '\n');
		}
		var togglePattern = element.Patterns.Toggle.PatternOrDefault;
		if (togglePattern != null)
		{
			return togglePattern.ToggleState.ToString();
		}
		return element.Name ?? string.Empty;
	}

	public static AutomationElement? FindWindowAncestor(AutomationElement element)
	{
		var current = element.Parent;
		for (var depth = 0; current != null && depth < 20; depth++)
		{
			if (current.ControlType == ControlType.Window)
			{
				return current;
			}
			current = current.Parent;
		}
		return null;
	}

	public static string Parameter(WorkflowStep step, string name, string defaultValue)
	{
		if (!step.Parameters.TryGetValue(name, out object value))
		{
			return defaultValue;
		}
		return value?.ToString() ?? defaultValue;
	}

	public static int IntParameter(WorkflowStep step, IVariableService variables, string name, int defaultValue)
	{
		if (!int.TryParse(variables.Resolve(Parameter(step, name, "")), out var result))
		{
			return defaultValue;
		}
		return result;
	}
}
