using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using InputSimulatorStandard;
using InputSimulatorStandard.Native;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Automation.Helpers;
using AutoMake.Automation.Native;

namespace AutoMake.Automation.Actions;

public class SetDataExecutor(IVariableService variables) : IStepExecutor
{
	public static readonly InputSimulator Sim = new InputSimulator();

	private const uint CF_UNICODETEXT = 13u;

	private const uint GMEM_MOVEABLE = 2u;

	public StepType SupportedType => StepType.SetData;

	[DllImport("user32.dll", SetLastError = true)]
	private static extern bool OpenClipboard(nint hWndNewOwner);

	[DllImport("user32.dll", SetLastError = true)]
	private static extern bool CloseClipboard();

	[DllImport("user32.dll", SetLastError = true)]
	private static extern bool EmptyClipboard();

	[DllImport("user32.dll", SetLastError = true)]
	private static extern nint SetClipboardData(uint uFormat, nint hMem);

	[DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern uint RegisterClipboardFormatW(string lpszFormat);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern nint GlobalAlloc(uint uFlags, nuint dwBytes);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern nint GlobalLock(nint hMem);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern bool GlobalUnlock(nint hMem);

	[DllImport("kernel32.dll", SetLastError = true)]
	private static extern nint GlobalFree(nint hMem);

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		string outputMode = Param(step, "outputMode", "Paste");
		string windowTitle = variables.Resolve(Param(step, "windowTitle", "")).Trim();
		int result;
		int delayMs = (int.TryParse(Param(step, "delayMs", "200"), out result) ? Math.Max(0, result) : 200);
		string json = Param(step, "setDataItems", "");
		List<SetDataItem> items = SetDataItem.DeserializeList(json);
		if (items.Count == 0)
		{
			string variableName = Param(step, "variableName", "{{GetData_Table1}}").Trim();
			string dataType = Param(step, "dataType", "Auto");
			string actionAfter = (Param(step, "pressEnter", "false").Equals("true", StringComparison.OrdinalIgnoreCase) ? "Enter" : "None");
			string imageResizeMode = Param(step, "imageResizeMode", "Original");
			int result2;
			int imageScalePercent = (int.TryParse(Param(step, "imageScalePercent", "100"), out result2) ? result2 : 100);
			int result3;
			int imageWidth = (int.TryParse(Param(step, "imageWidth", "0"), out result3) ? result3 : 0);
			int result4;
			int imageHeight = (int.TryParse(Param(step, "imageHeight", "0"), out result4) ? result4 : 0);
			bool imageKeepAspectRatio = !Param(step, "imageKeepAspectRatio", "true").Equals("false", StringComparison.OrdinalIgnoreCase);
			items.Add(new SetDataItem
			{
				VariableName = variableName,
				DataType = dataType,
				ActionAfter = actionAfter,
				ImageResizeMode = imageResizeMode,
				ImageScalePercent = imageScalePercent,
				ImageWidth = imageWidth,
				ImageHeight = imageHeight,
				ImageKeepAspectRatio = imageKeepAspectRatio
			});
		}
		if (!string.IsNullOrWhiteSpace(windowTitle) && !outputMode.Equals("ShowPopup", StringComparison.OrdinalIgnoreCase))
		{
			int num = ((step.TimeoutMs > 0) ? step.TimeoutMs : 8000);
			DateTime deadline = DateTime.UtcNow.AddMilliseconds(num);
			bool focused = false;
			while (!focused && DateTime.UtcNow < deadline)
			{
				ct.ThrowIfCancellationRequested();
				nint num2 = Win32Api.FindWindow(null, windowTitle);
				if (num2 != IntPtr.Zero)
				{
					Win32Api.FocusWindowForce(num2);
					focused = true;
				}
				else
				{
					foreach (nint allWindow in Win32Api.GetAllWindows())
					{
						if (Win32Api.GetWindowTitle(allWindow).Contains(windowTitle, StringComparison.OrdinalIgnoreCase))
						{
							Win32Api.FocusWindowForce(allWindow);
							focused = true;
							break;
						}
					}
				}
				if (!focused)
				{
					await Task.Delay(150, ct);
				}
			}
			if (!focused)
			{
				return StepResult.Fail(step.Id, step.Name, "Target window '" + windowTitle + "' not found");
			}
			if (delayMs > 0)
			{
				await Task.Delay(delayMs, ct);
			}
		}
		string lastEffectiveType = "Text";
		for (int i = 0; i < items.Count; i++)
		{
			ct.ThrowIfCancellationRequested();
			SetDataItem item = items[i];
			string text = item.VariableName.Trim();
			string resolvedVal = ResolveValue(text, context);
			string effectiveType = item.DataType;
			if (effectiveType.Equals("Auto", StringComparison.OrdinalIgnoreCase))
			{
				effectiveType = DetectDataType(resolvedVal);
			}
			lastEffectiveType = effectiveType;
			if (outputMode.Equals("ShowPopup", StringComparison.OrdinalIgnoreCase))
			{
				await ShowPopupAsync(effectiveType, resolvedVal, text, item.ImageResizeMode, item.ImageScalePercent, item.ImageWidth, item.ImageHeight, item.ImageKeepAspectRatio, ct);
				continue;
			}
			string text2 = effectiveType;
			if (!(text2 == "Image"))
			{
				if (text2 == "Table")
				{
					SetClipboardTable(resolvedVal);
				}
				else if (RichTextClipboardHelper.IsMarkdownFormatted(resolvedVal))
				{
					RichTextClipboardHelper.SetClipboardMarkdown(resolvedVal);
				}
				else
				{
					SetClipboardText(resolvedVal);
				}
			}
			else
			{
				SetClipboardImage(resolvedVal, item.ImageResizeMode, item.ImageScalePercent, item.ImageWidth, item.ImageHeight, item.ImageKeepAspectRatio);
			}
			if (outputMode.Equals("CopyToClipboard", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			if (delayMs > 0)
			{
				await Task.Delay(delayMs, ct);
			}
			if (outputMode.Equals("Type", StringComparison.OrdinalIgnoreCase) && effectiveType != "Image" && effectiveType != "Table")
			{
				for (int j = 0; j < resolvedVal.Length; j++)
				{
					ct.ThrowIfCancellationRequested();
					char c = resolvedVal[j];
					switch (c)
					{
					case '\r':
						if (j + 1 < resolvedVal.Length && resolvedVal[j + 1] == '\n')
						{
							j++;
						}
						Sim.Keyboard.KeyPress(VirtualKeyCode.RETURN);
						break;
					case '\n':
						Sim.Keyboard.KeyPress(VirtualKeyCode.RETURN);
						break;
					default:
						Sim.Keyboard.TextEntry(c);
						break;
					}
				}
			}
			else
			{
				Sim.Keyboard.ModifiedKeyStroke(VirtualKeyCode.CONTROL, VirtualKeyCode.VK_V);
			}
			if (item.ActionAfter.Equals("Enter", StringComparison.OrdinalIgnoreCase))
			{
				await Task.Delay(60, ct);
				Sim.Keyboard.KeyPress(VirtualKeyCode.RETURN);
			}
			else if (item.ActionAfter.Equals("Tab", StringComparison.OrdinalIgnoreCase))
			{
				await Task.Delay(60, ct);
				Sim.Keyboard.KeyPress(VirtualKeyCode.TAB);
			}
			else if (item.ActionAfter.Equals("Space", StringComparison.OrdinalIgnoreCase))
			{
				await Task.Delay(60, ct);
				Sim.Keyboard.KeyPress(VirtualKeyCode.SPACE);
			}
			if (i < items.Count - 1 && delayMs > 0)
			{
				await Task.Delay(delayMs, ct);
			}
		}
		StepResult stepResult = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
		stepResult.Outputs["outputType"] = lastEffectiveType;
		stepResult.Outputs["outputMode"] = outputMode;
		stepResult.Outputs["itemCount"] = items.Count.ToString();
		stepResult.Outputs["message"] = $"Successfully processed {items.Count} variable(s) via {outputMode}";
		return stepResult;
	}

	private string ResolveValue(string rawVar, JobContext context)
	{
		if (string.IsNullOrWhiteSpace(rawVar))
		{
			if (context.Variables.TryGetValue("GetData1_Table1", out object value) && value != null)
			{
				return value.ToString() ?? "";
			}
			if (context.Variables.TryGetValue("GetData_Table1", out object value2) && value2 != null)
			{
				return value2.ToString() ?? "";
			}
			if (context.Variables.TryGetValue("GetData1_Data1", out object value3) && value3 != null)
			{
				return value3.ToString() ?? "";
			}
			if (context.Variables.TryGetValue("GetData_Data1", out object value4) && value4 != null)
			{
				return value4.ToString() ?? "";
			}
			if (context.Variables.TryGetValue("triggerContent", out object value5) && value5 != null)
			{
				return value5.ToString() ?? "";
			}
			return "";
		}
		string text = rawVar.Trim();
		if (!text.StartsWith("{{") && !text.EndsWith("}}"))
		{
			text = "{{" + text + "}}";
		}
		string text2 = variables.Resolve(text);
		if (string.IsNullOrEmpty(text2) || text2 == text)
		{
			string key = rawVar.Trim('{', '}', ' ');
			if (context.Variables.TryGetValue(key, out object value6) && value6 != null)
			{
				return value6.ToString() ?? "";
			}
		}
		return text2;
	}

	private static string DetectDataType(string val)
	{
		if (string.IsNullOrWhiteSpace(val))
		{
			return "Text";
		}
		if (IsImagePath(val))
		{
			return "Image";
		}
		if (val.Contains('\t') && (val.Contains('\n') || val.Contains('\r')))
		{
			return "Table";
		}
		return "Text";
	}

	private static bool IsImagePath(string path)
	{
		if (string.IsNullOrWhiteSpace(path))
		{
			return false;
		}
		string text = path.Trim().Trim('\'', '"');
		string text2 = Path.GetExtension(text).ToLowerInvariant();
		if (text2 != null)
		{
			int length = text2.Length;
			if (length != 4)
			{
				if (length == 5)
				{
					char c = text2[1];
					if (c != 'j')
					{
						if (c == 'w' && text2 == ".webp")
						{
							goto IL_00fe;
						}
					}
					else if (text2 == ".jpeg")
					{
						goto IL_00fe;
					}
				}
			}
			else
			{
				switch (text2[1])
				{
				case 'p':
					break;
				case 'j':
					goto IL_00a6;
				case 'b':
					goto IL_00b5;
				case 'g':
					goto IL_00c4;
				case 'i':
					goto IL_00d3;
				default:
					goto IL_0102;
				}
				if (text2 == ".png")
				{
					goto IL_00fe;
				}
			}
		}
		goto IL_0102;
		IL_0102:
		bool flag = false;
		goto IL_0104;
		IL_0104:
		if (flag && File.Exists(ResolveImagePath(text)))
		{
			return true;
		}
		if (text.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase))
		{
			return true;
		}
		return false;
		IL_00fe:
		flag = true;
		goto IL_0104;
		IL_00b5:
		if (text2 == ".bmp")
		{
			goto IL_00fe;
		}
		goto IL_0102;
		IL_00c4:
		if (text2 == ".gif")
		{
			goto IL_00fe;
		}
		goto IL_0102;
		IL_00d3:
		if (text2 == ".ico")
		{
			goto IL_00fe;
		}
		goto IL_0102;
		IL_00a6:
		if (text2 == ".jpg")
		{
			goto IL_00fe;
		}
		goto IL_0102;
	}

	private static string ResolveImagePath(string path)
	{
		if (string.IsNullOrWhiteSpace(path))
		{
			return "";
		}
		string text = path.Trim().Trim('\'', '"');
		if (File.Exists(text))
		{
			return Path.GetFullPath(text);
		}
		string baseDirectory = AppDomain.CurrentDomain.BaseDirectory;
		string path2 = Path.Combine(baseDirectory, text);
		if (File.Exists(path2))
		{
			return Path.GetFullPath(path2);
		}
		string path3 = Path.Combine(Directory.GetCurrentDirectory(), text);
		if (File.Exists(path3))
		{
			return Path.GetFullPath(path3);
		}
		string path4 = Path.Combine(baseDirectory, "Outputs", Path.GetFileName(text));
		if (File.Exists(path4))
		{
			return Path.GetFullPath(path4);
		}
		return text;
	}

	private static Bitmap? LoadBitmap(string source)
	{
		string path = ResolveImagePath(source);
		if (File.Exists(path))
		{
			try
			{
				using FileStream stream = File.OpenRead(path);
				return new Bitmap(stream);
			}
			catch
			{
			}
		}
		string text = source.Trim();
		if (text.StartsWith("data:image", StringComparison.OrdinalIgnoreCase))
		{
			int num = text.IndexOf(',');
			if (num >= 0)
			{
				text = text.Substring(num + 1);
			}
		}
		if (text.Length > 100 && !text.Contains(' ') && !text.Contains('\n'))
		{
			try
			{
				using MemoryStream stream2 = new MemoryStream(Convert.FromBase64String(text));
				return new Bitmap(stream2);
			}
			catch
			{
			}
		}
		return null;
	}

	private static MemoryStream? ConvertToDib(Bitmap bmp)
	{
		try
		{
			MemoryStream memoryStream = new MemoryStream();
			bmp.Save(memoryStream, ImageFormat.Bmp);
			byte[] array = memoryStream.ToArray();
			if (array.Length > 14)
			{
				byte[] array2 = new byte[array.Length - 14];
				Array.Copy(array, 14, array2, 0, array2.Length);
				return new MemoryStream(array2);
			}
		}
		catch
		{
		}
		return null;
	}

	private static Bitmap ResizeBitmapIfNeeded(Bitmap src, string resizeMode, int scalePercent, int reqWidth, int reqHeight, bool keepAspect)
	{
		if (resizeMode.Equals("Original", StringComparison.OrdinalIgnoreCase))
		{
			return new Bitmap(src);
		}
		int num = src.Width;
		int num2 = src.Height;
		if (resizeMode.Equals("ScalePercent", StringComparison.OrdinalIgnoreCase))
		{
			if (scalePercent <= 0 || scalePercent == 100)
			{
				return new Bitmap(src);
			}
			num = Math.Max(1, (int)Math.Round((double)src.Width * ((double)scalePercent / 100.0)));
			num2 = Math.Max(1, (int)Math.Round((double)src.Height * ((double)scalePercent / 100.0)));
		}
		else if (resizeMode.Equals("CustomPixels", StringComparison.OrdinalIgnoreCase))
		{
			if (reqWidth > 0 && reqHeight > 0)
			{
				if (keepAspect)
				{
					double val = (double)reqWidth / (double)src.Width;
					double val2 = (double)reqHeight / (double)src.Height;
					double num3 = Math.Min(val, val2);
					num = Math.Max(1, (int)Math.Round((double)src.Width * num3));
					num2 = Math.Max(1, (int)Math.Round((double)src.Height * num3));
				}
				else
				{
					num = reqWidth;
					num2 = reqHeight;
				}
			}
			else if (reqWidth > 0 && reqHeight <= 0)
			{
				num = reqWidth;
				num2 = Math.Max(1, (int)Math.Round((double)src.Height * ((double)reqWidth / (double)src.Width)));
			}
			else
			{
				if (reqHeight <= 0 || reqWidth > 0)
				{
					return new Bitmap(src);
				}
				num2 = reqHeight;
				num = Math.Max(1, (int)Math.Round((double)src.Width * ((double)reqHeight / (double)src.Height)));
			}
		}
		if (num == src.Width && num2 == src.Height)
		{
			return new Bitmap(src);
		}
		Bitmap bitmap = new Bitmap(num, num2, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
		using Graphics graphics = Graphics.FromImage(bitmap);
		graphics.CompositingQuality = CompositingQuality.HighQuality;
		graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
		graphics.SmoothingMode = SmoothingMode.HighQuality;
		graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
		graphics.DrawImage(src, 0, 0, num, num2);
		return bitmap;
	}

	private static bool SetClipboardImage(string imageSource, string resizeMode = "Original", int scalePercent = 100, int reqWidth = 0, int reqHeight = 0, bool keepAspect = true)
	{
		string fullPath = ResolveImagePath(imageSource);
		TaskCompletionSource<bool> tcs = new TaskCompletionSource<bool>();
		Thread thread = new Thread((ThreadStart)delegate
		{
			try
			{
				using Bitmap bitmap = LoadBitmap(imageSource);
				if (bitmap == null)
				{
					tcs.TrySetResult(result: false);
					return;
				}
				using Bitmap bitmap2 = ResizeBitmapIfNeeded(bitmap, resizeMode, scalePercent, reqWidth, reqHeight, keepAspect);
				using MemoryStream imageStream = new MemoryStream();
				bitmap2.Save(imageStream, System.Drawing.Imaging.ImageFormat.Png);
				imageStream.Position = 0;
				BitmapImage image = new BitmapImage();
				image.BeginInit();
				image.CacheOption = BitmapCacheOption.OnLoad;
				image.StreamSource = imageStream;
				image.EndInit();
				image.Freeze();
				DataObject dataObject = new DataObject();
				dataObject.SetData(DataFormats.Bitmap, image);
				using MemoryStream memoryStream = ConvertToDib(bitmap2);
				if (memoryStream != null)
				{
					dataObject.SetData("DeviceIndependentBitmap", memoryStream);
				}
				if (File.Exists(fullPath) && resizeMode.Equals("Original", StringComparison.OrdinalIgnoreCase))
				{
					dataObject.SetData(DataFormats.FileDrop, new[] { fullPath });
				}
				Clipboard.SetDataObject(dataObject, copy: true);
				tcs.TrySetResult(result: true);
			}
			catch
			{
				tcs.TrySetResult(result: false);
			}
		});
		thread.SetApartmentState(ApartmentState.STA);
		thread.IsBackground = true;
		thread.Start();
		thread.Join(3500);
		if (tcs.Task.IsCompletedSuccessfully)
		{
			return tcs.Task.Result;
		}
		return false;
	}

	private static bool SetClipboardTable(string tsvContent)
	{
		string[] array = tsvContent.Split(new string[3] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
		if (array.Length == 0)
		{
			return SetClipboardText(tsvContent);
		}
		List<string> cols = array[0].Split('\t').ToList();
		List<List<string>> list = new List<List<string>>();
		for (int i = 1; i < array.Length; i++)
		{
			List<string> item = (from c in array[i].Split('\t')
				select (c)).ToList();
			list.Add(item);
		}
		string text = BuildCfHtml(cols, list);
		byte[] bytes = Encoding.UTF8.GetBytes(text + "\0");
		byte[] bytes2 = Encoding.Unicode.GetBytes(tsvContent.TrimEnd() + "\0");
		if (!OpenClipboard(IntPtr.Zero))
		{
			return false;
		}
		try
		{
			EmptyClipboard();
			PutHGlobal(RegisterClipboardFormatW("HTML Format"), bytes);
			PutHGlobal(13u, bytes2);
			return true;
		}
		finally
		{
			CloseClipboard();
		}
	}

	private static bool SetClipboardText(string text)
	{
		byte[] bytes = Encoding.Unicode.GetBytes(text + "\0");
		if (!OpenClipboard(IntPtr.Zero))
		{
			return false;
		}
		try
		{
			EmptyClipboard();
			PutHGlobal(13u, bytes);
			return true;
		}
		finally
		{
			CloseClipboard();
		}
	}

	private static void PutHGlobal(uint format, byte[] bytes)
	{
		nint num = GlobalAlloc(2u, (nuint)bytes.Length);
		if (num == IntPtr.Zero)
		{
			return;
		}
		nint num2 = GlobalLock(num);
		if (num2 == IntPtr.Zero)
		{
			GlobalFree(num);
			return;
		}
		Marshal.Copy(bytes, 0, num2, bytes.Length);
		GlobalUnlock(num);
		if (SetClipboardData(format, num) == IntPtr.Zero)
		{
			GlobalFree(num);
		}
	}

	private static string BuildCfHtml(List<string> cols, List<List<string?>> rows)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append("<table border=\"1\" cellspacing=\"0\" cellpadding=\"0\" width=\"100%\" style=\"border-collapse:collapse;table-layout:auto;width:100%;font-family:Calibri,'Segoe UI',Arial,sans-serif;font-size:13px;line-height:1.45;border:1px solid #B8CCE4;\">");
		stringBuilder.Append($"<tr><th colspan=\"{cols.Count}\" " + "style=\"background:#1F497D;color:#FFFFFF;font-weight:bold;text-align:center;padding:10px 14px;font-size:15px;letter-spacing:0.5px;border:1px solid #1F497D;\">Báo cáo tổng hợp danh sách</th></tr>");
		stringBuilder.Append("<tr>");
		foreach (string col in cols)
		{
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder3 = stringBuilder2;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(164, 1, stringBuilder2);
			handler.AppendLiteral("<th style=\"background:#2E75B6;color:#FFFFFF;font-weight:bold;padding:7px 12px;");
			handler.AppendLiteral("line-height:1.45;text-align:center;border:1px solid #B8CCE4;white-space:nowrap;\">");
			handler.AppendFormatted(SecurityElement.Escape(col));
			handler.AppendLiteral("</th>");
			stringBuilder3.Append(ref handler);
		}
		stringBuilder.Append("</tr>");
		for (int i = 0; i < rows.Count; i++)
		{
			string value = ((i % 2 == 1) ? "#F2F5F9" : "#FFFFFF");
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder4 = stringBuilder2;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(24, 1, stringBuilder2);
			handler.AppendLiteral("<tr style=\"background:");
			handler.AppendFormatted(value);
			handler.AppendLiteral("\">");
			stringBuilder4.Append(ref handler);
			string text;
			int num;
			object obj;
			string value2;
			string value3;
			StringBuilder stringBuilder5;
			for (int j = 0; j < cols.Count; value2 = (string)obj, value3 = ((num != 0) ? "white-space:nowrap;" : "word-break:normal;overflow-wrap:break-word;"), stringBuilder2 = stringBuilder, stringBuilder5 = stringBuilder2, handler = new StringBuilder.AppendInterpolatedStringHandler(104, 3, stringBuilder2), handler.AppendLiteral("<td style=\"padding:7px 12px;border:1px solid #D9E1F2;line-height:1.45;"), handler.AppendLiteral("text-align:"), handler.AppendFormatted(value2), handler.AppendLiteral(";"), handler.AppendFormatted(value3), handler.AppendLiteral(";color:#1E293B;\">"), handler.AppendFormatted(SecurityElement.Escape(text)), handler.AppendLiteral("</td>"), stringBuilder5.Append(ref handler), j++)
			{
				text = ((j < rows[i].Count) ? (rows[i][j] ?? "") : "");
				if (text.Length > 12 && !double.TryParse(text, out var _))
				{
					num = (DateTime.TryParse(text, out var _) ? 1 : 0);
					if (num == 0)
					{
						obj = "left";
						continue;
					}
				}
				else
				{
					num = 1;
				}
				obj = "center";
			}
			stringBuilder.Append("</tr>");
		}
		stringBuilder.Append("</table>");
		string text2 = stringBuilder.ToString();
		string text3 = "<!DOCTYPE HTML PUBLIC \"-//W3C//DTD HTML 4.0 Transitional//EN\"><HTML><HEAD></HEAD><BODY><!--StartFragment-->" + text2 + "<!--EndFragment--></BODY></HTML>";
		string format = "Version:0.9\r\nStartHTML:{0:D10}\r\nEndHTML:{1:D10}\r\nStartFragment:{2:D10}\r\nEndFragment:{3:D10}\r\n";
		string s = string.Format(format, 0, 0, 0, 0);
		int byteCount = Encoding.UTF8.GetByteCount(s);
		int num2 = byteCount + Encoding.UTF8.GetByteCount("<!DOCTYPE HTML PUBLIC \"-//W3C//DTD HTML 4.0 Transitional//EN\"><HTML><HEAD></HEAD><BODY><!--StartFragment-->");
		int num3 = num2 + Encoding.UTF8.GetByteCount(text2);
		int num4 = byteCount + Encoding.UTF8.GetByteCount(text3);
		return string.Format(format, byteCount, num4, num2, num3) + text3;
	}

	private async Task ShowPopupAsync(string dataType, string val, string varName, string resizeMode, int scalePercent, int reqWidth, int reqHeight, bool keepAspect, CancellationToken ct)
	{
		TaskCompletionSource<bool> tcs = new TaskCompletionSource<bool>();
		await System.Windows.Application.Current.Dispatcher.InvokeAsync(delegate
		{
			try
			{
				Window window = new Window
				{
					Title = "SetData Preview — " + varName,
					Width = 760.0,
					Height = 500.0,
					WindowStartupLocation = WindowStartupLocation.CenterScreen,
					Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(15, 23, 42)),
					Foreground = System.Windows.Media.Brushes.White,
					Topmost = true
				};
				Grid grid = new Grid
				{
					Margin = new Thickness(16.0)
				};
				grid.RowDefinitions.Add(new RowDefinition
				{
					Height = GridLength.Auto
				});
				grid.RowDefinitions.Add(new RowDefinition
				{
					Height = new GridLength(1.0, GridUnitType.Star)
				});
				TextBlock element = new TextBlock
				{
					Text = $"SetData: {varName} [{dataType}] (Resize: {resizeMode})",
					FontSize = 14.0,
					FontWeight = FontWeights.Bold,
					Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(56, 189, 248)),
					Margin = new Thickness(0.0, 0.0, 0.0, 12.0)
				};
				Grid.SetRow(element, 0);
				grid.Children.Add(element);
				string path = ResolveImagePath(val);
				FrameworkElement element2;
				if (dataType == "Image" && (File.Exists(path) || val.StartsWith("data:image", StringComparison.OrdinalIgnoreCase) || val.Length > 100))
				{
					System.Windows.Controls.Image image = new System.Windows.Controls.Image
					{
						Stretch = Stretch.Uniform
					};
					using Bitmap bitmap = LoadBitmap(val);
					if (bitmap != null)
					{
						using Bitmap bitmap2 = ResizeBitmapIfNeeded(bitmap, resizeMode, scalePercent, reqWidth, reqHeight, keepAspect);
						MemoryStream memoryStream = new MemoryStream();
						bitmap2.Save(memoryStream, ImageFormat.Png);
						memoryStream.Position = 0L;
						BitmapImage bitmapImage = new BitmapImage();
						bitmapImage.BeginInit();
						bitmapImage.StreamSource = memoryStream;
						bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
						bitmapImage.EndInit();
						image.Source = bitmapImage;
					}
					element2 = image;
				}
				else if (dataType == "Table" && val.Contains('\t'))
				{
					DataGrid dataGrid = new DataGrid
					{
						AutoGenerateColumns = true,
						IsReadOnly = true,
						Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(30, 41, 59)),
						Foreground = System.Windows.Media.Brushes.White,
						BorderThickness = new Thickness(0.0)
					};
					DataTable dataTable = new DataTable();
					string[] array = val.Split(new string[3] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
					if (array.Length != 0)
					{
						string[] array2 = array[0].Split('\t');
						foreach (string columnName in array2)
						{
							dataTable.Columns.Add(columnName);
						}
						for (int j = 1; j < array.Length; j++)
						{
							DataRowCollection rows = dataTable.Rows;
							object[] values = array[j].Split('\t');
							rows.Add(values);
						}
					}
					dataGrid.ItemsSource = dataTable.DefaultView;
					element2 = dataGrid;
				}
				else
				{
					element2 = new System.Windows.Controls.TextBox
					{
						Text = val,
						IsReadOnly = true,
						TextWrapping = TextWrapping.Wrap,
						VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
						Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(30, 41, 59)),
						Foreground = System.Windows.Media.Brushes.White,
						FontFamily = new System.Windows.Media.FontFamily("Consolas"),
						FontSize = 12.0
					};
				}
				Grid.SetRow(element2, 1);
				grid.Children.Add(element2);
				window.Content = grid;
				window.Closed += delegate
				{
					tcs.TrySetResult(result: true);
				};
				window.Show();
			}
			catch
			{
				tcs.TrySetResult(result: false);
			}
		});
		await tcs.Task;
	}

	private static string Param(WorkflowStep step, string key, string def)
	{
		if (!step.Parameters.TryGetValue(key, out object value))
		{
			return def;
		}
		return value?.ToString() ?? def;
	}
}
