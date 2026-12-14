using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Automation.Helpers;

namespace AutoMake.Automation.Actions;

public class WaitForImageExecutor(IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.WaitForImage;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		object value;
		string imageData = ((!step.Parameters.TryGetValue("imageData", out value)) ? "" : (value?.ToString() ?? ""));
		object value2;
		double result;
		double threshold = ((step.Parameters.TryGetValue("threshold", out value2) && double.TryParse(value2?.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out result)) ? result : 0.85);
		object value3;
		int result2;
		object value4;
		int result3;
		object value5;
		int result4;
		int timeoutMs = ((step.Parameters.TryGetValue("timeout", out value3) && int.TryParse(value3?.ToString(), out result2) && result2 > 0) ? result2 : ((step.Parameters.TryGetValue("_timeout", out value4) && int.TryParse(value4?.ToString(), out result3) && result3 > 0) ? result3 : ((step.Parameters.TryGetValue("timeoutMs", out value5) && int.TryParse(value5?.ToString(), out result4) && result4 > 0) ? result4 : ((step.TimeoutMs > 0 && step.TimeoutMs != 30000) ? step.TimeoutMs : 5000))));
		object value6;
		int result5;
		int pollingMs = ((step.Parameters.TryGetValue("pollingMs", out value6) && int.TryParse(value6?.ToString(), out result5)) ? Math.Max(100, result5) : 500);
		object value7;
		string outputVarX = ((!step.Parameters.TryGetValue("outputVarX", out value7)) ? "" : (value7?.ToString() ?? ""));
		object value8;
		string outputVarY = ((!step.Parameters.TryGetValue("outputVarY", out value8)) ? "" : (value8?.ToString() ?? ""));
		object value9;
		string outputVarImage = ((!step.Parameters.TryGetValue("outputVarImage", out value9)) ? "" : (value9?.ToString() ?? ""));
		object value10;
		string foundVar = ((step.Parameters.TryGetValue("foundVariable", out value10) && !string.IsNullOrWhiteSpace(value10?.ToString())) ? value10.ToString().Trim() : "imageFound");
		object value11;
		int result6;
		int imageX = ((step.Parameters.TryGetValue("imageX", out value11) && int.TryParse(value11?.ToString(), out result6)) ? result6 : 0);
		object value12;
		int result7;
		int imageY = ((step.Parameters.TryGetValue("imageY", out value12) && int.TryParse(value12?.ToString(), out result7)) ? result7 : 0);
		object value13;
		int result8;
		int imageW = ((step.Parameters.TryGetValue("imageW", out value13) && int.TryParse(value13?.ToString(), out result8)) ? result8 : 0);
		object value14;
		int result9;
		int imageH = ((step.Parameters.TryGetValue("imageH", out value14) && int.TryParse(value14?.ToString(), out result9)) ? result9 : 0);
		if (string.IsNullOrWhiteSpace(imageData))
		{
			return StepResult.Fail(step.Id, step.Name, "Chưa có ảnh mẫu — hãy Teach lại");
		}
		DateTime deadline = DateTime.Now.AddMilliseconds(timeoutMs);
		string lastMatchedBase64 = null;
		double lastScore = 0.0;
		while (!ct.IsCancellationRequested)
		{
			ImageMatcher.MatchResult matchResult = ImageMatcher.FindFromBase64(imageData, threshold, imageX, imageY, imageW, imageH);
			if (!string.IsNullOrEmpty(matchResult.MatchedImageBase64))
			{
				lastMatchedBase64 = matchResult.MatchedImageBase64;
				lastScore = matchResult.Score;
			}
			if (matchResult.Found)
			{
				variables.Set(foundVar, "true");
				variables.Set("imageFound", "true");
				if (!string.IsNullOrEmpty(outputVarX))
				{
					variables.Set(outputVarX, matchResult.CenterX);
				}
				if (!string.IsNullOrEmpty(outputVarY))
				{
					variables.Set(outputVarY, matchResult.CenterY);
				}
				if (!string.IsNullOrEmpty(outputVarImage) && !string.IsNullOrEmpty(matchResult.MatchedImageBase64))
				{
					variables.Set(outputVarImage, matchResult.MatchedImageBase64);
				}
				variables.Set("imageMatchScore", matchResult.Score);
				if (!string.IsNullOrEmpty(matchResult.MatchedImageBase64))
				{
					variables.Set("lastCapturedImage", matchResult.MatchedImageBase64);
					step.Parameters["lastCapturedImage"] = matchResult.MatchedImageBase64;
					step.Parameters["lastMatchScore"] = $"{matchResult.Score * 100.0:F1}%";
					step.Parameters["lastMatchStatus"] = "True";
				}
				object value15;
				string text = ((!step.Parameters.TryGetValue("imageFoundAction", out value15)) ? "Continue" : (value15?.ToString() ?? "Continue"));
				if (text.StartsWith("Jump", StringComparison.OrdinalIgnoreCase) && int.TryParse((!step.Parameters.TryGetValue("jumpToStepOnFound", out object value16)) ? null : value16?.ToString(), out var result10) && result10 > 0)
				{
					StepResult stepResult = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
					stepResult.Outputs["_jumpToStepNumber"] = result10;
					AttachOutputs(stepResult);
					return stepResult;
				}
				if (text.Equals("End", StringComparison.OrdinalIgnoreCase) || text.Equals("Stop", StringComparison.OrdinalIgnoreCase))
				{
					StepResult stepResult2 = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
					stepResult2.Outputs["_stopWorkflow"] = true;
					AttachOutputs(stepResult2);
					return stepResult2;
				}
				if (text.Equals("Error", StringComparison.OrdinalIgnoreCase) || text.Equals("Fail", StringComparison.OrdinalIgnoreCase))
				{
					StepResult stepResult3 = StepResult.Fail(step.Id, step.Name, "Image found — action configured to Error.");
					AttachOutputs(stepResult3);
					return stepResult3;
				}
				StepResult stepResult4 = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
				AttachOutputs(stepResult4);
				return stepResult4;
			}
			if (DateTime.Now >= deadline)
			{
				break;
			}
			await Task.Delay(pollingMs, ct);
		}
		variables.Set(foundVar, "false");
		variables.Set("imageFound", "false");
		variables.Set("imageMatchScore", lastScore);
		if (!string.IsNullOrEmpty(outputVarImage) && !string.IsNullOrEmpty(lastMatchedBase64))
		{
			variables.Set(outputVarImage, lastMatchedBase64);
		}
		if (!string.IsNullOrEmpty(lastMatchedBase64))
		{
			variables.Set("lastCapturedImage", lastMatchedBase64);
			step.Parameters["lastCapturedImage"] = lastMatchedBase64;
			step.Parameters["lastMatchScore"] = $"{lastScore * 100.0:F1}%";
			step.Parameters["lastMatchStatus"] = "False";
		}
		object value17;
		string text2 = ((!step.Parameters.TryGetValue("imageNotFoundAction", out value17)) ? "Error" : (value17?.ToString() ?? "Error"));
		if (text2.Equals("Continue", StringComparison.OrdinalIgnoreCase))
		{
			StepResult stepResult5 = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
			AttachNotFoundOutputs(stepResult5);
			return stepResult5;
		}
		if (text2.Equals("End", StringComparison.OrdinalIgnoreCase) || text2.Equals("Stop", StringComparison.OrdinalIgnoreCase))
		{
			StepResult stepResult6 = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
			stepResult6.Outputs["_stopWorkflow"] = true;
			AttachNotFoundOutputs(stepResult6);
			return stepResult6;
		}
		if (text2.StartsWith("Jump", StringComparison.OrdinalIgnoreCase) && int.TryParse((!step.Parameters.TryGetValue("jumpToStep", out object value18)) ? null : value18?.ToString(), out var result11) && result11 > 0)
		{
			StepResult stepResult7 = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
			stepResult7.Outputs["_jumpToStepNumber"] = result11;
			AttachNotFoundOutputs(stepResult7);
			return stepResult7;
		}
		object value19;
		bool flag = step.Parameters.TryGetValue("_continueOnError", out value19);
		if (flag)
		{
			string text3 = value19?.ToString();
			bool flag2 = ((text3 == "true" || text3 == "True") ? true : false);
			flag = flag2;
		}
		if (flag)
		{
			StepResult stepResult8 = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
			AttachNotFoundOutputs(stepResult8);
			return stepResult8;
		}
		StepResult stepResult9 = StepResult.Fail(step.Id, step.Name, $"Image not found within {timeoutMs}ms — {foundVar}=false");
		AttachNotFoundOutputs(stepResult9);
		return stepResult9;
		void AttachNotFoundOutputs(StepResult r)
		{
			if (!string.IsNullOrEmpty(lastMatchedBase64))
			{
				r.Outputs["lastCapturedImage"] = lastMatchedBase64;
				r.Outputs["lastMatchScore"] = lastScore;
				r.Outputs["lastMatchStatus"] = "False";
			}
		}
		void AttachOutputs(StepResult r)
		{
			if (!string.IsNullOrEmpty(lastMatchedBase64))
			{
				r.Outputs["lastCapturedImage"] = lastMatchedBase64;
				r.Outputs["lastMatchScore"] = lastScore;
				r.Outputs["lastMatchStatus"] = "True";
			}
		}
	}
}
