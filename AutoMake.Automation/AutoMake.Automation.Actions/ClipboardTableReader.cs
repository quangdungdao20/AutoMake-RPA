using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using InputSimulatorStandard;
using InputSimulatorStandard.Native;
using AutoMake.Automation.Native;

namespace AutoMake.Automation.Actions;

public static class ClipboardTableReader
{
	private readonly record struct ParsedCell(string Text, int Colspan, int Rowspan);

	private static readonly InputSimulator Input = new InputSimulator();

	private static readonly Regex TableRegex = new Regex("<table\\b[\\s\\S]*?</table>", RegexOptions.IgnoreCase | RegexOptions.Compiled);

	private static readonly Regex RowRegex = new Regex("<tr\\b[^>]*>([\\s\\S]*?)</tr>", RegexOptions.IgnoreCase | RegexOptions.Compiled);

	private static readonly Regex CellRegex = new Regex("<(?:td|th)\\b([^>]*)>([\\s\\S]*?)</(?:td|th)>", RegexOptions.IgnoreCase | RegexOptions.Compiled);

	private static readonly Regex AttributeRegex = new Regex("(?<name>colspan|rowspan)\\s*=\\s*['\"]?(?<value>\\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

	private static readonly Regex HtmlTagRegex = new Regex("<[^>]+>", RegexOptions.Compiled);

	private static readonly Regex WhitespaceRegex = new Regex("\\s+", RegexOptions.Compiled);

	public static ClipboardTableResult Capture(int? focusX, int? focusY, int regionX, int regionY, int regionWidth, int regionHeight, int? selectionStartX, int? selectionStartY, int? selectionEndX, int? selectionEndY, bool selectionIncludesHeader, bool clickTarget, bool selectAll, CancellationToken ct = default(CancellationToken))
	{
		ct.ThrowIfCancellationRequested();
		ClearClipboard();
		bool flag = regionWidth > 1 && regionHeight > 1;
		bool flag2 = selectionStartX.HasValue && selectionStartY.HasValue && selectionEndX.HasValue && selectionEndY.HasValue && (Math.Abs(selectionEndX.Value - selectionStartX.Value) >= 2 || Math.Abs(selectionEndY.Value - selectionStartY.Value) >= 2);
		if (selectAll && flag2)
		{
			int startX = selectionStartX.Value;
			int startY = selectionStartY.Value;
			int value = selectionEndX.Value;
			int value2 = selectionEndY.Value;
			if (selectionIncludesHeader)
			{
				if (UiaGridHeaderReader.TryGetHeaderGeometry(regionX, regionY, regionWidth, regionHeight, out var geometry))
				{
					startX = geometry.FirstColumnCenterX;
					startY = Math.Min(value2, geometry.Bottom + Math.Max(6, geometry.Height / 2));
				}
				else
				{
					startY = Math.Min(value2, regionY + Math.Clamp((int)Math.Round((double)regionHeight * 0.08), 28, 56));
				}
			}
			SelectGridRegion(startX, startY, value, value2);
		}
		else if (flag && selectAll)
		{
			SelectGridRegionFromBounds(regionX, regionY, regionWidth, regionHeight);
		}
		else if (focusX.HasValue && focusY.HasValue)
		{
			Win32Api.SendAbsoluteMove(focusX.Value, focusY.Value);
			Thread.Sleep(180);
			Win32Api.ActivateWindowUnderCursor();
			if (clickTarget)
			{
				Win32Api.SendAbsoluteClick(focusX.Value, focusY.Value, 2u, 4u);
				Thread.Sleep(180);
			}
		}
		ct.ThrowIfCancellationRequested();
		if (selectAll && !flag && !flag2)
		{
			Input.Keyboard.ModifiedKeyStroke(VirtualKeyCode.CONTROL, VirtualKeyCode.VK_A);
			Thread.Sleep(150);
		}
		Input.Keyboard.ModifiedKeyStroke(VirtualKeyCode.CONTROL, VirtualKeyCode.VK_C);
		ClipboardTableResult clipboardTableResult = null;
		for (int i = 0; i < 60; i++)
		{
			if (clipboardTableResult != null)
			{
				break;
			}
			ct.ThrowIfCancellationRequested();
			Thread.Sleep(50);
			clipboardTableResult = ReadClipboard();
		}
		return clipboardTableResult ?? ClipboardTableResult.Failure("KhÃ\u00b4ng Ä‘á»\u008dc Ä‘Æ°á»£c báº£ng tá»« Clipboard. Kiá»ƒm tra Grid cÃ³ há»— trá»£ Ctrl+C/Copy hay khÃ\u00b4ng.");
	}

	private static void SelectGridRegionFromBounds(int x, int y, int width, int height)
	{
		int num = Math.Clamp((int)Math.Round((double)width * 0.05), 36, 72);
		int num2 = Math.Clamp((int)Math.Round((double)height * 0.08), 28, 56);
		SelectGridRegion(x + num, y + num2, Math.Max(x + num, x + width - 6), Math.Max(y + num2, y + height - 6));
	}

	private static void SelectGridRegion(int startX, int startY, int endX, int endY)
	{
		Win32Api.GetCursorPos(out var lpPoint);
		try
		{
			Win32Api.SendAbsoluteMove(startX, startY);
			Win32Api.ActivateWindowUnderCursor();
			Thread.Sleep(50);
			Win32Api.SendAbsoluteButtonEvent(startX, startY, 2u);
			Thread.Sleep(30);
			Win32Api.SendAbsoluteMove(endX, endY);
			Thread.Sleep(30);
			Win32Api.SendAbsoluteButtonEvent(endX, endY, 4u);
			Thread.Sleep(80);
		}
		finally
		{
			Win32Api.SendAbsoluteMove(lpPoint.X, lpPoint.Y);
		}
	}

	private static void ClearClipboard()
	{
		RunSta(delegate
		{
			try
			{
				Clipboard.Clear();
			}
			catch
			{
			}
		});
	}

	private static ClipboardTableResult? ReadClipboard()
	{
		ClipboardTableResult result = null;
		RunSta(delegate
		{
			try
			{
				IDataObject dataObject = Clipboard.GetDataObject();
				if (dataObject != null)
				{
					string text = ReadHtml(dataObject);
					if (!string.IsNullOrWhiteSpace(text))
					{
						OcrTableLayout ocrTableLayout = ParseHtmlTable(text);
						if (ocrTableLayout != null && ocrTableLayout.Rows.Count > 0)
						{
							result = ClipboardTableResult.Success(ocrTableLayout, ocrTableLayout.ToTsv(), "HTML");
							return;
						}
					}
					string text2 = Clipboard.GetText();
					if (!string.IsNullOrWhiteSpace(text2))
					{
						OcrTableLayout ocrTableLayout2 = ParseTsv(text2);
						if (ocrTableLayout2.Rows.Count > 0)
						{
							result = ClipboardTableResult.Success(ocrTableLayout2, ocrTableLayout2.ToTsv(), "TSV");
						}
					}
				}
			}
			catch
			{
			}
		});
		return result;
	}

	private static string? ReadHtml(IDataObject data)
	{
		if (!data.GetDataPresent("HTML Format"))
		{
			return null;
		}
		object data2 = data.GetData("HTML Format");
		if (!(data2 is string result))
		{
			if (!(data2 is byte[] bytes))
			{
				if (data2 is MemoryStream memoryStream)
				{
					return Decode(memoryStream.ToArray());
				}
				return null;
			}
			return Decode(bytes);
		}
		return result;
	}

	private static string Decode(byte[] bytes)
	{
		string text = Encoding.UTF8.GetString(bytes);
		if (!text.Contains("<", StringComparison.Ordinal))
		{
			return Encoding.Default.GetString(bytes);
		}
		return text;
	}

	internal static OcrTableLayout? ParseHtmlTable(string html)
	{
		string value = TableRegex.Match(html).Value;
		string input = (string.IsNullOrWhiteSpace(value) ? html : value);
		MatchCollection matchCollection = RowRegex.Matches(input);
		if (matchCollection.Count == 0)
		{
			return null;
		}
		List<List<ParsedCell>> list = new List<List<ParsedCell>>();
		foreach (Match item in matchCollection)
		{
			List<ParsedCell> list2 = new List<ParsedCell>();
			foreach (Match item2 in CellRegex.Matches(item.Groups[1].Value))
			{
				Dictionary<string, int> dictionary = ParseAttributes(item2.Groups[1].Value);
				string text = CleanCellText(item2.Groups[2].Value);
				list2.Add(new ParsedCell(text, Math.Max(1, dictionary.GetValueOrDefault("colspan", 1)), Math.Max(1, dictionary.GetValueOrDefault("rowspan", 1))));
			}
			if (list2.Count > 0)
			{
				list.Add(list2);
			}
		}
		if (list.Count != 0)
		{
			return BuildLayout(list);
		}
		return null;
	}

	internal static OcrTableLayout ParseTsv(string text)
	{
		List<string[]> list = (from line in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n', StringSplitOptions.RemoveEmptyEntries)
			select line.Split('\t')).ToList();
		int columnCount = Math.Max(1, list.DefaultIfEmpty(Array.Empty<string>()).Max((string[] row) => row.Length));
		List<OcrTableRow> list2 = new List<OcrTableRow>(list.Count);
		foreach (string[] item in list)
		{
			OcrTableRow ocrTableRow = new OcrTableRow();
			for (int num = 0; num < item.Length; num++)
			{
				string text2 = item[num].Trim();
				if (text2.Length != 0)
				{
					ocrTableRow.Cells.Add(new OcrTableCell
					{
						Column = num,
						Text = text2
					});
				}
			}
			list2.Add(ocrTableRow);
		}
		return new OcrTableLayout(columnCount, list2);
	}

	private static OcrTableLayout BuildLayout(List<List<ParsedCell>> sourceRows)
	{
		HashSet<(int, int)> hashSet = new HashSet<(int, int)>();
		List<OcrTableRow> list = new List<OcrTableRow>(sourceRows.Count);
		int num = 1;
		for (int i = 0; i < sourceRows.Count; i++)
		{
			OcrTableRow ocrTableRow = new OcrTableRow();
			int j = 0;
			foreach (ParsedCell item in sourceRows[i])
			{
				for (; hashSet.Contains((i, j)); j++)
				{
				}
				int num2 = Math.Max(1, item.Colspan);
				int num3 = Math.Max(1, item.Rowspan);
				ocrTableRow.Cells.Add(new OcrTableCell
				{
					Column = j,
					Text = item.Text,
					Colspan = num2,
					Rowspan = num3
				});
				for (int k = i; k < i + num3; k++)
				{
					for (int l = j; l < j + num2; l++)
					{
						hashSet.Add((k, l));
					}
				}
				j += num2;
				num = Math.Max(num, j);
			}
			list.Add(ocrTableRow);
		}
		return new OcrTableLayout(num, list);
	}

	private static Dictionary<string, int> ParseAttributes(string attributes)
	{
		Dictionary<string, int> dictionary = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
		foreach (Match item in AttributeRegex.Matches(attributes))
		{
			if (int.TryParse(item.Groups["value"].Value, out var result))
			{
				dictionary[item.Groups["name"].Value] = result;
			}
		}
		return dictionary;
	}

	private static string CleanCellText(string value)
	{
		value = Regex.Replace(value, "<br\\s*/?>", "\n", RegexOptions.IgnoreCase);
		value = HtmlTagRegex.Replace(value, " ");
		value = WebUtility.HtmlDecode(value);
		return WhitespaceRegex.Replace(value, " ").Trim();
	}

	private static void RunSta(Action action)
	{
		Exception error = null;
		Thread thread = new Thread((ThreadStart)delegate
		{
			try
			{
				action();
			}
			catch (Exception ex)
			{
				error = ex;
			}
		});
		thread.SetApartmentState(ApartmentState.STA);
		thread.Start();
		thread.Join();
		if (error != null)
		{
			throw error;
		}
	}
}
