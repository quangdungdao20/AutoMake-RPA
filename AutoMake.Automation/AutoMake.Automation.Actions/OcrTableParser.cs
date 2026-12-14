using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace AutoMake.Automation.Actions;

public static class OcrTableParser
{
	private readonly record struct Word(int Left, int Top, int Right, int Bottom, string Text);

	private readonly record struct CandidateCell(int Left, int Right, string Text);

	private readonly record struct AssignedCell(CandidateCell Cell, int Column, int EndColumn);

	public static OcrTableLayout Build(List<(int left, int top, int right, int bottom, string text)> source, List<string> debugLines)
	{
		List<Word> list = (from word in source
			where word.right > word.left && word.bottom > word.top && !string.IsNullOrWhiteSpace(word.text)
			select new Word(word.left, word.top, word.right, word.bottom, Normalize(word.text)) into word
			where word.Text.Length > 0
			select word).ToList();
		debugLines.Add($"  table    : {list.Count} words collected from bounding boxes");
		if (list.Count == 0)
		{
			return new OcrTableLayout(1, new List<OcrTableRow>());
		}
		list.Sort((Word a, Word b) => (a.Top == b.Top) ? a.Left.CompareTo(b.Left) : a.Top.CompareTo(b.Top));
		int avgHeight = Math.Max(4, (int)Math.Round(list.Average((Word word) => word.Bottom - word.Top)));
		int num = Math.Max(6, (int)Math.Round((double)avgHeight * 0.75));
		List<List<Word>> list2 = GroupRows(list, num);
		foreach (List<Word> item2 in list2)
		{
			item2.Sort((Word a, Word b) => a.Left.CompareTo(b.Left));
		}
		int gapThreshold = FindCellGapThreshold(list2, avgHeight);
		List<List<CandidateCell>> list3 = list2.Select((List<Word> row) => GroupCells(row, gapThreshold)).ToList();
		List<int> starts = (from cell in list3.SelectMany((List<CandidateCell> cells) => cells)
			select cell.Left into value
			orderby value
			select value).ToList();
		int num2 = Math.Max(6, Math.Min(24, (int)Math.Round((double)avgHeight * 0.35)));
		List<int> columns = ClusterStarts(starts, num2);
		if (columns.Count == 0)
		{
			return new OcrTableLayout(1, new List<OcrTableRow>());
		}
		debugLines.Add($"  table    : {list2.Count} rows detected, rowTol={num}px");
		debugLines.Add($"  table    : {columns.Count} columns detected, cellGap={gapThreshold}px, startTol={num2}px, starts=[{string.Join(",", columns.Take(12))}]");
		List<OcrTableRow> list4 = new List<OcrTableRow>(list3.Count);
		int num3 = columns.Count;
		foreach (List<CandidateCell> item3 in list3)
		{
			List<AssignedCell> list5 = (from assignedCell in item3.Select(delegate(CandidateCell cell)
				{
					int num6 = NearestColumn(columns, cell.Left);
					int edgeTolerance = Math.Max(3, avgHeight / 4);
					int val = columns.FindLastIndex((int start) => start < cell.Right - edgeTolerance);
					return new AssignedCell(cell, num6, Math.Max(num6, val));
				})
				orderby assignedCell.Column, assignedCell.Cell.Left
				select assignedCell).ToList();
			OcrTableRow ocrTableRow = new OcrTableRow();
			foreach (AssignedCell item in list5)
			{
				if (item.Column >= 0 && item.Column < columns.Count)
				{
					int num4 = (from other in list5
						where other.Column > item.Column
						select other.Column).DefaultIfEmpty(columns.Count).Min();
					int num5 = Math.Max(1, Math.Min(item.EndColumn - item.Column + 1, num4 - item.Column));
					OcrTableCell ocrTableCell = ocrTableRow.Cells.FirstOrDefault((OcrTableCell cell) => cell.Column == item.Column);
					if (ocrTableCell != null)
					{
						ocrTableCell.Text = (string.IsNullOrWhiteSpace(ocrTableCell.Text) ? item.Cell.Text : (ocrTableCell.Text + " " + item.Cell.Text));
						continue;
					}
					ocrTableRow.Cells.Add(new OcrTableCell
					{
						Column = item.Column,
						Text = item.Cell.Text,
						Colspan = num5
					});
					num3 = Math.Max(num3, item.Column + num5);
				}
			}
			list4.Add(ocrTableRow);
		}
		return new OcrTableLayout(num3, list4);
	}

	private static List<List<Word>> GroupRows(List<Word> words, int rowTolerance)
	{
		List<List<Word>> list = new List<List<Word>>();
		foreach (Word word in words)
		{
			object obj;
			if (list.Count != 0)
			{
				obj = list[list.Count - 1];
			}
			else
			{
				obj = null;
			}
			List<Word> list2 = (List<Word>)obj;
			if (list2 == null || word.Top - list2[0].Top > rowTolerance)
			{
				int num = 1;
				List<Word> list3 = new List<Word>(num);
				CollectionsMarshal.SetCount(list3, num);
				CollectionsMarshal.AsSpan(list3)[0] = word;
				list.Add(list3);
			}
			else
			{
				list2.Add(word);
			}
		}
		return list;
	}

	private static List<CandidateCell> GroupCells(List<Word> row, int gapThreshold)
	{
		List<CandidateCell> list = new List<CandidateCell>();
		if (row.Count == 0)
		{
			return list;
		}
		int left = row[0].Left;
		int num = row[0].Right;
		StringBuilder stringBuilder = new StringBuilder(row[0].Text);
		for (int i = 1; i < row.Count; i++)
		{
			Word word = row[i];
			if (word.Left - num > gapThreshold)
			{
				list.Add(new CandidateCell(left, num, stringBuilder.ToString()));
				left = word.Left;
				stringBuilder.Clear();
				stringBuilder.Append(word.Text);
			}
			else
			{
				if (stringBuilder.Length > 0)
				{
					stringBuilder.Append(' ');
				}
				stringBuilder.Append(word.Text);
			}
			num = Math.Max(num, word.Right);
		}
		list.Add(new CandidateCell(left, num, stringBuilder.ToString()));
		return list;
	}

	private static int FindCellGapThreshold(List<List<Word>> rows, int averageHeight)
	{
		List<int> list = new List<int>();
		foreach (List<Word> row in rows)
		{
			for (int i = 1; i < row.Count; i++)
			{
				int num = row[i].Left - row[i - 1].Right;
				if (num > 0)
				{
					list.Add(num);
				}
			}
		}
		int num2 = Math.Max(8, (int)Math.Round((double)averageHeight * 0.75));
		if (list.Count < 2)
		{
			return num2;
		}
		list.Sort();
		double num3 = 1.0;
		for (int j = 0; j < list.Count - 1; j++)
		{
			int num4 = Math.Max(1, list[j]);
			double num5 = (double)list[j + 1] / (double)num4;
			if (!(num5 < 1.8) && !(num5 <= num3))
			{
				int num6 = (list[j] + list[j + 1]) / 2;
				if (num6 > num2)
				{
					num2 = num6;
					num3 = num5;
				}
			}
		}
		return num2;
	}

	private static List<int> ClusterStarts(List<int> starts, int tolerance)
	{
		List<int> list = new List<int>();
		List<int> list2 = new List<int>();
		foreach (int start in starts)
		{
			if (list.Count != 0)
			{
				if (start - list[list.Count - 1] <= tolerance)
				{
					int index = list.Count - 1;
					list[index] = (list[index] * list2[index] + start) / (list2[index] + 1);
					list2[index]++;
					continue;
				}
			}
			list.Add(start);
			list2.Add(1);
		}
		return list;
	}

	private static int NearestColumn(List<int> columns, int x)
	{
		int result = 0;
		int num = Math.Abs(columns[0] - x);
		for (int i = 1; i < columns.Count; i++)
		{
			int num2 = Math.Abs(columns[i] - x);
			if (num2 < num)
			{
				num = num2;
				result = i;
			}
		}
		return result;
	}

	private static string Normalize(string value)
	{
		return string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
	}
}
