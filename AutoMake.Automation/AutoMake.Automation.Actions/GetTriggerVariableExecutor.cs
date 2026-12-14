using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ClosedXML.Excel;
using InputSimulatorStandard;
using InputSimulatorStandard.Native;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Automation.Native;

namespace AutoMake.Automation.Actions;

public class GetTriggerVariableExecutor(IVariableService variables) : IStepExecutor
{
	private sealed record HtmlStyle(int FontPx, string Padding, bool WordWrap, double HeaderMul, int MinColPx, string TableWidth = "100%", double LineHeight = 1.45, string FontName = "Calibri")
	{
		public static readonly HtmlStyle Responsive = new HtmlStyle(13, "7px 12px", WordWrap: true, 1.25, 60);

		public static readonly HtmlStyle Compact = new HtmlStyle(11, "4px 8px", WordWrap: true, 1.2, 45, "100%", 1.35);

		public static readonly HtmlStyle Comfortable = new HtmlStyle(14, "9px 14px", WordWrap: true, 1.25, 75, "100%", 1.5);

		public static readonly HtmlStyle Fixed = new HtmlStyle(13, "7px 12px", WordWrap: false, 1.3, 60);

		public static readonly HtmlStyle Mobile = new HtmlStyle(11, "4px 8px", WordWrap: true, 1.1, 40, "100%", 1.35);

		public static HtmlStyle FromName(string? name)
		{
			return name switch
			{
				"Compact" => Compact, 
				"Comfortable" => Comfortable, 
				"Fixed" => Fixed, 
				"Mobile" => Mobile, 
				_ => Responsive, 
			};
		}

		[CompilerGenerated]
		private HtmlStyle(HtmlStyle original)
		{
			FontPx = original.FontPx;
			Padding = original.Padding;
			WordWrap = original.WordWrap;
			HeaderMul = original.HeaderMul;
			MinColPx = original.MinColPx;
			TableWidth = original.TableWidth;
			LineHeight = original.LineHeight;
			FontName = original.FontName;
		}
	}

	private static readonly InputSimulator Sim = new InputSimulator();

	private const uint GMEM_MOVEABLE = 2u;

	private const uint CF_UNICODETEXT = 13u;

	public virtual StepType SupportedType => StepType.GetTriggerVariable;

	private static bool IsRawJson(string? s)
	{
		if (string.IsNullOrWhiteSpace(s))
		{
			return false;
		}
		string text = s.Trim();
		if (text.StartsWith("{") && text.EndsWith("}") && (text.Contains("\"workflowName\"") || text.Contains("\"columns\"") || text.Contains("\"rows\"") || text.Contains("\"variables\"") || text.Contains("\"title\"")))
		{
			return true;
		}
		return false;
	}

	private static bool TryExtractTableFromContent(string? content, out string? title, out List<string>? cols, out List<List<string?>>? rows)
	{
		title = null;
		cols = null;
		rows = null;
		if (string.IsNullOrWhiteSpace(content))
		{
			return false;
		}
		string text = content.Trim();
		if (text.StartsWith("{") && text.EndsWith("}") && text.Contains("\"columns\""))
		{
			try
			{
				using JsonDocument jsonDocument = JsonDocument.Parse(text);
				JsonElement rootElement = jsonDocument.RootElement;
				if (rootElement.TryGetProperty("columns", out var value) && value.ValueKind == JsonValueKind.Array && rootElement.TryGetProperty("rows", out var value2) && value2.ValueKind == JsonValueKind.Array)
				{
					List<string> list = (from e in value.EnumerateArray()
						where e.ValueKind == JsonValueKind.String
						select e.GetString()).ToList();
					List<List<string>> list2 = new List<List<string>>();
					foreach (JsonElement rowEl in value2.EnumerateArray())
					{
						if (rowEl.ValueKind == JsonValueKind.Array)
						{
							List<string> item = (from c in rowEl.EnumerateArray()
								select (c.ValueKind != JsonValueKind.Null) ? c.GetString() : null).ToList();
							list2.Add(item);
						}
						else if (rowEl.ValueKind == JsonValueKind.Object)
						{
							JsonElement value4;
							List<string> item2 = list.Select((string col) => (!rowEl.TryGetProperty(col, out value4)) ? null : value4.ToString()).ToList();
							list2.Add(item2);
						}
					}
					if (list.Count > 0 && list2.Count > 0)
					{
						cols = list;
						rows = list2;
						if (rootElement.TryGetProperty("title", out var value3) && value3.ValueKind == JsonValueKind.String)
						{
							title = value3.GetString();
						}
						return true;
					}
				}
			}
			catch
			{
			}
		}
		if (text.Contains('\t') && (text.Contains('\n') || text.Contains('\r')))
		{
			string[] array = text.Split(new string[3] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
			if (array.Length >= 2)
			{
				List<string> list3 = (from c in array[0].Split('\t')
					select c.Trim()).ToList();
				List<List<string>> list4 = new List<List<string>>();
				for (int num = 1; num < array.Length; num++)
				{
					List<string> item3 = (from c in array[num].Split('\t')
						select c.Trim()).ToList();
					list4.Add(item3);
				}
				if (list3.Count > 0 && list4.Count > 0)
				{
					cols = list3;
					rows = list4;
					title = "Báo cáo tổng hợp danh sách";
					return true;
				}
			}
		}
		return false;
	}

	public virtual async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		string text = step.Parameters.GetValueOrDefault("inputContent")?.ToString()?.Trim() ?? "";
		string text2 = step.Parameters.GetValueOrDefault("triggerKey")?.ToString()?.Trim() ?? "";
		string text3 = step.Parameters.GetValueOrDefault("text")?.ToString()?.Trim() ?? "";
		string outputVar = step.Parameters.GetValueOrDefault("outputVariable")?.ToString()?.Trim() ?? "";
		string text4 = step.Parameters.GetValueOrDefault("defaultValue")?.ToString()?.Trim() ?? "";
		string text5 = "";
		if (!string.IsNullOrWhiteSpace(text))
		{
			text5 = text;
		}
		else if (!string.IsNullOrWhiteSpace(text2) && !text2.Equals("triggerContent", StringComparison.OrdinalIgnoreCase))
		{
			text5 = text2;
		}
		else if (!string.IsNullOrWhiteSpace(text3) && !text3.Equals("{{triggerContent}}", StringComparison.OrdinalIgnoreCase))
		{
			text5 = text3;
		}
		bool flag = !string.IsNullOrWhiteSpace(text5);
		bool flag2 = false;
		string title = null;
		List<string> cols = null;
		List<List<string?>> rows = null;
		string text6 = null;
		object value;
		string text8;
		Dictionary<string, CellSpan> spans;
		if (flag)
		{
			string text7 = text5.Trim().Trim('{', '}', ' ');
			value = variables.Get(text7);
			if (value == null && context.Variables.TryGetValue(text7, out object value2))
			{
				value = value2;
			}
			if (value == null)
			{
				text8 = variables.Resolve(text5);
				value = variables.Get(text8);
				if (value == null && context.Variables.TryGetValue(text8, out object value3))
				{
					value = value3;
				}
			}
			else
			{
				text8 = text7;
			}
			if (value == null && !string.IsNullOrEmpty(text4))
			{
				value = variables.Resolve(text4);
			}
			if (value == null)
			{
				value = ((!string.IsNullOrEmpty(text8)) ? text8 : text5);
			}
			if (string.IsNullOrEmpty(outputVar))
			{
				outputVar = ((!string.IsNullOrEmpty(text7)) ? text7 : "triggerOutput");
			}
			variables.Set(outputVar, value);
			string text9 = value?.ToString() ?? "";
			if (TryExtractTableFromContent(text9, out string title2, out List<string> cols2, out List<List<string>> rows2))
			{
				flag2 = true;
				cols = cols2;
				rows = rows2;
				title = ((!string.IsNullOrWhiteSpace(title2)) ? title2 : text7);
				spans = null;
				text6 = null;
			}
			else
			{
				flag2 = false;
				cols = null;
				rows = null;
				spans = null;
				text6 = text9;
			}
		}
		else
		{
			text8 = "triggerContent";
			value = variables.Get("triggerContent") ?? context.TriggerContent ?? "";
			if (value == null && !string.IsNullOrEmpty(text4))
			{
				value = variables.Resolve(text4);
			}
			if (string.IsNullOrEmpty(outputVar))
			{
				outputVar = "triggerOutput";
			}
			variables.Set(outputVar, value);
			if (variables.Get("triggerContent") == null && !string.IsNullOrEmpty(context.TriggerContent))
			{
				variables.Set("triggerContent", context.TriggerContent);
			}
			(string? title, List<string>? columns, List<List<string?>>? rows) tableData = variables.GetTableData();
			string item = tableData.title;
			List<string> item2 = tableData.columns;
			List<List<string>> item3 = tableData.rows;
			spans = variables.GetTableSpans();
			if (item2 != null && item2.Count > 0 && item3 != null && item3.Count > 0)
			{
				flag2 = true;
				title = item;
				cols = item2;
				rows = item3;
			}
			if (!((!step.Parameters.TryGetValue("contentMode", out object value4)) ? "Both" : (value4?.ToString() ?? "Both")).Equals("TableOnly", StringComparison.OrdinalIgnoreCase))
			{
				object value5;
				if (variables.Get("message") != null && !string.IsNullOrWhiteSpace(variables.Get("message").ToString()))
				{
					text6 = variables.Get("message").ToString();
				}
				else if (context.Variables.TryGetValue("message", out value5) && value5 != null && !string.IsNullOrWhiteSpace(value5.ToString()))
				{
					text6 = value5.ToString();
				}
				else if (!flag2)
				{
					text6 = variables.Get("triggerContent")?.ToString() ?? "";
				}
			}
		}
		string value6 = step.Parameters.GetValueOrDefault("autoPaste")?.ToString();
		if (!string.IsNullOrWhiteSpace(value6) && "false".Equals(value6, StringComparison.OrdinalIgnoreCase))
		{
			StepResult stepResult = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
			stepResult.Outputs[outputVar] = value;
			stepResult.Outputs["_debug"] = ((value == null) ? $"[GetTriggerContent] '{text8}' -> not found (available: {string.Join(", ", context.Variables.Keys)})" : $"[GetTriggerContent] '{(flag2 ? "Table: " : "Text: ")}{text8}' -> saved to {{{{ {outputVar} }}}} (AutoPaste disabled)");
			return stepResult;
		}
		string text10 = ((!string.IsNullOrWhiteSpace(text3)) ? text3 : (flag ? text5 : "{{triggerContent}}"));
		string text11 = variables.Resolve(text10);
		object value7;
		string windowTitle = variables.Resolve((!step.Parameters.TryGetValue("windowTitle", out value7)) ? "" : (value7?.ToString() ?? ""));
		object value8;
		int delayMs = (step.Parameters.TryGetValue("delayMs", out value8) ? Convert.ToInt32(value8 ?? ((object)200)) : 200);
		bool flag3;
		switch (text10)
		{
		case "{{triggerContent}}":
		case "{{triggerTableTsv}}":
		case "{{triggerTable}}":
			flag3 = true;
			break;
		default:
			flag3 = false;
			break;
		}
		bool flag4 = flag3;
		object value9;
		string text12 = ((!step.Parameters.TryGetValue("tableFormat", out value9)) ? "Auto" : (value9?.ToString() ?? "Auto"));
		object value10;
		HtmlStyle htmlStyle = HtmlStyle.FromName((!step.Parameters.TryGetValue("htmlStyle", out value10)) ? null : value10?.ToString());
		object value11;
		bool flag5 = step.Parameters.TryGetValue("previewHtml", out value11) && (value11?.ToString() ?? "").Equals("true", StringComparison.OrdinalIgnoreCase);
		if (step.Parameters.TryGetValue("htmlFontSize", out object value12) && int.TryParse(value12?.ToString(), out var result) && result > 0)
		{
			htmlStyle = htmlStyle with
			{
				FontPx = result
			};
		}
		if (step.Parameters.TryGetValue("htmlPadding", out object value13) && !string.IsNullOrWhiteSpace(value13?.ToString()))
		{
			htmlStyle = htmlStyle with
			{
				Padding = value13.ToString()
			};
		}
		if (step.Parameters.TryGetValue("htmlWordWrap", out object value14) && !string.IsNullOrWhiteSpace(value14?.ToString()))
		{
			htmlStyle = htmlStyle with
			{
				WordWrap = !"false".Equals(value14?.ToString(), StringComparison.OrdinalIgnoreCase)
			};
		}
		if (step.Parameters.TryGetValue("htmlMinColPx", out object value15) && int.TryParse(value15?.ToString(), out var result2) && result2 > 0)
		{
			htmlStyle = htmlStyle with
			{
				MinColPx = result2
			};
		}
		if (step.Parameters.TryGetValue("htmlTableWidth", out object value16) && !string.IsNullOrWhiteSpace(value16?.ToString()))
		{
			htmlStyle = htmlStyle with
			{
				TableWidth = value16.ToString()
			};
		}
		if (step.Parameters.TryGetValue("htmlLineHeight", out object value17) && double.TryParse(value17?.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var result3) && result3 > 0.0)
		{
			htmlStyle = htmlStyle with
			{
				LineHeight = result3
			};
		}
		if (step.Parameters.TryGetValue("fontName", out object value18) && !string.IsNullOrWhiteSpace(value18?.ToString()))
		{
			htmlStyle = htmlStyle with
			{
				FontName = value18.ToString()
			};
		}
		if (step.Parameters.TryGetValue("fontSize", out object value19) && int.TryParse(value19?.ToString(), out var result4) && result4 > 0)
		{
			htmlStyle = htmlStyle with
			{
				FontPx = result4
			};
		}
		object value20;
		string text13 = ((!step.Parameters.TryGetValue("contentMode", out value20)) ? "Both" : (value20?.ToString() ?? "Both"));
		if (text13.Equals("ChatOnly", StringComparison.OrdinalIgnoreCase))
		{
			string text14 = ((!string.IsNullOrWhiteSpace(text6)) ? text6 : ((!flag) ? (variables.Get("triggerContent")?.ToString() ?? text11) : (value?.ToString() ?? "")));
			if (IsRawJson(text14))
			{
				text14 = "";
			}
			SetUnicodeClipboard(string.IsNullOrEmpty(text14) ? " " : text14);
		}
		else if (flag2)
		{
			string text15 = (text13.Equals("TableOnly", StringComparison.OrdinalIgnoreCase) ? null : text6);
			if (flag5)
			{
				string text16 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "automake_table_preview.html");
				File.WriteAllText(text16, BuildAllStylesPreview(title, cols, rows, spans), Encoding.UTF8);
				Process.Start(new ProcessStartInfo(text16)
				{
					UseShellExecute = true
				});
				StepResult stepResult2 = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
				stepResult2.Outputs["message"] = "Preview: " + text16;
				return stepResult2;
			}
			switch (text12)
			{
			case "AllFormats":
				if (!OpenClipboard(IntPtr.Zero))
				{
					break;
				}
				try
				{
					EmptyClipboard();
					PutHGlobal(RegisterClipboardFormatW("XML Spreadsheet"), Encoding.UTF8.GetBytes(BuildXmlSpreadsheet(cols, rows) + "\0"));
					PutHGlobal(RegisterClipboardFormatW("Rich Text Format"), Encoding.ASCII.GetBytes(BuildRtfTable(cols, rows) + "\0"));
					PutHGlobal(RegisterClipboardFormatW("HTML Format"), Encoding.UTF8.GetBytes(BuildCfHtml(title, cols, rows, spans, htmlStyle, text15) + "\0"));
					string text20 = ((!string.IsNullOrWhiteSpace(text15)) ? (text15 + "\r\n\r\n") : "");
					PutHGlobal(13u, Encoding.Unicode.GetBytes(text20 + string.Join("\r\n", new string[1] { string.Join("\t", cols) }.Concat(rows.Select((List<string> r) => string.Join("\t", cols.Select((string _, int i) => (i >= r.Count) ? "" : (r[i] ?? "")))))) + "\0"));
				}
				finally
				{
					CloseClipboard();
				}
				break;
			case "XmlSpreadsheet":
			{
				byte[] bytes2 = Encoding.UTF8.GetBytes(BuildXmlSpreadsheet(cols, rows) + "\0");
				if (OpenClipboard(IntPtr.Zero))
				{
					try
					{
						EmptyClipboard();
						PutHGlobal(RegisterClipboardFormatW("XML Spreadsheet"), bytes2);
					}
					finally
					{
						CloseClipboard();
					}
				}
				break;
			}
			case "RTF":
			{
				byte[] bytes = Encoding.ASCII.GetBytes(BuildRtfTable(cols, rows) + "\0");
				if (OpenClipboard(IntPtr.Zero))
				{
					try
					{
						EmptyClipboard();
						PutHGlobal(RegisterClipboardFormatW("Rich Text Format"), bytes);
					}
					finally
					{
						CloseClipboard();
					}
				}
				break;
			}
			case "HtmlTable":
			{
				byte[] bytes3 = Encoding.UTF8.GetBytes(BuildCfHtml(title, cols, rows, spans, htmlStyle, text15) + "\0");
				if (OpenClipboard(IntPtr.Zero))
				{
					try
					{
						EmptyClipboard();
						PutHGlobal(RegisterClipboardFormatW("HTML Format"), bytes3);
					}
					finally
					{
						CloseClipboard();
					}
				}
				break;
			}
			case "TextArt":
			{
				string text19 = BuildTextTable(title, cols, rows);
				SetUnicodeClipboard((!string.IsNullOrWhiteSpace(text15)) ? (text15 + "\r\n\r\n" + text19) : text19);
				break;
			}
			case "MarkdownTable":
			{
				string text18 = BuildMarkdownTable(title, cols, rows);
				SetUnicodeClipboard((!string.IsNullOrWhiteSpace(text15)) ? (text15 + "\r\n\r\n" + text18) : text18);
				break;
			}
			case "FixedWidth":
			{
				string text17 = BuildFixedWidthTable(title, cols, rows);
				SetUnicodeClipboard((!string.IsNullOrWhiteSpace(text15)) ? (text15 + "\r\n\r\n" + text17) : text17);
				break;
			}
			case "PlainText":
			{
				string text21 = string.Join("\n", cols.Select((string c, int i) => c + " : " + ((rows.Count > 0 && i < rows[0].Count) ? (rows[0][i] ?? "") : "")));
				SetUnicodeClipboard((!string.IsNullOrWhiteSpace(text15)) ? (text15 + "\r\n\r\n" + text21) : text21);
				break;
			}
			case "TSV":
			{
				StringBuilder stringBuilder = new StringBuilder();
				if (!string.IsNullOrWhiteSpace(text15))
				{
					stringBuilder.AppendLine(text15);
					stringBuilder.AppendLine();
				}
				stringBuilder.AppendLine(string.Join("\t", cols));
				foreach (List<string> row in rows)
				{
					stringBuilder.AppendLine(string.Join("\t", cols.Select((string _, int i) => (i >= row.Count) ? "" : (row[i] ?? ""))));
				}
				SetUnicodeClipboard(stringBuilder.ToString().TrimEnd());
				break;
			}
			case "ExcelNative":
				if (!string.IsNullOrWhiteSpace(text15) || !TrySetClipboardViaExcel(title, cols, rows, spans, htmlStyle))
				{
					SetTableClipboard(title, cols, rows, spans, htmlStyle, text15);
				}
				break;
			default:
				SetTableClipboard(title, cols, rows, spans, htmlStyle, text15);
				break;
			}
		}
		else if (flag || (!string.IsNullOrWhiteSpace(text10) && !flag4))
		{
			string text22 = ((!string.IsNullOrWhiteSpace(text6)) ? text6 : (value?.ToString() ?? text11));
			if (IsRawJson(text22))
			{
				text22 = "";
			}
			SetUnicodeClipboard(string.IsNullOrEmpty(text22) ? " " : text22);
		}
		else
		{
			if (!(context.Variables.Count > 0 && flag4))
			{
				return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
			}
			SetUnicodeClipboard((!string.IsNullOrWhiteSpace(text6)) ? text6 : string.Join("\n", context.Variables.Select<KeyValuePair<string, object>, string>((KeyValuePair<string, object> kv) => kv.Key + " : " + kv.Value)));
		}
		if (!string.IsNullOrWhiteSpace(windowTitle))
		{
			int num = ((step.TimeoutMs > 0) ? step.TimeoutMs : 4000);
			DateTime deadline = DateTime.UtcNow.AddMilliseconds(num);
			bool focused = false;
			string normalizedSearch = windowTitle.Replace(" ", "");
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
						string windowTitle2 = Win32Api.GetWindowTitle(allWindow);
						if (windowTitle2.Contains(windowTitle, StringComparison.OrdinalIgnoreCase) || windowTitle2.Replace(" ", "").Contains(normalizedSearch, StringComparison.OrdinalIgnoreCase))
						{
							Win32Api.FocusWindowForce(allWindow);
							focused = true;
							break;
						}
					}
				}
				if (!focused)
				{
					await Task.Delay(100, ct);
				}
			}
			if (!focused)
			{
				return StepResult.Fail(step.Id, step.Name, "Window '" + windowTitle + "' not found");
			}
		}
		if (delayMs > 0)
		{
			await Task.Delay(delayMs, ct);
		}
		Sim.Keyboard.ModifiedKeyStroke(VirtualKeyCode.CONTROL, VirtualKeyCode.VK_V);
		string value21 = step.Parameters.GetValueOrDefault("pressEnter")?.ToString();
		bool pressEnter = "true".Equals(value21, StringComparison.OrdinalIgnoreCase);
		if (pressEnter)
		{
			await Task.Delay(100, ct);
			Sim.Keyboard.KeyPress(VirtualKeyCode.RETURN);
			await Task.Delay(50, ct);
		}
		StepResult stepResult3 = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
		stepResult3.Outputs[outputVar] = value;
		stepResult3.Outputs["pasted"] = true;
		if (pressEnter)
		{
			stepResult3.Outputs["pressedEnter"] = true;
		}
		if (!string.IsNullOrEmpty(windowTitle))
		{
			stepResult3.Outputs["windowTitle"] = windowTitle;
		}
		return stepResult3;
	}

	private static void SetTableClipboard(string? title, List<string> cols, List<List<string?>> rows, Dictionary<string, CellSpan?>? spans = null, HtmlStyle? style = null, string? messageText = null)
	{
		StringBuilder stringBuilder = new StringBuilder();
		if (!string.IsNullOrWhiteSpace(messageText))
		{
			stringBuilder.AppendLine(messageText);
			stringBuilder.AppendLine();
		}
		stringBuilder.AppendLine(string.Join("\t", cols));
		foreach (List<string> row in rows)
		{
			stringBuilder.AppendLine(string.Join("\t", cols.Select((string _, int i) => (i >= row.Count) ? "" : (row[i] ?? ""))));
		}
		byte[] bytes = Encoding.UTF8.GetBytes(BuildCfHtml(title, cols, rows, spans, style, messageText) + "\0");
		byte[] bytes2 = Encoding.Unicode.GetBytes(stringBuilder.ToString().TrimEnd() + "\0");
		if (!OpenClipboard(IntPtr.Zero))
		{
			return;
		}
		try
		{
			EmptyClipboard();
			PutHGlobal(RegisterClipboardFormatW("HTML Format"), bytes);
			PutHGlobal(13u, bytes2);
		}
		finally
		{
			CloseClipboard();
		}
	}

	private static void SetUnicodeClipboard(string text)
	{
		Win32Api.SetUnicodeClipboard(text);
	}

	private static void PutHGlobal(uint fmt, byte[] bytes)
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
		try
		{
			Marshal.Copy(bytes, 0, num2, bytes.Length);
		}
		finally
		{
			GlobalUnlock(num);
		}
		if (SetClipboardData(fmt, num) == IntPtr.Zero)
		{
			GlobalFree(num);
		}
	}

	[DllImport("user32.dll", SetLastError = true)]
	private static extern bool OpenClipboard(nint hWnd);

	[DllImport("user32.dll")]
	private static extern bool CloseClipboard();

	[DllImport("user32.dll")]
	private static extern bool EmptyClipboard();

	[DllImport("user32.dll")]
	private static extern nint SetClipboardData(uint uFormat, nint hMem);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern uint RegisterClipboardFormatW(string lpszFormat);

	[DllImport("user32.dll")]
	private static extern uint EnumClipboardFormats(uint format);

	[DllImport("user32.dll")]
	private static extern nint GetClipboardData(uint uFormat);

	[DllImport("kernel32.dll")]
	private static extern nint GlobalAlloc(uint uFlags, nuint dwBytes);

	[DllImport("kernel32.dll")]
	private static extern nint GlobalLock(nint hMem);

	[DllImport("kernel32.dll")]
	private static extern bool GlobalUnlock(nint hMem);

	[DllImport("kernel32.dll")]
	private static extern nint GlobalFree(nint hMem);

	[DllImport("kernel32.dll")]
	private static extern nuint GlobalSize(nint hMem);

	private static string BuildCfHtml(string? title, List<string> cols, List<List<string?>> rows, Dictionary<string, CellSpan?>? spans = null, HtmlStyle? style = null, string? messageText = null)
	{
		string text = BuildHtmlTable(title, cols, rows, spans, style, messageText);
		string text2 = "<html xmlns:o=\"urn:schemas-microsoft-com:office:office\" xmlns:x=\"urn:schemas-microsoft-com:office:excel\" xmlns=\"http://www.w3.org/TR/REC-html40\">\r\n<head><meta http-equiv=Content-Type content=\"text/html; charset=utf-8\"><meta name=ProgId content=Excel.Sheet><meta name=Generator content=\"Microsoft Excel 15\"></head>\r\n<body>\r\n<!--StartFragment-->" + text + "<!--EndFragment-->\r\n</body></html>";
		int byteCount = Encoding.UTF8.GetByteCount("Version:0.9\r\nStartHTML:XXXXXXXXXX\r\nEndHTML:XXXXXXXXXX\r\nStartFragment:XXXXXXXXXX\r\nEndFragment:XXXXXXXXXX\r\n");
		byte[] bytes = Encoding.UTF8.GetBytes(text2);
		int num = text2.IndexOf("<!--StartFragment-->", StringComparison.Ordinal);
		int length = text2.IndexOf("<!--EndFragment-->", StringComparison.Ordinal);
		return "Version:0.9\r\nStartHTML:XXXXXXXXXX\r\nEndHTML:XXXXXXXXXX\r\nStartFragment:XXXXXXXXXX\r\nEndFragment:XXXXXXXXXX\r\n".Replace("StartHTML:XXXXXXXXXX", $"StartHTML:{byteCount:D10}").Replace("EndHTML:XXXXXXXXXX", $"EndHTML:{byteCount + bytes.Length:D10}").Replace("StartFragment:XXXXXXXXXX", $"StartFragment:{byteCount + Encoding.UTF8.GetByteCount(text2.Substring(0, num + "<!--StartFragment-->".Length)):D10}")
			.Replace("EndFragment:XXXXXXXXXX", $"EndFragment:{byteCount + Encoding.UTF8.GetByteCount(text2.Substring(0, length)):D10}") + text2;
	}

	private static bool IsShortCodeOrNumber(string val)
	{
		if (string.IsNullOrWhiteSpace(val))
		{
			return true;
		}
		val = val.Trim();
		if (val.Length <= 4)
		{
			return true;
		}
		if (double.TryParse(val, out var _))
		{
			return true;
		}
		if (DateTime.TryParse(val, out var _))
		{
			return true;
		}
		return false;
	}

	private static string BuildHtmlTable(string? title, List<string> cols, List<List<string?>> rows, Dictionary<string, CellSpan?>? spans = null, HtmlStyle? style = null, string? messageText = null)
	{
		HtmlStyle s = style ?? HtmlStyle.Responsive;
		int[] array = cols.Select(delegate(string c, int ci)
		{
			int val = ((rows.Count > 0) ? rows.Max((List<string> r) => (ci < r.Count) ? (r[ci] ?? "").Length : 0) : 0);
			int num6 = Math.Max(c.Length, val);
			return Math.Max(s.MinColPx, Math.Min(400, (int)((double)num6 * 9.0) + 24));
		}).ToArray();
		StringBuilder stringBuilder = new StringBuilder();
		StringBuilder stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler;
		if (!string.IsNullOrWhiteSpace(messageText))
		{
			string value = SecurityElement.Escape(messageText).Replace("\r\n", "<br/>").Replace("\n", "<br/>");
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder3 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(144, 3, stringBuilder2);
			handler.AppendLiteral("<div style=\"font-family:");
			handler.AppendFormatted(s.FontName);
			handler.AppendLiteral(",'Segoe UI',Arial,sans-serif;font-size:");
			handler.AppendFormatted(s.FontPx + 1);
			handler.AppendLiteral("px;");
			handler.AppendLiteral("line-height:1.5;margin-bottom:12px;color:#1E293B;white-space:pre-wrap;\">");
			handler.AppendFormatted(value);
			handler.AppendLiteral("</div>");
			stringBuilder3.Append(ref handler);
		}
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder4 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(226, 3, stringBuilder2);
		handler.AppendLiteral("<table border=\"1\" cellspacing=\"0\" cellpadding=\"0\" width=\"100%\" ");
		handler.AppendLiteral("style=\"border-collapse:collapse;table-layout:auto;width:100%;");
		handler.AppendLiteral("font-family:");
		handler.AppendFormatted(s.FontName);
		handler.AppendLiteral(",'Segoe UI',Calibri,Arial,sans-serif;font-size:");
		handler.AppendFormatted(s.FontPx);
		handler.AppendLiteral("px;line-height:");
		handler.AppendFormatted(s.LineHeight);
		handler.AppendLiteral(";");
		handler.AppendLiteral("border:1px solid #B8CCE4;\">");
		stringBuilder4.Append(ref handler);
		stringBuilder.Append("<colgroup>");
		for (int num = 0; num < cols.Count; num++)
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder5 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(28, 1, stringBuilder2);
			handler.AppendLiteral("<col style=\"min-width:");
			handler.AppendFormatted(array[num]);
			handler.AppendLiteral("px;\"/>");
			stringBuilder5.Append(ref handler);
		}
		stringBuilder.Append("</colgroup>");
		if (!string.IsNullOrWhiteSpace(title))
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder6 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(173, 2, stringBuilder2);
			handler.AppendLiteral("<tr><th colspan=\"");
			handler.AppendFormatted(cols.Count);
			handler.AppendLiteral("\" ");
			handler.AppendLiteral("style=\"background:#1F497D;color:#FFFFFF;font-weight:bold;text-align:center;");
			handler.AppendLiteral("padding:10px 14px;font-size:");
			handler.AppendFormatted(s.FontPx + 2);
			handler.AppendLiteral("px;letter-spacing:0.5px;border:1px solid #1F497D;\">");
			stringBuilder6.Append(ref handler);
			stringBuilder.Append(HtmlEncode(title));
			stringBuilder.Append("</th></tr>");
		}
		stringBuilder.Append("<tr>");
		for (int num2 = 0; num2 < cols.Count; num2++)
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder7 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(152, 3, stringBuilder2);
			handler.AppendLiteral("<th style=\"background:#2E75B6;color:#FFFFFF;font-weight:bold;padding:");
			handler.AppendFormatted(s.Padding);
			handler.AppendLiteral(";");
			handler.AppendLiteral("line-height:");
			handler.AppendFormatted(s.LineHeight);
			handler.AppendLiteral(";text-align:center;border:1px solid #B8CCE4;white-space:nowrap;\">");
			handler.AppendFormatted(HtmlEncode(cols[num2]));
			handler.AppendLiteral("</th>");
			stringBuilder7.Append(ref handler);
		}
		stringBuilder.Append("</tr>");
		for (int num3 = 0; num3 < rows.Count; num3++)
		{
			string value2 = ((num3 % 2 == 0) ? "#FFFFFF" : "#F2F5F9");
			List<string> list = rows[num3];
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder8 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(24, 1, stringBuilder2);
			handler.AppendLiteral("<tr style=\"background:");
			handler.AppendFormatted(value2);
			handler.AppendLiteral("\">");
			stringBuilder8.Append(ref handler);
			for (int num4 = 0; num4 < cols.Count; num4++)
			{
				string key = $"{num3},{num4}";
				if (spans != null && spans.TryGetValue(key, out CellSpan value3) && value3 == null)
				{
					continue;
				}
				string text = ((num4 < list.Count) ? (list[num4] ?? "") : "");
				string value4 = "";
				string value5 = "";
				if (spans != null && spans.TryGetValue(key, out CellSpan value6) && value6 != null)
				{
					if (value6.Colspan > 1)
					{
						value4 = $" colspan=\"{value6.Colspan}\"";
					}
					if (value6.Rowspan > 1)
					{
						value5 = $" rowspan=\"{value6.Rowspan}\"";
					}
				}
				bool num5 = IsShortCodeOrNumber(text);
				string value7 = (num5 ? "center" : "left");
				string value8 = (num5 ? "white-space:nowrap;" : "word-break:normal;overflow-wrap:break-word;");
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder9 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(92, 7, stringBuilder2);
				handler.AppendLiteral("<td");
				handler.AppendFormatted(value4);
				handler.AppendFormatted(value5);
				handler.AppendLiteral(" ");
				handler.AppendLiteral("style=\"padding:");
				handler.AppendFormatted(s.Padding);
				handler.AppendLiteral(";border:1px solid #D9E1F2;line-height:");
				handler.AppendFormatted(s.LineHeight);
				handler.AppendLiteral(";");
				handler.AppendLiteral("text-align:");
				handler.AppendFormatted(value7);
				handler.AppendLiteral(";");
				handler.AppendFormatted(value8);
				handler.AppendLiteral(";color:#1E293B;\">");
				handler.AppendFormatted(HtmlEncode(text));
				handler.AppendLiteral("</td>");
				stringBuilder9.Append(ref handler);
			}
			stringBuilder.Append("</tr>");
		}
		stringBuilder.Append("</table>");
		return stringBuilder.ToString();
	}

	private static string BuildAllStylesPreview(string? title, List<string> cols, List<List<string?>> rows, Dictionary<string, CellSpan?>? spans)
	{
		(string, string, HtmlStyle)[] obj = new(string, string, HtmlStyle)[5]
		{
			("Responsive", "% width + word-wrap — PC &amp; mobile (mặc định)", HtmlStyle.Responsive),
			("Compact", "Font nhỏ 11px, padding hẹp — hiển thị nhiều cột", HtmlStyle.Compact),
			("Comfortable", "Font lớn 13px, padding rộng — đọc dễ màn hình to", HtmlStyle.Comfortable),
			("Fixed", "Pixel cố định + no-wrap — PC, không xuống dòng", HtmlStyle.Fixed),
			("Mobile", "Tối ưu điện thoại — font 11px, cột hẹp nhất", HtmlStyle.Mobile)
		};
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.AppendLine("<!DOCTYPE html><html><head><meta charset='utf-8'/>");
		stringBuilder.AppendLine("<meta name='viewport' content='width=device-width,initial-scale=1'/>");
		stringBuilder.AppendLine("<title>AutoMake Table Preview</title>");
		stringBuilder.AppendLine("<style>body{font-family:Calibri,Arial,sans-serif;margin:16px;background:#F5F5F5}");
		stringBuilder.AppendLine(".preset{background:#fff;border-radius:8px;padding:16px;margin-bottom:24px;box-shadow:0 1px 4px rgba(0,0,0,.12)}");
		stringBuilder.AppendLine(".label{font-size:15px;font-weight:bold;color:#1F497D;margin-bottom:4px}");
		stringBuilder.AppendLine(".desc{font-size:12px;color:#666;margin-bottom:10px}");
		stringBuilder.AppendLine("</style></head><body>");
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(51, 1, stringBuilder2);
		handler.AppendLiteral("<h2 style='color:#1F497D'>AutoMake Table Preview — ");
		handler.AppendFormatted(DateTime.Now, "dd/MM/yyyy HH:mm");
		handler.AppendLiteral("</h2>");
		stringBuilder3.AppendLine(ref handler);
		stringBuilder.AppendLine("<p style='font-size:13px;color:#555'>Thu nhỏ/phóng to cửa sổ để xem hành vi responsive của từng style.</p>");
		(string, string, HtmlStyle)[] array = obj;
		for (int i = 0; i < array.Length; i++)
		{
			var (value, value2, style) = array[i];
			stringBuilder.AppendLine("<div class='preset'>");
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder4 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(25, 1, stringBuilder2);
			handler.AppendLiteral("<div class='label'>");
			handler.AppendFormatted(value);
			handler.AppendLiteral("</div>");
			stringBuilder4.AppendLine(ref handler);
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder5 = stringBuilder2;
			handler = new StringBuilder.AppendInterpolatedStringHandler(24, 1, stringBuilder2);
			handler.AppendLiteral("<div class='desc'>");
			handler.AppendFormatted(value2);
			handler.AppendLiteral("</div>");
			stringBuilder5.AppendLine(ref handler);
			stringBuilder.Append(BuildHtmlTable(title, cols, rows, spans, style));
			stringBuilder.AppendLine("</div>");
		}
		stringBuilder.AppendLine("</body></html>");
		return stringBuilder.ToString();
	}

	private static string BuildTextTable(string? title, List<string> cols, List<List<string?>> rows)
	{
		int[] array = cols.Select((string c, int ci) => Math.Max(c.Length, (rows.Count > 0) ? rows.Max((List<string> r) => (ci < r.Count) ? (r[ci] ?? "").Length : 0) : 0)).ToArray();
		StringBuilder stringBuilder = new StringBuilder();
		if (!string.IsNullOrWhiteSpace(title))
		{
			int val = array.Sum() + array.Length * 3 - 1;
			stringBuilder.AppendLine(title);
			stringBuilder.AppendLine(new string('─', Math.Max(val, title.Length)));
		}
		AppendBorderRow(stringBuilder, array, '┌', '┬', '┐');
		stringBuilder.Append('│');
		for (int num = 0; num < cols.Count; num++)
		{
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder3 = stringBuilder2;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(3, 1, stringBuilder2);
			handler.AppendLiteral(" ");
			handler.AppendFormatted(cols[num].PadRight(array[num]));
			handler.AppendLiteral(" │");
			stringBuilder3.Append(ref handler);
		}
		stringBuilder.AppendLine();
		AppendBorderRow(stringBuilder, array, '├', '┼', '┤');
		foreach (List<string> row in rows)
		{
			stringBuilder.Append('│');
			for (int num2 = 0; num2 < cols.Count; num2++)
			{
				string text = ((num2 < row.Count) ? (row[num2] ?? "") : "");
				StringBuilder stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder4 = stringBuilder2;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(3, 1, stringBuilder2);
				handler.AppendLiteral(" ");
				handler.AppendFormatted(text.PadRight(array[num2]));
				handler.AppendLiteral(" │");
				stringBuilder4.Append(ref handler);
			}
			stringBuilder.AppendLine();
		}
		AppendBorderRow(stringBuilder, array, '└', '┴', '┘');
		return stringBuilder.ToString().TrimEnd();
	}

	private static void AppendBorderRow(StringBuilder sb, int[] widths, char left, char mid, char right)
	{
		sb.Append(left);
		for (int i = 0; i < widths.Length; i++)
		{
			sb.Append(new string('─', widths[i] + 2));
			sb.Append((i < widths.Length - 1) ? mid : right);
		}
		sb.AppendLine();
	}

	private static string BuildMarkdownTable(string? title, List<string> cols, List<List<string?>> rows)
	{
		int[] array = cols.Select((string c, int ci) => Math.Max(c.Length, (rows.Count > 0) ? rows.Max((List<string> r) => (ci < r.Count) ? (r[ci] ?? "").Length : 0) : 0)).ToArray();
		StringBuilder stringBuilder = new StringBuilder();
		if (!string.IsNullOrWhiteSpace(title))
		{
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder3 = stringBuilder2;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(4, 1, stringBuilder2);
			handler.AppendLiteral("**");
			handler.AppendFormatted(title);
			handler.AppendLiteral("**");
			stringBuilder3.AppendLine(ref handler);
		}
		stringBuilder.Append('|');
		for (int num = 0; num < cols.Count; num++)
		{
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder4 = stringBuilder2;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(3, 1, stringBuilder2);
			handler.AppendLiteral(" ");
			handler.AppendFormatted(cols[num].PadRight(array[num]));
			handler.AppendLiteral(" |");
			stringBuilder4.Append(ref handler);
		}
		stringBuilder.AppendLine();
		stringBuilder.Append('|');
		for (int num2 = 0; num2 < cols.Count; num2++)
		{
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder5 = stringBuilder2;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(3, 1, stringBuilder2);
			handler.AppendLiteral(" ");
			handler.AppendFormatted(new string('-', array[num2]));
			handler.AppendLiteral(" |");
			stringBuilder5.Append(ref handler);
		}
		stringBuilder.AppendLine();
		foreach (List<string> row in rows)
		{
			stringBuilder.Append('|');
			for (int num3 = 0; num3 < cols.Count; num3++)
			{
				string text = ((num3 < row.Count) ? (row[num3] ?? "") : "");
				StringBuilder stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder6 = stringBuilder2;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(3, 1, stringBuilder2);
				handler.AppendLiteral(" ");
				handler.AppendFormatted(text.PadRight(array[num3]));
				handler.AppendLiteral(" |");
				stringBuilder6.Append(ref handler);
			}
			stringBuilder.AppendLine();
		}
		return stringBuilder.ToString().TrimEnd();
	}

	private static string BuildFixedWidthTable(string? title, List<string> cols, List<List<string?>> rows)
	{
		int[] array = cols.Select((string c, int ci) => Math.Max(c.Length, (rows.Count > 0) ? rows.Max((List<string> r) => (ci < r.Count) ? (r[ci] ?? "").Length : 0) : 0)).ToArray();
		StringBuilder stringBuilder = new StringBuilder();
		if (!string.IsNullOrWhiteSpace(title))
		{
			stringBuilder.AppendLine(title);
			stringBuilder.AppendLine(new string('=', array.Sum() + array.Length * 2));
		}
		for (int num = 0; num < cols.Count; num++)
		{
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder3 = stringBuilder2;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(0, 2, stringBuilder2);
			handler.AppendFormatted(cols[num].PadRight(array[num]));
			handler.AppendFormatted((num < cols.Count - 1) ? "  " : "");
			stringBuilder3.Append(ref handler);
		}
		stringBuilder.AppendLine();
		for (int num2 = 0; num2 < cols.Count; num2++)
		{
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder4 = stringBuilder2;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(0, 2, stringBuilder2);
			handler.AppendFormatted(new string('-', array[num2]));
			handler.AppendFormatted((num2 < cols.Count - 1) ? "  " : "");
			stringBuilder4.Append(ref handler);
		}
		stringBuilder.AppendLine();
		foreach (List<string> row in rows)
		{
			for (int num3 = 0; num3 < cols.Count; num3++)
			{
				string text = ((num3 < row.Count) ? (row[num3] ?? "") : "");
				StringBuilder stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder5 = stringBuilder2;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(0, 2, stringBuilder2);
				handler.AppendFormatted(text.PadRight(array[num3]));
				handler.AppendFormatted((num3 < cols.Count - 1) ? "  " : "");
				stringBuilder5.Append(ref handler);
			}
			stringBuilder.AppendLine();
		}
		return stringBuilder.ToString().TrimEnd();
	}

	private static string BuildRtfTable(List<string> cols, List<List<string?>> rows)
	{
		int[] widths = cols.Select((string c, int ci) => Math.Max(1200, Math.Max(c.Length, (rows.Count > 0) ? rows.Max((List<string> r) => (ci < r.Count) ? (r[ci] ?? "").Length : 0) : 0) * 100)).ToArray();
		StringBuilder sb = new StringBuilder();
		sb.Append("{\\rtf1\\ansi\\deff0{\\fonttbl{\\f0\\fswiss Arial;}}");
		sb.Append("{\\colortbl;\\red31\\green119\\blue182;}");
		AppendRow(cols, isHeader: true);
		foreach (List<string> row in rows)
		{
			AppendRow(cols.Select((string _, int i) => (i >= row.Count) ? "" : (row[i] ?? "")), isHeader: false);
		}
		sb.Append('}');
		return sb.ToString();
		void AppendRow(IEnumerable<string> cells, bool isHeader)
		{
			sb.Append("\\trowd\\trgaph108\\trleft0");
			int num = 0;
			int[] array = widths;
			foreach (int num2 in array)
			{
				num += num2;
				StringBuilder stringBuilder = sb;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(6, 1, stringBuilder);
				handler.AppendLiteral("\\cellx");
				handler.AppendFormatted(num);
				stringBuilder.Append(ref handler);
			}
			sb.Append("\\pard\\intbl");
			if (isHeader)
			{
				sb.Append("\\cb1\\cf1\\b ");
			}
			foreach (string cell in cells)
			{
				if (isHeader)
				{
					sb.Append("\\b ");
				}
				sb.Append(RtfEncode(cell));
				if (isHeader)
				{
					sb.Append("\\b0");
				}
				sb.Append("\\cell ");
			}
			sb.Append("\\row ");
		}
	}

	private static string RtfEncode(string s)
	{
		StringBuilder stringBuilder = new StringBuilder();
		foreach (char c in s)
		{
			if (c == '\\')
			{
				stringBuilder.Append("\\\\");
			}
			else if (c == '{')
			{
				stringBuilder.Append("\\{");
			}
			else if (c == '}')
			{
				stringBuilder.Append("\\}");
			}
			else if (c > '\u007f')
			{
				StringBuilder stringBuilder2 = stringBuilder;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(3, 1, stringBuilder2);
				handler.AppendLiteral("\\u");
				handler.AppendFormatted((int)c);
				handler.AppendLiteral("?");
				stringBuilder2.Append(ref handler);
			}
			else
			{
				stringBuilder.Append(c);
			}
		}
		return stringBuilder.ToString();
	}

	private static string BuildXmlSpreadsheet(List<string> cols, List<List<string?>> rows)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.AppendLine("<?xml version=\"1.0\"?>");
		stringBuilder.AppendLine("<Workbook xmlns=\"urn:schemas-microsoft-com:office:spreadsheet\"");
		stringBuilder.AppendLine(" xmlns:ss=\"urn:schemas-microsoft-com:office:spreadsheet\">");
		stringBuilder.AppendLine(" <Worksheet ss:Name=\"Sheet1\"><Table>");
		stringBuilder.AppendLine("  <Row>");
		foreach (string col in cols)
		{
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder3 = stringBuilder2;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(46, 1, stringBuilder2);
			handler.AppendLiteral("   <Cell><Data ss:Type=\"String\">");
			handler.AppendFormatted(XmlEncode(col));
			handler.AppendLiteral("</Data></Cell>");
			stringBuilder3.AppendLine(ref handler);
		}
		stringBuilder.AppendLine("  </Row>");
		foreach (List<string> row in rows)
		{
			stringBuilder.AppendLine("  <Row>");
			for (int i = 0; i < cols.Count; i++)
			{
				string s = ((i < row.Count) ? (row[i] ?? "") : "");
				StringBuilder stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder4 = stringBuilder2;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(46, 1, stringBuilder2);
				handler.AppendLiteral("   <Cell><Data ss:Type=\"String\">");
				handler.AppendFormatted(XmlEncode(s));
				handler.AppendLiteral("</Data></Cell>");
				stringBuilder4.AppendLine(ref handler);
			}
			stringBuilder.AppendLine("  </Row>");
		}
		stringBuilder.AppendLine(" </Table></Worksheet></Workbook>");
		return stringBuilder.ToString();
	}

	private static string XmlEncode(string s)
	{
		return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;")
			.Replace("\"", "&quot;");
	}

	private static string HtmlEncode(string s)
	{
		return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;")
			.Replace("\"", "&quot;");
	}

	private static bool TrySetClipboardViaExcel(string? title, List<string> cols, List<List<string?>> rows, Dictionary<string, CellSpan?>? spans, HtmlStyle? style = null)
	{
		string tempPath = Path.Combine(Path.GetTempPath(), $"automake_{Guid.NewGuid():N}.xlsx");
		try
		{
			BuildExcelFile(tempPath, title, cols, rows, spans, style);
		}
		catch
		{
			return false;
		}
		Dictionary<uint, byte[]> saved = new Dictionary<uint, byte[]>();
		Exception threadEx = null;
		Thread thread = new Thread((ThreadStart)delegate
		{
			dynamic val = null;
			dynamic val2 = null;
			try
			{
				Type typeFromProgID = Type.GetTypeFromProgID("Excel.Application");
				if (!(typeFromProgID == null))
				{
					val = Activator.CreateInstance(typeFromProgID);
					dynamic val3 = val;
					val3.Visible = false;
					val3.DisplayAlerts = false;
					val3.ScreenUpdating = false;
					val2 = val3.Workbooks.Open(tempPath, ReadOnly: true, AddToMru: false);
					dynamic val4 = val3.ActiveSheet;
					dynamic val5 = val4.UsedRange;
					val5.Copy();
					Thread.Sleep(200);
					saved = SnapshotClipboard();
					Marshal.ReleaseComObject(val5);
					Marshal.ReleaseComObject(val4);
				}
			}
			catch (Exception ex)
			{
				threadEx = ex;
			}
			finally
			{
				try
				{
					if ((object)val2 != null)
					{
						val2.Close(false);
						Marshal.ReleaseComObject((object)val2);
					}
				}
				catch
				{
				}
				try
				{
					if ((object)val != null)
					{
						val.Quit();
						Marshal.ReleaseComObject((object)val);
					}
				}
				catch
				{
				}
			}
		});
		thread.SetApartmentState(ApartmentState.STA);
		thread.Start();
		thread.Join(TimeSpan.FromSeconds(30.0));
		try
		{
			File.Delete(tempPath);
		}
		catch
		{
		}
		if (threadEx != null || saved.Count == 0)
		{
			return false;
		}
		if (!OpenClipboard(IntPtr.Zero))
		{
			return false;
		}
		try
		{
			EmptyClipboard();
			foreach (KeyValuePair<uint, byte[]> item in saved)
			{
				PutHGlobal(item.Key, item.Value);
			}
			return true;
		}
		finally
		{
			CloseClipboard();
		}
	}

	private static Dictionary<uint, byte[]> SnapshotClipboard()
	{
		Dictionary<uint, byte[]> dictionary = new Dictionary<uint, byte[]>();
		uint num = RegisterClipboardFormatW("XML Spreadsheet");
		uint num2 = RegisterClipboardFormatW("HTML Format");
		uint[] array = new uint[3] { num, num2, 13u };
		if (!OpenClipboard(IntPtr.Zero))
		{
			return dictionary;
		}
		try
		{
			uint[] array2 = array;
			foreach (uint num3 in array2)
			{
				nint clipboardData = GetClipboardData(num3);
				if (clipboardData == IntPtr.Zero)
				{
					continue;
				}
				long num4 = (long)GlobalSize(clipboardData);
				if ((num4 <= 0 || num4 > 10000000) ? true : false)
				{
					continue;
				}
				nint num5 = GlobalLock(clipboardData);
				if (num5 != IntPtr.Zero)
				{
					try
					{
						byte[] array3 = new byte[num4];
						Marshal.Copy(num5, array3, 0, (int)num4);
						dictionary[num3] = array3;
					}
					finally
					{
						GlobalUnlock(clipboardData);
					}
				}
			}
			return dictionary;
		}
		finally
		{
			CloseClipboard();
		}
	}

	private static void BuildExcelFile(string path, string? title, List<string> cols, List<List<string?>> rows, Dictionary<string, CellSpan?>? spans, HtmlStyle? style = null)
	{
		HtmlStyle htmlStyle = style ?? HtmlStyle.Responsive;
		using XLWorkbook xLWorkbook = new XLWorkbook();
		IXLWorksheet iXLWorksheet = xLWorkbook.Worksheets.Add("Sheet1");
		int num = 1;
		if (!string.IsNullOrWhiteSpace(title))
		{
			IXLCell iXLCell = iXLWorksheet.Cell(num, 1);
			iXLCell.Value = title;
			iXLCell.Style.Font.Bold = true;
			iXLCell.Style.Font.FontColor = XLColor.White;
			iXLCell.Style.Font.FontName = htmlStyle.FontName;
			iXLCell.Style.Font.FontSize = htmlStyle.FontPx;
			iXLCell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1F497D");
			iXLCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
			if (cols.Count > 1)
			{
				iXLWorksheet.Range(num, 1, num, cols.Count).Merge();
			}
			num++;
		}
		for (int i = 0; i < cols.Count; i++)
		{
			IXLCell iXLCell2 = iXLWorksheet.Cell(num, i + 1);
			iXLCell2.Value = cols[i];
			iXLCell2.Style.Font.Bold = true;
			iXLCell2.Style.Font.FontColor = XLColor.White;
			iXLCell2.Style.Font.FontName = htmlStyle.FontName;
			iXLCell2.Style.Font.FontSize = htmlStyle.FontPx;
			iXLCell2.Style.Fill.BackgroundColor = XLColor.FromHtml("#2E75B6");
			iXLCell2.Style.Alignment.WrapText = false;
			iXLCell2.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
		}
		num++;
		int num2 = 0;
		while (num2 < rows.Count)
		{
			for (int j = 0; j < cols.Count; j++)
			{
				string key = $"{num2},{j}";
				if (spans == null || !spans.TryGetValue(key, out CellSpan value) || value != null)
				{
					string text = ((j < rows[num2].Count) ? (rows[num2][j] ?? "") : "");
					IXLCell iXLCell3 = iXLWorksheet.Cell(num, j + 1);
					iXLCell3.Value = text;
					iXLCell3.Style.Font.FontName = htmlStyle.FontName;
					iXLCell3.Style.Font.FontSize = htmlStyle.FontPx;
					if (spans != null && spans.TryGetValue(key, out CellSpan value2) && value2 != null && (value2.Colspan > 1 || value2.Rowspan > 1))
					{
						iXLWorksheet.Range(num, j + 1, num + value2.Rowspan - 1, j + value2.Colspan).Merge();
					}
				}
			}
			num2++;
			num++;
		}
		IXLRange iXLRange = iXLWorksheet.RangeUsed();
		if (iXLRange != null)
		{
			iXLRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
			iXLRange.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
			iXLRange.Style.Border.OutsideBorderColor = XLColor.FromHtml("#B8CCE4");
			iXLRange.Style.Border.InsideBorderColor = XLColor.FromHtml("#B8CCE4");
		}
		for (int k = 1; k <= cols.Count; k++)
		{
			int length = cols[k - 1].Length;
			for (int l = 0; l < rows.Count; l++)
			{
				string text2 = ((k - 1 < rows[l].Count) ? (rows[l][k - 1] ?? "") : "");
				if (text2.Length > length)
				{
					length = text2.Length;
				}
			}
			iXLWorksheet.Column(k).Width = Math.Max(10, Math.Min(50, length + 5));
		}
		xLWorkbook.SaveAs(path);
	}
}
