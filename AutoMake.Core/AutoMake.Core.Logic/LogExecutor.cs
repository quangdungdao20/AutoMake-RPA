using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using ClosedXML.Excel;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Core.Logic;

public class LogExecutor(IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.Log;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		object value;
		string msg = variables.Resolve((!step.Parameters.TryGetValue("message", out value)) ? "" : (value?.ToString() ?? ""));
		object value2;
		string level = ((!step.Parameters.TryGetValue("level", out value2)) ? "Info" : (value2?.ToString() ?? "Info"));
		object value3;
		string text = variables.Resolve((!step.Parameters.TryGetValue("logFolder", out value3)) ? "" : (value3?.ToString() ?? ""));
		object value4;
		string text2 = variables.Resolve((!step.Parameters.TryGetValue("logFileName", out value4)) ? "" : (value4?.ToString() ?? ""));
		object value5;
		string text3 = ((!step.Parameters.TryGetValue("logFormat", out value5)) ? "txt" : (value5?.ToString() ?? "txt"));
		object value6;
		bool tableMode = step.Parameters.TryGetValue("tableMode", out value6) && value6?.ToString() == "true";
		object value7;
		bool append = !step.Parameters.TryGetValue("appendMode", out value7) || !(value7?.ToString() == "false");
		if (string.IsNullOrWhiteSpace(text) || string.IsNullOrWhiteSpace(text2))
		{
			StepResult stepResult = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
			stepResult.Outputs["message"] = msg;
			return stepResult;
		}
		try
		{
			Directory.CreateDirectory(text);
			string text4 = text3.ToLowerInvariant();
			string text5 = ((text4 == "xlsx") ? ".xlsx" : ((!(text4 == "csv")) ? ".txt" : ".csv"));
			string text6 = text5;
			string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(text2);
			string path = Path.Combine(text, fileNameWithoutExtension + text6);
			text4 = text3.ToLowerInvariant();
			if (!(text4 == "xlsx"))
			{
				if (text4 == "csv")
				{
					await WriteCsvAsync(path, msg, tableMode, append, ct);
				}
				else
				{
					await WriteTxtAsync(path, msg, level, append, ct);
				}
			}
			else
			{
				WriteXlsx(path, msg, level, tableMode, append);
			}
		}
		catch (Exception ex)
		{
			StepResult stepResult2 = StepResult.Fail(step.Id, step.Name, "Không ghi được file: " + ex.Message);
			stepResult2.Outputs["message"] = msg;
			return stepResult2;
		}
		StepResult stepResult3 = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
		stepResult3.Outputs["message"] = msg;
		return stepResult3;
	}

	private static async Task WriteTxtAsync(string path, string msg, string level, bool append, CancellationToken ct)
	{
		string text = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{level.ToUpper()}] {msg}";
		if (append)
		{
			await File.AppendAllTextAsync(path, text + Environment.NewLine, Encoding.UTF8, ct);
		}
		else
		{
			await File.WriteAllTextAsync(path, text + Environment.NewLine, Encoding.UTF8, ct);
		}
	}

	private static async Task WriteCsvAsync(string path, string msg, bool tableMode, bool append, CancellationToken ct)
	{
		StringBuilder stringBuilder = new StringBuilder();
		if (tableMode)
		{
			List<List<string>> source = ParseTable(msg);
			int count = ((append && File.Exists(path)) ? 1 : 0);
			foreach (List<string> item in source.Skip(count))
			{
				stringBuilder.AppendLine(ToCsvRow(item));
			}
		}
		else
		{
			string[] array = msg.Split('\n', StringSplitOptions.RemoveEmptyEntries);
			foreach (string text in array)
			{
				stringBuilder.AppendLine(text.TrimEnd('\r'));
			}
		}
		if (append)
		{
			await File.AppendAllTextAsync(path, stringBuilder.ToString(), Encoding.UTF8, ct);
		}
		else
		{
			await File.WriteAllTextAsync(path, stringBuilder.ToString(), Encoding.UTF8, ct);
		}
	}

	private static void WriteXlsx(string path, string msg, string level, bool tableMode, bool append)
	{
		bool flag = File.Exists(path);
		XLWorkbook xLWorkbook;
		IXLWorksheet iXLWorksheet;
		if (append && flag)
		{
			xLWorkbook = new XLWorkbook(path);
			iXLWorksheet = xLWorkbook.Worksheets.First();
		}
		else
		{
			xLWorkbook = new XLWorkbook();
			iXLWorksheet = xLWorkbook.Worksheets.Add("Log");
		}
		if (tableMode)
		{
			List<List<string>> list = ParseTable(msg);
			IXLRow iXLRow = iXLWorksheet.LastRowUsed();
			int num;
			if ((num = ((iXLRow == null) ? 1 : (iXLRow.RowNumber() + 1))) == 1 && list.Count > 0)
			{
				List<string> list2 = list[0];
				for (int i = 0; i < list2.Count; i++)
				{
					IXLCell iXLCell = iXLWorksheet.Cell(num, i + 1);
					iXLCell.Value = list2[i];
					iXLCell.Style.Font.Bold = true;
					iXLCell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1E88E5");
					iXLCell.Style.Font.FontColor = XLColor.White;
				}
				num++;
				foreach (List<string> item in list.Skip(1))
				{
					for (int j = 0; j < item.Count; j++)
					{
						iXLWorksheet.Cell(num, j + 1).Value = item[j];
					}
					num++;
				}
			}
			else
			{
				foreach (List<string> item2 in list)
				{
					for (int k = 0; k < item2.Count; k++)
					{
						iXLWorksheet.Cell(num, k + 1).Value = item2[k];
					}
					num++;
				}
			}
			iXLWorksheet.Columns().AdjustToContents();
		}
		else
		{
			IXLRow iXLRow2 = iXLWorksheet.LastRowUsed();
			int num2 = ((iXLRow2 == null) ? 1 : (iXLRow2.RowNumber() + 1));
			if (num2 == 1)
			{
				iXLWorksheet.Cell(1, 1).Value = "Timestamp";
				iXLWorksheet.Cell(1, 2).Value = "Level";
				iXLWorksheet.Cell(1, 3).Value = "Message";
				IXLRow iXLRow3 = iXLWorksheet.Row(1);
				iXLRow3.Style.Font.Bold = true;
				iXLRow3.Style.Fill.BackgroundColor = XLColor.FromHtml("#1E88E5");
				iXLRow3.Style.Font.FontColor = XLColor.White;
				num2 = 2;
			}
			iXLWorksheet.Cell(num2, 1).Value = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
			iXLWorksheet.Cell(num2, 2).Value = level;
			iXLWorksheet.Cell(num2, 3).Value = msg;
			iXLWorksheet.Columns().AdjustToContents();
		}
		xLWorkbook.SaveAs(path);
		xLWorkbook.Dispose();
	}

	private static List<List<string>> ParseTable(string text)
	{
		List<List<string>> list = new List<List<string>>();
		string[] array = text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
		string text2 = null;
		if (array.Length != 0)
		{
			if (array[0].Contains('\t'))
			{
				text2 = "\t";
			}
			else if (array[0].Contains('|'))
			{
				text2 = "|";
			}
		}
		string[] array2 = array;
		for (int i = 0; i < array2.Length; i++)
		{
			string text3 = array2[i].TrimEnd('\r');
			List<string> list2;
			if (text2 != null)
			{
				list2 = (from c in text3.Split(text2)
					select c.Trim()).ToList();
				if (text2 == "|" && list2.Count > 0 && list2[0] == "")
				{
					list2.RemoveAt(0);
				}
				if (text2 == "|" && list2.Count > 0)
				{
					List<string> list3 = list2;
					if (list3[list3.Count - 1] == "")
					{
						list2.RemoveAt(list2.Count - 1);
					}
				}
				if (list2.All((string c) => Regex.IsMatch(c, "^[-:]+$")))
				{
					continue;
				}
			}
			else
			{
				list2 = (from c in Regex.Split(text3, "\\s{2,}")
					select c.Trim()).ToList();
			}
			if (list2.Any((string c) => !string.IsNullOrWhiteSpace(c)))
			{
				list.Add(list2);
			}
		}
		return list;
	}

	private static string ToCsvRow(IEnumerable<string> cells)
	{
		return string.Join(",", cells.Select((string c) => "\"" + c.Replace("\"", "\"\"") + "\""));
	}
}
