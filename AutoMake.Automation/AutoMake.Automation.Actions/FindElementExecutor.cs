using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Automation.Actions;

public class FindElementExecutor(IDetectionEngine detection, IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.FindElement;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		if (step.Parameters.TryGetValue("selectorType", out object value))
		{
			value?.ToString();
		}
		object value2;
		string text = (step.Parameters.TryGetValue("automationId", out value2) ? variables.Resolve(value2?.ToString() ?? "") : "");
		object value3;
		string text2 = (step.Parameters.TryGetValue("elementName", out value3) ? variables.Resolve(value3?.ToString() ?? "") : "");
		object value4;
		string controlType = ((!step.Parameters.TryGetValue("controlType", out value4)) ? "" : (value4?.ToString() ?? ""));
		object value5;
		string text3 = ((!step.Parameters.TryGetValue("className", out value5)) ? "" : (value5?.ToString() ?? ""));
		object value6;
		string outputVar = ((!step.Parameters.TryGetValue("outputVariable", out value6)) ? "foundElement" : (value6?.ToString() ?? "foundElement"));
		object value7;
		string foundVar = ((!step.Parameters.TryGetValue("foundVariable", out value7)) ? "elementFound" : (value7?.ToString() ?? "elementFound"));
		if (string.IsNullOrEmpty(text) && string.IsNullOrEmpty(text2) && string.IsNullOrEmpty(text3))
		{
			return StepResult.Fail(step.Id, step.Name, "At least one selector (automationId, elementName, or className) is required");
		}
		DetectionTarget target = new DetectionTarget
		{
			DetectionMethod = DetectionMethod.UIAutomation,
			UiAutomation = new UIAutomationTarget
			{
				AutomationId = text,
				Name = text2,
				ControlType = controlType,
				ClassName = text3
			}
		};
		DetectionResult detectionResult = await detection.FindElementAsync(target, 5000, ct);
		variables.Set(foundVar, detectionResult.Found ? "true" : "false");
		if (detectionResult.Found && detectionResult.Center.HasValue)
		{
			variables.Set(outputVar + ".x", detectionResult.Center.Value.X.ToString());
			variables.Set(outputVar + ".y", detectionResult.Center.Value.Y.ToString());
			variables.Set(outputVar + ".found", "true");
			if (!string.IsNullOrEmpty(detectionResult.ExtractedText))
			{
				variables.Set(outputVar + ".text", detectionResult.ExtractedText);
			}
		}
		else
		{
			variables.Set(outputVar + ".found", "false");
		}
		StepResult stepResult = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
		stepResult.Outputs[foundVar] = (detectionResult.Found ? "true" : "false");
		stepResult.Outputs[outputVar + ".found"] = (detectionResult.Found ? "true" : "false");
		if (detectionResult.Center.HasValue)
		{
			stepResult.Outputs[outputVar + ".x"] = detectionResult.Center.Value.X.ToString();
			stepResult.Outputs[outputVar + ".y"] = detectionResult.Center.Value.Y.ToString();
		}
		stepResult.Outputs["_debug"] = (detectionResult.Found ? $"[FindElement] Found at ({detectionResult.Center?.X}, {detectionResult.Center?.Y}) via {detectionResult.UsedMethod}" : ("[FindElement] Not found — " + detectionResult.ErrorMessage));
		return stepResult;
	}
}
