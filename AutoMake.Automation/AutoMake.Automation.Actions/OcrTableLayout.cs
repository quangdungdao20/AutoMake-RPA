using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace AutoMake.Automation.Actions;

public sealed class OcrTableLayout
{
	public int ColumnCount { get; }

	public List<OcrTableRow> Rows { get; }

	public OcrTableLayout(int columnCount, List<OcrTableRow> rows)
	{
		ColumnCount = Math.Max(1, columnCount);
		Rows = rows;
	}

	public string ToTsv()
	{
		StringBuilder stringBuilder = new StringBuilder();
		foreach (OcrTableRow row in Rows)
		{
			string[] array = new string[ColumnCount];
			foreach (OcrTableCell cell in row.Cells)
			{
				if (cell.Column >= 0 && cell.Column < array.Length)
				{
					array[cell.Column] = cell.Text;
				}
			}
			stringBuilder.AppendLine(string.Join("\t", array));
		}
		return stringBuilder.ToString().TrimEnd('\r', '\n');
	}

	public List<List<string?>> ToRows()
	{
		List<List<string>> list = new List<List<string>>(Rows.Count);
		foreach (OcrTableRow row in Rows)
		{
			List<string> list2 = Enumerable.Repeat<string>(null, ColumnCount).ToList();
			foreach (OcrTableCell cell in row.Cells)
			{
				if (cell.Column >= 0 && cell.Column < list2.Count)
				{
					list2[cell.Column] = cell.Text;
				}
			}
			list.Add(list2);
		}
		return list;
	}

	public OcrTableLayout WithHeader(IReadOnlyList<string> headers)
	{
		if (headers.Count == 0)
		{
			return this;
		}
		int num = Math.Max(ColumnCount, headers.Count);
		List<OcrTableRow> list = new List<OcrTableRow>(Rows.Count + 1);
		OcrTableRow ocrTableRow = new OcrTableRow();
		for (int i = 0; i < headers.Count; i++)
		{
			string text = headers[i]?.Trim() ?? "";
			if (text.Length > 0)
			{
				ocrTableRow.Cells.Add(new OcrTableCell
				{
					Column = i,
					Text = text
				});
			}
		}
		list.Add(ocrTableRow);
		foreach (OcrTableRow row in Rows)
		{
			OcrTableRow ocrTableRow2 = new OcrTableRow();
			foreach (OcrTableCell cell in row.Cells)
			{
				if (cell.Column >= 0 && cell.Column < num)
				{
					ocrTableRow2.Cells.Add(new OcrTableCell
					{
						Column = cell.Column,
						Text = cell.Text,
						Colspan = Math.Min(cell.Colspan, num - cell.Column),
						Rowspan = cell.Rowspan
					});
				}
			}
			list.Add(ocrTableRow2);
		}
		return new OcrTableLayout(num, list);
	}
}
