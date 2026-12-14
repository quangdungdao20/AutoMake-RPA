using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Core.Logic;

public class MathExecutor(IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.Math;

	public Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		string text = variables.Resolve(step.Parameters.GetValueOrDefault("expression")?.ToString() ?? "").Trim();
		if (text.Length == 0)
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Cần nhập biểu thức, ví dụ: {{a}} * 2 + 1"));
		}
		string text2 = step.Parameters.GetValueOrDefault("outputVariable")?.ToString();
		if (string.IsNullOrWhiteSpace(text2))
		{
			text2 = "mathResult";
		}
		try
		{
			double num = Convert.ToDouble(new DataTable().Compute(text, null), CultureInfo.InvariantCulture);
			if (!double.IsFinite(num))
			{
				return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Kết quả không hợp lệ (chia cho 0?): " + text));
			}
			if (int.TryParse(step.Parameters.GetValueOrDefault("decimals")?.ToString() ?? "", out var result) && result >= 0)
			{
				num = Math.Round(num, Math.Min(result, 15));
			}
			string text3 = num.ToString("0.############", CultureInfo.InvariantCulture);
			variables.Set(text2, text3);
			StepResult stepResult = StepResult.Ok(step.Id, step.Name, stopwatch.Elapsed);
			stepResult.Outputs[text2] = text3;
			stepResult.Outputs["message"] = text + " = " + text3;
			return Task.FromResult(stepResult);
		}
		catch (Exception ex)
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Biểu thức không hợp lệ: '" + text + "' — " + ex.Message, ex));
		}
	}
}
