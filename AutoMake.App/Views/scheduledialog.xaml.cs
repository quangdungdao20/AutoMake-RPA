using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using AutoMake.Abstractions.Models;
using AutoMake.Core.Jobs;
using AutoMake.App.Services;
using AutoMake.App.ViewModels;

namespace AutoMake.App.Views;

public partial class ScheduleDialog : Window
{
	private readonly JobLibraryItemViewModel _item;

	private readonly SchedulerService _scheduler;

	private readonly List<JobSchedule> _pending = new List<JobSchedule>();

	private static readonly SolidColorBrush Transparent = new SolidColorBrush(Colors.Transparent);





















	public ScheduleDialog(JobLibraryItemViewModel item, SchedulerService scheduler)
	{
		InitializeComponent();
		_item = item;
		_scheduler = scheduler;
		JobNameText.Text = item.Name;
		_pending.AddRange(scheduler.GetSchedules(item.FilePath));
		TypeCombo.SelectedIndex = 0;
		UpdatePanels();
		RebuildList();
		UpdatePreview();
	}

	private void TitleBar_Drag(object sender, MouseButtonEventArgs e)
	{
		DragMove();
	}

	private void Close_Click(object sender, RoutedEventArgs e)
	{
		Close();
	}

	private void Cancel_Click(object sender, RoutedEventArgs e)
	{
		Close();
	}

	private void TypeCombo_Changed(object sender, SelectionChangedEventArgs e)
	{
		if (TimePanel != null)
		{
			UpdatePanels();
			UpdatePreview();
		}
	}

	private void UpdatePanels()
	{
		string text = SelectedTag(TypeCombo);
		StackPanel timePanel = TimePanel;
		bool flag;
		switch (text)
		{
		case "Daily":
		case "Weekdays":
		case "Weekly":
		case "Monthly":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		timePanel.Visibility = ((!flag) ? Visibility.Collapsed : Visibility.Visible);
		DayPanel.Visibility = ((!(text == "Weekly")) ? Visibility.Collapsed : Visibility.Visible);
		DomPanel.Visibility = ((!(text == "Monthly")) ? Visibility.Collapsed : Visibility.Visible);
		IntervalPanel.Visibility = ((!(text == "Interval")) ? Visibility.Collapsed : Visibility.Visible);
	}

	private void Preview_Changed(object sender, RoutedEventArgs e)
	{
		UpdatePreview();
	}

	private void AddSchedule_Click(object sender, RoutedEventArgs e)
	{
		JobSchedule jobSchedule = BuildFromForm();
		if (jobSchedule != null)
		{
			jobSchedule.UpdateNextRun();
			_pending.Add(jobSchedule);
			RebuildList();
			UpdatePreview();
		}
	}

	private void RebuildList()
	{
		ScheduleListPanel.Children.Clear();
		if (_pending.Count == 0)
		{
			ScheduleListPanel.Children.Add(new TextBlock
			{
				Text = LocalizationService.Instance.NoScheduleYet,
				Foreground = Brush("#455A64"),
				FontSize = 11.0,
				Margin = new Thickness(0.0, 0.0, 0.0, 4.0)
			});
			return;
		}
		foreach (JobSchedule item in _pending.ToList())
		{
			JobSchedule captured = item;
			Border border = new Border
			{
				Background = Brush("#0D1525"),
				CornerRadius = new CornerRadius(6.0),
				Padding = new Thickness(10.0, 7.0, 6.0, 7.0),
				Margin = new Thickness(0.0, 0.0, 0.0, 4.0)
			};
			Grid grid = new Grid();
			grid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(1.0, GridUnitType.Star)
			});
			grid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = GridLength.Auto
			});
			StackPanel stackPanel = new StackPanel
			{
				VerticalAlignment = VerticalAlignment.Center
			};
			stackPanel.Children.Add(new TextBlock
			{
				Text = LocalizationService.Instance.GetLocalizedScheduleSummary(captured),
				Foreground = Brush("#E0E0E0"),
				FontSize = 12.0
			});
			if (captured.NextRun.HasValue)
			{
				stackPanel.Children.Add(new TextBlock
				{
					Text = LocalizationService.Instance.NextRunPrefix + captured.NextRun.Value.ToString("dd/MM/yyyy HH:mm"),
					Foreground = Brush("#5C6BC0"),
					FontSize = 10.0,
					Margin = new Thickness(0.0, 2.0, 0.0, 0.0)
				});
			}
			Button button = new Button
			{
				Content = "✕",
				Width = 26.0,
				Height = 26.0,
				Background = Transparent,
				BorderBrush = Transparent,
				Foreground = Brush("#EF5350"),
				FontSize = 13.0,
				Padding = new Thickness(0.0),
				VerticalAlignment = VerticalAlignment.Center,
				Cursor = Cursors.Hand
			};
			button.Click += delegate
			{
				_pending.Remove(captured);
				RebuildList();
			};
			Grid.SetColumn(stackPanel, 0);
			Grid.SetColumn(button, 1);
			grid.Children.Add(stackPanel);
			grid.Children.Add(button);
			border.Child = grid;
			ScheduleListPanel.Children.Add(border);
		}
	}

	private void Save_Click(object sender, RoutedEventArgs e)
	{
		_scheduler.ClearJobSchedules(_item.FilePath);
		foreach (JobSchedule item in _pending)
		{
			item.JobName = _item.Name;
			item.JobPath = _item.FilePath;
			item.IsEnabled = true;
			_scheduler.AddOrUpdateSchedule(item);
		}
		_item.ScheduleList = _pending.ToList();
		Close();
	}

	private void UpdatePreview()
	{
		if (NextRunPreview != null)
		{
			JobSchedule jobSchedule = BuildFromForm();
			if (jobSchedule == null)
			{
				NextRunPreview.Text = "-";
				return;
			}
			jobSchedule.UpdateNextRun();
			string text = LocalizationService.Instance.T("dddd, dd/MM/yyyy lúc HH:mm", "dddd, dd/MM/yyyy 'at' HH:mm", "dddd, dd/MM/yyyy HH:mm");
			NextRunPreview.Text = (jobSchedule.NextRun.HasValue ? jobSchedule.NextRun.Value.ToString(text, LocalizationService.Instance.Culture) : "-");
		}
	}

	private JobSchedule? BuildFromForm()
	{
		ScheduleType scheduleType = SelectedTag(TypeCombo) switch
		{
			"Daily" => ScheduleType.Daily, 
			"Weekdays" => ScheduleType.Weekdays, 
			"Weekly" => ScheduleType.Weekly, 
			"Monthly" => ScheduleType.Monthly, 
			"Interval" => ScheduleType.Interval, 
			_ => ScheduleType.None, 
		};
		if (scheduleType == ScheduleType.None)
		{
			return null;
		}
		int result;
		int hour = (int.TryParse(HourBox?.Text, out result) ? Math.Clamp(result, 0, 23) : 9);
		int result2;
		int minute = (int.TryParse(MinuteBox?.Text, out result2) ? Math.Clamp(result2, 0, 59) : 0);
		int result3;
		int intervalMinutes = (int.TryParse(IntervalBox?.Text, out result3) ? Math.Max(1, result3) : 60);
		int result4;
		int dayOfMonth = ((!int.TryParse(DomBox?.Text, out result4)) ? 1 : Math.Clamp(result4, 1, 28));
		List<DayOfWeek> list = SelectedWeekDays();
		if (scheduleType == ScheduleType.Weekly && list.Count == 0)
		{
			return null;
		}
		return new JobSchedule
		{
			Type = scheduleType,
			Hour = hour,
			Minute = minute,
			DayOfWeek = list.FirstOrDefault(DayOfWeek.Monday),
			DaysOfWeek = list,
			DayOfMonth = dayOfMonth,
			IntervalMinutes = intervalMinutes,
			IsEnabled = true
		};
	}

	private List<DayOfWeek> SelectedWeekDays()
	{
		List<DayOfWeek> list = new List<DayOfWeek>();
		CheckBox mondayBox = MondayBox;
		if (mondayBox != null && mondayBox.IsChecked == true)
		{
			list.Add(DayOfWeek.Monday);
		}
		CheckBox tuesdayBox = TuesdayBox;
		if (tuesdayBox != null && tuesdayBox.IsChecked == true)
		{
			list.Add(DayOfWeek.Tuesday);
		}
		CheckBox wednesdayBox = WednesdayBox;
		if (wednesdayBox != null && wednesdayBox.IsChecked == true)
		{
			list.Add(DayOfWeek.Wednesday);
		}
		CheckBox thursdayBox = ThursdayBox;
		if (thursdayBox != null && thursdayBox.IsChecked == true)
		{
			list.Add(DayOfWeek.Thursday);
		}
		CheckBox fridayBox = FridayBox;
		if (fridayBox != null && fridayBox.IsChecked == true)
		{
			list.Add(DayOfWeek.Friday);
		}
		CheckBox saturdayBox = SaturdayBox;
		if (saturdayBox != null && saturdayBox.IsChecked == true)
		{
			list.Add(DayOfWeek.Saturday);
		}
		CheckBox sundayBox = SundayBox;
		if (sundayBox != null && sundayBox.IsChecked == true)
		{
			list.Add(DayOfWeek.Sunday);
		}
		return list;
	}

	private static string? SelectedTag(ComboBox? combo)
	{
		return (combo?.SelectedItem as ComboBoxItem)?.Tag as string;
	}

	private static SolidColorBrush Brush(string hex)
	{
		try
		{
			return (SolidColorBrush)new BrushConverter().ConvertFrom(hex);
		}
		catch
		{
			return new SolidColorBrush(Colors.Gray);
		}
	}

}
