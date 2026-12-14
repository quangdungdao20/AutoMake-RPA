using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Automation.Actions;

public sealed class WriteCsvExecutor(IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.WriteCsv;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		string text = Resolve(step, "filePath");
		string delimiter = Delimiter(Resolve(step, "delimiter", ","));
		bool flag = BoolParameter(step, "includeHeader", defaultValue: true);
		bool flag2 = BoolParameter(step, "overwrite", defaultValue: true);
		(string, List<string>, List<List<string>>) tableData = variables.GetTableData();
		List<string> item = tableData.Item2;
		List<List<string?>> rows = tableData.Item3;
		if (string.IsNullOrWhiteSpace(text))
		{
			return StepResult.Fail(step.Id, step.Name, "Đường dẫn CSV không được để trống");
		}
		if (string.IsNullOrEmpty(delimiter))
		{
			return StepResult.Fail(step.Id, step.Name, "Ký tự phân cách CSV không được để trống");
		}
		if (item == null || item.Count <= 0 || rows == null)
		{
			return StepResult.Fail(step.Id, step.Name, "Chưa có dữ liệu bảng để ghi CSV");
		}
		if (File.Exists(text) && !flag2)
		{
			return StepResult.Fail(step.Id, step.Name, "File đã tồn tại: " + text);
		}
		try
		{
			string fullPath = Path.GetFullPath(text);
			string directoryName = Path.GetDirectoryName(fullPath);
			if (!string.IsNullOrWhiteSpace(directoryName))
			{
				Directory.CreateDirectory(directoryName);
			}
			StepResult result;
			await using (StreamWriter writer = new StreamWriter(fullPath, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true)))
			{
				if (flag)
				{
					await writer.WriteLineAsync(FormatRow(item, delimiter));
				}
				foreach (List<string> item2 in rows)
				{
					ct.ThrowIfCancellationRequested();
					await writer.WriteLineAsync(FormatRow(item2, delimiter));
				}
				variables.Set("csvOutputPath", fullPath);
				variables.Set("csvWrittenRows", rows.Count);
				StepResult stepResult = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
				stepResult.Outputs["csvOutputPath"] = fullPath;
				stepResult.Outputs["csvWrittenRows"] = rows.Count;
				result = stepResult;
			}
			return result;
		}
		catch (Exception ex)
		{
			return StepResult.Fail(step.Id, step.Name, "Lỗi ghi CSV: " + ex.Message, ex);
		}
	}

	private static string FormatRow(IEnumerable<string?> values, string delimiter)
	{
		return string.Join(delimiter, values.Select((string value) => Escape(value ?? "", delimiter)));
	}

	private static string Escape(string value, string delimiter)
	{
		if (!value.Contains(delimiter) && !value.Contains('"') && !value.Contains('\r') && !value.Contains('\n'))
		{
			return value;
		}
		return "\"" + value.Replace("\"", "\"\"") + "\"";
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
