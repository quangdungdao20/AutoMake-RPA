using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel.__Internals;
using CommunityToolkit.Mvvm.Input;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Core.Jobs;

namespace AutoMake.App.ViewModels;

public class JobQueueViewModel : ObservableObject
{
	private readonly WorkerPool _workerPool;

	private readonly IJobQueue _queue;

	private readonly DispatcherTimer _refreshTimer;
	private ObservableCollection<JobContext> _activeJobs = new ObservableCollection<JobContext>();
	private ObservableCollection<JobContext> _pendingJobs = new ObservableCollection<JobContext>();
	private int _activeCount;
	private int _pendingCount;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand<string>? cancelJobCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? cancelAllCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand<string>? cancelPendingJobCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public ObservableCollection<JobContext> ActiveJobs
	{
		get
		{
			return _activeJobs;
		}
		[MemberNotNull("_activeJobs")]
		set
		{
			if (!EqualityComparer<ObservableCollection<JobContext>>.Default.Equals(_activeJobs, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ActiveJobs);
				_activeJobs = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ActiveJobs);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public ObservableCollection<JobContext> PendingJobs
	{
		get
		{
			return _pendingJobs;
		}
		[MemberNotNull("_pendingJobs")]
		set
		{
			if (!EqualityComparer<ObservableCollection<JobContext>>.Default.Equals(_pendingJobs, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.PendingJobs);
				_pendingJobs = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.PendingJobs);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public int ActiveCount
	{
		get
		{
			return _activeCount;
		}
		set
		{
			if (!EqualityComparer<int>.Default.Equals(_activeCount, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ActiveCount);
				_activeCount = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ActiveCount);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public int PendingCount
	{
		get
		{
			return _pendingCount;
		}
		set
		{
			if (!EqualityComparer<int>.Default.Equals(_pendingCount, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.PendingCount);
				_pendingCount = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.PendingCount);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand<string> CancelJobCommand => cancelJobCommand ?? (cancelJobCommand = new RelayCommand<string>(CancelJob));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand CancelAllCommand => cancelAllCommand ?? (cancelAllCommand = new RelayCommand(CancelAll));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand<string> CancelPendingJobCommand => cancelPendingJobCommand ?? (cancelPendingJobCommand = new RelayCommand<string>(CancelPendingJob));

	public JobQueueViewModel(WorkerPool pool, IJobQueue queue)
	{
		_workerPool = pool;
		_queue = queue;
		pool.JobStarted += OnJobStarted;
		pool.JobFinished += OnJobFinished;
		_refreshTimer = new DispatcherTimer
		{
			Interval = TimeSpan.FromSeconds(5.0)
		};
		_refreshTimer.Tick += delegate
		{
			RefreshPending();
		};
		_refreshTimer.Start();
		RefreshPending();
	}
	public void CancelJob(string jobId)
	{
		_workerPool.CancelJob(jobId);
	}
	public void CancelAll()
	{
		_workerPool.CancelAll();
	}
	public void CancelPendingJob(string jobId)
	{
		_queue.CancelPending(jobId);
		RefreshPending();
	}

	private void RefreshPending()
	{
		PendingJobs = new ObservableCollection<JobContext>(_queue.GetPending());
		PendingCount = _queue.PendingCount;
	}

	private void OnJobStarted(object? sender, JobContext job)
	{
		Application.Current?.Dispatcher.BeginInvoke((Action)delegate
		{
			ActiveJobs.Add(job);
			ActiveCount = ActiveJobs.Count;
			RefreshPending();
		});
	}

	private void OnJobFinished(object? sender, JobContext job)
	{
		Application.Current?.Dispatcher.BeginInvoke((Action)delegate
		{
			ActiveJobs.Remove(job);
			ActiveCount = ActiveJobs.Count;
		});
	}
}
