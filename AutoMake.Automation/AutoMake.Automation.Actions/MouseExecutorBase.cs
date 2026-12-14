using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Exceptions;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Automation.Native;

namespace AutoMake.Automation.Actions;

public abstract class MouseExecutorBase(IDetectionEngine detection, IVariableService variables) : IStepExecutor
{
	public abstract StepType SupportedType { get; }

	private bool ShouldShowClickIndicator
	{
		get
		{
			StepType supportedType = SupportedType;
			if ((uint)supportedType <= 2u || supportedType == StepType.ClickContinues)
			{
				return true;
			}
			return false;
		}
	}

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		DetectionTarget detectionTarget = GetDetectionTarget(step);
		object value;
		int result;
		int? taughtX = ((step.Parameters.TryGetValue("x", out value) && int.TryParse(value?.ToString(), out result)) ? new int?(result) : ((int?)null));
		object value2;
		int result2;
		int? taughtY = ((step.Parameters.TryGetValue("y", out value2) && int.TryParse(value2?.ToString(), out result2)) ? new int?(result2) : ((int?)null));
		System.Drawing.Point clickPoint;
		AutomationElement? detectedElement = null;
		if (detectionTarget != null)
		{
			DetectionResult detectionResult = await detection.FindElementAsync(detectionTarget, GetDetectionTimeout(step), ct);
			if (!detectionResult.Found)
			{
				return StepResult.Fail(step.Id, step.Name, detectionResult.ErrorMessage ?? "Element not found");
			}
			detectedElement = detectionResult.NativeElement as AutomationElement;
			clickPoint = ResolveClickPoint(detectionResult, taughtX, taughtY);
		}
		else
		{
			int x = GetInt(step.Parameters, "x", variables, taughtX.GetValueOrDefault());
			int y = GetInt(step.Parameters, "y", variables, taughtY.GetValueOrDefault());
			clickPoint = new System.Drawing.Point(x, y);
		}
		int num = GetInt(step.Parameters, "waitBeforeMs", variables);
		if (num > 0)
		{
			await Task.Delay(num, ct);
		}
		if (SupportedType == StepType.Click
			&& GetButton(step) == MouseButton.Left
			&& detectedElement != null
			&& UiControlActionHelper.TryInvokeDefaultAction(detectedElement, out var patternName))
		{
			context.LiveLog?.Invoke($"[FlaUI] Click executed with {patternName}: {detectedElement.Name}");
			return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
		}

		context.LiveLog?.Invoke(detectedElement == null
			? "[Win32] Physical mouse action (coordinate target)."
			: "[FlaUI→Win32] No supported semantic pattern; using physical mouse fallback.");
		Win32Api.SetCursorPos(clickPoint.X, clickPoint.Y);
		if (ShouldShowClickIndicator)
		{
			await RuntimeClickIndicator.MoveCursorAndShowAsync(clickPoint.X, clickPoint.Y, ct);
			await Task.Delay(200, ct);
		}
		PerformClick(clickPoint, GetButton(step));
		if (SupportedType == StepType.MouseMove)
		{
			await Task.Delay(150, ct);
		}
		return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
	}

	protected abstract void PerformClick(System.Drawing.Point p, MouseButton button);

	private static System.Drawing.Point ResolveClickPoint(DetectionResult result, int? taughtX, int? taughtY)
	{
		if (result.NativeElement is AutomationElement automationElement)
		{
			try
			{
				Rectangle boundingRectangle = automationElement.BoundingRectangle;
				if (!boundingRectangle.IsEmpty && taughtX.HasValue && taughtY.HasValue && boundingRectangle.Contains(new Point(taughtX.Value, taughtY.Value)))
				{
					return new System.Drawing.Point(taughtX.Value, taughtY.Value);
				}
			}
			catch
			{
			}
			try
			{
				Point clickablePoint = automationElement.GetClickablePoint();
				return new System.Drawing.Point(clickablePoint.X, clickablePoint.Y);
			}
			catch (NoClickablePointException)
			{
			}
			catch (Exception)
			{
			}
		}
		System.Drawing.Point? center = result.Center;
		if (!center.HasValue)
		{
			if (!taughtX.HasValue || !taughtY.HasValue)
			{
				return new System.Drawing.Point(0, 0);
			}
			return new System.Drawing.Point(taughtX.Value, taughtY.Value);
		}
		return center.GetValueOrDefault();
	}

	protected static DetectionTarget? GetDetectionTarget(WorkflowStep step)
	{
		if (step.Parameters.TryGetValue("target", out object value) && value is DetectionTarget result)
		{
			return result;
		}
		if (((!step.Parameters.TryGetValue("selectorType", out object value2)) ? "Coordinate" : value2?.ToString()) != "UIAutomation")
		{
			return null;
		}
		object value3;
		string text = ((!step.Parameters.TryGetValue("automationId", out value3)) ? null : value3?.ToString());
		object value4;
		string controlType = ((!step.Parameters.TryGetValue("controlType", out value4)) ? null : value4?.ToString());
		object value5;
		string text2 = ((!step.Parameters.TryGetValue("elementName", out value5)) ? null : value5?.ToString());
		object value6;
		string text3 = ((!step.Parameters.TryGetValue("className", out value6)) ? null : value6?.ToString());
		if (string.IsNullOrEmpty(text) && string.IsNullOrEmpty(text2) && string.IsNullOrEmpty(text3))
		{
			return null;
		}
		object value7;
		int result2;
		int? hintX = ((step.Parameters.TryGetValue("x", out value7) && int.TryParse(value7?.ToString(), out result2)) ? new int?(result2) : ((int?)null));
		object value8;
		int result3;
		int? hintY = ((step.Parameters.TryGetValue("y", out value8) && int.TryParse(value8?.ToString(), out result3)) ? new int?(result3) : ((int?)null));
		return new DetectionTarget
		{
			DetectionMethod = DetectionMethod.UIAutomation,
			UiAutomation = new UIAutomationTarget
			{
				AutomationId = text,
				ControlType = controlType,
				Name = text2,
				ClassName = text3,
				ProcessId = step.Parameters.TryGetValue("processId", out var processValue)
					&& int.TryParse(processValue?.ToString(), out var processId) ? processId : null,
				WindowTitle = step.Parameters.TryGetValue("windowTitle", out var titleValue) ? titleValue?.ToString() : null,
				FrameworkId = step.Parameters.TryGetValue("frameworkId", out var frameworkValue) ? frameworkValue?.ToString() : null,
				HintX = hintX,
				HintY = hintY
			}
		};
	}

	protected static int GetDetectionTimeout(WorkflowStep step)
	{
		if (step.Parameters.TryGetValue("_timeout", out object value) && int.TryParse(value?.ToString(), out var result) && result > 0)
		{
			return result;
		}
		return 5000;
	}

	protected static MouseButton GetButton(WorkflowStep step)
	{
		if (step.Parameters.TryGetValue("mouseButton", out object value) && Enum.TryParse<MouseButton>(value?.ToString(), out var result))
		{
			return result;
		}
		return MouseButton.Left;
	}

	protected static int GetInt(Dictionary<string, object?> p, string key, IVariableService vars, int def = 0)
	{
		if (!p.TryGetValue(key, out object value))
		{
			return def;
		}
		if (!int.TryParse(vars.Resolve(value?.ToString() ?? "0"), out var result))
		{
			return def;
		}
		return result;
	}

	protected static void MoveTo(System.Drawing.Point p)
	{
		Win32Api.SendAbsoluteMove(p.X, p.Y);
	}

	protected static void Click(System.Drawing.Point p, MouseButton btn, int count = 1)
	{
		var (downFlag, upFlag) = btn switch
		{
			MouseButton.Right => (8u, 16u), 
			MouseButton.Middle => (32u, 64u), 
			_ => (2u, 4u), 
		};
		Win32Api.SendAbsoluteClick(p.X, p.Y, downFlag, upFlag, count);
	}
}
