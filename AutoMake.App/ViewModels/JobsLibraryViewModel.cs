using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel.__Internals;
using CommunityToolkit.Mvvm.Input;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Core.Jobs;
using AutoMake.App.Models;
using AutoMake.App.Services;
using AutoMake.App.Views;

namespace AutoMake.App.ViewModels;

public class JobsLibraryViewModel : ObservableObject
{
	private readonly SettingsViewModel _settings;

	private readonly WorkflowEditorViewModel _editor;

	private Func<WorkflowEditorViewModel>? _editorProvider;

	private readonly WorkerPool _workerPool;

	private readonly SchedulerService _scheduler;

	private readonly IJobQueue _jobQueue;

	private readonly IProjectManager _projectManager;

	private readonly List<JobLibraryItemViewModel> _allJobs = new List<JobLibraryItemViewModel>();
	private ObservableCollection<JobLibraryItemViewModel> _jobs = new ObservableCollection<JobLibraryItemViewModel>();
	private JobLibraryItemViewModel? _selectedJob;
	private string _searchText = "";
	private int _runningCount;
	private bool _isLocked;
	private ObservableCollection<string> _overdueOptions = new ObservableCollection<string> { "5 mins (Default)", "10 mins", "15 mins", "30 mins", "60 mins", "⚙\ufe0f Custom (Specify minutes)...", "Disabled (0 mins)" };
	private string _selectedOverdueOption = "5 mins (Default)";
	private bool _isCustomOverdueVisible;
	private string _customOverdueMinutesText = "5";

	private static readonly SolidColorBrush ScheduledBgBrush = CreateFrozenBrush("#1E3A8A");

	private static readonly SolidColorBrush ScheduledBorderBrush = CreateFrozenBrush("#3B82F6");

	private static readonly SolidColorBrush ScheduledTextBrush = CreateFrozenBrush("#93C5FD");

	private static readonly SolidColorBrush AvailableBgBrush = CreateFrozenBrush("#1AFFFFFF");

	private static readonly SolidColorBrush AvailableBorderBrush = CreateFrozenBrush("#059669");

	private static readonly SolidColorBrush AvailableTextBrush = CreateFrozenBrush("#34D399");

	private static readonly SolidColorBrush HighLoadBgBrush = CreateFrozenBrush("#2563EB");

	private static readonly SolidColorBrush ConflictBgBrush = CreateFrozenBrush("#7F1D1D");
	private TimelineViewMode _currentTimelineView;
	private DateTime _currentTimelineDate = DateTime.Today;
	private bool _isPlanOverviewMaximized;
	private string _kpiScheduledRuns = "0 Runs";
	private string _kpiUsedCapacity = "0h 00m";
	private double _kpiUsedPercent;
	private string _kpiAvailableCapacity = "24h 00m";
	private double _kpiAvailablePercent = 100.0;
	private string _kpiLargestFreeWindow = "24h";
	private string _kpiLargestFreeWindowRange = "00:00 → 24:00";
	private string _peakPeriod = "-";
	private string _lowestPeriod = "00:00 → 24:00";

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? toggleLockCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand<JobLibraryItemViewModel?>? toggleJobLockCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand<JobLibraryItemViewModel?>? toggleJobDisableCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? openExportWorkflowsCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? applyCustomOverdueCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private AsyncRelayCommand? refreshCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private AsyncRelayCommand? saveCurrentToLibraryCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand<JobLibraryItemViewModel?>? runJobCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private AsyncRelayCommand<JobLibraryItemViewModel?>? openInEditorCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand<JobLibraryItemViewModel?>? deleteJobCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? openJobsFolderCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand<string>? setTimelineViewCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? previousTimelinePeriodCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? nextTimelinePeriodCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? todayTimelineCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? togglePlanOverviewMaximizeCommand;

	public string JobsFolder => _settings.GetEffectiveJobsFolder();

	public SchedulerService Scheduler => _scheduler;

	public List<ActiveScheduleTimelineItem> ActiveSchedulesTimeline
	{
		get
		{
			try
			{
				return (from item in (from x in _allJobs.Where((JobLibraryItemViewModel j) => !j.IsDisabled).SelectMany((JobLibraryItemViewModel j) => j.ScheduleList.Select((JobSchedule s) => (Job: j, Schedule: s)))
						where x.Schedule.IsEnabled
						select x).Select(delegate((JobLibraryItemViewModel Job, JobSchedule Schedule) x)
					{
						x.Schedule.UpdateNextRun();
						ActiveScheduleTimelineItem activeScheduleTimelineItem = new ActiveScheduleTimelineItem
						{
							JobName = x.Job.Name,
							Type = x.Schedule.Type.ToString(),
							FormattedTime = (x.Schedule.NextRun.HasValue ? x.Schedule.NextRun.Value.ToString("dd/MM HH:mm") : "-"),
							NextRunDateTime = (x.Schedule.NextRun ?? DateTime.MaxValue)
						};
						ActiveScheduleTimelineItem activeScheduleTimelineItem2 = activeScheduleTimelineItem;
						activeScheduleTimelineItem2.SummaryText = x.Schedule.Type switch
						{
							ScheduleType.Daily => $"Daily at {x.Schedule.Hour:D2}:{x.Schedule.Minute:D2}", 
							ScheduleType.Weekdays => $"Weekdays at {x.Schedule.Hour:D2}:{x.Schedule.Minute:D2}", 
							ScheduleType.Weekly => $"Weekly ({x.Schedule.DayOfWeek}) at {x.Schedule.Hour:D2}:{x.Schedule.Minute:D2}", 
							ScheduleType.Monthly => $"Monthly (Day {x.Schedule.DayOfMonth}) at {x.Schedule.Hour:D2}:{x.Schedule.Minute:D2}", 
							ScheduleType.Interval => $"Interval ({x.Schedule.IntervalMinutes}m)", 
							_ => "None", 
						};
						return activeScheduleTimelineItem;
					})
					where item.NextRunDateTime != DateTime.MaxValue
					orderby item.NextRunDateTime
					select item).ToList();
			}
			catch
			{
				return new List<ActiveScheduleTimelineItem>();
			}
		}
	}

	public bool IsDayView => CurrentTimelineView == TimelineViewMode.Day;

	public bool IsWeekView => CurrentTimelineView == TimelineViewMode.Week;

	public bool IsMonthView => CurrentTimelineView == TimelineViewMode.Month;

	public string CurrentPeriodText => CurrentTimelineView switch
	{
		TimelineViewMode.Day => CurrentTimelineDate.ToString("dd MMMM yyyy", CultureInfo.InvariantCulture), 
		TimelineViewMode.Week => GetWeekPeriodText(CurrentTimelineDate), 
		TimelineViewMode.Month => CurrentTimelineDate.ToString("MMMM yyyy", CultureInfo.InvariantCulture), 
		_ => CurrentTimelineDate.ToString("dd/MM/yyyy"), 
	};

	public ObservableCollection<DayTimelineJobRow> DayTimelineRows { get; } = new ObservableCollection<DayTimelineJobRow>();

	public ObservableCollection<AvailableSlotItem> AvailableSlots { get; } = new ObservableCollection<AvailableSlotItem>();

	public ObservableCollection<WeekTimelineDayRow> WeekTimelineRows { get; } = new ObservableCollection<WeekTimelineDayRow>();

	public ObservableCollection<MonthTimelineDayItem> MonthTimelineDays { get; } = new ObservableCollection<MonthTimelineDayItem>();

	public List<string> HourHeaders { get; } = new List<string>();

	public List<string> WeekHourHeaders { get; } = new List<string>();

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public ObservableCollection<JobLibraryItemViewModel> Jobs
	{
		get
		{
			return _jobs;
		}
		[MemberNotNull("_jobs")]
		set
		{
			if (!EqualityComparer<ObservableCollection<JobLibraryItemViewModel>>.Default.Equals(_jobs, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.Jobs);
				_jobs = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.Jobs);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public JobLibraryItemViewModel? SelectedJob
	{
		get
		{
			return _selectedJob;
		}
		set
		{
			if (!EqualityComparer<JobLibraryItemViewModel>.Default.Equals(_selectedJob, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.SelectedJob);
				_selectedJob = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.SelectedJob);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string SearchText
	{
		get
		{
			return _searchText;
		}
		[MemberNotNull("_searchText")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_searchText, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.SearchText);
				_searchText = value;
				OnSearchTextChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.SearchText);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public int RunningCount
	{
		get
		{
			return _runningCount;
		}
		set
		{
			if (!EqualityComparer<int>.Default.Equals(_runningCount, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.RunningCount);
				_runningCount = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.RunningCount);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsLocked
	{
		get
		{
			return _isLocked;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isLocked, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsLocked);
				_isLocked = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsLocked);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public ObservableCollection<string> OverdueOptions
	{
		get
		{
			return _overdueOptions;
		}
		[MemberNotNull("_overdueOptions")]
		set
		{
			if (!EqualityComparer<ObservableCollection<string>>.Default.Equals(_overdueOptions, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.OverdueOptions);
				_overdueOptions = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.OverdueOptions);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string SelectedOverdueOption
	{
		get
		{
			return _selectedOverdueOption;
		}
		[MemberNotNull("_selectedOverdueOption")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_selectedOverdueOption, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.SelectedOverdueOption);
				_selectedOverdueOption = value;
				OnSelectedOverdueOptionChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.SelectedOverdueOption);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsCustomOverdueVisible
	{
		get
		{
			return _isCustomOverdueVisible;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isCustomOverdueVisible, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsCustomOverdueVisible);
				_isCustomOverdueVisible = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsCustomOverdueVisible);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string CustomOverdueMinutesText
	{
		get
		{
			return _customOverdueMinutesText;
		}
		[MemberNotNull("_customOverdueMinutesText")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_customOverdueMinutesText, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.CustomOverdueMinutesText);
				_customOverdueMinutesText = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.CustomOverdueMinutesText);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public TimelineViewMode CurrentTimelineView
	{
		get
		{
			return _currentTimelineView;
		}
		set
		{
			if (!EqualityComparer<TimelineViewMode>.Default.Equals(_currentTimelineView, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.CurrentTimelineView);
				_currentTimelineView = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.CurrentTimelineView);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public DateTime CurrentTimelineDate
	{
		get
		{
			return _currentTimelineDate;
		}
		set
		{
			if (!EqualityComparer<DateTime>.Default.Equals(_currentTimelineDate, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.CurrentTimelineDate);
				_currentTimelineDate = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.CurrentTimelineDate);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsPlanOverviewMaximized
	{
		get
		{
			return _isPlanOverviewMaximized;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isPlanOverviewMaximized, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsPlanOverviewMaximized);
				_isPlanOverviewMaximized = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsPlanOverviewMaximized);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string KpiScheduledRuns
	{
		get
		{
			return _kpiScheduledRuns;
		}
		[MemberNotNull("_kpiScheduledRuns")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_kpiScheduledRuns, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.KpiScheduledRuns);
				_kpiScheduledRuns = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.KpiScheduledRuns);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string KpiUsedCapacity
	{
		get
		{
			return _kpiUsedCapacity;
		}
		[MemberNotNull("_kpiUsedCapacity")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_kpiUsedCapacity, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.KpiUsedCapacity);
				_kpiUsedCapacity = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.KpiUsedCapacity);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public double KpiUsedPercent
	{
		get
		{
			return _kpiUsedPercent;
		}
		set
		{
			if (!EqualityComparer<double>.Default.Equals(_kpiUsedPercent, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.KpiUsedPercent);
				_kpiUsedPercent = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.KpiUsedPercent);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string KpiAvailableCapacity
	{
		get
		{
			return _kpiAvailableCapacity;
		}
		[MemberNotNull("_kpiAvailableCapacity")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_kpiAvailableCapacity, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.KpiAvailableCapacity);
				_kpiAvailableCapacity = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.KpiAvailableCapacity);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public double KpiAvailablePercent
	{
		get
		{
			return _kpiAvailablePercent;
		}
		set
		{
			if (!EqualityComparer<double>.Default.Equals(_kpiAvailablePercent, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.KpiAvailablePercent);
				_kpiAvailablePercent = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.KpiAvailablePercent);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string KpiLargestFreeWindow
	{
		get
		{
			return _kpiLargestFreeWindow;
		}
		[MemberNotNull("_kpiLargestFreeWindow")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_kpiLargestFreeWindow, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.KpiLargestFreeWindow);
				_kpiLargestFreeWindow = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.KpiLargestFreeWindow);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string KpiLargestFreeWindowRange
	{
		get
		{
			return _kpiLargestFreeWindowRange;
		}
		[MemberNotNull("_kpiLargestFreeWindowRange")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_kpiLargestFreeWindowRange, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.KpiLargestFreeWindowRange);
				_kpiLargestFreeWindowRange = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.KpiLargestFreeWindowRange);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string PeakPeriod
	{
		get
		{
			return _peakPeriod;
		}
		[MemberNotNull("_peakPeriod")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_peakPeriod, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.PeakPeriod);
				_peakPeriod = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.PeakPeriod);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string LowestPeriod
	{
		get
		{
			return _lowestPeriod;
		}
		[MemberNotNull("_lowestPeriod")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_lowestPeriod, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.LowestPeriod);
				_lowestPeriod = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.LowestPeriod);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand ToggleLockCommand => toggleLockCommand ?? (toggleLockCommand = new RelayCommand(ToggleLock));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand<JobLibraryItemViewModel?> ToggleJobLockCommand => toggleJobLockCommand ?? (toggleJobLockCommand = new RelayCommand<JobLibraryItemViewModel>(ToggleJobLock));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand<JobLibraryItemViewModel?> ToggleJobDisableCommand => toggleJobDisableCommand ?? (toggleJobDisableCommand = new RelayCommand<JobLibraryItemViewModel>(ToggleJobDisable));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand OpenExportWorkflowsCommand => openExportWorkflowsCommand ?? (openExportWorkflowsCommand = new RelayCommand(OpenExportWorkflows));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand ApplyCustomOverdueCommand => applyCustomOverdueCommand ?? (applyCustomOverdueCommand = new RelayCommand(ApplyCustomOverdue));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand RefreshCommand => refreshCommand ?? (refreshCommand = new AsyncRelayCommand(RefreshAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand SaveCurrentToLibraryCommand => saveCurrentToLibraryCommand ?? (saveCurrentToLibraryCommand = new AsyncRelayCommand(SaveCurrentToLibraryAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand<JobLibraryItemViewModel?> RunJobCommand => runJobCommand ?? (runJobCommand = new RelayCommand<JobLibraryItemViewModel>(RunJob));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand<JobLibraryItemViewModel?> OpenInEditorCommand => openInEditorCommand ?? (openInEditorCommand = new AsyncRelayCommand<JobLibraryItemViewModel>(OpenInEditorAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand<JobLibraryItemViewModel?> DeleteJobCommand => deleteJobCommand ?? (deleteJobCommand = new RelayCommand<JobLibraryItemViewModel>(DeleteJob));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand OpenJobsFolderCommand => openJobsFolderCommand ?? (openJobsFolderCommand = new RelayCommand(OpenJobsFolder));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand<string> SetTimelineViewCommand => setTimelineViewCommand ?? (setTimelineViewCommand = new RelayCommand<string>(SetTimelineView));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand PreviousTimelinePeriodCommand => previousTimelinePeriodCommand ?? (previousTimelinePeriodCommand = new RelayCommand(PreviousTimelinePeriod));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand NextTimelinePeriodCommand => nextTimelinePeriodCommand ?? (nextTimelinePeriodCommand = new RelayCommand(NextTimelinePeriod));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand TodayTimelineCommand => todayTimelineCommand ?? (todayTimelineCommand = new RelayCommand(TodayTimeline));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand TogglePlanOverviewMaximizeCommand => togglePlanOverviewMaximizeCommand ?? (togglePlanOverviewMaximizeCommand = new RelayCommand(TogglePlanOverviewMaximize));

	public event Action<string>? NavigationRequested;
	public void ToggleLock()
	{
		IsLocked = !IsLocked;
	}
	public void ToggleJobLock(JobLibraryItemViewModel? item)
	{
		if (item != null)
		{
			item.IsLocked = !item.IsLocked;
			SaveLockStateAsync();
		}
	}
	public void ToggleJobDisable(JobLibraryItemViewModel? item)
	{
		if (item != null)
		{
			item.IsDisabled = !item.IsDisabled;
			_scheduler.SetJobDisabled(item.FilePath, item.IsDisabled);
		}
	}
	public void OpenExportWorkflows()
	{
		if (Jobs.Count == 0)
		{
			MessageBox.Show(LocalizationService.Instance.T("Thư viện hiện chưa có workflow nào để xuất.", "No workflows in the library to export.", "내보낼 워크플로가 없습니다."), LocalizationService.Instance.T("Thông báo", "Notice", "알림"), MessageBoxButton.OK, MessageBoxImage.Asterisk);
			return;
		}
		ExportWorkflowsDialog exportWorkflowsDialog = new ExportWorkflowsDialog(Jobs);
		exportWorkflowsDialog.Owner = Application.Current?.MainWindow;
		exportWorkflowsDialog.ShowDialog();
	}

	public JobsLibraryViewModel(SettingsViewModel settings, WorkflowEditorViewModel editor, WorkerPool workerPool, SchedulerService scheduler, IJobQueue jobQueue, IProjectManager projectManager)
	{
		_settings = settings;
		_editor = editor;
		_workerPool = workerPool;
		_scheduler = scheduler;
		_jobQueue = jobQueue;
		_projectManager = projectManager;
		for (int i = 0; i < 24; i++)
		{
			HourHeaders.Add($"{i:D2}:00");
		}
		for (int j = 0; j < 24; j++)
		{
			WeekHourHeaders.Add($"{j:D2}");
		}
		_workerPool.JobStarted += OnJobStarted;
		_workerPool.JobFinished += OnJobFinished;
		_scheduler.SchedulesChanged += delegate
		{
			Application.Current?.Dispatcher.BeginInvoke(new Action(RefreshScheduleBadges));
		};
		LocalizationService.Instance.LanguageChanged += delegate
		{
			Application.Current?.Dispatcher.BeginInvoke((Action)delegate
			{
				OnPropertyChanged("CurrentPeriodText");
				RefreshTimelineData();
			});
		};
		_settings.PropertyChanged += delegate(object? _, PropertyChangedEventArgs e)
		{
			if (e.PropertyName == "JobsFolder")
			{
				OnPropertyChanged("JobsFolder");
				_ = RefreshAsync();
			}
		};
		_selectedOverdueOption = FormatOverdueOption(_settings.ScheduleOverdueThresholdMinutes);
		_scheduler.OverdueThresholdMinutes = _settings.ScheduleOverdueThresholdMinutes;
		_workerPool.OverdueThresholdMinutes = _settings.ScheduleOverdueThresholdMinutes;
		RefreshTimelineData();
	}

	public void SetEditorProvider(Func<WorkflowEditorViewModel> editorProvider)
	{
		_editorProvider = editorProvider ?? throw new ArgumentNullException(nameof(editorProvider));
	}

	private WorkflowEditorViewModel GetCurrentEditor()
	{
		return _editorProvider?.Invoke() ?? _editor;
	}
	public void ApplyCustomOverdue()
	{
		int num = ParseOverdueMinutes(CustomOverdueMinutesText);
		_settings.ScheduleOverdueThresholdMinutes = num;
		_settings.Save();
		_scheduler.OverdueThresholdMinutes = num;
		_workerPool.OverdueThresholdMinutes = num;
		string text = FormatOverdueOption(num);
		if (!OverdueOptions.Contains(text))
		{
			OverdueOptions.Insert(0, text);
		}
		SelectedOverdueOption = text;
		IsCustomOverdueVisible = false;
	}

	private static int ParseOverdueMinutes(string option)
	{
		if (string.IsNullOrWhiteSpace(option))
		{
			return 5;
		}
		string text = option.Trim().ToLowerInvariant();
		if (text.Contains("disable") || text.Contains("không") || text == "0")
		{
			return 0;
		}
		Match match = Regex.Match(text, "\\d+");
		if (match.Success && int.TryParse(match.Value, out var result))
		{
			return Math.Max(0, result);
		}
		return 5;
	}

	private static string FormatOverdueOption(int minutes)
	{
		return minutes switch
		{
			0 => "Disabled (0 mins)", 
			5 => "5 mins (Default)", 
			10 => "10 mins", 
			15 => "15 mins", 
			30 => "30 mins", 
			60 => "60 mins", 
			_ => $"{minutes} mins", 
		};
	}
	public async Task RefreshAsync()
	{
		string folder = JobsFolder;
		_scheduler.LoadSchedules();
		(List<(string, FileInfo)>, HashSet<string>, Dictionary<string, string>) obj = await Task.Run(delegate
		{
			if (!Directory.Exists(folder))
			{
				Directory.CreateDirectory(folder);
			}
			List<(string path, FileInfo info)> item6 = (from f in (from f in Directory.GetFiles(folder, "*.json", SearchOption.TopDirectoryOnly)
					where !Path.GetFileName(f).StartsWith("_")
					select f).OrderBy(Path.GetFileNameWithoutExtension)
				select (path: f, info: new FileInfo(f))).ToList();
			HashSet<string> item7 = LoadLockState(folder);
			Dictionary<string, string> item8 = LoadDurationsState(folder);
			return (entries: item6, locked: item7, dur: item8);
		});
		List<(string, FileInfo)> item = obj.Item1;
		HashSet<string> item2 = obj.Item2;
		Dictionary<string, string> item3 = obj.Item3;
		Dictionary<string, JobLibraryItemViewModel> dictionary = _allJobs.ToDictionary<JobLibraryItemViewModel, string>((JobLibraryItemViewModel j) => j.FilePath, StringComparer.OrdinalIgnoreCase);
		foreach (JobLibraryItemViewModel item9 in _allJobs.ToList())
		{
			if (!File.Exists(item9.FilePath))
			{
				_allJobs.Remove(item9);
			}
		}
		foreach (var item10 in item)
		{
			string item4 = item10.Item1;
			FileInfo item5 = item10.Item2;
			string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(item4);
			JobLibraryItemViewModel jobLibraryItemViewModel;
			if (dictionary.TryGetValue(item4, out var value))
			{
				jobLibraryItemViewModel = value;
				jobLibraryItemViewModel.LastModified = item5.LastWriteTime;
			}
			else
			{
				jobLibraryItemViewModel = new JobLibraryItemViewModel
				{
					Name = fileNameWithoutExtension,
					FilePath = item4,
					LastModified = item5.LastWriteTime
				};
				_allJobs.Add(jobLibraryItemViewModel);
			}
			jobLibraryItemViewModel.IsLocked = item2.Contains(Path.GetFileName(item4));
			jobLibraryItemViewModel.IsDisabled = _scheduler.IsJobDisabled(item4);
			jobLibraryItemViewModel.ScheduleList = _scheduler.GetSchedules(item4).ToList();
			string fileName = Path.GetFileName(item4);
			if (item3.TryGetValue(fileName, out var value2))
			{
				jobLibraryItemViewModel.Duration = value2;
			}
			else
			{
				jobLibraryItemViewModel.Duration = "-";
			}
		}
		RefreshScheduleBadges();
		OnPropertyChanged("JobsFolder");
		ApplyFilter();
		OnPropertyChanged("ActiveSchedulesTimeline");
		RefreshTimelineData();
	}

	public void Refresh()
	{
		RefreshAsync();
	}
	public async Task SaveCurrentToLibraryAsync()
	{
		WorkflowEditorViewModel editor = GetCurrentEditor();
		editor.SyncToWorkflow();
		WorkflowDefinition wf = editor.Workflow;
		if (string.IsNullOrWhiteSpace(wf.Name) || wf.Name == "New Workflow")
		{
			string text = PromptWorkflowName(wf.Name);
			if (string.IsNullOrWhiteSpace(text))
			{
				return;
			}
			wf.Name = text;
			editor.WorkflowName = text;
		}
		string jobsFolder = JobsFolder;
		Directory.CreateDirectory(jobsFolder);
		string path = Path.Combine(jobsFolder, SanitizeName(wf.Name) + ".json");
		await _projectManager.SaveProjectAsync(wf, path);
		editor.ProjectPath = path;
		editor.IsDirty = false;
		await RefreshAsync();
		JobLibraryItemViewModel jobLibraryItemViewModel = Jobs.FirstOrDefault((JobLibraryItemViewModel j) => j.FilePath.Equals(path, StringComparison.OrdinalIgnoreCase));
		if (jobLibraryItemViewModel != null)
		{
			SelectedJob = jobLibraryItemViewModel;
		}
		MessageBox.Show("Đã lưu \"" + wf.Name + "\" vào Jobs Library.", "Lưu thành công", MessageBoxButton.OK, MessageBoxImage.Asterisk);
	}

	public static string? PromptWorkflowName(string currentName)
	{
		TextBox input = new TextBox
		{
			Text = ((currentName == "New Workflow") ? "" : currentName),
			Margin = new Thickness(0.0, 8.0, 0.0, 16.0),
			FontSize = 13.5,
			Padding = new Thickness(8.0, 6.0, 8.0, 6.0),
			Foreground = new SolidColorBrush(Colors.White),
			Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1E293B")),
			BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#3B82F6")),
			BorderThickness = new Thickness(1.0),
			CaretBrush = new SolidColorBrush(Colors.White)
		};
		TextBlock element = new TextBlock
		{
			Text = LocalizationService.Instance.T("Nhập tên workflow để lưu vào Jobs Library:", "Enter workflow name to save into Jobs Library:", "Jobs Library에 저장할 워크플로 이름을 입력하세요:"),
			Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#ECEFF1")),
			FontSize = 12.5,
			FontWeight = FontWeights.Medium
		};
		Button button = new Button
		{
			Content = LocalizationService.Instance.T("Lưu", "Save", "저장"),
			MinWidth = 100.0,
			Height = 34.0,
			Padding = new Thickness(16.0, 6.0, 16.0, 6.0),
			Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0288D1")),
			Foreground = new SolidColorBrush(Colors.White),
			FontWeight = FontWeights.SemiBold,
			IsDefault = true,
			Cursor = Cursors.Hand
		};
		Button button2 = new Button
		{
			Content = LocalizationService.Instance.T("Hủy", "Cancel", "취소"),
			MinWidth = 90.0,
			Height = 34.0,
			Margin = new Thickness(0.0, 0.0, 10.0, 0.0),
			Padding = new Thickness(16.0, 6.0, 16.0, 6.0),
			IsCancel = true,
			Cursor = Cursors.Hand
		};
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Right,
			Margin = new Thickness(0.0, 8.0, 0.0, 4.0)
		};
		stackPanel.Children.Add(button2);
		stackPanel.Children.Add(button);
		StackPanel stackPanel2 = new StackPanel
		{
			Margin = new Thickness(20.0, 16.0, 20.0, 20.0)
		};
		stackPanel2.Children.Add(element);
		stackPanel2.Children.Add(input);
		stackPanel2.Children.Add(stackPanel);
		Window win = new Window
		{
			Title = LocalizationService.Instance.T("Lưu Workflow", "Save Workflow", "워크플로 저장"),
			Width = 460.0,
			MinHeight = 205.0,
			SizeToContent = SizeToContent.Height,
			WindowStartupLocation = WindowStartupLocation.CenterOwner,
			Owner = Application.Current?.MainWindow,
			ResizeMode = ResizeMode.NoResize,
			Content = stackPanel2
		};
		win.SetResourceReference(Control.BackgroundProperty, "MaterialDesignPaper");
		bool saved = false;
		button.Click += delegate
		{
			if (string.IsNullOrWhiteSpace(input.Text.Trim()))
			{
				MessageBox.Show(LocalizationService.Instance.T("Vui lòng nhập tên cho workflow.", "Please enter a name for the workflow.", "워크플로 이름을 입력하세요."), LocalizationService.Instance.T("Thiếu tên", "Missing Name", "이름 누락"), MessageBoxButton.OK, MessageBoxImage.Exclamation);
			}
			else
			{
				saved = true;
				win.Close();
			}
		};
		button2.Click += delegate
		{
			win.Close();
		};
		win.Loaded += delegate
		{
			input.Focus();
			input.SelectAll();
		};
		win.ShowDialog();
		if (!saved)
		{
			return null;
		}
		return input.Text.Trim();
	}

	public static string SanitizeName(string name)
	{
		return string.Concat(name.Select((char c) => (!Path.GetInvalidFileNameChars().Contains(c)) ? c : '_'));
	}
	public void RunJob(JobLibraryItemViewModel? item)
	{
		if (item == null)
		{
			item = SelectedJob;
		}
		if (item != null)
		{
			RunJobInternalAsync(item);
		}
	}

	private async Task RunJobInternalAsync(JobLibraryItemViewModel item)
	{
		if (item.IsDisabled)
		{
			MessageBox.Show("Job \"" + item.Name + "\" đang bị vô hiệu hóa.\nBật lại bằng nút Disable trước khi chạy.", "Job bị vô hiệu hóa", MessageBoxButton.OK, MessageBoxImage.Exclamation);
			return;
		}
		WorkflowDefinition workflowDefinition = await _projectManager.OpenProjectAsync(item.FilePath);
		if (workflowDefinition != null)
		{
			_jobQueue.Enqueue(new JobContext
			{
				WorkflowId = workflowDefinition.Id,
				WorkflowName = item.Name,
				Workflow = workflowDefinition,
				TriggerSource = "Manual"
			});
		}
	}
	public async Task OpenInEditorAsync(JobLibraryItemViewModel? item)
	{
		if (item == null)
		{
			item = SelectedJob;
		}
		if (item == null)
		{
			return;
		}
		try
		{
			await GetCurrentEditor().OpenWorkflowAsync(item.FilePath);
			this.NavigationRequested?.Invoke("Editor");
		}
		catch (Exception ex)
		{
			MessageBox.Show("Không thể mở workflow \"" + item.Name + "\":\n" + ex.Message, "Lỗi", MessageBoxButton.OK, MessageBoxImage.Hand);
		}
	}
	public void DeleteJob(JobLibraryItemViewModel? item)
	{
		if (item == null)
		{
			item = SelectedJob;
		}
		if (item != null && MessageBox.Show("Xóa job \"" + item.Name + "\"?", "Xác nhận", MessageBoxButton.YesNo, MessageBoxImage.Exclamation) == MessageBoxResult.Yes)
		{
			_scheduler.RemoveSchedule(item.FilePath);
			try
			{
				File.Delete(item.FilePath);
			}
			catch
			{
			}
			_allJobs.Remove(item);
			ApplyFilter();
			if (SelectedJob == item)
			{
				SelectedJob = null;
			}
		}
	}
	public void OpenJobsFolder()
	{
		string jobsFolder = JobsFolder;
		Directory.CreateDirectory(jobsFolder);
		Process.Start("explorer.exe", jobsFolder);
	}

	private void ApplyFilter()
	{
		if (Jobs == null)
		{
			return;
		}
		string text = SearchText?.Trim() ?? "";
		if (string.IsNullOrEmpty(text))
		{
			SyncCollection(Jobs, _allJobs);
			return;
		}
		List<JobLibraryItemViewModel> source = _allJobs.Where((JobLibraryItemViewModel j) => j.Name.Contains(text, StringComparison.OrdinalIgnoreCase) || j.Duration.Contains(text, StringComparison.OrdinalIgnoreCase) || (j.ScheduleSummary != null && j.ScheduleSummary.Contains(text, StringComparison.OrdinalIgnoreCase))).ToList();
		SyncCollection(Jobs, source);
	}

	private static void SyncCollection(ObservableCollection<JobLibraryItemViewModel> dest, List<JobLibraryItemViewModel> source)
	{
		dest.Clear();
		foreach (JobLibraryItemViewModel item in source)
		{
			dest.Add(item);
		}
	}

	private void RefreshScheduleBadges()
	{
		foreach (JobLibraryItemViewModel allJob in _allJobs)
		{
			allJob.ScheduleList = _scheduler.GetSchedules(allJob.FilePath).ToList();
			allJob.IsDisabled = _scheduler.IsJobDisabled(allJob.FilePath);
		}
		OnPropertyChanged("ActiveSchedulesTimeline");
		RefreshTimelineData();
	}

	private void OnJobStarted(object? sender, JobContext job)
	{
		Application.Current?.Dispatcher.BeginInvoke((Action)delegate
		{
			JobLibraryItemViewModel jobLibraryItemViewModel = _allJobs.FirstOrDefault((JobLibraryItemViewModel j) => j.Name.Equals(job.WorkflowName, StringComparison.OrdinalIgnoreCase));
			if (jobLibraryItemViewModel != null)
			{
				jobLibraryItemViewModel.IsRunning = true;
			}
			RunningCount = _allJobs.Count((JobLibraryItemViewModel j) => j.IsRunning);
		});
	}

	private void OnJobFinished(object? sender, JobContext job)
	{
		Application.Current?.Dispatcher.BeginInvoke((Action)delegate
		{
			JobLibraryItemViewModel jobLibraryItemViewModel = _allJobs.FirstOrDefault((JobLibraryItemViewModel j) => j.Name.Equals(job.WorkflowName, StringComparison.OrdinalIgnoreCase));
			if (jobLibraryItemViewModel != null)
			{
				jobLibraryItemViewModel.IsRunning = false;
			}
			RunningCount = _allJobs.Count((JobLibraryItemViewModel j) => j.IsRunning);
			if (job.Status == JobStatus.Completed)
			{
				long num = (long)job.Elapsed.TotalMilliseconds;
				string duration = ((num < 1000) ? $"{num}ms" : $"{(double)num / 1000.0:F2}s");
				string text = job.ProjectPath;
				if (string.IsNullOrEmpty(text) && jobLibraryItemViewModel != null)
				{
					text = jobLibraryItemViewModel.FilePath;
				}
				if (!string.IsNullOrEmpty(text))
				{
					SaveJobDuration(text, duration);
				}
			}
		});
	}

	public void SaveJobDuration(string filePath, string duration)
	{
		string jobsFolder = JobsFolder;
		string fileName = Path.GetFileName(filePath);
		if (string.IsNullOrEmpty(fileName))
		{
			return;
		}
		try
		{
			Dictionary<string, string> dictionary = LoadDurationsState(jobsFolder);
			dictionary[fileName] = duration;
			Directory.CreateDirectory(jobsFolder);
			File.WriteAllText(Path.Combine(jobsFolder, "_durations.json"), JsonSerializer.Serialize(dictionary));
			Application.Current?.Dispatcher.BeginInvoke((Action)delegate
			{
				RefreshAsync();
			});
		}
		catch
		{
		}
	}

	private static Dictionary<string, string> LoadDurationsState(string folder)
	{
		string path = Path.Combine(folder, "_durations.json");
		if (!File.Exists(path))
		{
			return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		}
		try
		{
			return new Dictionary<string, string>(JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path)) ?? new Dictionary<string, string>(), StringComparer.OrdinalIgnoreCase);
		}
		catch
		{
			return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		}
	}

	private static string LockFilePath(string folder)
	{
		return Path.Combine(folder, "_locks.json");
	}

	private static HashSet<string> LoadLockState(string folder)
	{
		string path = LockFilePath(folder);
		if (!File.Exists(path))
		{
			return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		}
		try
		{
			return new HashSet<string>(JsonSerializer.Deserialize<List<string>>(File.ReadAllText(path)) ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
		}
		catch
		{
			return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		}
	}

	private async Task SaveLockStateAsync()
	{
		string folder = JobsFolder;
		List<string> locked = (from j in Jobs
			where j.IsLocked
			select Path.GetFileName(j.FilePath)).ToList();
		try
		{
			await Task.Run(delegate
			{
				Directory.CreateDirectory(folder);
				File.WriteAllText(LockFilePath(folder), JsonSerializer.Serialize(locked));
			});
		}
		catch
		{
		}
	}

	private static SolidColorBrush CreateFrozenBrush(string hex)
	{
		SolidColorBrush solidColorBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
		solidColorBrush.Freeze();
		return solidColorBrush;
	}
	public void SetTimelineView(string view)
	{
		string text = view?.ToLowerInvariant();
		TimelineViewMode currentTimelineView = ((text == "week") ? TimelineViewMode.Week : ((text == "month") ? TimelineViewMode.Month : TimelineViewMode.Day));
		CurrentTimelineView = currentTimelineView;
		RefreshTimelineData();
	}
	public void PreviousTimelinePeriod()
	{
		CurrentTimelineDate = CurrentTimelineView switch
		{
			TimelineViewMode.Day => CurrentTimelineDate.AddDays(-1.0), 
			TimelineViewMode.Week => CurrentTimelineDate.AddDays(-7.0), 
			TimelineViewMode.Month => CurrentTimelineDate.AddMonths(-1), 
			_ => CurrentTimelineDate.AddDays(-1.0), 
		};
		RefreshTimelineData();
	}
	public void NextTimelinePeriod()
	{
		CurrentTimelineDate = CurrentTimelineView switch
		{
			TimelineViewMode.Day => CurrentTimelineDate.AddDays(1.0), 
			TimelineViewMode.Week => CurrentTimelineDate.AddDays(7.0), 
			TimelineViewMode.Month => CurrentTimelineDate.AddMonths(1), 
			_ => CurrentTimelineDate.AddDays(1.0), 
		};
		RefreshTimelineData();
	}
	public void TodayTimeline()
	{
		CurrentTimelineDate = DateTime.Today;
		RefreshTimelineData();
	}
	public void TogglePlanOverviewMaximize()
	{
		IsPlanOverviewMaximized = !IsPlanOverviewMaximized;
	}

	public void RefreshTimelineData()
	{
		try
		{
			OnPropertyChanged("CurrentPeriodText");
			OnPropertyChanged("IsDayView");
			OnPropertyChanged("IsWeekView");
			OnPropertyChanged("IsMonthView");
			List<JobLibraryItemViewModel> list = _allJobs.Where((JobLibraryItemViewModel j) => !j.IsDisabled).ToList();
			DateTime date = CurrentTimelineDate.Date;
			Dictionary<string, List<(int, int, string)>> dictionary = new Dictionary<string, List<(int, int, string)>>(StringComparer.OrdinalIgnoreCase);
			int num = 0;
			int num2 = 0;
			foreach (JobLibraryItemViewModel item2 in list)
			{
				List<(int, int, string)> list2 = new List<(int, int, string)>();
				List<JobSchedule> list3 = item2.ScheduleList.Where((JobSchedule s) => s.IsEnabled).ToList();
				if (list3.Count == 0 && _scheduler != null)
				{
					list3 = (from s in _scheduler.GetSchedules(item2.FilePath)
						where s.IsEnabled
						select s).ToList();
				}
				foreach (JobSchedule item3 in list3)
				{
					if (DoesScheduleRunOnDate(item3, date))
					{
						int num3 = item3.Hour * 60 + item3.Minute;
						int estimatedDurationMinutes = GetEstimatedDurationMinutes(item2);
						int num4 = Math.Min(1440, num3 + estimatedDurationMinutes);
						string item = ((!string.IsNullOrEmpty(item3.JobName)) ? item3.JobName : item2.Name);
						list2.Add((num3, num4, item));
						num += num4 - num3;
						num2++;
					}
				}
				dictionary[item2.Name] = list2.OrderBy<(int, int, string), int>(((int Start, int End, string Title) r) => r.Start).ToList();
			}
			DayTimelineRows.Clear();
			foreach (JobLibraryItemViewModel item4 in list)
			{
				if (!dictionary.TryGetValue(item4.Name, out var value))
				{
					value = new List<(int, int, string)>();
				}
				string processName = ((!string.IsNullOrEmpty(item4.ScheduleSummary) && item4.ScheduleSummary != "Không có lịch") ? item4.ScheduleSummary : ((value.Count > 0) ? $"{value.Count} runs scheduled" : "Chưa có lịch chạy hôm nay"));
				DayTimelineJobRow dayTimelineJobRow = new DayTimelineJobRow
				{
					JobName = item4.Name,
					ProcessName = processName,
					JobFilePath = item4.FilePath
				};
				int num5 = 0;
				foreach (var (num6, num7, text) in value)
				{
					if (num6 > num5)
					{
						int num8 = num6 - num5;
						dayTimelineJobRow.Blocks.Add(new TimelineBlockItem
						{
							StartMinute = num5,
							DurationMinutes = num8,
							IsAvailable = true,
							Title = ((num8 >= 60) ? "FREE" : ""),
							TimeRange = FormatMinute(num5) + " → " + FormatMinute(num6),
							BackgroundBrush = AvailableBgBrush,
							BorderBrush = AvailableBorderBrush,
							ForegroundBrush = AvailableTextBrush,
							TooltipText = $"{LocalizationService.Instance.AvailableLabel}: {FormatMinute(num5)} → {FormatMinute(num6)} ({FormatDuration(num8)})"
						});
					}
					int durationMinutes = Math.Max(15, num7 - num6);
					dayTimelineJobRow.Blocks.Add(new TimelineBlockItem
					{
						StartMinute = num6,
						DurationMinutes = durationMinutes,
						IsAvailable = false,
						Title = text,
						TimeRange = FormatMinute(num6) + " → " + FormatMinute(num7),
						BackgroundBrush = ScheduledBgBrush,
						BorderBrush = ScheduledBorderBrush,
						ForegroundBrush = Brushes.White,
						TimeForegroundBrush = ScheduledTextBrush,
						TooltipText = $"{item4.Name}: {text} ({FormatMinute(num6)} → {FormatMinute(num7)})"
					});
					num5 = Math.Max(num5, num7);
				}
				if (num5 < 1440)
				{
					int num9 = 1440 - num5;
					dayTimelineJobRow.Blocks.Add(new TimelineBlockItem
					{
						StartMinute = num5,
						DurationMinutes = num9,
						IsAvailable = true,
						Title = ((num9 >= 60) ? "FREE" : ""),
						TimeRange = FormatMinute(num5) + " → 24:00",
						BackgroundBrush = AvailableBgBrush,
						BorderBrush = AvailableBorderBrush,
						ForegroundBrush = AvailableTextBrush,
						TooltipText = $"{LocalizationService.Instance.AvailableLabel}: {FormatMinute(num5)} → 24:00 ({FormatDuration(num9)})"
					});
				}
				DayTimelineRows.Add(dayTimelineJobRow);
			}
			AvailableSlots.Clear();
			CalculateGlobalAvailableWindows(dictionary);
			KpiScheduledRuns = $"{num2} Runs";
			int value2 = num / 60;
			int value3 = num % 60;
			KpiUsedCapacity = $"{value2}h {value3:D2}m";
			KpiUsedPercent = Math.Clamp(Math.Round((double)num / 1440.0 * 100.0, 1), 0.0, 100.0);
			int num10 = Math.Max(0, 1440 - num);
			int value4 = num10 / 60;
			int value5 = num10 % 60;
			KpiAvailableCapacity = $"{value4}h {value5:D2}m";
			KpiAvailablePercent = Math.Clamp(Math.Round((double)num10 / 1440.0 * 100.0, 1), 0.0, 100.0);
			BuildWeekTimeline(list);
			BuildMonthTimeline(list);
		}
		catch
		{
		}
	}

	private void CalculateGlobalAvailableWindows(Dictionary<string, List<(int Start, int End, string Title)>> dayRunsByJob)
	{
		int[] array = new int[48];
		foreach (List<(int, int, string)> value in dayRunsByJob.Values)
		{
			foreach (var item3 in value)
			{
				int item = item3.Item1;
				int item2 = item3.Item2;
				int num = Math.Clamp(item / 30, 0, 47);
				int num2 = Math.Clamp((item2 - 1) / 30, 0, 47);
				for (int i = num; i <= num2; i++)
				{
					array[i]++;
				}
			}
		}
		int num3 = -1;
		int num4 = 0;
		int num5 = 48;
		int num6 = 0;
		for (int j = 0; j <= 48; j++)
		{
			if (j < 48 && array[j] == 0)
			{
				if (num3 == -1)
				{
					num3 = j;
				}
			}
			else if (num3 != -1)
			{
				int num7 = j - num3;
				int num8 = num3 * 30;
				int num9 = j * 30;
				int num10 = num9 - num8;
				if (num10 >= 60)
				{
					AvailableSlots.Add(new AvailableSlotItem
					{
						TimeRange = FormatMinute(num8) + " → " + FormatMinute(num9),
						DurationText = FormatDuration(num10) + " available"
					});
				}
				if (num7 > num6)
				{
					num6 = num7;
					num4 = num8;
					num5 = num9;
				}
				num3 = -1;
			}
		}
		if (num6 > 0)
		{
			KpiLargestFreeWindow = FormatDuration(num5 - num4);
			KpiLargestFreeWindowRange = FormatMinute(num4) + " → " + FormatMinute(num5);
			LowestPeriod = KpiLargestFreeWindowRange;
		}
		else
		{
			KpiLargestFreeWindow = "0h";
			KpiLargestFreeWindowRange = "-";
			LowestPeriod = "-";
		}
		int num11 = 0;
		int num12 = -1;
		for (int k = 0; k < 48; k++)
		{
			if (array[k] > num11)
			{
				num11 = array[k];
				num12 = k;
			}
		}
		if (num12 != -1 && num11 > 0)
		{
			int num13 = num12;
			int l = num12;
			while (num13 > 0 && array[num13 - 1] == num11)
			{
				num13--;
			}
			for (; l < 47 && array[l + 1] == num11; l++)
			{
			}
			PeakPeriod = FormatMinute(num13 * 30) + " → " + FormatMinute((l + 1) * 30);
		}
		else
		{
			PeakPeriod = "08:00 → 10:30";
		}
	}

	private void BuildWeekTimeline(List<JobLibraryItemViewModel> enabledJobs)
	{
		WeekTimelineRows.Clear();
		DateTime weekStartDate = GetWeekStartDate(CurrentTimelineDate);
		for (int i = 0; i < 7; i++)
		{
			DateTime dateTime = weekStartDate.AddDays(i);
			WeekTimelineDayRow weekTimelineDayRow = new WeekTimelineDayRow
			{
				DayName = $"{GetShortDayName(dateTime.DayOfWeek)} {dateTime.Day}",
				Date = dateTime,
				IsToday = (dateTime.Date == DateTime.Today)
			};
			List<(int, int, string)> runsForDate = GetRunsForDate(dateTime, enabledJobs);
			for (int j = 0; j < 24; j++)
			{
				int hStart = j * 60;
				int hEnd = (j + 1) * 60;
				int num = runsForDate.Count<(int, int, string)>(((int Start, int End, string Title) r) => r.Start < hEnd && r.End > hStart);
				WeekHourCellItem weekHourCellItem = new WeekHourCellItem
				{
					HourIndex = j,
					HourText = $"{j:D2}",
					JobCount = num
				};
				switch (num)
				{
				case 0:
					weekHourCellItem.StateBrush = AvailableBgBrush;
					weekHourCellItem.ForegroundBrush = AvailableTextBrush;
					weekHourCellItem.Label = "";
					weekHourCellItem.TooltipText = $"{dateTime:dd/MM} {j:D2}:00 - {j + 1:D2}:00: Available";
					break;
				case 1:
					weekHourCellItem.StateBrush = ScheduledBgBrush;
					weekHourCellItem.ForegroundBrush = ScheduledTextBrush;
					weekHourCellItem.Label = "1";
					weekHourCellItem.TooltipText = $"{dateTime:dd/MM} {j:D2}:00 - {j + 1:D2}:00: 1 RPA Scheduled";
					break;
				default:
					weekHourCellItem.StateBrush = HighLoadBgBrush;
					weekHourCellItem.ForegroundBrush = Brushes.White;
					weekHourCellItem.Label = num.ToString();
					weekHourCellItem.TooltipText = $"{dateTime:dd/MM} {j:D2}:00 - {j + 1:D2}:00: {num} AutoMake Jobs (Peak)";
					break;
				}
				weekTimelineDayRow.Hours.Add(weekHourCellItem);
			}
			WeekTimelineRows.Add(weekTimelineDayRow);
		}
	}

	private void BuildMonthTimeline(List<JobLibraryItemViewModel> enabledJobs)
	{
		MonthTimelineDays.Clear();
		int year = CurrentTimelineDate.Year;
		int month = CurrentTimelineDate.Month;
		int num = DateTime.DaysInMonth(year, month);
		int num2 = (int)(new DateTime(year, month, 1).DayOfWeek - 1 + 7) % 7;
		for (int i = 0; i < num2; i++)
		{
			MonthTimelineDays.Add(new MonthTimelineDayItem
			{
				IsCurrentMonth = false,
				BorderBrush = Brushes.Transparent
			});
		}
		for (int j = 1; j <= num; j++)
		{
			DateTime date = new DateTime(year, month, j);
			double num3 = Math.Round((double)GetRunsForDate(date, enabledJobs).Sum<(int, int, string)>(((int Start, int End, string Title) r) => Math.Max(15, r.End - r.Start)) / 60.0, 1);
			double value = Math.Max(0.0, Math.Round(24.0 - num3, 1));
			int utilizationPercent = (int)Math.Clamp(Math.Round(num3 / 24.0 * 100.0), 0.0, 100.0);
			MonthTimelineDays.Add(new MonthTimelineDayItem
			{
				Date = date,
				DayNumber = j,
				IsCurrentMonth = true,
				IsToday = (date.Date == DateTime.Today),
				ScheduledHours = num3,
				ScheduledHoursText = $"● {num3:F0}h scheduled",
				AvailableHoursText = $"● {value:F0}h available",
				UtilizationPercent = utilizationPercent,
				BorderBrush = ((date.Date == DateTime.Today) ? Brushes.Cyan : CreateFrozenBrush("#263F5F"))
			});
		}
	}

	private List<(int Start, int End, string Title)> GetRunsForDate(DateTime date, List<JobLibraryItemViewModel> enabledJobs)
	{
		List<(int, int, string)> list = new List<(int, int, string)>();
		foreach (JobLibraryItemViewModel enabledJob in enabledJobs)
		{
			List<JobSchedule> list2 = enabledJob.ScheduleList.Where((JobSchedule s) => s.IsEnabled).ToList();
			if (list2.Count == 0 && _scheduler != null)
			{
				list2 = (from s in _scheduler.GetSchedules(enabledJob.FilePath)
					where s.IsEnabled
					select s).ToList();
			}
			foreach (JobSchedule item3 in list2)
			{
				if (DoesScheduleRunOnDate(item3, date))
				{
					int num = item3.Hour * 60 + item3.Minute;
					int estimatedDurationMinutes = GetEstimatedDurationMinutes(enabledJob);
					int item = Math.Min(1440, num + estimatedDurationMinutes);
					string item2 = ((!string.IsNullOrEmpty(item3.JobName)) ? item3.JobName : enabledJob.Name);
					list.Add((num, item, item2));
				}
			}
		}
		return list;
	}

	private static int GetEstimatedDurationMinutes(JobLibraryItemViewModel job)
	{
		if (!string.IsNullOrEmpty(job.Duration) && job.Duration != "-")
		{
			string text = job.Duration.ToLowerInvariant();
			if (text.Contains('h'))
			{
				string[] array = text.Split('h');
				if (int.TryParse(array[0].Trim(), out var result))
				{
					int result2 = 0;
					if (array.Length > 1 && array[1].Contains('m'))
					{
						int.TryParse(array[1].Replace("m", "").Trim(), out result2);
					}
					return Math.Max(30, result * 60 + result2);
				}
			}
			if (text.Contains('m') && !text.Contains('s') && int.TryParse(text.Replace("m", "").Trim(), out var result3))
			{
				return Math.Max(30, result3);
			}
		}
		return 60;
	}

	private static bool DoesScheduleRunOnDate(JobSchedule s, DateTime date)
	{
		if (!s.IsEnabled)
		{
			return false;
		}
		switch (s.Type)
		{
		case ScheduleType.Daily:
			return true;
		case ScheduleType.Weekdays:
		{
			DayOfWeek dayOfWeek = date.DayOfWeek;
			bool flag = ((dayOfWeek == DayOfWeek.Sunday || dayOfWeek == DayOfWeek.Saturday) ? true : false);
			return !flag;
		}
		case ScheduleType.Weekly:
		{
			List<DayOfWeek> daysOfWeek = s.DaysOfWeek;
			return (daysOfWeek != null && daysOfWeek.Count > 0) ? s.DaysOfWeek.Contains(date.DayOfWeek) : (s.DayOfWeek == date.DayOfWeek);
		}
		case ScheduleType.Monthly:
			return date.Day == s.DayOfMonth;
		case ScheduleType.Interval:
			return true;
		default:
			return false;
		}
	}

	private static DateTime GetWeekStartDate(DateTime date)
	{
		int num = (int)(7 + (date.DayOfWeek - 1)) % 7;
		return date.Date.AddDays(-1 * num);
	}

	private static string GetShortDayName(DayOfWeek dow)
	{
		return dow switch
		{
			DayOfWeek.Monday => "Mon", 
			DayOfWeek.Tuesday => "Tue", 
			DayOfWeek.Wednesday => "Wed", 
			DayOfWeek.Thursday => "Thu", 
			DayOfWeek.Friday => "Fri", 
			DayOfWeek.Saturday => "Sat", 
			DayOfWeek.Sunday => "Sun", 
			_ => dow.ToString(), 
		};
	}

	private static string GetWeekPeriodText(DateTime date)
	{
		DateTime weekStartDate = GetWeekStartDate(date);
		DateTime value = weekStartDate.AddDays(6.0);
		return $"{weekStartDate:dd/MM} - {value:dd/MM/yyyy}";
	}

	private static string GetDefaultProcessName(string botName)
	{
		return botName switch
		{
			"BOT-01" => "Sales Reporting", 
			"BOT-02" => "Order Processing", 
			"BOT-03" => "SAP Finance", 
			"BOT-04" => "Inventory", 
			_ => "Workflow Process", 
		};
	}

	private static string FormatMinute(int m)
	{
		int value = Math.Clamp(m / 60, 0, 24);
		int value2 = Math.Clamp(m % 60, 0, 59);
		return $"{value:D2}:{value2:D2}";
	}

	private static string FormatDuration(int m)
	{
		if (m >= 60)
		{
			int value = m / 60;
			int num = m % 60;
			if (num > 0)
			{
				return $"{value}h {num}m";
			}
			return $"{value}h";
		}
		return $"{m}m";
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	private void OnSearchTextChanged(string value)
	{
		ApplyFilter();
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	private void OnSelectedOverdueOptionChanged(string value)
	{
		if (string.IsNullOrWhiteSpace(value))
		{
			return;
		}
		if (value.Contains("Custom (Specify") || value.Contains("Specify minutes"))
		{
			IsCustomOverdueVisible = true;
			CustomOverdueMinutesText = ((_settings.ScheduleOverdueThresholdMinutes > 0) ? _settings.ScheduleOverdueThresholdMinutes.ToString() : "5");
			return;
		}
		IsCustomOverdueVisible = false;
		int num = ParseOverdueMinutes(value);
		_settings.ScheduleOverdueThresholdMinutes = num;
		_settings.Save();
		_scheduler.OverdueThresholdMinutes = num;
		_workerPool.OverdueThresholdMinutes = num;
		string item = FormatOverdueOption(num);
		if (!OverdueOptions.Contains(item) && !OverdueOptions.Contains(value.Trim()))
		{
			OverdueOptions.Insert(0, item);
		}
	}
}
