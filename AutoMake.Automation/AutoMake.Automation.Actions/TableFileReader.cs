using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using ClosedXML.Excel;
using Microsoft.VisualBasic.FileIO;

namespace AutoMake.Automation.Actions;

public static class TableFileReader
{
	public static (List<string> columns, List<List<string?>> rows) Read(string filePath, string sheetName, bool hasHeader, string csvDelimiter, string excelRange, CancellationToken ct)
	{
		bool flag;
		switch (Path.GetExtension(filePath).ToLowerInvariant())
		{
		case ".xlsx":
		case ".xlsm":
		case ".xlsb":
		case ".xls":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (!flag)
		{
			return ReadCsv(filePath, hasHeader, csvDelimiter, ct);
		}
		return ReadExcel(filePath, sheetName, hasHeader, excelRange);
	}

	public static XLWorkbook OpenWorkbook(string filePath)
	{
		MemoryStream memoryStream = new MemoryStream();
		using (FileStream fileStream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
		{
			fileStream.CopyTo(memoryStream);
		}
		memoryStream.Position = 0L;
		return new XLWorkbook(memoryStream);
	}

	public static void SaveWorkbook(XLWorkbook workbook, string filePath)
	{
		using MemoryStream memoryStream = new MemoryStream();
		workbook.SaveAs(memoryStream);
		memoryStream.Position = 0L;
		using FileStream destination = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
		memoryStream.CopyTo(destination);
	}

	private static (List<string>, List<List<string?>>) ReadExcel(string filePath, string sheetName, bool hasHeader, string excelRange)
	{
		using XLWorkbook xLWorkbook = OpenWorkbook(filePath);
		IXLWorksheet iXLWorksheet = (string.IsNullOrWhiteSpace(sheetName) ? xLWorkbook.Worksheet(1) : xLWorkbook.Worksheet(sheetName));
		IXLRange range = (string.IsNullOrWhiteSpace(excelRange) ? iXLWorksheet.RangeUsed() : iXLWorksheet.Range(excelRange));
		if (range == null)
		{
			return (new List<string>(), new List<List<string>>());
		}
		List<IXLRangeRow> list = range.RowsUsed().ToList();
		if (list.Count == 0)
		{
			return (new List<string>(), new List<List<string>>());
		}
		int colCount = list.Max((IXLRangeRow r) => r.CellsUsed().Any() ? (r.CellsUsed().Max((IXLCell c) => c.Address.ColumnNumber) - range.FirstCell().Address.ColumnNumber + 1) : 0);
		if (hasHeader)
		{
			List<string> item = (from c in list[0].Cells(1, colCount)
				select c.GetString()).ToList();
			List<List<string>> item2 = (from r in list.Skip(1)
				select (from c in r.Cells(1, colCount)
					select c.GetString()).ToList()).ToList();
			return (item, item2);
		}
		List<string> item3 = (from i in Enumerable.Range(1, colCount)
			select $"Cột {i}").ToList();
		List<List<string>> item4 = list.Select((IXLRangeRow r) => (from c in r.Cells(1, colCount)
			select c.GetString()).ToList()).ToList();
		return (item3, item4);
	}

	private static (List<string>, List<List<string?>>) ReadCsv(string filePath, bool hasHeader, string delimiter, CancellationToken ct)
	{
		delimiter = ((delimiter == "\\t") ? "\t" : (string.IsNullOrEmpty(delimiter) ? "," : delimiter));
		using TextFieldParser textFieldParser = new TextFieldParser(filePath, Encoding.UTF8)
		{
			TextFieldType = FieldType.Delimited,
			HasFieldsEnclosedInQuotes = true
		};
		textFieldParser.SetDelimiters(delimiter);
		List<List<string>> list = new List<List<string>>();
		while (!textFieldParser.EndOfData)
		{
			ct.ThrowIfCancellationRequested();
			list.Add((textFieldParser.ReadFields() ?? Array.Empty<string>()).Select((string v) => v).ToList());
		}
		if (list.Count == 0)
		{
			return (new List<string>(), new List<List<string>>());
		}
		int count = list.Max((List<string> r) => r.Count);
		List<string> item = (hasHeader ? list[0].Select((string v) => v ?? "").ToList() : (from i in Enumerable.Range(1, count)
			select $"Cột {i}").ToList());
		List<List<string>> item2 = (hasHeader ? list.Skip(1).ToList() : list);
		return (item, item2);
	}
}
