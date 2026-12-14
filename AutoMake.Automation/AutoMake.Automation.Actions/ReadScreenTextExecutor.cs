using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using ClosedXML.Excel;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Automation.Detection;
using AutoMake.Automation.Helpers;
using AutoMake.Core.Engine;
using Tesseract;

namespace AutoMake.Automation.Actions;

public class ReadScreenTextExecutor(IVariableService variables) : IStepExecutor
{
	private static readonly string _appDir = Path.GetDirectoryName(Environment.ProcessPath ?? "") ?? AppContext.BaseDirectory;

	public StepType SupportedType => StepType.ReadScreenText;

	public Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		if (((!step.Parameters.TryGetValue("captureMode", out object value)) ? "Region" : (value?.ToString() ?? "Region")).Equals("MultiData", StringComparison.OrdinalIgnoreCase))
		{
			return Task.FromResult(ExecuteMultiData(step, context, stopwatch, ct));
		}
		int num = GetInt(step.Parameters, "x", 0);
		int num2 = GetInt(step.Parameters, "y", 0);
		int num3 = GetInt(step.Parameters, "width", 0);
		int num4 = GetInt(step.Parameters, "height", 0);
		string text = MultiDataItem.CleanPrefix(step.Name);
		object value2;
		string text2 = ((!step.Parameters.TryGetValue("lang", out value2)) ? "Auto" : (value2?.ToString() ?? "Auto"));
		object value3;
		string text3 = ((!step.Parameters.TryGetValue("ocrEngine", out value3)) ? "Auto" : (value3?.ToString() ?? "Auto"));
		object value4;
		string obj = ((!step.Parameters.TryGetValue("resultType", out value4)) ? "Text" : (value4?.ToString() ?? "Text"));
		object value5;
		string text4 = ((!step.Parameters.TryGetValue("captureMethod", out value5)) ? "OCR" : (value5?.ToString() ?? "OCR"));
		bool flag = text4.Equals("ClipboardTable", StringComparison.OrdinalIgnoreCase) || text4.Equals("Clipboard Table", StringComparison.OrdinalIgnoreCase);
		bool flag2 = obj.Equals("Image", StringComparison.OrdinalIgnoreCase);
		object value6;
		bool flag3 = obj.Equals("Table", StringComparison.OrdinalIgnoreCase) || (step.Parameters.TryGetValue("tableOutput", out value6) && value6?.ToString() == "true");
		string text5 = (flag3 ? (text + "_Table1") : (flag2 ? (text + "_Image1") : (text + "_Data1")));
		string text7;
		if (step.Parameters.TryGetValue("outputVariable", out object value7))
		{
			string text6 = value7?.ToString();
			if (text6 != null && text6.Length > 0 && !text6.Equals("ocrText", StringComparison.OrdinalIgnoreCase))
			{
				text7 = text6;
				goto IL_0262;
			}
		}
		text7 = text5;
		goto IL_0262;
		IL_0262:
		string text8 = text7;
		object value8;
		bool flag4 = step.Parameters.TryGetValue("exportToFile", out value8) && value8 != null && value8.ToString()?.Equals("true", StringComparison.OrdinalIgnoreCase) == true;
		string text9 = ((!step.Parameters.TryGetValue("fileFormat", out object value9)) ? "xlsx" : (value9?.ToString()?.ToLowerInvariant() ?? "xlsx"));
		text9 = (flag2 ? "png" : ((text9 == "png") ? "xlsx" : text9));
		object value10;
		string text10 = variables.Resolve((!step.Parameters.TryGetValue("filePath", out value10)) ? "" : (value10?.ToString() ?? ""));
		object obj2;
		if (step.Parameters.TryGetValue("fileVariable", out object value11))
		{
			string text11 = value11?.ToString();
			if (text11 != null && text11.Length > 0)
			{
				obj2 = text11;
				goto IL_0392;
			}
		}
		obj2 = "ocrFile";
		goto IL_0392;
		IL_0392:
		string text12 = (string)obj2;
		object value12;
		string nameMode = ((!step.Parameters.TryGetValue("fileNameMode", out value12)) ? "Auto" : (value12?.ToString() ?? "Auto"));
		object value13;
		string fileName = variables.Resolve((!step.Parameters.TryGetValue("fileName", out value13)) ? "" : (value13?.ToString() ?? ""));
		string configuredPath = BuildOutputTarget(text10, nameMode, fileName, "ocr");
		if (flag4 && string.IsNullOrWhiteSpace(text10))
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Export is enabled but no output folder was selected."));
		}
		if (flag && !flag3)
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Clipboard Table chỉ dùng với Capture Result = Table."));
		}
		if (flag && flag4 && text9 != "xlsx")
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Clipboard Table only supports XLSX output."));
		}
		if ((num3 < 1 || num4 < 1) && !flag)
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, "No capture region selected. Use Select Region or Teach Element."));
		}
		if (flag)
		{
			int? focusX = ((num3 > 1 && num4 > 1) ? new int?(num + num3 / 2) : ((int?)null));
			int? focusY = ((num3 > 1 && num4 > 1) ? new int?(num2 + num4 / 2) : ((int?)null));
			int? optionalInt = GetOptionalInt(step.Parameters, "clipboardStartX");
			int? optionalInt2 = GetOptionalInt(step.Parameters, "clipboardStartY");
			int? optionalInt3 = GetOptionalInt(step.Parameters, "clipboardEndX");
			int? optionalInt4 = GetOptionalInt(step.Parameters, "clipboardEndY");
			bool selectionIncludesHeader = GetBool(step.Parameters, "clipboardSelectionIncludesHeader", def: false);
			return Task.FromResult(ExecuteClipboardTable(step, context, focusX, focusY, num, num2, num3, num4, optionalInt, optionalInt2, optionalInt3, optionalInt4, selectionIncludesHeader, flag4, configuredPath, text9, text8, text12, GetBool(step.Parameters, "clipboardClickTarget", def: true), GetBool(step.Parameters, "clipboardSelectAll", def: true), stopwatch, ct));
		}
		if (flag2 && !flag4)
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Image output requires Export result to file with a PNG output folder."));
		}
		bool flag5 = flag4;
		if (flag5)
		{
			bool flag6 = flag2 && text9 != "png";
			if (!flag6)
			{
				bool flag7 = !flag2;
				if (flag7)
				{
					bool flag8 = ((text9 == "xlsx" || text9 == "txt") ? true : false);
					flag7 = !flag8;
				}
				flag6 = flag7;
			}
			flag5 = flag6;
		}
		if (flag5)
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, flag2 ? "Image output must use PNG format." : ("GetData file format is not supported: '" + text9 + "'")));
		}
		string text13 = Path.Combine(Path.GetTempPath(), "automake_ocr_debug.txt");
		List<string> list = new List<string>
		{
			$"[{DateTime.Now:HH:mm:ss}] OCR bắt đầu",
			"  engine   : " + text3,
			"  lang     : " + text2,
			$"  region   : X={num} Y={num2} W={num3} H={num4}"
		};
		string value14 = string.Empty;
		try
		{
			using Bitmap bitmap = ScreenCapture.CaptureRegion(num, num2, num3, num4);
			if (flag2)
			{
				string text14 = SaveImageFile(configuredPath, bitmap);
				variables.Set(text8, text14);
				variables.Set(text12, text14);
				variables.Set("ocrFile", text14);
				StepResult stepResult = StepResult.Ok(step.Id, step.Name, stopwatch.Elapsed);
				stepResult.Outputs["message"] = "Image saved: " + text14;
				stepResult.Outputs[text8] = text14;
				stepResult.Outputs[text12] = text14;
				return Task.FromResult(stepResult);
			}
			string text15 = Path.Combine(Path.GetTempPath(), "automake_ocr_capture.png");
			bitmap.Save(text15, System.Drawing.Imaging.ImageFormat.Png);
			list.Add("  capture  : " + text15);
			list.Add($"  captureSize: {bitmap.Width}x{bitmap.Height}");
			using Bitmap bitmap2 = AddOcrPadding(bitmap, 12);
			list.Add($"  ocrSourceSize: {bitmap2.Width}x{bitmap2.Height}");
			using Bitmap bitmap3 = Preprocess(bitmap2);
			list.Add($"  processedSize: {bitmap3.Width}x{bitmap3.Height}");
			string text16 = "";
			float num5 = 0f;
			bool flag9 = false;
			OcrTableLayout ocrTableLayout = null;
			if (!text3.Equals("Tesseract", StringComparison.OrdinalIgnoreCase))
			{
				try
				{
					WindowsOcrReader.OcrOutput ocrOutput = WindowsOcrReader.Read(WindowsOcrReader.FitsLimit(bitmap3) ? bitmap3 : bitmap2, text2);
					if (ocrOutput != null)
					{
						flag9 = true;
						if (flag3)
						{
							ocrTableLayout = OcrTableParser.Build(ocrOutput.Words, list);
							text16 = ocrTableLayout.ToTsv();
						}
						else
						{
							text16 = ocrOutput.Text;
						}
						num5 = 1f;
						list.Add("  engine   : Windows OCR OK");
					}
					else
					{
						list.Add("  engine   : Windows OCR thiếu language pack '" + text2 + "' → fallback Tesseract");
					}
				}
				catch (Exception ex)
				{
					list.Add("  engine   : Windows OCR lỗi (" + ex.Message + ") → fallback Tesseract");
				}
			}
			if (!flag9)
			{
				string text17 = FindTessData();
				if (text17 == null)
				{
					return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Không tìm thấy tessdata. Kiểm tra thư mục tessdata/ cạnh file .exe"));
				}
				list.Add("  tessdata : " + text17);
				using MemoryStream memoryStream = new MemoryStream();
				bitmap3.Save(memoryStream, System.Drawing.Imaging.ImageFormat.Png);
				list.Add("  engine   : khởi tạo TesseractEngine...");
				try
				{
					object obj3 = (typeof(TesseractEngine).Assembly.GetType("InteropDotNet.LibraryLoader")?.GetProperty("Instance", BindingFlags.Static | BindingFlags.Public))?.GetValue(null);
					obj3?.GetType().GetProperty("CustomSearchPath")?.SetValue(obj3, _appDir);
				}
				catch
				{
				}
				using TesseractEngine tesseractEngine = new TesseractEngine(text17, text2.Equals("Auto", StringComparison.OrdinalIgnoreCase) ? "vie+eng" : text2, EngineMode.LstmOnly);
				tesseractEngine.SetVariable("user_defined_dpi", "96");
				list.Add("  OCR      : đang xử lý...");
				using Pix image = Pix.LoadFromMemory(memoryStream.ToArray());
				using Page page = tesseractEngine.Process(image);
				num5 = page.GetMeanConfidence();
				if (flag3)
				{
					ocrTableLayout = ExtractTableLayout(page, list);
					text16 = ocrTableLayout.ToTsv();
				}
				else
				{
					text16 = page.GetText()?.Trim() ?? "";
				}
			}
			value14 = text16;
			list.Add($"  tableMode: {flag3}");
			list.Add("  result   : \"" + text16 + "\"");
			list.Add($"  confidence: {num5:P0}");
			variables.Set(text8, text16);
			variables.Set("ocrConfidence", num5);
			variables.Set("ocrError", "");
			string text18 = null;
			if (flag4)
			{
				text18 = SaveOcrFile(configuredPath, text9, text16, flag3, ocrTableLayout);
				variables.Set(text12, text18);
				variables.Set("ocrFile", text18);
				list.Add("  file     : " + text18);
			}
			File.WriteAllLines(text13, list);
			StepResult stepResult2 = StepResult.Ok(step.Id, step.Name, stopwatch.Elapsed);
			if (flag3)
			{
				(List<string>, List<IReadOnlyList<string>>) tuple = BuildLogTablePreview(text16, ocrTableLayout);
				stepResult2.Outputs["logTableColumns"] = tuple.Item1;
				stepResult2.Outputs["logTableRows"] = tuple.Item2;
				string text19 = $"Table captured: {tuple.Item2.Count} row(s) x {tuple.Item1.Count} column(s)";
				stepResult2.Outputs["message"] = ((text18 == null) ? text19 : (text19 + Environment.NewLine + "-> " + text18));
			}
			else
			{
				string text20 = (string.IsNullOrWhiteSpace(text16) ? "(No text detected)" : text16);
				stepResult2.Outputs["message"] = ((text18 == null) ? text20 : (text20 + Environment.NewLine + "-> " + text18));
			}
			stepResult2.Outputs[text8] = text16;
			stepResult2.Outputs["ocrConfidence"] = num5;
			if (text18 != null)
			{
				stepResult2.Outputs[text12] = text18;
			}
			if (flag3)
			{
				step.Parameters["_lastValue_GetData_Table"] = text16;
				step.Parameters["_lastValue_" + text + "_Table"] = text16;
				VariableService.RecordLastRunVariable("GetData_Table", text16);
				VariableService.RecordLastRunVariable(text + "_Table", text16);
			}
			else
			{
				step.Parameters["_lastValue_GetData_Text"] = text16;
				step.Parameters["_lastValue_" + text + "_Text"] = text16;
				VariableService.RecordLastRunVariable("GetData_Text", text16);
				VariableService.RecordLastRunVariable(text + "_Text", text16);
			}
			if (!string.IsNullOrWhiteSpace(text8))
			{
				step.Parameters["_lastValue_" + text8] = text16;
				VariableService.RecordLastRunVariable(text8, text16);
			}
			return Task.FromResult(stepResult2);
		}
		catch (Exception ex2)
		{
			string message = ex2.Message;
			list.Add("  LỖI     : " + message);
			if (ex2.InnerException != null)
			{
				list.Add("  Inner   : " + ex2.InnerException.Message);
			}
			File.WriteAllLines(text13, list);
			variables.Set(text8, value14);
			variables.Set("ocrError", message);
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, "OCR lỗi: " + message + "\n→ Xem chi tiết: " + text13));
		}
	}

	private StepResult ExecuteClipboardTable(WorkflowStep step, JobContext context, int? focusX, int? focusY, int regionX, int regionY, int regionWidth, int regionHeight, int? selectionStartX, int? selectionStartY, int? selectionEndX, int? selectionEndY, bool selectionIncludesHeader, bool exportToFile, string configuredPath, string fileFormat, string outputVar, string fileVariable, bool clickTarget, bool selectAll, Stopwatch sw, CancellationToken ct)
	{
		try
		{
			int x = ((selectionStartX.HasValue && selectionEndX.HasValue) ? Math.Min(selectionStartX.Value, selectionEndX.Value) : regionX);
			int y = ((selectionStartY.HasValue && selectionEndY.HasValue) ? Math.Min(selectionStartY.Value, selectionEndY.Value) : regionY);
			int width = ((selectionStartX.HasValue && selectionEndX.HasValue) ? Math.Max(2, Math.Abs(selectionEndX.Value - selectionStartX.Value) + 1) : regionWidth);
			int height = ((selectionStartY.HasValue && selectionEndY.HasValue) ? Math.Max(2, Math.Abs(selectionEndY.Value - selectionStartY.Value) + 1) : regionHeight);
			UiaGridTableReadResult uiaGridTableReadResult = UiaGridTableReader.Read(x, y, width, height);
			string value = "UIAutomation";
			string value2 = "UIAutomation";
			List<string> columns;
			List<List<string>> list;
			OcrTableLayout ocrTableLayout;
			if (uiaGridTableReadResult.IsSuccess)
			{
				columns = uiaGridTableReadResult.Columns.ToList();
				list = uiaGridTableReadResult.Rows.Select((IReadOnlyList<string> row) => row.Select((string result) => result).ToList()).ToList();
				ocrTableLayout = BuildTableLayout(columns, list);
			}
			else
			{
				ClipboardTableResult clipboardTableResult = ClipboardTableReader.Capture(focusX, focusY, regionX, regionY, regionWidth, regionHeight, selectionStartX, selectionStartY, selectionEndX, selectionEndY, selectionIncludesHeader, clickTarget, selectAll, ct);
				if (!clipboardTableResult.IsSuccess || clipboardTableResult.Layout == null)
				{
					string text = clipboardTableResult.Error ?? "Unable to read Grid data through UI Automation or Clipboard.";
					variables.Set(outputVar, "");
					variables.Set("ocrError", text);
					return StepResult.Fail(step.Id, step.Name, text);
				}
				OcrTableLayout layout = clipboardTableResult.Layout;
				IReadOnlyList<string> readOnlyList = UiaGridHeaderReader.ReadHeaders(regionX, regionY, regionWidth, regionHeight, layout.ColumnCount);
				bool flag = readOnlyList.Count >= 2;
				ocrTableLayout = (flag ? layout.WithHeader(readOnlyList) : layout);
				columns = (flag ? readOnlyList.Select((string header, int index) => string.IsNullOrWhiteSpace(header) ? $"Column {index + 1}" : header).ToList() : (from index in Enumerable.Range(1, ocrTableLayout.ColumnCount)
					select $"Column {index}").ToList());
				list = (flag ? ocrTableLayout.ToRows().Skip(1).ToList() : ocrTableLayout.ToRows());
				value = "Clipboard (" + clipboardTableResult.Source + ")";
				value2 = (flag ? "UIAutomation" : "");
			}
			string text2 = ocrTableLayout.ToTsv();
			variables.SetTableData("Grid Table", columns, list);
			variables.Set(outputVar, text2);
			variables.Set("ocrConfidence", 1f);
			variables.Set("ocrError", "");
			string text3 = null;
			if (exportToFile)
			{
				text3 = SaveOcrFile(configuredPath, fileFormat, text2, tableOutput: true, ocrTableLayout);
				variables.Set(fileVariable, text3);
				variables.Set("ocrFile", text3);
			}
			StepResult stepResult = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
			List<IReadOnlyList<string>> list2 = ((IEnumerable<List<string>>)list).Select((Func<List<string>, IReadOnlyList<string>>)((List<string> row) => (from index in Enumerable.Range(0, columns.Count)
				select (index >= row.Count) ? string.Empty : (row[index] ?? string.Empty)).ToList())).ToList();
			string text4 = $"Grid table captured via {value}: {list2.Count} row(s) x {columns.Count} column(s)";
			stepResult.Outputs["message"] = ((text3 == null) ? text4 : (text4 + Environment.NewLine + "-> " + text3));
			stepResult.Outputs["logTableColumns"] = columns;
			stepResult.Outputs["logTableRows"] = list2;
			stepResult.Outputs[outputVar] = text2;
			stepResult.Outputs["captureMethod"] = value;
			stepResult.Outputs["headerSource"] = value2;
			stepResult.Outputs["tableRows"] = list.Count;
			stepResult.Outputs["tableColumns"] = ocrTableLayout.ColumnCount;
			if (text3 != null)
			{
				stepResult.Outputs[fileVariable] = text3;
			}
			return stepResult;
		}
		catch (Exception ex)
		{
			variables.Set(outputVar, "");
			variables.Set("ocrError", ex.Message);
			return StepResult.Fail(step.Id, step.Name, "Grid Table error: " + ex.Message, ex);
		}
	}

	private StepResult ExecuteMultiData(WorkflowStep step, JobContext context, Stopwatch sw, CancellationToken ct)
	{
		object value;
		string json = ((!step.Parameters.TryGetValue("multiDataItems", out value)) ? "[]" : (value?.ToString() ?? "[]"));
		List<MultiDataItem> list = null;
		try
		{
			list = JsonSerializer.Deserialize<List<MultiDataItem>>(json, new JsonSerializerOptions
			{
				PropertyNameCaseInsensitive = true
			});
		}
		catch
		{
		}
		if (list == null || list.Count == 0)
		{
			return StepResult.Fail(step.Id, step.Name, "MultiData action contains no items to read.");
		}
		object obj2;
		if (step.Parameters.TryGetValue("outputVariable", out object value2))
		{
			string text = value2?.ToString();
			if (text != null && text.Length > 0)
			{
				obj2 = text;
				goto IL_00a9;
			}
		}
		obj2 = "multiDataResult";
		goto IL_00a9;
		IL_00a9:
		string text2 = (string)obj2;
		object value3;
		string lang = ((!step.Parameters.TryGetValue("lang", out value3)) ? "Auto" : (value3?.ToString() ?? "Auto"));
		object value4;
		bool flag = ((!step.Parameters.TryGetValue("resultType", out value4)) ? "Text" : (value4?.ToString() ?? "Text")).Equals("Image", StringComparison.OrdinalIgnoreCase);
		object value5;
		bool flag2 = step.Parameters.TryGetValue("exportToFile", out value5) && value5 != null && value5.ToString()?.Equals("true", StringComparison.OrdinalIgnoreCase) == true;
		object value6;
		bool flag3 = flag || (step.Parameters.TryGetValue("saveImages", out value6) && value6 != null && value6.ToString()?.Equals("true", StringComparison.OrdinalIgnoreCase) == true);
		object value7;
		string text3 = variables.Resolve((!step.Parameters.TryGetValue("filePath", out value7)) ? "" : (value7?.ToString() ?? ""));
		if (string.IsNullOrWhiteSpace(text3) && (flag || flag3))
		{
			text3 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "AutoMake", "CapturedImages");
		}
		if (!string.IsNullOrWhiteSpace(text3) && (flag || flag3))
		{
			try
			{
				Directory.CreateDirectory(text3);
			}
			catch
			{
			}
		}
		Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		for (int i = 0; i < list.Count; i++)
		{
			MultiDataItem multiDataItem = list[i];
			if (ct.IsCancellationRequested)
			{
				break;
			}
			string text4 = "";
			string text5 = "";
			if (multiDataItem.Width > 2 && multiDataItem.Height > 2)
			{
				try
				{
					using Bitmap bitmap = ScreenCapture.CaptureRegion(multiDataItem.X, multiDataItem.Y, multiDataItem.Width, multiDataItem.Height);
					if (bitmap != null)
					{
						if (flag || flag3 || multiDataItem.ConvertImage)
						{
							string value8 = string.Join("_", ((!string.IsNullOrWhiteSpace(multiDataItem.Name)) ? multiDataItem.Name : multiDataItem.Id).Split(Path.GetInvalidFileNameChars()));
							text5 = Path.Combine(text3, $"{value8}_{DateTime.Now:yyyyMMdd_HHmmssfff}.png");
							bitmap.Save(text5, System.Drawing.Imaging.ImageFormat.Png);
							context.Variables[multiDataItem.OutputVariable + "_image"] = text5;
						}
						if (multiDataItem.ConvertDataTable)
						{
							UiaGridTableReadResult uiaGridTableReadResult = UiaGridTableReader.Read(multiDataItem.X, multiDataItem.Y, multiDataItem.Width, multiDataItem.Height);
							if (uiaGridTableReadResult.IsSuccess && uiaGridTableReadResult.Rows.Count > 0)
							{
								List<string> columns = uiaGridTableReadResult.Columns.ToList();
								List<List<string>> list2 = uiaGridTableReadResult.Rows.Select((IReadOnlyList<string> row) => row.Select((string result) => result).ToList()).ToList();
								string text6 = BuildTableLayout(columns, list2).ToTsv();
								text4 = text6;
								context.Variables[multiDataItem.OutputVariable + "_table"] = text6;
								context.Variables[multiDataItem.OutputVariable + "_rows"] = list2;
								variables.SetTableData(multiDataItem.Name, columns, list2);
								if (multiDataItem.ConvertText)
								{
									context.Variables[multiDataItem.OutputVariable + "_text"] = text6;
								}
							}
							else
							{
								var (text7, ocrTableLayout, _) = RecognizeContent(bitmap, parseTable: true, lang);
								if (ocrTableLayout != null && ocrTableLayout.Rows.Count > 0)
								{
									string text8 = ocrTableLayout.ToTsv();
									text4 = text8;
									context.Variables[multiDataItem.OutputVariable + "_table"] = text8;
									context.Variables[multiDataItem.OutputVariable + "_rows"] = ocrTableLayout.ToRows();
									if (multiDataItem.ConvertText)
									{
										context.Variables[multiDataItem.OutputVariable + "_text"] = ((!string.IsNullOrWhiteSpace(text7)) ? text7 : text8);
									}
								}
								else if (!string.IsNullOrWhiteSpace(text7))
								{
									text4 = text7;
									context.Variables[multiDataItem.OutputVariable + "_table"] = text7;
									if (multiDataItem.ConvertText)
									{
										context.Variables[multiDataItem.OutputVariable + "_text"] = text7;
									}
								}
							}
						}
						else if (flag || (multiDataItem.ConvertImage && !multiDataItem.ConvertText))
						{
							text4 = text5;
						}
						else
						{
							if (multiDataItem.SourceType == "Element")
							{
								try
								{
									AutomationElement automationElement = UiaTreeSearch.FindDeepest(new System.Windows.Point((double)multiDataItem.X + ((multiDataItem.Width > 0) ? ((double)multiDataItem.Width / 2.0) : 5.0), (double)multiDataItem.Y + ((multiDataItem.Height > 0) ? ((double)multiDataItem.Height / 2.0) : 5.0)));
									if (automationElement != null)
									{
										string elementTextOrValue = UiaTreeSearch.GetElementTextOrValue(automationElement);
										if (!string.IsNullOrWhiteSpace(elementTextOrValue))
										{
											text4 = elementTextOrValue;
											context.Variables[multiDataItem.OutputVariable + "_text"] = text4;
										}
									}
								}
								catch
								{
								}
							}
							if (string.IsNullOrWhiteSpace(text4))
							{
								string item = RecognizeContent(bitmap, parseTable: false, lang).Text;
								if (!string.IsNullOrWhiteSpace(item))
								{
									text4 = item;
									context.Variables[multiDataItem.OutputVariable + "_text"] = text4;
								}
							}
						}
						if (multiDataItem.ConvertImage)
						{
							try
							{
								string text9 = ((!string.IsNullOrWhiteSpace(multiDataItem.PathImage)) ? multiDataItem.PathImage.Trim() : ((!string.IsNullOrWhiteSpace(multiDataItem.PathFile)) ? multiDataItem.PathFile.Trim() : ""));
								if (!string.IsNullOrWhiteSpace(text9))
								{
									if (!Path.IsPathRooted(text9))
									{
										text9 = Path.Combine((!string.IsNullOrWhiteSpace(text3)) ? text3 : AppDomain.CurrentDomain.BaseDirectory, text9);
									}
									string directoryName = Path.GetDirectoryName(text9);
									if (!string.IsNullOrWhiteSpace(directoryName))
									{
										Directory.CreateDirectory(directoryName);
									}
									string text10 = Path.GetExtension(text9).ToLowerInvariant();
									string text11 = Path.Combine(directoryName ?? "", Path.GetFileNameWithoutExtension(text9));
									bool flag4;
									switch (text10)
									{
									case ".png":
									case ".jpg":
									case ".jpeg":
									case ".bmp":
										flag4 = true;
										break;
									default:
										flag4 = false;
										break;
									}
									string text12 = (flag4 ? text9 : (text11 + ".png"));
									bitmap.Save(text12, System.Drawing.Imaging.ImageFormat.Png);
									text5 = text12;
									context.Variables[multiDataItem.OutputVariable + "_image"] = text12;
									context.Variables[multiDataItem.OutputVariable + "_image_path"] = text12;
								}
							}
							catch
							{
							}
						}
					}
				}
				catch
				{
				}
			}
			int num = i + 1;
			string text13 = MultiDataItem.CleanPrefix(step.Name);
			multiDataItem.EnsureCardIdentity(text13, list, num);
			string text14 = ((!string.IsNullOrWhiteSpace(multiDataItem.CardId)) ? multiDataItem.CardId : $"Data{num}");
			string text15 = text13 + "_" + text14;
			string text16 = ((!string.IsNullOrWhiteSpace(multiDataItem.Name)) ? multiDataItem.Name : multiDataItem.Id);
			string text17 = ((!string.IsNullOrWhiteSpace(multiDataItem.OutputVariable)) ? multiDataItem.OutputVariable : text15);
			if (multiDataItem.ConvertImage)
			{
				object value10;
				string value9 = ((!context.Variables.TryGetValue(multiDataItem.OutputVariable + "_image", out value10)) ? text5 : value10?.ToString());
				if (!string.IsNullOrEmpty(value9))
				{
					variables.Set($"Image_Data{num}", value9);
					context.Variables[$"Image_Data{num}"] = value9;
					variables.Set($"Image_Data{num}_path", value9);
					context.Variables[$"Image_Data{num}_path"] = value9;
					if (num == 1)
					{
						variables.Set("Image_Data", value9);
						context.Variables["Image_Data"] = value9;
						variables.Set("Image_Data_path", value9);
						context.Variables["Image_Data_path"] = value9;
					}
					variables.Set(text17 + "_Image", value9);
					context.Variables[text17 + "_Image"] = value9;
					variables.Set(text15 + "_Image", value9);
					context.Variables[text15 + "_Image"] = value9;
					variables.Set("Image_" + text17, value9);
					context.Variables["Image_" + text17] = value9;
					variables.Set(text17 + "_image", value9);
					context.Variables[text17 + "_image"] = value9;
					string imageVariableName = multiDataItem.GetImageVariableName(text13);
					variables.Set(imageVariableName, value9);
					context.Variables[imageVariableName] = value9;
					variables.Set(text13 + "_Image", value9);
					context.Variables[text13 + "_Image"] = value9;
					step.Parameters["_lastValue_" + imageVariableName] = value9;
					step.Parameters["_lastValue_" + text13 + "_Image"] = value9;
					VariableService.RecordLastRunVariable(imageVariableName, value9);
					VariableService.RecordLastRunVariable(text13 + "_Image", value9);
					if (string.Equals(text13, "GetData", StringComparison.OrdinalIgnoreCase))
					{
						variables.Set("GetData_Image", value9);
						context.Variables["GetData_Image"] = value9;
						step.Parameters["_lastValue_GetData_Image"] = value9;
						VariableService.RecordLastRunVariable("GetData_Image", value9);
					}
					dictionary[text16 + "_Image"] = value9;
					dictionary[text15 + "_Image"] = value9;
					dictionary[imageVariableName] = value9;
				}
			}
			if (multiDataItem.ConvertDataTable)
			{
				object value11;
				string text18 = ((!context.Variables.TryGetValue(multiDataItem.OutputVariable + "_table", out value11)) ? text4 : value11?.ToString());
				if (!string.IsNullOrEmpty(text18))
				{
					string text19 = ((!string.IsNullOrWhiteSpace(multiDataItem.PathTable)) ? multiDataItem.PathTable.Trim() : ((!string.IsNullOrWhiteSpace(multiDataItem.PathFile)) ? multiDataItem.PathFile.Trim() : ""));
					if (!string.IsNullOrWhiteSpace(text19))
					{
						try
						{
							if (!Path.IsPathRooted(text19))
							{
								text19 = Path.Combine((!string.IsNullOrWhiteSpace(text3)) ? text3 : AppDomain.CurrentDomain.BaseDirectory, text19);
							}
							string directoryName2 = Path.GetDirectoryName(text19);
							if (!string.IsNullOrWhiteSpace(directoryName2))
							{
								Directory.CreateDirectory(directoryName2);
							}
							string text20 = Path.GetExtension(text19).ToLowerInvariant();
							string text21 = Path.Combine(directoryName2 ?? "", Path.GetFileNameWithoutExtension(text19));
							bool flag4;
							switch (text20)
							{
							case ".tsv":
							case ".csv":
							case ".xlsx":
							case ".txt":
								flag4 = true;
								break;
							default:
								flag4 = false;
								break;
							}
							string text22 = (flag4 ? text19 : (text21 + ".tsv"));
							File.WriteAllText(text22, text18);
							context.Variables[multiDataItem.OutputVariable + "_table_path"] = text22;
							context.Variables[$"DataTable_Data{num}_path"] = text22;
							if (num == 1)
							{
								context.Variables["DataTable_Data_path"] = text22;
							}
						}
						catch
						{
						}
					}
					variables.Set($"DataTable_Data{num}", text18);
					context.Variables[$"DataTable_Data{num}"] = text18;
					if (num == 1)
					{
						variables.Set("DataTable_Data", text18);
						context.Variables["DataTable_Data"] = text18;
					}
					variables.Set(text17 + "_DataTable", text18);
					context.Variables[text17 + "_DataTable"] = text18;
					variables.Set(text15 + "_DataTable", text18);
					context.Variables[text15 + "_DataTable"] = text18;
					variables.Set(text17 + "_Table", text18);
					context.Variables[text17 + "_Table"] = text18;
					variables.Set(text15 + "_Table", text18);
					context.Variables[text15 + "_Table"] = text18;
					variables.Set("DataTable_" + text17, text18);
					context.Variables["DataTable_" + text17] = text18;
					variables.Set(text17 + "_table", text18);
					context.Variables[text17 + "_table"] = text18;
					string tableVariableName = multiDataItem.GetTableVariableName(text13);
					variables.Set(tableVariableName, text18);
					context.Variables[tableVariableName] = text18;
					variables.Set(text13 + "_Table", text18);
					context.Variables[text13 + "_Table"] = text18;
					multiDataItem.ValuePreview = text18;
					step.Parameters["_lastValue_" + tableVariableName] = text18;
					step.Parameters["_lastValue_" + text13 + "_Table"] = text18;
					VariableService.RecordLastRunVariable(tableVariableName, text18);
					VariableService.RecordLastRunVariable(text13 + "_Table", text18);
					if (string.Equals(text13, "GetData", StringComparison.OrdinalIgnoreCase))
					{
						variables.Set("GetData_Table", text18);
						context.Variables["GetData_Table"] = text18;
						step.Parameters["_lastValue_GetData_Table"] = text18;
						VariableService.RecordLastRunVariable("GetData_Table", text18);
					}
					if (!variables.Exists($"{text13}_Text{num}"))
					{
						variables.Set($"{text13}_Text{num}", text18);
						context.Variables[$"{text13}_Text{num}"] = text18;
					}
					if (!variables.Exists($"{text13}_Data{num}"))
					{
						variables.Set($"{text13}_Data{num}", text18);
						context.Variables[$"{text13}_Data{num}"] = text18;
					}
					dictionary[text16 + "_DataTable"] = text18;
					dictionary[text15 + "_DataTable"] = text18;
					dictionary[tableVariableName] = text18;
				}
			}
			if (multiDataItem.ConvertText || multiDataItem.SourceType == "Element")
			{
				object value12;
				string text23 = ((!context.Variables.TryGetValue(multiDataItem.OutputVariable + "_text", out value12)) ? text4 : value12?.ToString());
				if (!string.IsNullOrEmpty(text23))
				{
					string text24 = ((!string.IsNullOrWhiteSpace(multiDataItem.PathText)) ? multiDataItem.PathText.Trim() : ((!string.IsNullOrWhiteSpace(multiDataItem.PathFile)) ? multiDataItem.PathFile.Trim() : ""));
					if (!string.IsNullOrWhiteSpace(text24))
					{
						try
						{
							if (!Path.IsPathRooted(text24))
							{
								text24 = Path.Combine((!string.IsNullOrWhiteSpace(text3)) ? text3 : AppDomain.CurrentDomain.BaseDirectory, text24);
							}
							string directoryName3 = Path.GetDirectoryName(text24);
							if (!string.IsNullOrWhiteSpace(directoryName3))
							{
								Directory.CreateDirectory(directoryName3);
							}
							string text25 = Path.GetExtension(text24).ToLowerInvariant();
							string text26 = Path.Combine(directoryName3 ?? "", Path.GetFileNameWithoutExtension(text24));
							string text27 = ((text25 == ".txt") ? text24 : (text26 + ".txt"));
							File.WriteAllText(text27, text23);
							context.Variables[multiDataItem.OutputVariable + "_text_path"] = text27;
							context.Variables[$"Text_Data{num}_path"] = text27;
							if (num == 1)
							{
								context.Variables["Text_Data_path"] = text27;
							}
						}
						catch
						{
						}
					}
					variables.Set($"Text_Data{num}", text23);
					context.Variables[$"Text_Data{num}"] = text23;
					if (num == 1)
					{
						variables.Set("Text_Data", text23);
						context.Variables["Text_Data"] = text23;
					}
					variables.Set(text17 + "_Text", text23);
					context.Variables[text17 + "_Text"] = text23;
					variables.Set(text15 + "_Text", text23);
					context.Variables[text15 + "_Text"] = text23;
					variables.Set("Text_" + text17, text23);
					context.Variables["Text_" + text17] = text23;
					variables.Set(text17 + "_text", text23);
					context.Variables[text17 + "_text"] = text23;
					string textVariableName = multiDataItem.GetTextVariableName(text13);
					variables.Set(textVariableName, text23);
					context.Variables[textVariableName] = text23;
					variables.Set(text13 + "_Text", text23);
					context.Variables[text13 + "_Text"] = text23;
					if (string.IsNullOrEmpty(multiDataItem.ValuePreview))
					{
						multiDataItem.ValuePreview = text23;
					}
					step.Parameters["_lastValue_" + textVariableName] = text23;
					step.Parameters["_lastValue_" + text13 + "_Text"] = text23;
					VariableService.RecordLastRunVariable(textVariableName, text23);
					VariableService.RecordLastRunVariable(text13 + "_Text", text23);
					if (string.Equals(text13, "GetData", StringComparison.OrdinalIgnoreCase))
					{
						variables.Set("GetData_Text", text23);
						context.Variables["GetData_Text"] = text23;
						step.Parameters["_lastValue_GetData_Text"] = text23;
						VariableService.RecordLastRunVariable("GetData_Text", text23);
					}
					dictionary[text16 + "_Text"] = text23;
					dictionary[text15 + "_Text"] = text23;
					dictionary[textVariableName] = text23;
				}
			}
			dictionary[text16] = text4;
			dictionary[text15] = text4;
			if (text17 != text15)
			{
				dictionary[text17] = text4;
			}
			variables.Set(text17, text4);
			context.Variables[text17] = text4;
			if (text17 != text15)
			{
				variables.Set(text15, text4);
				context.Variables[text15] = text4;
			}
			if (!string.IsNullOrWhiteSpace(multiDataItem.CardId))
			{
				string text28 = "GetData_" + multiDataItem.CardId;
				variables.Set(text28, text4);
				context.Variables[text28] = text4;
				variables.Set(multiDataItem.CardId, text4);
				context.Variables[multiDataItem.CardId] = text4;
				if (multiDataItem.ConvertDataTable)
				{
					variables.Set(text28 + "_Table", text4);
					context.Variables[text28 + "_Table"] = text4;
					variables.Set(text28 + "_DataTable", text4);
					context.Variables[text28 + "_DataTable"] = text4;
				}
			}
		}
		string text29 = JsonSerializer.Serialize(dictionary, new JsonSerializerOptions
		{
			WriteIndented = true
		});
		variables.Set(text2, text29);
		context.Variables[text2] = dictionary;
		context.Variables[text2 + "_json"] = text29;
		string text30 = null;
		if (flag2 && !string.IsNullOrWhiteSpace(text3))
		{
			text30 = Path.Combine(text3, $"MultiData_{DateTime.Now:yyyyMMdd_HHmmss}.json");
			File.WriteAllText(text30, text29);
			variables.Set("ocrFile", text30);
		}
		step.Parameters["multiDataItems"] = JsonSerializer.Serialize(list, new JsonSerializerOptions
		{
			WriteIndented = true
		});
		sw.Stop();
		StepResult stepResult = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
		List<string> list3 = new List<string>(list.Count);
		foreach (MultiDataItem item2 in list)
		{
			string text31 = ((!string.IsNullOrWhiteSpace(item2.OutputVariable)) ? item2.OutputVariable : ((!string.IsNullOrWhiteSpace(item2.Name)) ? item2.Name : item2.CardId));
			string value13;
			string text32 = ((!string.IsNullOrEmpty(item2.ValuePreview)) ? item2.ValuePreview : (dictionary.TryGetValue(text31, out value13) ? value13 : ""));
			string text33 = string.Join(" ", text32.Split(new char[3] { '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries)).Trim();
			if (text33.Length > 60)
			{
				text33 = text33.Substring(0, 60) + "...";
			}
			if (item2.ConvertDataTable)
			{
				int value14 = text32.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length;
				list3.Add($"  • {text31} (Table: {value14} rows) = \"{text33}\"");
			}
			else
			{
				list3.Add($"  • {text31} = \"{text33}\"");
			}
		}
		string text34 = ((list.Count == 1) ? "1 item" : $"{list.Count} items");
		stepResult.Outputs["message"] = "MultiData captured " + text34 + ":\n" + string.Join("\n", list3);
		stepResult.Outputs[text2] = text29;
		if (text30 != null)
		{
			stepResult.Outputs["filePath"] = text30;
		}
		return stepResult;
	}

	public static OcrTableLayout BuildTableLayout(IReadOnlyList<string> columns, IReadOnlyList<List<string?>> rows)
	{
		int num = Math.Max(1, columns.Count);
		List<OcrTableRow> list = new List<OcrTableRow>(rows.Count + 1);
		OcrTableRow ocrTableRow = new OcrTableRow();
		for (int i = 0; i < columns.Count; i++)
		{
			if (!string.IsNullOrWhiteSpace(columns[i]))
			{
				ocrTableRow.Cells.Add(new OcrTableCell
				{
					Column = i,
					Text = columns[i]
				});
			}
		}
		list.Add(ocrTableRow);
		foreach (List<string> row in rows)
		{
			OcrTableRow ocrTableRow2 = new OcrTableRow();
			for (int j = 0; j < Math.Min(num, row.Count); j++)
			{
				if (!string.IsNullOrWhiteSpace(row[j]))
				{
					ocrTableRow2.Cells.Add(new OcrTableCell
					{
						Column = j,
						Text = row[j]
					});
				}
			}
			list.Add(ocrTableRow2);
		}
		return new OcrTableLayout(num, list);
	}

	private static (List<string> Columns, List<IReadOnlyList<string>> Rows) BuildLogTablePreview(string text, OcrTableLayout? tableLayout)
	{
		List<List<string>> list = (from row in tableLayout?.ToRows()
			select row.Select((string cell) => cell ?? string.Empty).ToList()).ToList() ?? (from row in text.Split('\n', StringSplitOptions.RemoveEmptyEntries)
			select row.TrimEnd('\r').Split('\t').ToList()).ToList();
		int columnCount = Math.Max(1, list.Select((List<string> row) => row.Count).DefaultIfEmpty(0).Max());
		if (list.Count == 0)
		{
			int num = 1;
			List<string> list2 = new List<string>(num);
			CollectionsMarshal.SetCount(list2, num);
			CollectionsMarshal.AsSpan(list2)[0] = "Column 1";
			return (Columns: list2, Rows: new List<IReadOnlyList<string>>());
		}
		List<string> header = list[0];
		List<string> item = (from index in Enumerable.Range(0, columnCount)
			select (index >= header.Count || string.IsNullOrWhiteSpace(header[index])) ? $"Column {index + 1}" : header[index].Trim()).ToList();
		List<IReadOnlyList<string>> item2 = list.Skip(1).Select((Func<List<string>, IReadOnlyList<string>>)((List<string> row) => (from index in Enumerable.Range(0, columnCount)
			select (index >= row.Count) ? string.Empty : (row[index] ?? string.Empty)).ToList())).ToList();
		return (Columns: item, Rows: item2);
	}

	private static string BuildOutputTarget(string folderOrLegacyPath, string nameMode, string fileName, string prefix)
	{
		if (string.IsNullOrWhiteSpace(folderOrLegacyPath))
		{
			return "";
		}
		if (string.IsNullOrWhiteSpace(fileName) && Path.HasExtension(folderOrLegacyPath))
		{
			return folderOrLegacyPath;
		}
		string path = ((nameMode.Equals("Custom", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(fileName)) ? Path.GetFileNameWithoutExtension(fileName) : $"{prefix}_{DateTime.Now:yyyyMMdd_HHmmss}");
		return Path.Combine(folderOrLegacyPath, path);
	}

	private static string SaveImageFile(string configuredPath, Bitmap image)
	{
		string fullPath = Path.GetFullPath(Path.ChangeExtension(configuredPath, ".png"));
		Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
		image.Save(fullPath, System.Drawing.Imaging.ImageFormat.Png);
		return fullPath;
	}

	private static string SaveOcrFile(string configuredPath, string format, string text, bool tableOutput, OcrTableLayout? tableLayout)
	{
		string extension = ((format == "xlsx") ? ".xlsx" : ".txt");
		string fullPath = Path.GetFullPath(Path.ChangeExtension(configuredPath, extension));
		Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
		if (format == "xlsx")
		{
			WriteOcrWorkbook(fullPath, text, tableOutput, tableLayout);
		}
		else
		{
			File.WriteAllText(fullPath, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
		}
		return fullPath;
	}

	private static void WriteOcrWorkbook(string path, string text, bool tableOutput, OcrTableLayout? tableLayout)
	{
		using XLWorkbook xLWorkbook = new XLWorkbook();
		IXLWorksheet iXLWorksheet = xLWorkbook.Worksheets.Add("OCR");
		if (tableOutput && tableLayout != null)
		{
			for (int i = 0; i < tableLayout.Rows.Count; i++)
			{
				foreach (OcrTableCell cell in tableLayout.Rows[i].Cells)
				{
					if (cell.Column >= 0 && cell.Column < tableLayout.ColumnCount)
					{
						int num = cell.Column + 1;
						int num2 = Math.Min(tableLayout.ColumnCount, cell.Column + Math.Max(1, cell.Colspan));
						int num3 = i + 1;
						int num4 = Math.Min(tableLayout.Rows.Count, i + Math.Max(1, cell.Rowspan));
						iXLWorksheet.Cell(num3, num).Value = cell.Text;
						if (num2 > num || num4 > num3)
						{
							iXLWorksheet.Range(num3, num, num4, num2).Merge();
						}
					}
				}
			}
			if (tableLayout.Rows.Count > 0)
			{
				iXLWorksheet.Row(1).Style.Font.Bold = true;
				iXLWorksheet.SheetView.FreezeRows(1);
			}
		}
		else if (tableOutput)
		{
			string[] array = text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
			for (int j = 0; j < array.Length; j++)
			{
				string[] array2 = array[j].TrimEnd('\r').Split('\t');
				for (int k = 0; k < array2.Length; k++)
				{
					iXLWorksheet.Cell(j + 1, k + 1).Value = array2[k];
				}
			}
			if (array.Length != 0)
			{
				iXLWorksheet.Row(1).Style.Font.Bold = true;
				iXLWorksheet.SheetView.FreezeRows(1);
			}
		}
		else
		{
			iXLWorksheet.Cell(1, 1).Value = "OCR Text";
			iXLWorksheet.Cell(1, 1).Style.Font.Bold = true;
			iXLWorksheet.Cell(2, 1).Value = text;
			iXLWorksheet.Cell(2, 1).Style.Alignment.WrapText = true;
		}
		iXLWorksheet.Columns().AdjustToContents();
		xLWorkbook.SaveAs(path);
	}

	private static OcrTableLayout ExtractTableLayout(Page page, List<string> debugLines)
	{
		List<(int, int, int, int, string)> list = new List<(int, int, int, int, string)>();
		using ResultIterator resultIterator = page.GetIterator();
		resultIterator.Begin();
		do
		{
			if (resultIterator.TryGetBoundingBox(PageIteratorLevel.Word, out var bounds))
			{
				string text = resultIterator.GetText(PageIteratorLevel.Word)?.Trim() ?? "";
				if (!string.IsNullOrWhiteSpace(text))
				{
					list.Add((bounds.X1, bounds.Y1, bounds.X2, bounds.Y2, text));
				}
			}
		}
		while (resultIterator.Next(PageIteratorLevel.Word));
		return OcrTableParser.Build(list, debugLines);
	}

	private static string ExtractTableText(Page page, List<string> debugLines)
	{
		return ExtractTableLayout(page, debugLines).ToTsv();
	}

	private static string BuildTableFromWords(List<(int left, int top, int right, int bottom, string text)> words, List<string> debugLines)
	{
		return OcrTableParser.Build(words, debugLines).ToTsv();
	}

	private static Bitmap Preprocess(Bitmap src)
	{
		int num = src.Width * 3;
		int num2 = src.Height * 3;
		Bitmap bitmap = new Bitmap(num, num2);
		using (Graphics graphics = Graphics.FromImage(bitmap))
		{
			graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
			graphics.CompositingQuality = CompositingQuality.HighQuality;
			graphics.SmoothingMode = SmoothingMode.HighQuality;
			graphics.DrawImage(src, 0, 0, num, num2);
		}
		Bitmap bitmap2 = new Bitmap(num, num2);
		ColorMatrix colorMatrix = new ColorMatrix(new float[5][]
		{
			new float[5] { 0.299f, 0.299f, 0.299f, 0f, 0f },
			new float[5] { 0.587f, 0.587f, 0.587f, 0f, 0f },
			new float[5] { 0.114f, 0.114f, 0.114f, 0f, 0f },
			new float[5] { 0f, 0f, 0f, 1f, 0f },
			new float[5] { 0f, 0f, 0f, 0f, 1f }
		});
		using ImageAttributes imageAttributes = new ImageAttributes();
		imageAttributes.SetColorMatrix(colorMatrix);
		using (Graphics graphics2 = Graphics.FromImage(bitmap2))
		{
			graphics2.DrawImage(bitmap, new Rectangle(0, 0, num, num2), 0, 0, num, num2, GraphicsUnit.Pixel, imageAttributes);
		}
		bitmap.Dispose();
		return bitmap2;
	}

	private static Bitmap AddOcrPadding(Bitmap source, int padding)
	{
		int num = Math.Clamp(padding, 0, 64);
		if (num == 0)
		{
			return new Bitmap(source);
		}
		Bitmap bitmap = new Bitmap(source.Width + num * 2, source.Height + num * 2, PixelFormat.Format24bppRgb);
		using Graphics graphics = Graphics.FromImage(bitmap);
		graphics.Clear(Color.White);
		graphics.DrawImageUnscaled(source, num, num);
		return bitmap;
	}

	private static string? FindTessData()
	{
		string[] array = new string[3]
		{
			Path.Combine(AppContext.BaseDirectory, "tessdata"),
			Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tessdata"),
			Path.Combine(Path.GetDirectoryName(Environment.ProcessPath ?? "") ?? "", "tessdata")
		};
		foreach (string text in array)
		{
			if (Directory.Exists(text) && (File.Exists(Path.Combine(text, "vie.traineddata")) || File.Exists(Path.Combine(text, "eng.traineddata"))))
			{
				return text;
			}
		}
		return null;
	}

	public static (string Text, OcrTableLayout? TableLayout, List<(int Left, int Top, int Right, int Bottom, string Word)> Words) RecognizeContent(Bitmap raw, bool parseTable = true, string lang = "Auto")
	{
		if (raw == null)
		{
			return (Text: "", TableLayout: null, Words: new List<(int, int, int, int, string)>());
		}
		using Bitmap bitmap = AddOcrPadding(raw, 12);
		using Bitmap bitmap2 = Preprocess(bitmap);
		List<string> debugLines = new List<string>();
		string item = "";
		OcrTableLayout item2 = null;
		List<(int, int, int, int, string)> list = new List<(int, int, int, int, string)>();
		try
		{
			WindowsOcrReader.OcrOutput ocrOutput = WindowsOcrReader.Read(WindowsOcrReader.FitsLimit(bitmap2) ? bitmap2 : bitmap, lang);
			if (ocrOutput != null && (!string.IsNullOrWhiteSpace(ocrOutput.Text) || ocrOutput.Words.Count > 0))
			{
				item = ocrOutput.Text.Trim();
				list = ocrOutput.Words;
				if (parseTable && list.Count > 0)
				{
					item2 = OcrTableParser.Build(list, debugLines);
				}
				return (Text: item, TableLayout: item2, Words: list);
			}
		}
		catch
		{
		}
		try
		{
			string text = FindTessData();
			if (text != null)
			{
				using MemoryStream memoryStream = new MemoryStream();
				bitmap2.Save(memoryStream, System.Drawing.Imaging.ImageFormat.Png);
				try
				{
					Type? type = typeof(TesseractEngine).Assembly.GetType("InteropDotNet.LibraryLoader");
					object obj2 = (type?.GetProperty("Instance", BindingFlags.Static | BindingFlags.Public))?.GetValue(null);
					PropertyInfo propertyInfo = type?.GetProperty("CustomSearchPath", BindingFlags.Instance | BindingFlags.Public);
					if (obj2 != null && propertyInfo != null)
					{
						propertyInfo.SetValue(obj2, _appDir);
					}
				}
				catch
				{
				}
				string language = (lang.Equals("vi", StringComparison.OrdinalIgnoreCase) ? "vie" : (lang.Equals("ko", StringComparison.OrdinalIgnoreCase) ? "kor" : (lang.Equals("Auto", StringComparison.OrdinalIgnoreCase) ? "vie+eng" : "eng")));
				using TesseractEngine tesseractEngine = new TesseractEngine(text, language, EngineMode.LstmOnly);
				tesseractEngine.SetVariable("user_defined_dpi", "96");
				using Pix image = Pix.LoadFromMemory(memoryStream.ToArray());
				using Page page = tesseractEngine.Process(image);
				item = page.GetText()?.Trim() ?? "";
				if (parseTable)
				{
					item2 = ExtractTableLayout(page, debugLines);
				}
			}
		}
		catch
		{
		}
		return (Text: item, TableLayout: item2, Words: list);
	}

	private static int GetInt(Dictionary<string, object?> p, string key, int def)
	{
		if (!p.TryGetValue(key, out object value))
		{
			return def;
		}
		if (!int.TryParse(value?.ToString(), out var result))
		{
			return def;
		}
		return result;
	}

	private static int? GetOptionalInt(Dictionary<string, object?> p, string key)
	{
		if (!p.TryGetValue(key, out object value))
		{
			return null;
		}
		if (!int.TryParse(value?.ToString(), out var result))
		{
			return null;
		}
		return result;
	}

	private static bool GetBool(Dictionary<string, object?> p, string key, bool def)
	{
		if (!p.TryGetValue(key, out object value))
		{
			return def;
		}
		if (!bool.TryParse(value?.ToString(), out var result))
		{
			return def;
		}
		return result;
	}
}
