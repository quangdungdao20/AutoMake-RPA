using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Automation.Actions;

public sealed class RecordScreenExecutor(IScreenRecordingService recording, IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.RecordScreen;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		string text = Param(step, "stopMode", "Duration");
		int result;
		int framesPerSecond = (int.TryParse(Param(step, "framesPerSecond", "12"), out result) ? Math.Clamp(result, 5, 30) : 12);
		int? durationSeconds = null;
		int? stepCount = null;
		if (text == "Duration")
		{
			if (!int.TryParse(Param(step, "durationSeconds", "30"), out var result2) || result2 < 1)
			{
				return StepResult.Fail(step.Id, step.Name, "Duration must be at least 1 second");
			}
			durationSeconds = result2;
		}
		else
		{
			if (!(text == "StepCount"))
			{
				return StepResult.Fail(step.Id, step.Name, "Unsupported recording stop mode: " + text);
			}
			if (!int.TryParse(Param(step, "stepCount", "5"), out var result3) || result3 < 1)
			{
				return StepResult.Fail(step.Id, step.Name, "Step count must be at least 1");
			}
			stepCount = result3;
		}
		string text2 = Param(step, "captureMode", "FullScreen");
		int? captureX = null;
		int? captureY = null;
		int? captureWidth = null;
		int? captureHeight = null;
		if (text2 == "Region")
		{
			if (!int.TryParse(Param(step, "x", "0"), out var result4) || !int.TryParse(Param(step, "y", "0"), out var result5) || !int.TryParse(Param(step, "width", "0"), out var result6) || !int.TryParse(Param(step, "height", "0"), out var result7) || result6 < 2 || result7 < 2)
			{
				return StepResult.Fail(step.Id, step.Name, "A valid screen recording region is required");
			}
			captureX = result4;
			captureY = result5;
			captureWidth = result6;
			captureHeight = result7;
		}
		else if (text2 != "FullScreen")
		{
			return StepResult.Fail(step.Id, step.Name, "Unsupported capture mode: " + text2);
		}
		string text3 = ResolveSavePath(step, context);
		string directoryName = Path.GetDirectoryName(text3);
		if (!string.IsNullOrWhiteSpace(directoryName))
		{
			Directory.CreateDirectory(directoryName);
		}
		text3 = await recording.StartAsync(context.JobId, step.Id, text3, framesPerSecond, durationSeconds, stepCount, captureX, captureY, captureWidth, captureHeight, ct);
		variables.Set("recordingPath", text3);
		StepResult stepResult = StepResult.Ok(step.Id, step.Name, stopwatch.Elapsed);
		stepResult.Outputs["recordingPath"] = text3;
		return stepResult;
	}

	private string ResolveSavePath(WorkflowStep step, JobContext context)
	{
		string text = variables.Resolve(Param(step, "saveFolder", "")).Trim();
		if (string.IsNullOrWhiteSpace(text))
		{
			text = Path.Combine(string.IsNullOrWhiteSpace(context.ProjectPath) ? AppContext.BaseDirectory : context.ProjectPath, "output", "recordings");
		}
		return Path.GetFullPath(Path.Combine(text, $"recording_{DateTime.Now:yyyyMMdd_HHmmss}.mp4"));
	}

	private static string Param(WorkflowStep step, string key, string defaultValue)
	{
		if (!step.Parameters.TryGetValue(key, out object value))
		{
			return defaultValue;
		}
		return value?.ToString() ?? defaultValue;
	}
}
