using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using AutoMake.Abstractions.Models;
using AutoMake.App.ViewModels;

namespace AutoMake.App.Views;

public partial class JobHistoryView : UserControl
{

	public JobHistoryView()
	{
		InitializeComponent();
	}

	private void CopyRowButton_Click(object sender, RoutedEventArgs e)
	{
		if (sender is Button { CommandParameter: JobHistoryEntry commandParameter })
		{
			Clipboard.SetText(BuildClipboardText(new JobHistoryEntry[1] { commandParameter }));
		}
	}

	private void CopyStepsButton_Click(object sender, RoutedEventArgs e)
	{
		if (!(base.DataContext is JobHistoryViewModel { SelectedEntry: not null } jobHistoryViewModel))
		{
			return;
		}
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.AppendLine("STT\tTên bước\tTrạng thái\tThời lượng (ms)\tLỗi");
		foreach (JobHistoryStepEntry step in jobHistoryViewModel.SelectedEntry.Steps)
		{
			string value = (step.Success ? "Thành công" : "Thất bại");
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(4, 5, stringBuilder2);
			handler.AppendFormatted(step.StepIndex);
			handler.AppendLiteral("\t");
			handler.AppendFormatted(EscapeClipboardCell(step.StepName));
			handler.AppendLiteral("\t");
			handler.AppendFormatted(value);
			handler.AppendLiteral("\t");
			handler.AppendFormatted(step.DurationMs, "F0");
			handler.AppendLiteral("\t");
			handler.AppendFormatted(EscapeClipboardCell(step.ErrorMessage));
			stringBuilder2.AppendLine(ref handler);
		}
		Clipboard.SetText(stringBuilder.ToString());
	}

	private void CopyNotesButton_Click(object sender, RoutedEventArgs e)
	{
		if (base.DataContext is JobHistoryViewModel { SelectedEntry: not null } jobHistoryViewModel && !string.IsNullOrEmpty(jobHistoryViewModel.SelectedEntry.FirstError))
		{
			Clipboard.SetText(jobHistoryViewModel.SelectedEntry.FirstError);
		}
	}

	private void HistoryGrid_CopyingRowClipboardContent(object sender, DataGridRowClipboardEventArgs e)
	{
		if (e.Item is JobHistoryEntry jobHistoryEntry)
		{
			e.ClipboardRowContent.Clear();
			AddClipboardCell(e, 1, jobHistoryEntry.StartTime.ToString("dd/MM/yyyy HH:mm:ss"));
			AddClipboardCell(e, 2, jobHistoryEntry.WorkflowName);
			AddClipboardCell(e, 3, jobHistoryEntry.Status.ToString());
			AddClipboardCell(e, 4, jobHistoryEntry.Duration.ToString("mm\\:ss\\.ff"));
			AddClipboardCell(e, 5, jobHistoryEntry.TotalSteps.ToString());
			AddClipboardCell(e, 6, jobHistoryEntry.TriggerSource);
			AddClipboardCell(e, 7, jobHistoryEntry.FirstError);
		}
	}

	private void AddClipboardCell(DataGridRowClipboardEventArgs e, int columnIndex, string? value)
	{
		if (columnIndex < HistoryGrid.Columns.Count)
		{
			e.ClipboardRowContent.Add(new DataGridClipboardCellContent(e.Item, HistoryGrid.Columns[columnIndex], value ?? string.Empty));
		}
	}

	private static string BuildClipboardText(IEnumerable<JobHistoryEntry> entries)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.AppendLine("Thời gian\tWorkflow\tTrạng thái\tThời lượng\tBước\tNguồn\tGhi chú");
		foreach (JobHistoryEntry entry in entries)
		{
			stringBuilder.Append(EscapeClipboardCell(entry.StartTime.ToString("dd/MM/yyyy HH:mm:ss"))).Append('\t').Append(EscapeClipboardCell(entry.WorkflowName))
				.Append('\t')
				.Append(EscapeClipboardCell(entry.Status.ToString()))
				.Append('\t')
				.Append(EscapeClipboardCell(entry.Duration.ToString("mm\\:ss\\.ff")))
				.Append('\t')
				.Append(EscapeClipboardCell(entry.TotalSteps.ToString()))
				.Append('\t')
				.Append(EscapeClipboardCell(entry.TriggerSource))
				.Append('\t')
				.AppendLine(EscapeClipboardCell(entry.FirstError));
		}
		return stringBuilder.ToString();
	}

	private static string EscapeClipboardCell(string? value)
	{
		return (value ?? string.Empty).Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ')
			.Replace('\t', ' ');
	}

}
