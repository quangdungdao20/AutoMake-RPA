using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Windows;
using ClosedXML.Excel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel.__Internals;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Models;
using AutoMake.Core.Jobs;
using AutoMake.App.Services;

namespace AutoMake.App.ViewModels;

public class JobHistoryViewModel : ObservableObject
{
	private readonly JobHistoryService _history;
	private ObservableCollection<JobHistoryEntry> _entries = new ObservableCollection<JobHistoryEntry>();
	private JobHistoryEntry? _selectedEntry;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? exportExcelCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? deleteSelectedCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? clearHistoryCommand;

	public int TotalCount => Entries.Count;

	public int CompletedCount => Entries.Count((JobHistoryEntry e) => e.Status == JobStatus.Completed);

	public int FailedCount => Entries.Count((JobHistoryEntry e) => e.Status == JobStatus.Failed);

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public ObservableCollection<JobHistoryEntry> Entries
	{
		get
		{
			return _entries;
		}
		[MemberNotNull("_entries")]
		set
		{
			if (!EqualityComparer<ObservableCollection<JobHistoryEntry>>.Default.Equals(_entries, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.Entries);
				_entries = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.Entries);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public JobHistoryEntry? SelectedEntry
	{
		get
		{
			return _selectedEntry;
		}
		set
		{
			if (!EqualityComparer<JobHistoryEntry>.Default.Equals(_selectedEntry, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.SelectedEntry);
				_selectedEntry = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.SelectedEntry);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand ExportExcelCommand => exportExcelCommand ?? (exportExcelCommand = new RelayCommand(ExportExcel));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand DeleteSelectedCommand => deleteSelectedCommand ?? (deleteSelectedCommand = new RelayCommand(DeleteSelected));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand ClearHistoryCommand => clearHistoryCommand ?? (clearHistoryCommand = new RelayCommand(ClearHistory));

	public JobHistoryViewModel(JobHistoryService history)
	{
		_history = history;
		foreach (JobHistoryEntry entry in history.Entries)
		{
			_entries.Add(entry);
		}
		history.EntryAdded += delegate(object? _, JobHistoryEntry entry)
		{
			Application.Current?.Dispatcher.BeginInvoke((Action)delegate
			{
				Entries.Insert(0, entry);
				RefreshStats();
			});
		};
	}
	public void ExportExcel()
	{
		if (Entries.Count == 0)
		{
			MessageBox.Show(LocalizationService.Instance.T("Không có dữ liệu lịch sử để xuất.", "No history data to export.", "내보낼 실행 기록이 없습니다."), LocalizationService.Instance.T("Thông báo", "Notice", "알림"), MessageBoxButton.OK, MessageBoxImage.Asterisk);
			return;
		}
		SaveFileDialog saveFileDialog = new SaveFileDialog
		{
			Filter = "Excel Workbook (*.xlsx)|*.xlsx",
			FileName = $"JobHistory_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx",
			Title = LocalizationService.Instance.T("Xuất lịch sử chạy ra Excel", "Export Run History to Excel", "실행 기록 Excel로 내보내기")
		};
		if (saveFileDialog.ShowDialog() != true)
		{
			return;
		}
		try
		{
			ExportToExcelFile(saveFileDialog.FileName);
			if (MessageBox.Show(LocalizationService.Instance.T("Xuất Excel thành công!\nĐường dẫn: " + saveFileDialog.FileName + "\n\nBạn có muốn mở file ngay bây giờ không?", "Exported to Excel successfully!\nPath: " + saveFileDialog.FileName + "\n\nDo you want to open the file now?", "Excel 내보내기 완료!\n경로: " + saveFileDialog.FileName + "\n\n지금 파일을 여시겠습니까?"), LocalizationService.Instance.T("Thành công", "Success", "성공"), MessageBoxButton.YesNo, MessageBoxImage.Asterisk) == MessageBoxResult.Yes)
			{
				Process.Start(new ProcessStartInfo
				{
					FileName = saveFileDialog.FileName,
					UseShellExecute = true
				});
			}
		}
		catch (Exception ex)
		{
			MessageBox.Show(LocalizationService.Instance.T("Lỗi xuất Excel: " + ex.Message, "Error exporting to Excel: " + ex.Message, "Excel 내보내기 오류: " + ex.Message), LocalizationService.Instance.T("Lỗi", "Error", "오류"), MessageBoxButton.OK, MessageBoxImage.Hand);
		}
	}

	public void ExportToExcelFile(string filePath)
	{
		using XLWorkbook xLWorkbook = new XLWorkbook();
		IXLWorksheet iXLWorksheet = xLWorkbook.Worksheets.Add(LocalizationService.Instance.T("Tổng quan lịch sử", "Overview", "실행 기록 개요"));
		iXLWorksheet.ShowGridLines = true;
		string[] array = new string[11]
		{
			LocalizationService.Instance.T("STT", "No.", "번호"),
			LocalizationService.Instance.T("Mã Job (Job ID)", "Job ID", "작업 ID"),
			LocalizationService.Instance.T("Tên Workflow", "Workflow Name", "워크플로 이름"),
			LocalizationService.Instance.T("Trạng thái", "Status", "상태"),
			LocalizationService.Instance.T("Thời gian bắt đầu", "Start Time", "시작 시간"),
			LocalizationService.Instance.T("Thời gian kết thúc", "End Time", "종료 시간"),
			LocalizationService.Instance.T("Thời lượng (giây)", "Duration (s)", "실행 시간(초)"),
			LocalizationService.Instance.T("Tổng số bước", "Total Steps", "총 단계"),
			LocalizationService.Instance.T("Số bước lỗi", "Failed Steps", "실패 단계"),
			LocalizationService.Instance.T("Nguồn kích hoạt", "Trigger Source", "트리거 소스"),
			LocalizationService.Instance.T("Ghi chú / Chi tiết lỗi", "Notes / Error Detail", "비고 / 오류 상세")
		};
		for (int i = 0; i < array.Length; i++)
		{
			IXLCell iXLCell = iXLWorksheet.Cell(1, i + 1);
			iXLCell.Value = array[i];
			iXLCell.Style.Font.Bold = true;
			iXLCell.Style.Font.FontColor = XLColor.White;
			iXLCell.Style.Fill.BackgroundColor = XLColor.FromArgb(15, 52, 96);
			iXLCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
			iXLCell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
			iXLCell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
			iXLCell.Style.Border.OutsideBorderColor = XLColor.FromArgb(51, 65, 85);
		}
		iXLWorksheet.Row(1).Height = 28.0;
		int num = 2;
		int num2 = 1;
		foreach (JobHistoryEntry entry in Entries)
		{
			iXLWorksheet.Cell(num, 1).SetValue(num2++);
			iXLWorksheet.Cell(num, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
			iXLWorksheet.Cell(num, 2).SetValue(entry.JobId);
			iXLWorksheet.Cell(num, 3).SetValue(entry.WorkflowName);
			IXLCell iXLCell2 = iXLWorksheet.Cell(num, 4);
			iXLCell2.SetValue(entry.Status.ToString());
			iXLCell2.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
			iXLCell2.Style.Font.Bold = true;
			if (entry.Status == JobStatus.Completed)
			{
				iXLCell2.Style.Font.FontColor = XLColor.FromArgb(46, 125, 50);
				iXLCell2.Style.Fill.BackgroundColor = XLColor.FromArgb(232, 245, 233);
			}
			else if (entry.Status == JobStatus.Failed)
			{
				iXLCell2.Style.Font.FontColor = XLColor.FromArgb(198, 40, 40);
				iXLCell2.Style.Fill.BackgroundColor = XLColor.FromArgb(255, 235, 238);
			}
			else if (entry.Status == JobStatus.Running)
			{
				iXLCell2.Style.Font.FontColor = XLColor.FromArgb(21, 101, 192);
				iXLCell2.Style.Fill.BackgroundColor = XLColor.FromArgb(227, 242, 253);
			}
			iXLWorksheet.Cell(num, 5).SetValue(entry.StartTime.ToString("yyyy-MM-dd HH:mm:ss"));
			iXLWorksheet.Cell(num, 6).SetValue(entry.EndTime.HasValue ? entry.EndTime.Value.ToString("yyyy-MM-dd HH:mm:ss") : "");
			iXLWorksheet.Cell(num, 7).SetValue(Math.Round(entry.Duration.TotalSeconds, 2));
			iXLWorksheet.Cell(num, 7).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
			iXLWorksheet.Cell(num, 8).SetValue(entry.TotalSteps);
			iXLWorksheet.Cell(num, 8).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
			iXLWorksheet.Cell(num, 9).SetValue(entry.FailedSteps);
			iXLWorksheet.Cell(num, 9).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
			if (entry.FailedSteps > 0)
			{
				iXLWorksheet.Cell(num, 9).Style.Font.FontColor = XLColor.Red;
				iXLWorksheet.Cell(num, 9).Style.Font.Bold = true;
			}
			iXLWorksheet.Cell(num, 10).SetValue(entry.TriggerSource ?? "");
			iXLWorksheet.Cell(num, 11).SetValue(entry.FirstError ?? "");
			if (num % 2 == 1)
			{
				for (int j = 1; j <= array.Length; j++)
				{
					if (j != 4)
					{
						iXLWorksheet.Cell(num, j).Style.Fill.BackgroundColor = XLColor.FromArgb(248, 250, 252);
					}
				}
			}
			for (int k = 1; k <= array.Length; k++)
			{
				iXLWorksheet.Cell(num, k).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
				iXLWorksheet.Cell(num, k).Style.Border.OutsideBorderColor = XLColor.FromArgb(226, 232, 240);
			}
			iXLWorksheet.Row(num).Height = 22.0;
			num++;
		}
		iXLWorksheet.Range(1, 1, Math.Max(2, num - 1), array.Length).SetAutoFilter();
		iXLWorksheet.Columns().AdjustToContents(10.0, 60.0);
		IXLWorksheet iXLWorksheet2 = xLWorkbook.Worksheets.Add(LocalizationService.Instance.T("Chi tiết các bước", "Step Details", "단계별 상세"));
		iXLWorksheet2.ShowGridLines = true;
		string[] array2 = new string[8]
		{
			LocalizationService.Instance.T("STT", "No.", "번호"),
			LocalizationService.Instance.T("Mã Job", "Job ID", "작업 ID"),
			LocalizationService.Instance.T("Tên Workflow", "Workflow Name", "워크플로 이름"),
			LocalizationService.Instance.T("STT Bước", "Step Index", "단계 번호"),
			LocalizationService.Instance.T("Tên Bước", "Step Name", "단계 이름"),
			LocalizationService.Instance.T("Kết quả", "Result", "결과"),
			LocalizationService.Instance.T("Thời lượng (ms)", "Duration (ms)", "소요 시간(ms)"),
			LocalizationService.Instance.T("Chi tiết lỗi", "Error Message", "오류 메시지")
		};
		for (int l = 0; l < array2.Length; l++)
		{
			IXLCell iXLCell3 = iXLWorksheet2.Cell(1, l + 1);
			iXLCell3.Value = array2[l];
			iXLCell3.Style.Font.Bold = true;
			iXLCell3.Style.Font.FontColor = XLColor.White;
			iXLCell3.Style.Fill.BackgroundColor = XLColor.FromArgb(30, 58, 138);
			iXLCell3.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
			iXLCell3.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
			iXLCell3.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
			iXLCell3.Style.Border.OutsideBorderColor = XLColor.FromArgb(51, 65, 85);
		}
		iXLWorksheet2.Row(1).Height = 28.0;
		int num3 = 2;
		int num4 = 1;
		foreach (JobHistoryEntry entry2 in Entries)
		{
			if (entry2.Steps == null || entry2.Steps.Count == 0)
			{
				continue;
			}
			foreach (JobHistoryStepEntry step in entry2.Steps)
			{
				iXLWorksheet2.Cell(num3, 1).SetValue(num4++);
				iXLWorksheet2.Cell(num3, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
				iXLWorksheet2.Cell(num3, 2).SetValue(entry2.JobId);
				iXLWorksheet2.Cell(num3, 3).SetValue(entry2.WorkflowName);
				iXLWorksheet2.Cell(num3, 4).SetValue(step.StepIndex);
				iXLWorksheet2.Cell(num3, 4).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
				iXLWorksheet2.Cell(num3, 5).SetValue(step.StepName);
				IXLCell iXLCell4 = iXLWorksheet2.Cell(num3, 6);
				iXLCell4.SetValue(step.Success ? "OK" : "FAIL");
				iXLCell4.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
				iXLCell4.Style.Font.Bold = true;
				if (step.Success)
				{
					iXLCell4.Style.Font.FontColor = XLColor.FromArgb(46, 125, 50);
					iXLCell4.Style.Fill.BackgroundColor = XLColor.FromArgb(232, 245, 233);
				}
				else
				{
					iXLCell4.Style.Font.FontColor = XLColor.FromArgb(198, 40, 40);
					iXLCell4.Style.Fill.BackgroundColor = XLColor.FromArgb(255, 235, 238);
				}
				iXLWorksheet2.Cell(num3, 7).SetValue(Math.Round(step.DurationMs, 1));
				iXLWorksheet2.Cell(num3, 7).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
				iXLWorksheet2.Cell(num3, 8).SetValue(step.ErrorMessage ?? "");
				if (num3 % 2 == 1)
				{
					for (int m = 1; m <= array2.Length; m++)
					{
						if (m != 6)
						{
							iXLWorksheet2.Cell(num3, m).Style.Fill.BackgroundColor = XLColor.FromArgb(248, 250, 252);
						}
					}
				}
				for (int n = 1; n <= array2.Length; n++)
				{
					iXLWorksheet2.Cell(num3, n).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
					iXLWorksheet2.Cell(num3, n).Style.Border.OutsideBorderColor = XLColor.FromArgb(226, 232, 240);
				}
				iXLWorksheet2.Row(num3).Height = 20.0;
				num3++;
			}
		}
		iXLWorksheet2.Range(1, 1, Math.Max(2, num3 - 1), array2.Length).SetAutoFilter();
		iXLWorksheet2.Columns().AdjustToContents(8.0, 60.0);
		xLWorkbook.SaveAs(filePath);
	}
	public void DeleteSelected()
	{
		if (SelectedEntry != null)
		{
			_history.Remove(SelectedEntry);
			Entries.Remove(SelectedEntry);
			SelectedEntry = null;
			RefreshStats();
		}
	}
	public void ClearHistory()
	{
		if (MessageBox.Show(LocalizationService.Instance.T("Xóa toàn bộ lịch sử chạy?", "Clear all run history?", "실행 기록을 모두 지울까요?"), LocalizationService.Instance.T("Xác nhận", "Confirm", "확인"), MessageBoxButton.YesNo, MessageBoxImage.Exclamation) == MessageBoxResult.Yes)
		{
			_history.Clear();
			Entries.Clear();
			SelectedEntry = null;
			RefreshStats();
		}
	}

	private void RefreshStats()
	{
		OnPropertyChanged("TotalCount");
		OnPropertyChanged("CompletedCount");
		OnPropertyChanged("FailedCount");
	}
}
