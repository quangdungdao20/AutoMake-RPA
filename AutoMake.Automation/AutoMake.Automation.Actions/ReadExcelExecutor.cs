using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ClosedXML.Excel;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Automation.Actions;

public class ReadExcelExecutor(IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.ReadExcel;

	public Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		object value;
		string text = variables.Resolve((!step.Parameters.TryGetValue("filePath", out value)) ? "" : (value?.ToString() ?? ""));
		object value2;
		string sheetName = variables.Resolve((!step.Parameters.TryGetValue("sheetName", out value2)) ? "" : (value2?.ToString() ?? ""));
		object value3;
		string readMode = ((!step.Parameters.TryGetValue("readMode", out value3)) ? null : value3?.ToString()) ?? "Table";
		if (!File.Exists(text))
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, "File không tồn tại: " + text));
		}
		try
		{
			return Task.FromResult(ReadClosedXml(step, text, sheetName, readMode, sw));
		}
		catch (Exception ex)
		{
			try
			{
				return Task.FromResult(ReadViaExcel(step, text, sheetName, readMode, sw));
			}
			catch (Exception ex2)
			{
				return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Lỗi đọc Excel: " + ex.Message + " — đọc qua ứng dụng Excel cũng lỗi: " + ex2.Message, ex));
			}
		}
	}

	private StepResult ReadClosedXml(WorkflowStep step, string filePath, string sheetName, string readMode, Stopwatch sw)
	{
		using XLWorkbook xLWorkbook = TableFileReader.OpenWorkbook(filePath);
		IXLWorksheet iXLWorksheet = (string.IsNullOrWhiteSpace(sheetName) ? xLWorkbook.Worksheet(1) : xLWorkbook.Worksheet(sheetName));
		if (readMode.Equals("Cell", StringComparison.OrdinalIgnoreCase))
		{
			object value;
			string text = variables.Resolve((!step.Parameters.TryGetValue("cell", out value)) ? "A1" : (value?.ToString() ?? "A1")).Trim();
			if (string.IsNullOrEmpty(text))
			{
				text = "A1";
			}
			object value2;
			string text2 = ((!step.Parameters.TryGetValue("outputVariable", out value2)) ? null : value2?.ToString());
			if (string.IsNullOrWhiteSpace(text2))
			{
				text2 = "excelCellValue";
			}
			string formattedString = iXLWorksheet.Cell(text).GetFormattedString();
			variables.Set(text2, formattedString);
			variables.Set("excelTable", formattedString);
			variables.Set("excelGeneratedColumnLabels", false);
			StepResult stepResult = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
			stepResult.Outputs[text2] = formattedString;
			return stepResult;
		}
		object value3;
		bool flag = step.Parameters.TryGetValue("hasHeader", out value3);
		if (flag)
		{
			string text3 = value3?.ToString();
			bool flag2 = ((text3 == "true" || text3 == "True") ? true : false);
			flag = flag2;
		}
		bool flag3 = flag;
		object value4;
		string text4 = variables.Resolve((!step.Parameters.TryGetValue("range", out value4)) ? "" : (value4?.ToString() ?? ""));
		IXLRange range = (string.IsNullOrWhiteSpace(text4) ? iXLWorksheet.RangeUsed() : iXLWorksheet.Range(text4));
		if (range == null)
		{
			return StepResult.Fail(step.Id, step.Name, "Sheet trống hoặc range không hợp lệ");
		}
		List<IXLRangeRow> list = range.RowsUsed().ToList();
		if (list.Count == 0)
		{
			return StepResult.Fail(step.Id, step.Name, "Không có dữ liệu trong range");
		}
		int colCount = list.Max((IXLRangeRow r) => r.CellsUsed().Any() ? (r.CellsUsed().Max((IXLCell c) => c.Address.ColumnNumber) - range.FirstCell().Address.ColumnNumber + 1) : 0);
		List<string> list2;
		List<List<string>> list3;
		if (flag3)
		{
			list2 = (from c in list[0].Cells(1, colCount)
				select c.GetString()).ToList();
			list3 = (from r in list.Skip(1)
				select (from c in r.Cells(1, colCount)
					select c.GetString()).ToList()).ToList();
		}
		else
		{
			list2 = Enumerable.Range(1, colCount).Select(ExcelColumnName).ToList();
			list3 = list.Select((IXLRangeRow r) => (from c in r.Cells(1, colCount)
				select c.GetString()).ToList()).ToList();
		}
		string title = (string.IsNullOrWhiteSpace(sheetName) ? iXLWorksheet.Name : sheetName);
		variables.SetTableData(title, list2, list3);
		string name = NormalizeVariableName(step.Parameters.GetValueOrDefault("rowCountVariable"), "excelRowCount");
		string name2 = NormalizeVariableName(step.Parameters.GetValueOrDefault("colCountVariable"), "excelColCount");
		string name3 = NormalizeVariableName(step.Parameters.GetValueOrDefault("tableVariable"), "excelTable");
		string name4 = NormalizeVariableName(step.Parameters.GetValueOrDefault("sheetNameVariable"), "excelSheetName");
		string value5 = SerializeTable(list2, list3, flag3);
		variables.Set("excelRowCount", list3.Count);
		variables.Set(name, list3.Count);
		variables.Set("excelColCount", list2.Count);
		variables.Set(name2, list2.Count);
		variables.Set("excelSheetName", iXLWorksheet.Name);
		variables.Set(name4, iXLWorksheet.Name);
		variables.Set("excelGeneratedColumnLabels", !flag3);
		variables.Set("excelTable", value5);
		variables.Set(name3, value5);
		return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
	}

	private static string ExcelColumnName(int column)
	{
		string text = string.Empty;
		while (column > 0)
		{
			column--;
			text = (char)(65 + column % 26) + text;
			column /= 26;
		}
		return text;
	}

	private static string NormalizeVariableName(object? value, string fallback)
	{
		string text = value?.ToString()?.Trim() ?? string.Empty;
		if (text.StartsWith("{{", StringComparison.Ordinal) && text.EndsWith("}}", StringComparison.Ordinal))
		{
			string text2 = text;
			text = text2.Substring(2, text2.Length - 2 - 2).Trim();
		}
		if (text.Equals("excelrowcount", StringComparison.OrdinalIgnoreCase))
		{
			return "excelRowCount";
		}
		if (text.Equals("excelcolcount", StringComparison.OrdinalIgnoreCase))
		{
			return "excelColCount";
		}
		if (text.Equals("exceltable", StringComparison.OrdinalIgnoreCase))
		{
			return "excelTable";
		}
		if (text.Equals("excelsheetname", StringComparison.OrdinalIgnoreCase))
		{
			return "excelSheetName";
		}
		if (!string.IsNullOrWhiteSpace(text))
		{
			return text;
		}
		return fallback;
	}

	private static string SerializeTable(List<string> columns, List<List<string?>> rows, bool includeHeader = true)
	{
		List<string> list = new List<string>();
		if (includeHeader)
		{
			list.Add(string.Join("\t", columns.Select(CellText)));
		}
		list.AddRange(rows.Select((List<string> row) => string.Join("\t", from index in Enumerable.Range(0, columns.Count)
			select CellText((index < row.Count) ? row[index] : null))));
		return string.Join(Environment.NewLine, list);
		static string CellText(string? value)
		{
			return (value ?? string.Empty).Replace("\r\n", " ").Replace("\r", " ").Replace("\n", " ")
				.Replace("\t", " ");
		}
	}

	private StepResult ReadViaExcel(WorkflowStep step, string filePath, string sheetName, string readMode, Stopwatch sw)
	{
		if (readMode.Equals("Cell", StringComparison.OrdinalIgnoreCase))
		{
			object value;
			string text = variables.Resolve((!step.Parameters.TryGetValue("cell", out value)) ? "A1" : (value?.ToString() ?? "A1")).Trim();
			if (string.IsNullOrEmpty(text))
			{
				text = "A1";
			}
			object value2;
			string text2 = ((!step.Parameters.TryGetValue("outputVariable", out value2)) ? null : value2?.ToString());
			if (string.IsNullOrWhiteSpace(text2))
			{
				text2 = "excelCellValue";
			}
			string value3 = ExcelComReader.ReadCell(filePath, sheetName, text);
			variables.Set(text2, value3);
			StepResult stepResult = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
			stepResult.Outputs[text2] = value3;
			return stepResult;
		}
		object value4;
		bool flag = step.Parameters.TryGetValue("hasHeader", out value4);
		if (flag)
		{
			string text3 = value4?.ToString();
			bool flag2 = ((text3 == "true" || text3 == "True") ? true : false);
			flag = flag2;
		}
		bool flag3 = flag;
		object value5;
		string range = variables.Resolve((!step.Parameters.TryGetValue("range", out value5)) ? "" : (value5?.ToString() ?? ""));
		var (list, list2) = ExcelComReader.ReadTable(filePath, sheetName, flag3, range);
		if (list.Count == 0)
		{
			return StepResult.Fail(step.Id, step.Name, "Không có dữ liệu trong sheet/range");
		}
		string text4 = (string.IsNullOrWhiteSpace(sheetName) ? ExcelComReader.ReadFirstSheetName(filePath) : sheetName);
		variables.SetTableData(text4, list, list2);
		string name = NormalizeVariableName(step.Parameters.GetValueOrDefault("rowCountVariable"), "excelRowCount");
		string name2 = NormalizeVariableName(step.Parameters.GetValueOrDefault("colCountVariable"), "excelColCount");
		string name3 = NormalizeVariableName(step.Parameters.GetValueOrDefault("tableVariable"), "excelTable");
		string name4 = NormalizeVariableName(step.Parameters.GetValueOrDefault("sheetNameVariable"), "excelSheetName");
		string value6 = SerializeTable(list, list2, flag3);
		variables.Set("excelRowCount", list2.Count);
		variables.Set(name, list2.Count);
		variables.Set("excelColCount", list.Count);
		variables.Set(name2, list.Count);
		variables.Set("excelSheetName", text4);
		variables.Set(name4, text4);
		variables.Set("excelGeneratedColumnLabels", !flag3);
		variables.Set("excelTable", value6);
		variables.Set(name3, value6);
		return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
	}
}
