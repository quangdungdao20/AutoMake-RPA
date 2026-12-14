using System;
using System.CodeDom.Compiler;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using AutoMake.App.Models;
using AutoMake.App.ViewModels;

namespace AutoMake.App.Views;

public partial class JobsLibraryView : UserControl
{


	private JobsLibraryViewModel? Vm => base.DataContext as JobsLibraryViewModel;

	public JobsLibraryView()
	{
		InitializeComponent();
		base.Loaded += async delegate
		{
			if (Vm != null)
			{
				await Vm.RefreshAsync();
			}
		};
	}

	private static JobLibraryItemViewModel? Item(object sender)
	{
		return (sender as FrameworkElement)?.Tag as JobLibraryItemViewModel;
	}

	private void JobCard_Click(object sender, MouseButtonEventArgs e)
	{
		if ((sender as FrameworkElement)?.Tag is JobLibraryItemViewModel selectedJob && Vm != null)
		{
			Vm.SelectedJob = selectedJob;
		}
	}

	private void RunBtn_Click(object sender, RoutedEventArgs e)
	{
		JobLibraryItemViewModel jobLibraryItemViewModel = Item(sender);
		if (jobLibraryItemViewModel != null && Vm != null)
		{
			e.Handled = true;
			Vm.RunJobCommand.Execute(jobLibraryItemViewModel);
		}
	}

	private void ScheduleBtn_Click(object sender, RoutedEventArgs e)
	{
		JobLibraryItemViewModel jobLibraryItemViewModel = Item(sender);
		if (jobLibraryItemViewModel != null && Vm != null)
		{
			e.Handled = true;
			ScheduleDialog scheduleDialog = new ScheduleDialog(jobLibraryItemViewModel, Vm.Scheduler);
			scheduleDialog.Owner = Window.GetWindow(this);
			scheduleDialog.ShowDialog();
			Vm.Refresh();
		}
	}

	private void EditBtn_Click(object sender, RoutedEventArgs e)
	{
		JobLibraryItemViewModel jobLibraryItemViewModel = Item(sender);
		if (jobLibraryItemViewModel != null && Vm != null)
		{
			e.Handled = true;
			Vm.OpenInEditorCommand.Execute(jobLibraryItemViewModel);
		}
	}

	private void DeleteBtn_Click(object sender, RoutedEventArgs e)
	{
		JobLibraryItemViewModel jobLibraryItemViewModel = Item(sender);
		if (jobLibraryItemViewModel != null && Vm != null)
		{
			e.Handled = true;
			Vm.DeleteJobCommand.Execute(jobLibraryItemViewModel);
		}
	}

	private void LockBtn_Click(object sender, RoutedEventArgs e)
	{
		JobLibraryItemViewModel jobLibraryItemViewModel = Item(sender);
		if (jobLibraryItemViewModel != null && Vm != null)
		{
			e.Handled = true;
			Vm.ToggleJobLockCommand.Execute(jobLibraryItemViewModel);
		}
	}

	private void DisableBtn_Click(object sender, RoutedEventArgs e)
	{
		JobLibraryItemViewModel jobLibraryItemViewModel = Item(sender);
		if (jobLibraryItemViewModel != null && Vm != null)
		{
			e.Handled = true;
			Vm.ToggleJobDisableCommand.Execute(jobLibraryItemViewModel);
		}
	}

	private void ScheduleRpaBtn_Click(object sender, RoutedEventArgs e)
	{
		if (Vm != null)
		{
			JobLibraryItemViewModel jobLibraryItemViewModel = Vm.SelectedJob ?? Vm.Jobs.FirstOrDefault();
			if (jobLibraryItemViewModel != null)
			{
				ScheduleDialog scheduleDialog = new ScheduleDialog(jobLibraryItemViewModel, Vm.Scheduler);
				scheduleDialog.Owner = Window.GetWindow(this);
				scheduleDialog.ShowDialog();
				Vm.Refresh();
			}
			else
			{
				MessageBox.Show("Vui lòng chọn hoặc thêm một workflow vào Jobs Library để lên lịch.", "RPA Plan", MessageBoxButton.OK, MessageBoxImage.Asterisk);
			}
		}
	}

	private void TimelineRow_DoubleClick(object sender, MouseButtonEventArgs e)
	{
		if (Vm == null)
		{
			return;
		}
		DayTimelineJobRow row = (sender as FrameworkElement)?.Tag as DayTimelineJobRow;
		if (row != null)
		{
			JobLibraryItemViewModel jobLibraryItemViewModel = Vm.Jobs.FirstOrDefault((JobLibraryItemViewModel j) => j.Name.Equals(row.JobName, StringComparison.OrdinalIgnoreCase));
			if (jobLibraryItemViewModel != null)
			{
				ScheduleDialog scheduleDialog = new ScheduleDialog(jobLibraryItemViewModel, Vm.Scheduler);
				scheduleDialog.Owner = Window.GetWindow(this);
				scheduleDialog.ShowDialog();
				Vm.Refresh();
			}
		}
	}

}
