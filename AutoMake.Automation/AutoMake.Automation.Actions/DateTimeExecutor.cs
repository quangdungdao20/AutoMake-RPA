using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Automation.Actions;

public class DateTimeExecutor(IVariableService variables) : IStepExecutor
{
	private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

	public StepType SupportedType => StepType.DateTime;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		string op = Get(step, "operation", "Get");
		try
		{
			return op switch
			{
				"Get" => GetOp(step, sw), 
				"Add" => AddOp(step, sw), 
				"Diff" => DiffOp(step, sw), 
				"WaitUntil" => await WaitUntilOp(step, context, sw, ct), 
				"StopwatchStart" => StopwatchStartOp(step, sw), 
				"StopwatchStop" => StopwatchStopOp(step, sw), 
				_ => StepResult.Fail(step.Id, step.Name, "Operation không hợp lệ: " + op), 
			};
		}
		catch (OperationCanceledException)
		{
			throw;
		}
		catch (Exception ex2)
		{
			return StepResult.Fail(step.Id, step.Name, "Lỗi Date Time (" + op + "): " + ex2.Message, ex2);
		}
	}

	private StepResult GetOp(WorkflowStep step, Stopwatch sw)
	{
		if (!TryGetInput(step, "value", out DateTime dt, out string error))
		{
			return StepResult.Fail(step.Id, step.Name, error);
		}
		string text = Get(step, "format", "yyyy-MM-dd HH:mm:ss");
		string text2 = Get(step, "outputVariable", "dateTime");
		if (string.IsNullOrWhiteSpace(text2))
		{
			text2 = "dateTime";
		}
		string text3 = dt.ToString(text, Vi);
		variables.Set(text2, text3);
		variables.Set("dtDate", dt.ToString("yyyy-MM-dd"));
		variables.Set("dtTime", dt.ToString("HH:mm:ss"));
		variables.Set("dtYear", dt.Year);
		variables.Set("dtMonth", dt.Month);
		variables.Set("dtDay", dt.Day);
		variables.Set("dtHour", dt.Hour);
		variables.Set("dtMinute", dt.Minute);
		variables.Set("dtSecond", dt.Second);
		variables.Set("dtDayOfWeek", dt.ToString("dddd", Vi));
		IVariableService variableService = variables;
		DayOfWeek dayOfWeek = dt.DayOfWeek;
		bool flag = ((dayOfWeek == DayOfWeek.Sunday || dayOfWeek == DayOfWeek.Saturday) ? true : false);
		variableService.Set("dtIsWeekend", flag ? "true" : "false");
		variableService = variables;
		dayOfWeek = dt.DayOfWeek;
		flag = ((dayOfWeek == DayOfWeek.Sunday || dayOfWeek == DayOfWeek.Saturday) ? true : false);
		variableService.Set("dtIsWorkday", flag ? "false" : "true");
		variables.Set("dtTimestamp", dt.ToString("yyyyMMdd_HHmmss"));
		variables.Set("dtUnix", new DateTimeOffset(dt).ToUnixTimeSeconds());
		StepResult stepResult = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
		stepResult.Outputs[text2] = text3;
		stepResult.Outputs["message"] = text3 + " (" + dt.ToString("dddd", Vi) + ")";
		return stepResult;
	}

	private StepResult AddOp(WorkflowStep step, Stopwatch sw)
	{
		if (!TryGetInput(step, "value", out DateTime dt, out string error))
		{
			return StepResult.Fail(step.Id, step.Name, error);
		}
		dt = dt.AddYears(GetInt(step, "years")).AddMonths(GetInt(step, "months")).AddDays(GetInt(step, "days"))
			.AddHours(GetInt(step, "hours"))
			.AddMinutes(GetInt(step, "minutes"))
			.AddSeconds(GetInt(step, "seconds"));
		string text = Get(step, "format", "yyyy-MM-dd HH:mm:ss");
		string text2 = Get(step, "outputVariable", "dateTime");
		if (string.IsNullOrWhiteSpace(text2))
		{
			text2 = "dateTime";
		}
		string value = dt.ToString(text, Vi);
		variables.Set(text2, value);
		StepResult stepResult = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
		stepResult.Outputs[text2] = value;
		stepResult.Outputs["message"] = value;
		return stepResult;
	}

	private StepResult DiffOp(WorkflowStep step, Stopwatch sw)
	{
		if (!TryGetInput(step, "fromValue", out DateTime dt, out string error))
		{
			return StepResult.Fail(step.Id, step.Name, error);
		}
		if (!TryGetInput(step, "toValue", out DateTime dt2, out string error2))
		{
			return StepResult.Fail(step.Id, step.Name, error2);
		}
		TimeSpan value = dt2 - dt;
		string text = Get(step, "unit", "Seconds");
		double value2 = text switch
		{
			"Days" => value.TotalDays, 
			"Hours" => value.TotalHours, 
			"Minutes" => value.TotalMinutes, 
			_ => value.TotalSeconds, 
		};
		string text2 = Get(step, "outputVariable", "timeDiff");
		if (string.IsNullOrWhiteSpace(text2))
		{
			text2 = "timeDiff";
		}
		string value3 = Math.Round(value2, 2).ToString(CultureInfo.InvariantCulture);
		variables.Set(text2, value3);
		variables.Set("timeDiffText", value.ToString("d\\.hh\\:mm\\:ss"));
		StepResult stepResult = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
		stepResult.Outputs[text2] = value3;
		stepResult.Outputs["message"] = $"{value3} {text} ({value:d\\.hh\\:mm\\:ss})";
		return stepResult;
	}

	private async Task<StepResult> WaitUntilOp(WorkflowStep step, JobContext context, Stopwatch sw, CancellationToken ct)
	{
		string text = Get(step, "targetTime", "").Trim();
		if (text.Length == 0)
		{
			return StepResult.Fail(step.Id, step.Name, "Cần nhập thời điểm chờ (HH:mm hoặc yyyy-MM-dd HH:mm:ss)");
		}
		DateTime target;
		if (TimeSpan.TryParseExact(text, new string[2] { "hh\\:mm", "hh\\:mm\\:ss" }, CultureInfo.InvariantCulture, out var result))
		{
			target = DateTime.Today + result;
			bool flag = Get(step, "waitTomorrow", "true").Equals("true", StringComparison.OrdinalIgnoreCase);
			if (target <= DateTime.Now && flag)
			{
				target = target.AddDays(1.0);
			}
		}
		else if (!TryParseDt(text, out target))
		{
			return StepResult.Fail(step.Id, step.Name, "Không hiểu thời điểm: '" + text + "'");
		}
		if (target <= DateTime.Now)
		{
			return StepResult.Fail(step.Id, step.Name, $"Thời điểm {target:yyyy-MM-dd HH:mm:ss} đã qua");
		}
		context.LiveLog?.Invoke($"Chờ đến {target:yyyy-MM-dd HH:mm:ss} (còn {(target - DateTime.Now).TotalMinutes:F1} phút)…");
		while (DateTime.Now < target)
		{
			TimeSpan timeSpan = target - DateTime.Now;
			await Task.Delay((timeSpan > TimeSpan.FromSeconds(1.0)) ? 1000 : Math.Max(1, (int)timeSpan.TotalMilliseconds), ct).ConfigureAwait(continueOnCapturedContext: false);
		}
		StepResult stepResult = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
		stepResult.Outputs["message"] = $"Đã đến {target:yyyy-MM-dd HH:mm:ss}";
		return stepResult;
	}

	private StepResult StopwatchStartOp(WorkflowStep step, Stopwatch sw)
	{
		string text = Get(step, "timerName", "timer");
		variables.Set("_stopwatch_" + text, DateTime.UtcNow.Ticks.ToString());
		StepResult stepResult = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
		stepResult.Outputs["message"] = "Bắt đầu đếm giờ '" + text + "'";
		return stepResult;
	}

	private StepResult StopwatchStopOp(WorkflowStep step, Stopwatch sw)
	{
		string text = Get(step, "timerName", "timer");
		if (!long.TryParse(variables.Get<string>("_stopwatch_" + text), out var result))
		{
			return StepResult.Fail(step.Id, step.Name, "Chưa có Stopwatch Start cho '" + text + "' — đặt operation StopwatchStart trước các bước cần đo");
		}
		TimeSpan timeSpan = DateTime.UtcNow - new DateTime(result, DateTimeKind.Utc);
		string text2 = Get(step, "unit", "Seconds");
		string value = ((text2 == "Milliseconds") ? Math.Round(timeSpan.TotalMilliseconds).ToString(CultureInfo.InvariantCulture) : Math.Round(timeSpan.TotalSeconds, 2).ToString(CultureInfo.InvariantCulture));
		string text3 = Get(step, "outputVariable", "elapsed");
		if (string.IsNullOrWhiteSpace(text3))
		{
			text3 = "elapsed";
		}
		variables.Set(text3, value);
		StepResult stepResult = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
		stepResult.Outputs[text3] = value;
		stepResult.Outputs["message"] = $"'{text}': {value} {text2}";
		return stepResult;
	}

	private bool TryGetInput(WorkflowStep step, string key, out DateTime dt, out string? error)
	{
		string text = Get(step, key, "").Trim();
		if (text.Length == 0)
		{
			dt = DateTime.Now;
			error = null;
			return true;
		}
		if (TryParseDt(text, out dt))
		{
			error = null;
			return true;
		}
		error = "Không hiểu thời điểm '" + text + "' — dùng dạng 25/12/2026, 2026-12-25 hoặc 2026-12-25 08:30:00";
		return false;
	}

	private static bool TryParseDt(string s, out DateTime dt)
	{
		if (!DateTime.TryParse(s, Vi, DateTimeStyles.None, out dt))
		{
			return DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out dt);
		}
		return true;
	}

	private int GetInt(WorkflowStep step, string key)
	{
		if (!int.TryParse(Get(step, key, "0"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
		{
			return 0;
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
