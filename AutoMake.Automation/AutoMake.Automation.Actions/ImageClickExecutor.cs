using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Automation.Helpers;
using AutoMake.Automation.Native;

namespace AutoMake.Automation.Actions;

public class ImageClickExecutor(IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.ImageClick;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		object value;
		string imageData = ((!step.Parameters.TryGetValue("imageData", out value)) ? "" : (value?.ToString() ?? ""));
		object value2;
		string clickType = ((!step.Parameters.TryGetValue("clickType", out value2)) ? "Left" : (value2?.ToString() ?? "Left"));
		object value3;
		double result;
		double threshold = ((step.Parameters.TryGetValue("threshold", out value3) && double.TryParse(value3?.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out result)) ? result : 0.85);
		object value4;
		int result2;
		int num = ((step.Parameters.TryGetValue("_timeout", out value4) && int.TryParse(value4?.ToString(), out result2) && result2 > 0) ? result2 : 10000);
		object value5;
		int result3;
		int offsetX = ((step.Parameters.TryGetValue("offsetX", out value5) && int.TryParse(value5?.ToString(), out result3)) ? result3 : 0);
		object value6;
		int result4;
		int offsetY = ((step.Parameters.TryGetValue("offsetY", out value6) && int.TryParse(value6?.ToString(), out result4)) ? result4 : 0);
		if (string.IsNullOrWhiteSpace(imageData))
		{
			return StepResult.Fail(step.Id, step.Name, "Chưa có ảnh mẫu — hãy Teach lại bằng nút Capture");
		}
		DateTime deadline = DateTime.Now.AddMilliseconds(num);
		ImageMatcher.MatchResult match;
		do
		{
			match = ImageMatcher.FindFromBase64(imageData, threshold);
			if (match.Found)
			{
				break;
			}
			await Task.Delay(300, ct);
		}
		while (DateTime.Now < deadline && !ct.IsCancellationRequested);
		if (!string.IsNullOrEmpty(match.MatchedImageBase64))
		{
			variables.Set("lastCapturedImage", match.MatchedImageBase64);
			step.Parameters["lastCapturedImage"] = match.MatchedImageBase64;
			step.Parameters["lastMatchScore"] = $"{match.Score * 100.0:F1}%";
			step.Parameters["lastMatchStatus"] = (match.Found ? "True" : "False");
		}
		if (!match.Found)
		{
			StepResult stepResult = StepResult.Fail(step.Id, step.Name, $"Không tìm thấy ảnh mẫu trên màn hình (best score={match.Score:P0}, threshold={threshold:P0})");
			if (!string.IsNullOrEmpty(match.MatchedImageBase64))
			{
				stepResult.Outputs["lastCapturedImage"] = match.MatchedImageBase64;
				stepResult.Outputs["lastMatchScore"] = match.Score;
				stepResult.Outputs["lastMatchStatus"] = "False";
			}
			return stepResult;
		}
		int cx = match.CenterX + offsetX;
		int cy = match.CenterY + offsetY;
		await RuntimeClickIndicator.MoveCursorAndShowAsync(cx, cy, ct);
		await Task.Delay(200, ct);
		string text = clickType;
		if (!(text == "Right"))
		{
			if (text == "Double")
			{
				Win32Api.SendAbsoluteClick(cx, cy, 2u, 4u, 2);
			}
			else
			{
				Win32Api.SendAbsoluteClick(cx, cy, 2u, 4u);
			}
		}
		else
		{
			Win32Api.SendAbsoluteClick(cx, cy, 8u, 16u);
		}
		variables.Set("imageMatchX", cx);
		variables.Set("imageMatchY", cy);
		variables.Set("imageMatchScore", match.Score);
		StepResult stepResult2 = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
		if (!string.IsNullOrEmpty(match.MatchedImageBase64))
		{
			stepResult2.Outputs["lastCapturedImage"] = match.MatchedImageBase64;
			stepResult2.Outputs["lastMatchScore"] = match.Score;
			stepResult2.Outputs["lastMatchStatus"] = "True";
		}
		return stepResult2;
	}
}
