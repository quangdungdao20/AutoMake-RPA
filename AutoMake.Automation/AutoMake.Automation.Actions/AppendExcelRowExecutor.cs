using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using ClosedXML.Excel;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Automation.Actions;

public sealed class AppendExcelRowExecutor(IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.AppendExcelRow;

	public Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		string text = Resolve(step, "filePath");
		string sheetName = Resolve(step, "sheetName", "Sheet1");
		string text2 = Resolve(step, "delimiter", "|");
		string text3 = variables.Resolve(step.Parameters.GetValueOrDefault("values")?.ToString() ?? "");
		if (string.IsNullOrEmpty(text2))
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Ký tự phân cách không được để trống"));
		}
		string[] array = text3.Split(text2);
		if (string.IsNullOrWhiteSpace(text))
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Đường dẫn file Excel không được để trống"));
		}
		if (string.IsNullOrWhiteSpace(text3))
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Dữ liệu dòng không được để trống"));
		}
		try
		{
			string fullPath = Path.GetFullPath(text);
			string directoryName = Path.GetDirectoryName(fullPath);
			if (!string.IsNullOrWhiteSpace(directoryName))
			{
				Directory.CreateDirectory(directoryName);
			}
			using XLWorkbook xLWorkbook = (File.Exists(fullPath) ? TableFileReader.OpenWorkbook(fullPath) : new XLWorkbook());
			IXLWorksheet worksheet;
			IXLWorksheet iXLWorksheet = (xLWorkbook.Worksheets.TryGetWorksheet(sheetName, out worksheet) ? worksheet : xLWorkbook.Worksheets.Add(sheetName));
			int num = (iXLWorksheet.LastRowUsed()?.RowNumber() ?? 0) + 1;
			for (int i = 0; i < array.Length; i++)
			{
				iXLWorksheet.Cell(num, i + 1).Value = array[i];
			}
			TableFileReader.SaveWorkbook(xLWorkbook, fullPath);
			variables.Set("excelAppendedRow", num);
			StepResult stepResult = StepResult.Ok(step.Id, step.Name, stopwatch.Elapsed);
			stepResult.Outputs["excelAppendedRow"] = num;
			return Task.FromResult(stepResult);
		}
		catch (Exception ex)
		{
			return Task.FromResult(StepResult.Fail(step.Id, step.Name, "Lỗi thêm dòng Excel: " + ex.Message, ex));
		}
	}

	private string Resolve(WorkflowStep step, string name, string defaultValue = "")
	{
		return variables.Resolve(step.Parameters.GetValueOrDefault(name)?.ToString() ?? defaultValue).Trim();
	}
}
