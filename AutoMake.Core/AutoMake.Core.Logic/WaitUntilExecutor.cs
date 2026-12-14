using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Core.Engine;

namespace AutoMake.Core.Logic;

public class WaitUntilExecutor(ExpressionEvaluator evaluator, IDetectionEngine detection, IImageMatcher imageMatcher, IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.WaitUntil;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		object value;
		int result;
		object value2;
		int result2;
		object value3;
		int result3;
		int timeoutMs = ((step.Parameters.TryGetValue("timeout", out value) && int.TryParse(value?.ToString(), out result) && result > 0) ? result : ((step.Parameters.TryGetValue("_timeout", out value2) && int.TryParse(value2?.ToString(), out result2) && result2 > 0) ? result2 : ((step.Parameters.TryGetValue("timeoutMs", out value3) && int.TryParse(value3?.ToString(), out result3) && result3 > 0) ? result3 : ((step.TimeoutMs > 0 && step.TimeoutMs != 30000) ? step.TimeoutMs : 5000))));
		object value4;
		int pollingMs = (step.Parameters.TryGetValue("pollingInterval", out value4) ? Convert.ToInt32(value4 ?? ((object)500)) : 500);
		object value5;
		string conditionExpr = ((!step.Parameters.TryGetValue("condition", out value5)) ? null : value5?.ToString());
		object value6;
		string imageData = ((!step.Parameters.TryGetValue("imageData", out value6)) ? null : value6?.ToString());
		object value7;
		double result4;
		double threshold = ((step.Parameters.TryGetValue("threshold", out value7) && double.TryParse(value7?.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out result4)) ? result4 : 0.85);
		object value8;
		int result5;
		int imageX = ((step.Parameters.TryGetValue("imageX", out value8) && int.TryParse(value8?.ToString(), out result5)) ? result5 : 0);
		object value9;
		int result6;
		int imageY = ((step.Parameters.TryGetValue("imageY", out value9) && int.TryParse(value9?.ToString(), out result6)) ? result6 : 0);
		object value10;
		int result7;
		int imageW = ((step.Parameters.TryGetValue("imageW", out value10) && int.TryParse(value10?.ToString(), out result7)) ? result7 : 0);
		object value11;
		int result8;
		int imageH = ((step.Parameters.TryGetValue("imageH", out value11) && int.TryParse(value11?.ToString(), out result8)) ? result8 : 0);
		object value12;
		string outputVarX = ((!step.Parameters.TryGetValue("outputVarX", out value12)) ? "" : (value12?.ToString() ?? ""));
		object value13;
		string outputVarY = ((!step.Parameters.TryGetValue("outputVarY", out value13)) ? "" : (value13?.ToString() ?? ""));
		object value14;
		string outputVarImage = ((!step.Parameters.TryGetValue("outputVarImage", out value14)) ? "" : (value14?.ToString() ?? ""));
		object value15;
		string foundVar = ((step.Parameters.TryGetValue("foundVariable", out value15) && !string.IsNullOrWhiteSpace(value15?.ToString())) ? value15.ToString() : "conditionMet");
		bool continueOnError = step.ContinueOnError;
		string lastMatchedBase64;
		double lastScore;
		bool lastFound;
		int lastMatchX;
		int lastMatchY;
		using (CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(ct))
		{
			cts.CancelAfter(timeoutMs);
			lastMatchedBase64 = null;
			lastScore = 0.0;
			lastFound = false;
			lastMatchX = 0;
			lastMatchY = 0;
			try
			{
				while (!cts.Token.IsCancellationRequested)
				{
					bool met = false;
					if (!string.IsNullOrWhiteSpace(imageData))
					{
						(bool, int, int, double, string) tuple = imageMatcher.Find(imageData, threshold, imageX, imageY, imageW, imageH);
						if (!string.IsNullOrEmpty(tuple.Item5))
						{
							lastMatchedBase64 = tuple.Item5;
							lastScore = tuple.Item4;
						}
						if (tuple.Item1)
						{
							met = true;
							lastFound = true;
							lastMatchX = tuple.Item2;
							lastMatchY = tuple.Item3;
						}
					}
					if (!met && conditionExpr != null && evaluator.Evaluate(conditionExpr))
					{
						met = true;
					}
					if (!met && step.Parameters.TryGetValue("target", out object value16) && value16 is DetectionTarget target && (await detection.FindElementAsync(target, 5000, cts.Token)).Found)
					{
						met = true;
					}
					if (met)
					{
						object value17;
						string text = ((!step.Parameters.TryGetValue("imageFoundAction", out value17)) ? "Continue" : (value17?.ToString() ?? "Continue"));
						if (text.StartsWith("Jump", StringComparison.OrdinalIgnoreCase) && int.TryParse((!step.Parameters.TryGetValue("jumpToStepOnFound", out object value18)) ? null : value18?.ToString(), out var result9) && result9 > 0)
						{
							StepResult stepResult = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
							stepResult.Outputs["_jumpToStepNumber"] = result9;
							AttachOutputs(stepResult, isMet: true);
							return stepResult;
						}
						if (text.Equals("End", StringComparison.OrdinalIgnoreCase) || text.Equals("Stop", StringComparison.OrdinalIgnoreCase))
						{
							StepResult stepResult2 = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
							stepResult2.Outputs["_stopWorkflow"] = true;
							AttachOutputs(stepResult2, isMet: true);
							return stepResult2;
						}
						if (text.Equals("Error", StringComparison.OrdinalIgnoreCase) || text.Equals("Fail", StringComparison.OrdinalIgnoreCase))
						{
							StepResult stepResult3 = StepResult.Fail(step.Id, step.Name, "Condition met / image found — action configured to Error.");
							AttachOutputs(stepResult3, isMet: true);
							return stepResult3;
						}
						StepResult stepResult4 = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
						AttachOutputs(stepResult4, isMet: true);
						return stepResult4;
					}
					await Task.Delay(pollingMs, cts.Token);
				}
			}
			catch (OperationCanceledException) when (!ct.IsCancellationRequested)
			{
				object value19;
				string text2 = ((!step.Parameters.TryGetValue("imageNotFoundAction", out value19)) ? "Error" : (value19?.ToString() ?? "Error"));
				if (text2.StartsWith("Jump", StringComparison.OrdinalIgnoreCase) && int.TryParse((!step.Parameters.TryGetValue("jumpToStep", out object value20)) ? null : value20?.ToString(), out var result10) && result10 > 0)
				{
					StepResult stepResult5 = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
					stepResult5.Outputs["_jumpToStepNumber"] = result10;
					AttachOutputs(stepResult5, isMet: false);
					return stepResult5;
				}
				if (text2.Equals("End", StringComparison.OrdinalIgnoreCase) || text2.Equals("Stop", StringComparison.OrdinalIgnoreCase))
				{
					StepResult stepResult6 = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
					stepResult6.Outputs["_stopWorkflow"] = true;
					AttachOutputs(stepResult6, isMet: false);
					return stepResult6;
				}
				if (text2.Equals("Continue", StringComparison.OrdinalIgnoreCase) || continueOnError)
				{
					StepResult stepResult7 = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
					AttachOutputs(stepResult7, isMet: false);
					return stepResult7;
				}
				StepResult stepResult8 = StepResult.Fail(step.Id, step.Name, $"WaitUntil timeout sau {timeoutMs}ms");
				AttachOutputs(stepResult8, isMet: false);
				return stepResult8;
			}
			StepResult stepResult9 = StepResult.Fail(step.Id, step.Name, "WaitUntil bị huỷ");
			AttachOutputs(stepResult9, isMet: false);
			return stepResult9;
		}
		void AttachOutputs(StepResult r, bool isMet)
		{
			variables.Set(foundVar, isMet ? "true" : "false");
			variables.Set("imageFound", isMet ? "true" : "false");
			variables.Set("conditionMet", isMet ? "true" : "false");
			if (isMet && lastFound)
			{
				if (!string.IsNullOrEmpty(outputVarX))
				{
					variables.Set(outputVarX, lastMatchX);
				}
				if (!string.IsNullOrEmpty(outputVarY))
				{
					variables.Set(outputVarY, lastMatchY);
				}
			}
			if (!string.IsNullOrEmpty(outputVarImage) && !string.IsNullOrEmpty(lastMatchedBase64))
			{
				variables.Set(outputVarImage, lastMatchedBase64);
			}
			if (!string.IsNullOrEmpty(lastMatchedBase64))
			{
				variables.Set("lastCapturedImage", lastMatchedBase64);
			}
			variables.Set("imageMatchScore", lastScore);
			if (!string.IsNullOrEmpty(lastMatchedBase64))
			{
				r.Outputs["lastCapturedImage"] = lastMatchedBase64;
				r.Outputs["lastMatchScore"] = lastScore;
				r.Outputs["lastMatchStatus"] = ((lastFound || isMet) ? "True" : "False");
				step.Parameters["lastCapturedImage"] = lastMatchedBase64;
				step.Parameters["lastMatchScore"] = $"{lastScore * 100.0:F1}%";
				step.Parameters["lastMatchStatus"] = ((lastFound || isMet) ? "True" : "False");
			}
		}
	}
}
