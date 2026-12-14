using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Runtime.InteropServices;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel.__Internals;
using AutoMake.Abstractions.Models;

namespace AutoMake.App.ViewModels;

public class JobLibraryItemViewModel : ObservableObject
{
	private string _name = "";
	private string _filePath = "";
	private DateTime _lastModified;
	private bool _isRunning;
	private bool _isLocked;
	private bool _isDisabled;
	private string _duration = "-";
	private List<JobSchedule> _scheduleList = new List<JobSchedule>();

	public JobSchedule? Schedule
	{
		get
		{
			if (ScheduleList.Count <= 0)
			{
				return null;
			}
			return ScheduleList[0];
		}
		set
		{
			List<JobSchedule> list;
			if (value == null)
			{
				list = new List<JobSchedule>();
			}
			else
			{
				int num = 1;
				list = new List<JobSchedule>(num);
				CollectionsMarshal.SetCount(list, num);
				CollectionsMarshal.AsSpan(list)[0] = value;
			}
			ScheduleList = list;
		}
	}

	public string StatusText
	{
		get
		{
			if (!IsRunning)
			{
				return "Chờ";
			}
			return "Đang chạy";
		}
	}

	public string StatusColor
	{
		get
		{
			if (!IsRunning)
			{
				return "#607D8B";
			}
			return "#4CAF50";
		}
	}

	public string ScheduleSummary => ScheduleList.Count switch
	{
		0 => "Không có plan", 
		1 => ScheduleList[0].Summary, 
		_ => $"{ScheduleList.Count} plan", 
	};

	public bool HasSchedule => ScheduleList.Count > 0;

	public string NextRunText
	{
		get
		{
			DateTime? dateTime = ScheduleList.Where((JobSchedule s) => s.NextRun.HasValue).MinBy((JobSchedule s) => s.NextRun.Value)?.NextRun;
			if (!dateTime.HasValue)
			{
				return "-";
			}
			return dateTime.Value.ToString("dd/MM HH:mm");
		}
	}

	public string LastModifiedText
	{
		get
		{
			if (!(LastModified == default(DateTime)))
			{
				return LastModified.ToString("dd/MM/yyyy HH:mm");
			}
			return "-";
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string Name
	{
		get
		{
			return _name;
		}
		[MemberNotNull("_name")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_name, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.Name);
				_name = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.Name);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string FilePath
	{
		get
		{
			return _filePath;
		}
		[MemberNotNull("_filePath")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_filePath, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.FilePath);
				_filePath = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.FilePath);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public DateTime LastModified
	{
		get
		{
			return _lastModified;
		}
		set
		{
			if (!EqualityComparer<DateTime>.Default.Equals(_lastModified, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.LastModified);
				_lastModified = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.LastModified);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsRunning
	{
		get
		{
			return _isRunning;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isRunning, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsRunning);
				_isRunning = value;
				OnIsRunningChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsRunning);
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
	public bool IsDisabled
	{
		get
		{
			return _isDisabled;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isDisabled, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsDisabled);
				_isDisabled = value;
				OnIsDisabledChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsDisabled);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string Duration
	{
		get
		{
			return _duration;
		}
		[MemberNotNull("_duration")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_duration, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.Duration);
				_duration = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.Duration);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public List<JobSchedule> ScheduleList
	{
		get
		{
			return _scheduleList;
		}
		[MemberNotNull("_scheduleList")]
		set
		{
			if (!EqualityComparer<List<JobSchedule>>.Default.Equals(_scheduleList, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ScheduleList);
				_scheduleList = value;
				OnScheduleListChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ScheduleList);
			}
		}
	}

	private void RefreshScheduleProps()
	{
		OnPropertyChanged("StatusText");
		OnPropertyChanged("StatusColor");
		OnPropertyChanged("ScheduleSummary");
		OnPropertyChanged("HasSchedule");
		OnPropertyChanged("NextRunText");
		OnPropertyChanged("Schedule");
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	private void OnIsRunningChanged(bool value)
	{
		RefreshScheduleProps();
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	private void OnIsDisabledChanged(bool value)
	{
		RefreshScheduleProps();
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	private void OnScheduleListChanged(List<JobSchedule> value)
	{
		RefreshScheduleProps();
	}
}
