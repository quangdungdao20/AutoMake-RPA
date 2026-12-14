using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Conditions;
using FlaUI.Core.Definitions;
using FlaUI.UIA3;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Models;
using AutoMake.Automation.Native;

namespace AutoMake.Automation.Detection;

public sealed class UIAutomationDetector : IDisposable
{
	private readonly UIA3Automation _automation = new();
	private readonly object _automationLock = new();

	public async Task<DetectionResult> FindAsync(UIAutomationTarget target, int timeoutMs, CancellationToken ct)
	{
		DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
		string? lastDiagnostic = null;
		while (DateTime.UtcNow < deadline && !ct.IsCancellationRequested)
		{
			try
			{
				AutomationElement? element;
				lock (_automationLock)
				{
					element = FindFromHint(target, out lastDiagnostic)
						?? FindBySelectors(target, out lastDiagnostic);
				}
				if (element != null)
				{
					Rectangle bounds = element.BoundingRectangle;
					if (bounds.Width > 0 && bounds.Height > 0)
					{
						return DetectionResult.Success(DetectionMethod.UIAutomation, bounds, element);
					}
				}
			}
			catch (Exception ex)
			{
				lastDiagnostic = "Lỗi khi quét FlaUI: " + ex.Message;
			}
			await Task.Delay(50, ct);
		}

		string criteria = $"AutomationId='{target.AutomationId}' Name='{Truncate(target.Name)}' ClassName='{target.ClassName}' ControlType='{target.ControlType}' ProcessId='{target.ProcessId}' Window='{Truncate(target.WindowTitle)}'";
		string error = $"FlaUI: không tìm thấy sau {timeoutMs}ms. Tiêu chí Teach: {criteria}.";
		if (lastDiagnostic != null)
		{
			error += " " + lastDiagnostic;
		}
		return DetectionResult.Failure(error);
	}

	public void Dispose()
	{
		lock (_automationLock)
		{
			_automation.Dispose();
		}
	}

	private AutomationElement? FindFromHint(UIAutomationTarget target, out string? diagnostic)
	{
		diagnostic = null;
		if (!target.HintX.HasValue || !target.HintY.HasValue)
		{
			return null;
		}

		int x = target.HintX.Value;
		int y = target.HintY.Value;
		try
		{
			if (Win32Api.IsTaskbarPoint(x, y))
			{
				Win32Api.SendAbsoluteMove(x, y);
				Thread.Sleep(60);
			}

			AutomationElement? element = _automation.FromPoint(new Point(x, y));
			if (element == null)
			{
				diagnostic = $"Tại hint ({x},{y}): FlaUI không đọc được phần tử.";
				return null;
			}

			for (int depth = 0; element != null && depth < 10; depth++)
			{
				string? mismatch = MatchFailureReason(element, target);
				if (mismatch == null)
				{
					return element;
				}
				diagnostic ??= mismatch;
				element = element.Parent;
			}
		}
		catch (Exception ex)
		{
			diagnostic = $"Tại hint ({x},{y}) lỗi đọc FlaUI: {ex.Message}";
		}
		return null;
	}

	private AutomationElement? FindBySelectors(UIAutomationTarget target, out string? diagnostic)
	{
		diagnostic = null;
		ConditionBase? condition = BuildCondition(target);
		var desktop = _automation.GetDesktop();
		var candidates = condition == null
			? desktop.FindAllDescendants()
			: desktop.FindAllDescendants(condition);

		foreach (AutomationElement element in candidates)
		{
			if (MatchFailureReason(element, target) == null)
			{
				return element;
			}
		}
		return null;
	}

	private ConditionBase? BuildCondition(UIAutomationTarget target)
	{
		ConditionBase? condition = null;
		ConditionFactory factory = _automation.ConditionFactory;
		if (!string.IsNullOrWhiteSpace(target.AutomationId))
		{
			condition = factory.ByAutomationId(target.AutomationId);
		}
		if (!string.IsNullOrWhiteSpace(target.ClassName))
		{
			condition = AddCondition(condition, factory.ByClassName(target.ClassName));
		}
		if (target.ProcessId.HasValue)
		{
			condition = AddCondition(condition, factory.ByProcessId(target.ProcessId.Value));
		}
		if (!string.IsNullOrWhiteSpace(target.FrameworkId))
		{
			condition = AddCondition(condition, factory.ByFrameworkId(target.FrameworkId));
		}
		ControlType? controlType = GetControlType(target.ControlType);
		if (controlType.HasValue)
		{
			condition = AddCondition(condition, factory.ByControlType(controlType.Value));
		}
		return condition;
	}

	private static ConditionBase AddCondition(ConditionBase? current, ConditionBase next)
	{
		return current == null ? next : current.And(next);
	}

	private static string? MatchFailureReason(AutomationElement element, UIAutomationTarget target)
	{
		try
		{
			if (!string.IsNullOrWhiteSpace(target.AutomationId)
				&& !string.Equals(element.AutomationId, target.AutomationId, StringComparison.Ordinal))
			{
				return $"AutomationId khác: Teach='{target.AutomationId}' hiện tại='{element.AutomationId}'";
			}
			if (!string.IsNullOrWhiteSpace(target.ClassName)
				&& !string.Equals(element.ClassName, target.ClassName, StringComparison.Ordinal))
			{
				return $"ClassName khác: Teach='{target.ClassName}' hiện tại='{element.ClassName}'";
			}
			if (target.ProcessId.HasValue
				&& element.Properties.ProcessId.ValueOrDefault != target.ProcessId.Value)
			{
				return $"ProcessId khác: Teach='{target.ProcessId}' hiện tại='{element.Properties.ProcessId.ValueOrDefault}'";
			}
			if (!string.IsNullOrWhiteSpace(target.FrameworkId)
				&& !string.Equals(element.Properties.FrameworkId.ValueOrDefault, target.FrameworkId, StringComparison.OrdinalIgnoreCase))
			{
				return $"FrameworkId khác: Teach='{target.FrameworkId}' hiện tại='{element.Properties.FrameworkId.ValueOrDefault}'";
			}
			if (!WindowTitleMatches(element, target.WindowTitle))
			{
				return $"WindowTitle không khớp: Teach='{Truncate(target.WindowTitle)}'";
			}
			if (GetControlType(target.ControlType) is ControlType controlType && element.ControlType != controlType)
			{
				return $"ControlType khác: Teach='{target.ControlType}' hiện tại='{element.ControlType}'";
			}
			if (!NameMatches(target.Name, element.Name ?? string.Empty))
			{
				return $"Name khác: Teach='{Truncate(target.Name)}' hiện tại='{Truncate(element.Name)}'";
			}
			return null;
		}
		catch (Exception ex)
		{
			return "Lỗi khi đọc/so khớp phần tử FlaUI: " + ex.GetType().Name + ": " + ex.Message;
		}
	}

	private static bool WindowTitleMatches(AutomationElement element, string? expectedTitle)
	{
		if (string.IsNullOrWhiteSpace(expectedTitle))
		{
			return true;
		}

		AutomationElement? current = element;
		for (int depth = 0; current != null && depth < 20; depth++)
		{
			try
			{
				if (current.ControlType == ControlType.Window
					&& NameMatches(expectedTitle, current.Name ?? string.Empty))
				{
					return true;
				}
				current = current.Parent;
			}
			catch
			{
				break;
			}
		}
		return false;
	}

	private static bool NameMatches(string? targetName, string currentName)
	{
		if (string.IsNullOrWhiteSpace(targetName))
		{
			return true;
		}

		string expected = NormalizeWhitespace(targetName);
		string actual = NormalizeWhitespace(currentName);
		return actual.Equals(expected, StringComparison.OrdinalIgnoreCase)
			|| actual.Contains(expected, StringComparison.OrdinalIgnoreCase);
	}

	private static string NormalizeWhitespace(string value)
	{
		return string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
	}

	private static string Truncate(string? value)
	{
		if (string.IsNullOrEmpty(value))
		{
			return string.Empty;
		}
		string normalized = value.Replace('\n', ' ').Replace('\r', ' ');
		return normalized.Length <= 60 ? normalized : normalized.Substring(0, 60) + "…";
	}

	private static ControlType? GetControlType(string? name)
	{
		if (string.IsNullOrWhiteSpace(name))
		{
			return null;
		}

		string normalized = name.Replace("_", string.Empty).Replace(" ", string.Empty);
		if (normalized.Equals("Edit", StringComparison.OrdinalIgnoreCase)
			|| normalized.Equals("TextBox", StringComparison.OrdinalIgnoreCase))
		{
			return ControlType.Edit;
		}
		if (normalized.Equals("ListBox", StringComparison.OrdinalIgnoreCase))
		{
			return ControlType.List;
		}
		if (normalized.Equals("Hyperlink", StringComparison.OrdinalIgnoreCase))
		{
			return ControlType.Hyperlink;
		}
		return Enum.TryParse(normalized, true, out ControlType controlType) ? controlType : null;
	}
}
