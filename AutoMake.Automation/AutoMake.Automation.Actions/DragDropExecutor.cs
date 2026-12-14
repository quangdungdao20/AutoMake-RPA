using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Automation.Native;

namespace AutoMake.Automation.Actions;

public sealed class DragDropExecutor(IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.DragDrop;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		string sourceCell = "";
		string destCell = "";
		string text = variables.Resolve(step.Parameters.GetValueOrDefault("excelRange")?.ToString() ?? "").Trim();
		if (!string.IsNullOrEmpty(text))
		{
			string[] array = text.Split(':', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
			if (array.Length >= 2)
			{
				sourceCell = array[0];
				destCell = array[1];
			}
			else if (array.Length == 1)
			{
				sourceCell = array[0];
				destCell = array[0];
			}
		}
		int sourceX = GetInt(step, "sourceX");
		int sourceY = GetInt(step, "sourceY");
		int destinationX = GetInt(step, "destinationX");
		int destinationY = GetInt(step, "destinationY");
		bool value = false;
		if (!string.IsNullOrEmpty(sourceCell) && TryResolveExcelCell(sourceCell, out var screenX, out var screenY))
		{
			sourceX = screenX;
			sourceY = screenY;
			value = true;
		}
		bool value2 = false;
		if (!string.IsNullOrEmpty(destCell) && TryResolveExcelCell(destCell, out var screenX2, out var screenY2))
		{
			destinationX = screenX2;
			destinationY = screenY2;
			value2 = true;
		}
		try
		{
			string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "automake_crash.log");
			string contents = $"\n[{DateTime.Now:HH:mm:ss}] [DRAGDROP DEBUG]\n  excelRange: '{text}'\n  sourceCell: '{sourceCell}' (resolved={value})\n  destCell: '{destCell}' (resolved={value2})\n  sourceX: {sourceX}, sourceY: {sourceY}\n  destinationX: {destinationX}, destinationY: {destinationY}\n";
			File.AppendAllText(path, contents);
		}
		catch
		{
		}
		int durationMs = Math.Clamp(GetInt(step, "durationMs", 500), 100, 10000);
		List<(int Time, int X, int Y)> recordedPath = GetDragPath(step);
		Win32Api.SendAbsoluteMove(sourceX, sourceY);
		await Task.Delay(150, ct);
		Win32Api.SendAbsoluteButtonEvent(sourceX, sourceY, 2u);
		await Task.Delay(150, ct);
		try
		{
			if (recordedPath.Count >= 2 && string.IsNullOrEmpty(sourceCell) && string.IsNullOrEmpty(destCell))
			{
				int num = recordedPath[0].Time;
				foreach (var point in recordedPath.Skip(1))
				{
					ct.ThrowIfCancellationRequested();
					Win32Api.SendAbsoluteMoveNoCoalesce(point.X, point.Y);
					await Task.Delay(Math.Clamp(point.Time - num, 1, 1000), ct);
					(num, _, _) = point;
				}
				if (durationMs > num)
				{
					await Task.Delay(durationMs - num, ct);
				}
			}
			else
			{
				int steps = Math.Clamp(durationMs / 16, 6, 120);
				for (int index = 1; index <= steps; index++)
				{
					ct.ThrowIfCancellationRequested();
					double num2 = (double)index / (double)steps;
					int x = sourceX + (int)Math.Round((double)(destinationX - sourceX) * num2);
					int y = sourceY + (int)Math.Round((double)(destinationY - sourceY) * num2);
					Win32Api.SendAbsoluteMoveNoCoalesce(x, y);
					await Task.Delay(durationMs / steps, ct);
				}
			}
			await Task.Delay(150, ct);
		}
		finally
		{
			Win32Api.SendAbsoluteButtonEvent(destinationX, destinationY, 4u);
			await Task.Delay(100, ct);
		}
		return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
	}

	[DllImport("user32.dll")]
	private static extern uint GetDpiForWindow(nint hwnd);

	[DllImport("ole32.dll", PreserveSig = false)]
	private static extern void CLSIDFromProgID([MarshalAs(UnmanagedType.LPWStr)] string lpszProgID, out Guid pclsid);

	[DllImport("oleaut32.dll", PreserveSig = false)]
	private static extern void GetActiveObject(ref Guid rclsid, nint pvReserved, [MarshalAs(UnmanagedType.IUnknown)] out object ppunk);

	private static object GetActiveObjectHelper(string progId)
	{
		CLSIDFromProgID(progId, out var pclsid);
		GetActiveObject(ref pclsid, IntPtr.Zero, out object ppunk);
		return ppunk;
	}

	private static bool TryResolveExcelCell(string cellAddress, out int screenX, out int screenY)
	{
		screenX = 0;
		screenY = 0;
		if (string.IsNullOrWhiteSpace(cellAddress))
		{
			return false;
		}
		try
		{
			dynamic activeObjectHelper;
			try
			{
				activeObjectHelper = GetActiveObjectHelper("Excel.Application");
			}
			catch
			{
				return false;
			}
			if (activeObjectHelper == null)
			{
				return false;
			}
			nint num = IntPtr.Zero;
			try
			{
				num = (nint)activeObjectHelper.Hwnd;
				if (num != IntPtr.Zero)
				{
					Win32Api.FocusWindowForce(num);
				}
			}
			catch
			{
			}
			dynamic val = activeObjectHelper.ActiveWindow;
			dynamic val2 = activeObjectHelper.ActiveSheet;
			if (val == null || val2 == null)
			{
				return false;
			}
			dynamic val3 = val2.Range[cellAddress];
			if (val3 == null)
			{
				return false;
			}
			double num2 = val3.Left;
			double num3 = val3.Top;
			double num4 = val3.Width;
			double num5 = val3.Height;
			double a = num2 + num4 / 2.0;
			double a2 = num3 + num5 / 2.0;
			double num6 = 1.0;
			if (num != IntPtr.Zero)
			{
				uint dpiForWindow = GetDpiForWindow(num);
				if (dpiForWindow != 0)
				{
					num6 = (double)dpiForWindow / 96.0;
				}
			}
			screenX = (int)Math.Round(val.PointsToScreenPixelsX((int)Math.Round(a)) * num6);
			screenY = (int)Math.Round(val.PointsToScreenPixelsY((int)Math.Round(a2)) * num6);
			return true;
		}
		catch
		{
			return false;
		}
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

	private int GetInt(WorkflowStep step, string name, int defaultValue = 0)
	{
		if (!int.TryParse(variables.Resolve(step.Parameters.GetValueOrDefault(name)?.ToString() ?? ""), out var result))
		{
			return defaultValue;
		}
		return result;
	}
}
