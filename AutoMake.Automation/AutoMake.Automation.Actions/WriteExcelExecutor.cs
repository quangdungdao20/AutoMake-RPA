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

public class WriteExcelExecutor(IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.WriteExcel;

	public Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		ct.ThrowIfCancellationRequested();
		string text = variables.Resolve(step.Parameters.GetValueOrDefault("filePath")?.ToString() ?? "").Trim();
		string text2 = variables.Resolve(step.Parameters.GetValueOrDefault("sheetName")?.ToString() ?? "Sheet1").Trim();
		bool flag = IsTrue(step.Parameters.GetValueOrDefault("includeHeader"), defaultValue: true);
		bool flag2 = IsTrue(step.Parameters.GetValueOrDefault("overwrite"), defaultValue: true);
		string text3 = step.Parameters.GetValueOrDefault("writeMode")?.ToString() ?? "Table";
		if (string.IsNullOrWhiteSpace(text))
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Chưa chọn đường dẫn file Excel đầu ra"));
		}
		if (!string.Equals(Path.GetExtension(text), ".xlsx", StringComparison.OrdinalIgnoreCase))
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, "File đầu ra phải có đuôi .xlsx"));
		}
		if (text3.Equals("Cell", StringComparison.OrdinalIgnoreCase))
		{
			return Task.FromResult(WriteCell(step, text, string.IsNullOrWhiteSpace(text2) ? "Sheet1" : text2, stopwatch));
		}
		string text4 = step.Parameters.GetValueOrDefault("tableInput")?.ToString() ?? "";
		string text5 = variables.Resolve(text4);
		string text6;
		List<string> list;
		List<List<string>> list2;
		if (string.IsNullOrWhiteSpace(text5) || (text4.Contains("{{", StringComparison.Ordinal) && text5 == text4))
		{
			(text6, list, list2) = variables.GetTableData();
		}
		else
		{
			(List<string> Columns, List<List<string?>> Rows) tuple2 = ParseTableText(text5);
			list = tuple2.Columns;
			list2 = tuple2.Rows;
			text6 = text2;
		}
		if (list == null || list.Count <= 0 || list2 == null)
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Chưa có dữ liệu bảng. Hãy chạy Read Excel trước Write Excel"));
		}
		string fullPath = Path.GetFullPath(text);
		if (File.Exists(fullPath) && !flag2)
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, "File đã tồn tại: " + fullPath));
		}
		string directoryName = Path.GetDirectoryName(fullPath);
		if (!string.IsNullOrWhiteSpace(directoryName))
		{
			Directory.CreateDirectory(directoryName);
		}
		string sheetName = (string.IsNullOrWhiteSpace(text2) ? (text6 ?? "Sheet1") : text2);
		bool includeHeader = flag && !AreGeneratedExcelColumnLabels(list);
		try
		{
			try
			{
				WriteTableClosedXml(fullPath, sheetName, includeHeader, list, list2);
			}
			catch (Exception ex)
			{
				try
				{
					ExcelComWriter.WriteTable(fullPath, sheetName, includeHeader, list, list2);
				}
				catch (Exception ex2)
				{
					return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Lỗi ghi Excel: " + ex.Message + " — ghi qua ứng dụng Excel cũng lỗi: " + ex2.Message, ex));
				}
			}
			variables.Set("excelOutputPath", fullPath);
			variables.Set("excelWrittenRows", list2.Count);
			StepResult stepResult = StepResult.Ok(step.Id, step.Name, stopwatch.Elapsed);
			stepResult.Outputs["excelOutputPath"] = fullPath;
			stepResult.Outputs["excelWrittenRows"] = list2.Count;
			return Task.FromResult(stepResult);
		}
		catch (Exception ex3)
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Lỗi ghi Excel: " + ex3.Message, ex3));
		}
	}

	private static void WriteTableClosedXml(string fullPath, string sheetName, bool includeHeader, List<string> columns, List<List<string?>> rows)
	{
		using XLWorkbook xLWorkbook = new XLWorkbook();
		IXLWorksheet iXLWorksheet = xLWorkbook.Worksheets.Add(sheetName);
		int num = (includeHeader ? 1 : 0);
		if (includeHeader)
		{
			for (int i = 0; i < columns.Count; i++)
			{
				iXLWorksheet.Cell(1, i + 1).Value = columns[i];
			}
		}
		for (int j = 0; j < rows.Count; j++)
		{
			for (int k = 0; k < columns.Count; k++)
			{
				iXLWorksheet.Cell(j + num + 1, k + 1).Value = ((k < rows[j].Count) ? (rows[j][k] ?? "") : "");
			}
		}
		iXLWorksheet.ColumnsUsed().AdjustToContents();
		TableFileReader.SaveWorkbook(xLWorkbook, fullPath);
	}

	private StepResult WriteCell(WorkflowStep step, string filePath, string sheetName, Stopwatch sw)
	{
		string text = variables.Resolve(step.Parameters.GetValueOrDefault("cell")?.ToString() ?? "A1").Trim();
		if (string.IsNullOrEmpty(text))
		{
			text = "A1";
		}
		string text2 = variables.Resolve(step.Parameters.GetValueOrDefault("value")?.ToString() ?? "");
		string fullPath = Path.GetFullPath(filePath);
		string directoryName = Path.GetDirectoryName(fullPath);
		if (!string.IsNullOrWhiteSpace(directoryName))
		{
			Directory.CreateDirectory(directoryName);
		}
		try
		{
			try
			{
				using XLWorkbook xLWorkbook = (File.Exists(fullPath) ? TableFileReader.OpenWorkbook(fullPath) : new XLWorkbook());
				(xLWorkbook.Worksheets.TryGetWorksheet(sheetName, out var worksheet) ? worksheet : xLWorkbook.Worksheets.Add(sheetName)).Cell(text).Value = text2;
				TableFileReader.SaveWorkbook(xLWorkbook, fullPath);
			}
			catch (Exception ex)
			{
				try
				{
					ExcelComWriter.WriteCell(fullPath, sheetName, text, text2);
				}
				catch (Exception ex2)
				{
					return StepResult.Fail(step.Id, step.Name, "Lỗi ghi ô Excel: " + ex.Message + " — ghi qua ứng dụng Excel cũng lỗi: " + ex2.Message, ex);
				}
			}
			variables.Set("excelOutputPath", fullPath);
			StepResult stepResult = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
			stepResult.Outputs["excelOutputPath"] = fullPath;
			return stepResult;
		}
		catch (Exception ex3)
		{
			return StepResult.Fail(step.Id, step.Name, "Lỗi ghi ô Excel: " + ex3.Message, ex3);
		}
	}

	private static (List<string> Columns, List<List<string?>> Rows) ParseTableText(string text)
	{
		List<string> list = (from line in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n', StringSplitOptions.RemoveEmptyEntries)
			select line.TrimEnd()).ToList();
		if (list.Count == 0)
		{
			return (Columns: new List<string>(), Rows: new List<List<string>>());
		}
		char delimiter = (list.Any((string line) => line.Contains('\t')) ? '\t' : (list.Any((string line) => line.Contains(';')) ? ';' : (list.Any((string line) => line.Contains('|')) ? '|' : ',')));
		List<List<string>> list2 = list.Select((string line) => (from cell in line.Split(delimiter)
			select cell.Trim()).ToList()).ToList();
		int columnCount = list2.Max((List<string> row) => row.Count);
		if (columnCount == 0)
		{
			return (Columns: new List<string>(), Rows: new List<List<string>>());
		}
		List<string> list3 = list2[0];
		while (list3.Count < columnCount)
		{
			list3.Add(ExcelColumnName(list3.Count + 1));
		}
		List<List<string>> item = list2.Skip(1).Select(delegate(List<string> row)
		{
			while (row.Count < columnCount)
			{
				row.Add("");
			}
			return row;
		}).ToList();
		return (Columns: list3, Rows: item);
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

	private static bool AreGeneratedExcelColumnLabels(List<string> columns)
	{
		if (columns.Count == 0)
		{
			return false;
		}
		for (int i = 0; i < columns.Count; i++)
		{
			if (!string.Equals(columns[i]?.Trim(), ExcelColumnName(i + 1), StringComparison.OrdinalIgnoreCase))
			{
				return false;
			}
		}
		return true;
	}

	private static bool IsTrue(object? value, bool defaultValue)
	{
		if (!bool.TryParse(value?.ToString(), out var result))
		{
			return defaultValue;
		}
		return result;
	}
}
