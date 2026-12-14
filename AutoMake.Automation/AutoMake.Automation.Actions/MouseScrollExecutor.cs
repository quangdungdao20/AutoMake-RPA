using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Automation.Native;

namespace AutoMake.Automation.Actions;

public class MouseScrollExecutor(IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.MouseScroll;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		if (string.Equals((!step.Parameters.TryGetValue("scrollMode", out object value)) ? "Wheel" : value?.ToString(), "DragScrollbar", StringComparison.OrdinalIgnoreCase))
		{
			int sourceX = GetInt(step, "sourceX");
			int sourceY = GetInt(step, "sourceY");
			int destinationX = GetInt(step, "destinationX");
			int destinationY = GetInt(step, "destinationY");
			int duration = Math.Clamp(GetInt(step, "durationMs", 500), 100, 10000);
			List<(int Time, int X, int Y)> recordedPath = GetDragPath(step);
			Win32Api.SendAbsoluteMove(sourceX, sourceY);
			await Task.Delay(100, ct);
			Win32Api.SendAbsoluteButtonEvent(sourceX, sourceY, 2u);
			try
			{
				if (recordedPath.Count >= 2)
				{
					int num = recordedPath[0].Time;
					foreach (var point in recordedPath.Skip(1))
					{
						Win32Api.SendAbsoluteMoveNoCoalesce(point.X, point.Y);
						await Task.Delay(Math.Clamp(point.Time - num, 1, 1000), ct);
						(num, _, _) = point;
					}
					if (duration > num)
					{
						await Task.Delay(duration - num, ct);
					}
				}
				else
				{
					int moves = Math.Clamp(duration / 16, 6, 120);
					for (int index = 1; index <= moves; index++)
					{
						double num2 = (double)index / (double)moves;
						int x = sourceX + (int)Math.Round((double)(destinationX - sourceX) * num2);
						int y = sourceY + (int)Math.Round((double)(destinationY - sourceY) * num2);
						Win32Api.SendAbsoluteMoveNoCoalesce(x, y);
						await Task.Delay(duration / moves, ct);
					}
				}
			}
			finally
			{
				Win32Api.SendAbsoluteButtonEvent(destinationX, destinationY, 4u);
			}
			return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
		}
		List<(int Time, int X, int Y, int Delta)> timeline = GetWheelTimeline(step);
		if (timeline.Count > 0)
		{
			int item = timeline[0].Time;
			for (int duration = 0; duration < timeline.Count; duration++)
			{
				(int Time, int X, int Y, int Delta) item2 = timeline[duration];
				if (duration > 0)
				{
					await Task.Delay(Math.Clamp(item2.Time - item, 1, 10000), ct);
				}
				Win32Api.SendAbsoluteWheel(item2.X, item2.Y, item2.Delta, duration == 0);
				item = item2.Time;
			}
			return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
		}
		int num3 = GetInt(step, "x");
		int num4 = GetInt(step, "y");
		int num5 = GetInt(step, "delta", 120);
		if (num5 == 0)
		{
			num5 = 120;
		}
		if (num3 == 0 && num4 == 0)
		{
			return StepResult.Fail(step.Id, step.Name, "Mouse Scroll has no recorded cursor position. Teach the scroll action again.");
		}
		object value2;
		int wheelDelta = (((!step.Parameters.TryGetValue("direction", out value2)) ? "Down" : (value2?.ToString() ?? "Down")).Equals("Up", StringComparison.OrdinalIgnoreCase) ? num5 : (-num5));
		Win32Api.SendAbsoluteWheel(num3, num4, wheelDelta);
		return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
	}

	private int GetInt(WorkflowStep step, string key, int fallback = 0)
	{
		if (!int.TryParse(variables.Resolve(step.Parameters.GetValueOrDefault(key)?.ToString() ?? ""), out var result))
		{
			return fallback;
		}
		return result;
	}

	private List<(int Time, int X, int Y, int Delta)> GetWheelTimeline(WorkflowStep step)
	{
		string text = variables.Resolve(step.Parameters.GetValueOrDefault("wheelTimeline")?.ToString() ?? "");
		List<(int, int, int, int)> list = new List<(int, int, int, int)>();
		string[] array = text.Split(';', StringSplitOptions.RemoveEmptyEntries);
		for (int i = 0; i < array.Length; i++)
		{
			string[] array2 = array[i].Split(',');
			if (array2.Length == 4 && int.TryParse(array2[0], out var result) && int.TryParse(array2[1], out var result2) && int.TryParse(array2[2], out var result3) && int.TryParse(array2[3], out var result4) && result4 != 0)
			{
				list.Add((Math.Max(0, result), result2, result3, result4));
			}
		}
		return list.OrderBy<(int, int, int, int), int>(((int Time, int X, int Y, int Delta) item) => item.Time).ToList();
	}

	private List<(int Time, int X, int Y)> GetDragPath(WorkflowStep step)
	{
		string text = variables.Resolve(step.Parameters.GetValueOrDefault("dragPath")?.ToString() ?? "");
		List<(int, int, int)> list = new List<(int, int, int)>();
		string[] array = text.Split(';', StringSplitOptions.RemoveEmptyEntries);
		for (int i = 0; i < array.Length; i++)
		{
			string[] array2 = array[i].Split(',');
			if (array2.Length == 3 && int.TryParse(array2[0], out var result) && int.TryParse(array2[1], out var result2) && int.TryParse(array2[2], out var result3))
			{
				list.Add((Math.Max(0, result), result2, result3));
			}
		}
		return list.OrderBy<(int, int, int), int>(((int Time, int X, int Y) point) => point.Time).ToList();
	}
}
