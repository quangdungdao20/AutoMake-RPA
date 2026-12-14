using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ClosedXML.Excel;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Automation.Helpers;
using ZXing;
using ZXing.Common;
using ZXing.Windows.Compatibility;

namespace AutoMake.Automation.Actions;

public sealed class ReadBarcodeExecutor(IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.ReadBarcode;

	public Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		int num = GetInt(step.Parameters, "x");
		int num2 = GetInt(step.Parameters, "y");
		int num3 = GetInt(step.Parameters, "width");
		int num4 = GetInt(step.Parameters, "height");
		string parameter = GetParameter(step.Parameters, "outputVariable", "barcodeText");
		string parameter2 = GetParameter(step.Parameters, "formatVariable", "barcodeFormat");
		bool flag = GetParameter(step.Parameters, "exportToFile", "false").Equals("true", StringComparison.OrdinalIgnoreCase);
		string text = GetParameter(step.Parameters, "fileFormat", "xlsx").ToLowerInvariant();
		string text2 = variables.Resolve(GetParameter(step.Parameters, "filePath", ""));
		string parameter3 = GetParameter(step.Parameters, "fileVariable", "barcodeFile");
		if (num3 < 1 || num4 < 1)
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Chưa chọn vùng barcode/QR — bấm Select Region trong properties panel"));
		}
		if (flag && string.IsNullOrWhiteSpace(text2))
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Đã bật xuất file nhưng chưa chọn đường dẫn lưu"));
		}
		bool flag2 = flag;
		if (flag2)
		{
			bool flag3 = ((text == "xlsx" || text == "txt") ? true : false);
			flag2 = !flag3;
		}
		if (flag2)
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Định dạng file barcode/QR không hỗ trợ: '" + text + "'"));
		}
		string text3 = Path.Combine(Path.GetTempPath(), "automake_barcode_debug.txt");
		string text4 = Path.Combine(Path.GetTempPath(), "automake_barcode_capture.png");
		try
		{
			ct.ThrowIfCancellationRequested();
			using Bitmap bitmap = ScreenCapture.CaptureRegion(num, num2, num3, num4);
			bitmap.Save(text4, ImageFormat.Png);
			BarcodeReader barcodeReader = new BarcodeReader
			{
				AutoRotate = true,
				Options = new DecodingOptions
				{
					TryHarder = true,
					TryInverted = true
				}
			};
			Result result = barcodeReader.Decode(bitmap);
			if (result == null)
			{
				using Bitmap barcodeBitmap = Enlarge(bitmap);
				result = barcodeReader.Decode(barcodeBitmap);
			}
			if (result == null)
			{
				variables.Set(parameter, "");
				variables.Set(parameter2, "");
				variables.Set("barcodeError", "Không tìm thấy barcode hoặc QR code trong vùng đã chọn");
				File.WriteAllLines(text3, new string[4]
				{
					$"[{DateTime.Now:HH:mm:ss}] Barcode/QR scan",
					$"  region  : X={num} Y={num2} W={num3} H={num4}",
					"  capture : " + text4,
					"  result  : not found"
				});
				return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Không đọc được barcode/QR trong vùng đã chọn\n→ Xem ảnh: " + text4));
			}
			string text5 = result.BarcodeFormat.ToString();
			variables.Set(parameter, result.Text);
			variables.Set(parameter2, text5);
			variables.Set("barcodeError", "");
			string text6 = null;
			if (flag)
			{
				text6 = SaveBarcodeFile(text2, text, text5, result.Text);
				variables.Set(parameter3, text6);
				variables.Set("barcodeFile", text6);
			}
			File.WriteAllLines(text3, new string[6]
			{
				$"[{DateTime.Now:HH:mm:ss}] Barcode/QR scan",
				$"  region  : X={num} Y={num2} W={num3} H={num4}",
				"  capture : " + text4,
				"  format  : " + text5,
				"  result  : " + result.Text,
				"  file    : " + (text6 ?? "(không xuất)")
			});
			StepResult stepResult = StepResult.Ok(step.Id, step.Name, stopwatch.Elapsed);
			stepResult.Outputs["message"] = ((text6 == null) ? (text5 + ": " + result.Text) : $"{text5}: {result.Text}\n→ {text6}");
			stepResult.Outputs[parameter] = result.Text;
			stepResult.Outputs[parameter2] = text5;
			if (text6 != null)
			{
				stepResult.Outputs[parameter3] = text6;
			}
			return Task.FromResult(stepResult);
		}
		catch (Exception ex)
		{
			variables.Set(parameter, "");
			variables.Set(parameter2, "");
			variables.Set("barcodeError", ex.Message);
			File.WriteAllLines(text3, new string[3]
			{
				$"[{DateTime.Now:HH:mm:ss}] Barcode/QR scan",
				$"  region  : X={num} Y={num2} W={num3} H={num4}",
				"  ERROR   : " + ex.Message
			});
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Barcode/QR lỗi: " + ex.Message + "\n→ Xem chi tiết: " + text3));
		}
	}

	private static Bitmap Enlarge(Bitmap source)
	{
		Bitmap bitmap = new Bitmap(source.Width * 3, source.Height * 3);
		using Graphics graphics = Graphics.FromImage(bitmap);
		graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
		graphics.PixelOffsetMode = PixelOffsetMode.Half;
		graphics.DrawImage(source, 0, 0, bitmap.Width, bitmap.Height);
		return bitmap;
	}

	private static string SaveBarcodeFile(string configuredPath, string format, string barcodeFormat, string text)
	{
		string extension = ((format == "xlsx") ? ".xlsx" : ".txt");
		string fullPath = Path.GetFullPath(Path.ChangeExtension(configuredPath, extension));
		Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
		if (format == "xlsx")
		{
			using XLWorkbook xLWorkbook = new XLWorkbook();
			IXLWorksheet iXLWorksheet = xLWorkbook.Worksheets.Add("Barcode");
			iXLWorksheet.Cell(1, 1).Value = "Format";
			iXLWorksheet.Cell(1, 2).Value = "Content";
			iXLWorksheet.Range(1, 1, 1, 2).Style.Font.Bold = true;
			iXLWorksheet.Cell(2, 1).Value = barcodeFormat;
			iXLWorksheet.Cell(2, 2).Value = text;
			iXLWorksheet.Columns().AdjustToContents();
			xLWorkbook.SaveAs(fullPath);
		}
		else
		{
			File.WriteAllText(fullPath, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
		}
		return fullPath;
	}

	private static int GetInt(Dictionary<string, object?> parameters, string key)
	{
		if (!parameters.TryGetValue(key, out object value) || !int.TryParse(value?.ToString(), out var result))
		{
			return 0;
		}
		return result;
	}

	private static string GetParameter(Dictionary<string, object?> parameters, string key, string defaultValue)
	{
		if (!parameters.TryGetValue(key, out object value) || string.IsNullOrWhiteSpace(value?.ToString()))
		{
			return defaultValue;
		}
		return value.ToString();
	}
}
