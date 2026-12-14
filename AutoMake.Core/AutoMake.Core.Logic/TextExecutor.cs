using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Core.Logic;

public class TextExecutor(IVariableService variables) : IStepExecutor
{
	private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

	public StepType SupportedType => StepType.Text;

	public Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		string text = Get(step, "operation", "Substring");
		string text2 = Get(step, "input", "");
		string text3 = step.Parameters.GetValueOrDefault("outputVariable")?.ToString();
		if (string.IsNullOrWhiteSpace(text3))
		{
			text3 = "textResult";
		}
		try
		{
			string text6;
			switch (text)
			{
			case "Substring":
			{
				int num5 = GetInt(step, "startIndex", 1);
				int num6 = GetInt(step, "length", 0);
				int val = ((num5 >= 1) ? (num5 - 1) : ((num5 < 0) ? Math.Max(0, text2.Length + num5) : 0));
				val = Math.Min(val, text2.Length);
				int length = ((num6 > 0) ? Math.Min(num6, text2.Length - val) : (text2.Length - val));
				text6 = text2.Substring(val, length);
				break;
			}
			case "Replace":
			{
				string text14 = Get(step, "search", "");
				if (text14.Length == 0)
				{
					return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Cần nhập chuỗi cần tìm để thay thế"));
				}
				string text15 = Get(step, "replaceWith", "");
				text6 = (IsTrue(step, "ignoreCase") ? Regex.Replace(text2, Regex.Escape(text14), text15.Replace("$", "$$"), RegexOptions.IgnoreCase) : text2.Replace(text14, text15));
				break;
			}
			case "Split":
			{
				string text13 = Get(step, "delimiter", ",").Replace("\\t", "\t").Replace("\\n", "\n");
				if (text13.Length == 0)
				{
					text13 = ",";
				}
				int num3 = GetInt(step, "index", 1);
				string[] array = text2.Split(text13);
				variables.Set("textPartsCount", array.Length);
				int num4 = ((num3 >= 1) ? (num3 - 1) : (array.Length + num3));
				text6 = ((num4 >= 0 && num4 < array.Length) ? array[num4] : "");
				break;
			}
			case "Trim":
			{
				string text7 = Get(step, "trimMode", "Both");
				string text8 = Get(step, "trimChars", "");
				string text10;
				if (text8.Length == 0)
				{
					string text9 = ((text7 == "Start") ? text2.TrimStart() : ((!(text7 == "End")) ? text2.Trim() : text2.TrimEnd()));
					text10 = text9;
				}
				else
				{
					string text9 = ((text7 == "Start") ? text2.TrimStart(text8.ToCharArray()) : ((!(text7 == "End")) ? text2.Trim(text8.ToCharArray()) : text2.TrimEnd(text8.ToCharArray())));
					text10 = text9;
				}
				text6 = text10;
				break;
			}
			case "Case":
			{
				string text9 = Get(step, "caseMode", "UPPER");
				string text10 = ((text9 == "lower") ? text2.ToLower(Vi) : ((!(text9 == "Capitalize")) ? text2.ToUpper(Vi) : Vi.TextInfo.ToTitleCase(text2.ToLower(Vi))));
				text6 = text10;
				break;
			}
			case "Length":
				text6 = text2.Length.ToString();
				break;
			case "Find":
			{
				string text11 = Get(step, "search", "");
				if (text11.Length == 0)
				{
					return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Cần nhập chuỗi cần tìm"));
				}
				int num = text2.IndexOf(text11, IsTrue(step, "ignoreCase") ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
				variables.Set("textFound", (num >= 0) ? "true" : "false");
				text6 = (num + 1).ToString();
				break;
			}
			case "Pad":
			{
				int num2 = GetInt(step, "totalLength", 0);
				string text12 = Get(step, "padChar", "0");
				char paddingChar = ((text12.Length > 0) ? text12[0] : ' ');
				text6 = ((num2 <= 0) ? text2 : ((Get(step, "padSide", "Left") == "Right") ? text2.PadRight(num2, paddingChar) : text2.PadLeft(num2, paddingChar)));
				break;
			}
			case "RegexExtract":
			{
				string text4 = Get(step, "pattern", "");
				if (text4.Length == 0)
				{
					return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Cần nhập mẫu regex"));
				}
				MatchCollection matchCollection = Regex.Matches(text2, text4, RegexOptions.None, TimeSpan.FromSeconds(2.0));
				variables.Set("textMatchCount", matchCollection.Count);
				variables.Set("textFound", (matchCollection.Count > 0) ? "true" : "false");
				string text5 = Get(step, "regexGroup", "").Trim();
				text6 = ((matchCollection.Count == 0) ? "" : ((text5.Length == 0) ? matchCollection[0].Value : (int.TryParse(text5, out var result) ? matchCollection[0].Groups[result].Value : matchCollection[0].Groups[text5].Value)));
				break;
			}
			default:
				return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Operation không hợp lệ: " + text));
			}
			variables.Set(text3, text6);
			StepResult stepResult = StepResult.Ok(step.Id, step.Name, stopwatch.Elapsed);
			stepResult.Outputs[text3] = text6;
			stepResult.Outputs["message"] = ((text6.Length > 120) ? (text6.Substring(0, 120) + "…") : text6);
			return Task.FromResult(stepResult);
		}
		catch (Exception ex)
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Lỗi xử lý chuỗi (" + text + "): " + ex.Message, ex));
		}
	}

	private bool IsTrue(WorkflowStep step, string key)
	{
		return Get(step, key, "false").Equals("true", StringComparison.OrdinalIgnoreCase);
	}

	private int GetInt(WorkflowStep step, string key, int fallback)
	{
		if (!int.TryParse(Get(step, key, fallback.ToString()), NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
		{
			return fallback;
		}
		return result;
	}

	private string Get(WorkflowStep step, string key, string fallback)
	{
		if (!step.Parameters.TryGetValue(key, out object value))
		{
			return fallback;
		}
		return variables.Resolve(value?.ToString() ?? fallback);
	}
}
