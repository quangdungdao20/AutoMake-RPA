using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualBasic.FileIO;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Automation.Actions;

public sealed class ReadCsvExecutor(IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.ReadCsv;

	public Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		string text = Resolve(step, "filePath");
		string text2 = Delimiter(Resolve(step, "delimiter", ","));
		bool flag = BoolParameter(step, "hasHeader", defaultValue: true);
		if (!File.Exists(text))
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, "File không tồn tại: " + text));
		}
		if (string.IsNullOrEmpty(text2))
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Ký tự phân cách CSV không được để trống"));
		}
		try
		{
			using TextFieldParser textFieldParser = new TextFieldParser(text, Encoding.UTF8)
			{
				TextFieldType = FieldType.Delimited,
				HasFieldsEnclosedInQuotes = true
			};
			textFieldParser.SetDelimiters(text2);
			List<List<string>> list = new List<List<string>>();
			while (!textFieldParser.EndOfData)
			{
				ct.ThrowIfCancellationRequested();
				list.Add((textFieldParser.ReadFields() ?? Array.Empty<string>()).Select((string value) => value).ToList());
			}
			if (list.Count == 0)
			{
				return Task.FromResult(StepResult.Fail(step.Id, step.Name, "File CSV không có dữ liệu"));
			}
			int count = list.Max((List<string> row) => row.Count);
			List<string> list2 = (flag ? list[0].Select((string value) => value ?? "").ToList() : (from index in Enumerable.Range(1, count)
				select $"Cột {index}").ToList());
			List<List<string>> list3 = (flag ? list.Skip(1).ToList() : list);
			variables.SetTableData(Path.GetFileNameWithoutExtension(text), list2, list3);
			variables.Set("csvRowCount", list3.Count);
			variables.Set("csvColCount", list2.Count);
			return Task.FromResult(StepResult.Ok(step.Id, step.Name, stopwatch.Elapsed));
		}
		catch (MalformedLineException ex)
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, $"CSV sai định dạng tại dòng {ex.LineNumber}: {ex.Message}", ex));
		}
		catch (Exception ex2)
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Lỗi đọc CSV: " + ex2.Message, ex2));
		}
	}

	private string Resolve(WorkflowStep step, string name, string defaultValue = "")
	{
		return variables.Resolve(step.Parameters.GetValueOrDefault(name)?.ToString() ?? defaultValue).Trim();
	}

	private static string Delimiter(string value)
	{
		if (!(value == "\\t"))
		{
			return value;
		}
		return "\t";
	}

	private static bool BoolParameter(WorkflowStep step, string name, bool defaultValue)
	{
		if (!bool.TryParse(step.Parameters.GetValueOrDefault(name)?.ToString(), out var result))
		{
			return defaultValue;
		}
		return result;
	}
}
