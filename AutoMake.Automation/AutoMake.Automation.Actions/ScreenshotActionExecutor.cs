using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Automation.Helpers;

namespace AutoMake.Automation.Actions;

public class ScreenshotActionExecutor(IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.Screenshot;

	public Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		object value;
		string text = variables.Resolve((!step.Parameters.TryGetValue("savePath", out value)) ? "" : (value?.ToString() ?? ""));
		string text3;
		if (string.IsNullOrEmpty(text))
		{
			string text2 = Path.Combine(context.ProjectPath, "output");
			Directory.CreateDirectory(text2);
			text3 = Path.Combine(text2, $"screenshot_{DateTime.Now:yyyyMMdd_HHmmss}.png");
		}
		else if (Directory.Exists(text) || text.EndsWith("\\") || text.EndsWith("/") || string.IsNullOrEmpty(Path.GetExtension(text)))
		{
			Directory.CreateDirectory(text);
			text3 = Path.Combine(text, $"screenshot_{DateTime.Now:yyyyMMdd_HHmmss}.png");
		}
		else
		{
			text3 = text;
			string directoryName = Path.GetDirectoryName(text3);
			if (!string.IsNullOrEmpty(directoryName))
			{
				Directory.CreateDirectory(directoryName);
			}
		}
		Rectangle rectangle;
		if (((!step.Parameters.TryGetValue("captureMode", out object value2)) ? "FullScreen" : (value2?.ToString() ?? "FullScreen")).Equals("Region", StringComparison.OrdinalIgnoreCase))
		{
			object value3;
			string s = (step.Parameters.TryGetValue("x", out value3) ? variables.Resolve(value3?.ToString() ?? "0") : "0");
			object value4;
			string s2 = (step.Parameters.TryGetValue("y", out value4) ? variables.Resolve(value4?.ToString() ?? "0") : "0");
			object value5;
			string s3 = (step.Parameters.TryGetValue("width", out value5) ? variables.Resolve(value5?.ToString() ?? "100") : "100");
			object value6;
			string s4 = (step.Parameters.TryGetValue("height", out value6) ? variables.Resolve(value6?.ToString() ?? "100") : "100");
			int.TryParse(s, out var result);
			int.TryParse(s2, out var result2);
			int.TryParse(s3, out var result3);
			int.TryParse(s4, out var result4);
			if (result3 <= 0)
			{
				result3 = 100;
			}
			if (result4 <= 0)
			{
				result4 = 100;
			}
			rectangle = new Rectangle(result, result2, result3, result4);
		}
		else
		{
			rectangle = ScreenCapture.GetVirtualScreenBounds();
		}
		using Bitmap bitmap = new Bitmap(rectangle.Width, rectangle.Height, PixelFormat.Format32bppArgb);
		using Graphics graphics = Graphics.FromImage(bitmap);
		graphics.CopyFromScreen(rectangle.Left, rectangle.Top, 0, 0, rectangle.Size);
		bitmap.Save(text3, ImageFormat.Png);
		StepResult stepResult = StepResult.Ok(step.Id, step.Name, stopwatch.Elapsed);
		stepResult.Outputs["screenshotPath"] = text3;
		return Task.FromResult(stepResult);
	}
}
