using System;
using System.CodeDom.Compiler;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel.__Internals;
using CommunityToolkit.Mvvm.Input;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Core.Engine;

namespace AutoMake.App.ViewModels;

public class ExecutionViewModel : ObservableObject
{
	private readonly IWorkflowEngine _engine;

	private readonly BreakpointManager _breakpoints;

	private CancellationTokenSource? _cts;

	private DispatcherTimer? _elapsedTimer;

	private readonly Stopwatch _sw = new Stopwatch();

	private string? _debugJobId;

	private JobContext? _debugContext;

	private WorkflowDefinition? _debugWorkflow;

	private string? _pausedStepId;

	private bool _isRerunningStep;

	private readonly HashSet<string> _activeJobIds = new HashSet<string>();

	private readonly object _activeJobsLock = new object();

	private readonly ConcurrentDictionary<string, DateTime> _stepStartTimes = new ConcurrentDictionary<string, DateTime>();
	private ObservableCollection<LogLineViewModel> _logLines = new ObservableCollection<LogLineViewModel>();
	private string _currentStepName = string.Empty;
	private string _runningWorkflowName = "Workflow";
	private int _progress;
	private int _totalSteps;
	private string _elapsedTime = "00:00:00";
	private bool _isRunning;
	private bool _isPaused;
	private JobStatus _jobStatus;
	private string _statusText = "Ready";
	private ObservableCollection<DebugStepItemViewModel> _debugSteps = new ObservableCollection<DebugStepItemViewModel>();
	private DebugStepItemViewModel? _selectedDebugStep;
	private bool _isStepDebugMode;
	private bool _shutdownAfterRun;
	private bool _isShutdownPending;
	private string _shutdownPendingText = string.Empty;

	private DispatcherTimer? _shutdownCountdownTimer;

	private int _shutdownCountdownSeconds;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private AsyncRelayCommand<WorkflowDefinition?>? runWorkflowCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private AsyncRelayCommand<WorkflowDefinition?>? debugWorkflowCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? cancelShutdownCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? stopWorkflowCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private AsyncRelayCommand? pauseResumeCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? clearLogCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private AsyncRelayCommand? stepOverCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private AsyncRelayCommand? runAllDebugStepsCommand;

	public double ProgressPercent
	{
		get
		{
			if (TotalSteps <= 0)
			{
				return 0.0;
			}
			return (double)Progress / (double)TotalSteps * 100.0;
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public ObservableCollection<LogLineViewModel> LogLines
	{
		get
		{
			return _logLines;
		}
		[MemberNotNull("_logLines")]
		set
		{
			if (!EqualityComparer<ObservableCollection<LogLineViewModel>>.Default.Equals(_logLines, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.LogLines);
				_logLines = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.LogLines);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string CurrentStepName
	{
		get
		{
			return _currentStepName;
		}
		[MemberNotNull("_currentStepName")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_currentStepName, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.CurrentStepName);
				_currentStepName = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.CurrentStepName);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string RunningWorkflowName
	{
		get
		{
			return _runningWorkflowName;
		}
		[MemberNotNull("_runningWorkflowName")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_runningWorkflowName, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.RunningWorkflowName);
				_runningWorkflowName = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.RunningWorkflowName);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public int Progress
	{
		get
		{
			return _progress;
		}
		set
		{
			if (!EqualityComparer<int>.Default.Equals(_progress, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.Progress);
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ProgressPercent);
				_progress = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.Progress);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ProgressPercent);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public int TotalSteps
	{
		get
		{
			return _totalSteps;
		}
		set
		{
			if (!EqualityComparer<int>.Default.Equals(_totalSteps, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.TotalSteps);
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ProgressPercent);
				_totalSteps = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.TotalSteps);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ProgressPercent);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string ElapsedTime
	{
		get
		{
			return _elapsedTime;
		}
		[MemberNotNull("_elapsedTime")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_elapsedTime, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ElapsedTime);
				_elapsedTime = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ElapsedTime);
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
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsRunning);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsPaused
	{
		get
		{
			return _isPaused;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isPaused, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsPaused);
				_isPaused = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsPaused);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public JobStatus JobStatus
	{
		get
		{
			return _jobStatus;
		}
		set
		{
			if (!EqualityComparer<JobStatus>.Default.Equals(_jobStatus, value))
			{
				_ = _jobStatus;
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.JobStatus);
				_jobStatus = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.JobStatus);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string StatusText
	{
		get
		{
			return _statusText;
		}
		[MemberNotNull("_statusText")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_statusText, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.StatusText);
				_statusText = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.StatusText);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public ObservableCollection<DebugStepItemViewModel> DebugSteps
	{
		get
		{
			return _debugSteps;
		}
		[MemberNotNull("_debugSteps")]
		set
		{
			if (!EqualityComparer<ObservableCollection<DebugStepItemViewModel>>.Default.Equals(_debugSteps, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.DebugSteps);
				_debugSteps = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.DebugSteps);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public DebugStepItemViewModel? SelectedDebugStep
	{
		get
		{
			return _selectedDebugStep;
		}
		set
		{
			if (!EqualityComparer<DebugStepItemViewModel>.Default.Equals(_selectedDebugStep, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.SelectedDebugStep);
				_selectedDebugStep = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.SelectedDebugStep);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsStepDebugMode
	{
		get
		{
			return _isStepDebugMode;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isStepDebugMode, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsStepDebugMode);
				_isStepDebugMode = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsStepDebugMode);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public bool ShutdownAfterRun
	{
		get
		{
			return _shutdownAfterRun;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_shutdownAfterRun, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ShutdownAfterRun);
				_shutdownAfterRun = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ShutdownAfterRun);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsShutdownPending
	{
		get
		{
			return _isShutdownPending;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isShutdownPending, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsShutdownPending);
				_isShutdownPending = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsShutdownPending);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string ShutdownPendingText
	{
		get
		{
			return _shutdownPendingText;
		}
		[MemberNotNull("_shutdownPendingText")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_shutdownPendingText, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ShutdownPendingText);
				_shutdownPendingText = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ShutdownPendingText);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand<WorkflowDefinition?> RunWorkflowCommand => runWorkflowCommand ?? (runWorkflowCommand = new AsyncRelayCommand<WorkflowDefinition>(RunWorkflowAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand<WorkflowDefinition?> DebugWorkflowCommand => debugWorkflowCommand ?? (debugWorkflowCommand = new AsyncRelayCommand<WorkflowDefinition>(DebugWorkflowAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand CancelShutdownCommand => cancelShutdownCommand ?? (cancelShutdownCommand = new RelayCommand(CancelShutdown));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand StopWorkflowCommand => stopWorkflowCommand ?? (stopWorkflowCommand = new RelayCommand(StopWorkflow));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand PauseResumeCommand => pauseResumeCommand ?? (pauseResumeCommand = new AsyncRelayCommand(PauseResumeAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand ClearLogCommand => clearLogCommand ?? (clearLogCommand = new RelayCommand(ClearLog));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand StepOverCommand => stepOverCommand ?? (stepOverCommand = new AsyncRelayCommand(StepOverAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand RunAllDebugStepsCommand => runAllDebugStepsCommand ?? (runAllDebugStepsCommand = new AsyncRelayCommand(RunAllDebugStepsAsync));

	public event Action<string?, bool>? StepHighlightRequested;

	public event Action<string>? RunningStepFocusRequested;

	public event Action<string>? CurrentDebugStepChanged;

	public event Action? InteractiveSessionStarted;

	public event Action? InteractiveSessionEnded;

	public event Action<bool>? AutomationActivityChanged;

	public event Action? NormalRunStarted;

	public event Action? NormalRunEnded;

	public ExecutionViewModel(IWorkflowEngine engine, BreakpointManager breakpoints)
	{
		_engine = engine;
		_breakpoints = breakpoints;
		_engine.LogEmitted += OnLogEmitted;
		_engine.StepStarted += OnStepStarted;
		_engine.StepCompleted += OnStepCompleted;
		_engine.JobStatusChanged += OnJobStatusChanged;
		_engine.BreakpointHit += OnBreakpointHit;
	}
	public async Task RunWorkflowAsync(WorkflowDefinition? workflow)
	{
		await RunWorkflowInternalAsync(workflow, stepDebugMode: false);
	}
	public async Task DebugWorkflowAsync(WorkflowDefinition? workflow)
	{
		await RunWorkflowInternalAsync(workflow, stepDebugMode: true);
	}

	private async Task RunWorkflowInternalAsync(WorkflowDefinition? workflow, bool stepDebugMode)
	{
		if (workflow == null || IsRunning)
		{
			return;
		}
		LogLines.Clear();
		PrepareDebugSteps(workflow);
		Progress = 0;
		TotalSteps = workflow.Steps.Count;
		RunningWorkflowName = workflow.Name ?? "Workflow";
		_cts = new CancellationTokenSource();
		IsRunning = true;
		IsPaused = false;
		IsStepDebugMode = stepDebugMode;
		StatusText = "Running";
		if (!stepDebugMode)
		{
			this.NormalRunStarted?.Invoke();
		}
		this.StepHighlightRequested?.Invoke(null, arg2: false);
		_sw.Restart();
		StartElapsedTimer();
		JobContext context = new JobContext
		{
			WorkflowId = workflow.Id,
			WorkflowName = workflow.Name,
			Workflow = workflow
		};
		_debugJobId = context.JobId;
		_debugContext = context;
		_debugWorkflow = workflow;
		_pausedStepId = null;
		List<(WorkflowStep Step, bool Breakpoint)> originalBreakpoints = workflow.Steps.Select((WorkflowStep step) => (Step: step, Breakpoint: step.Breakpoint)).ToList();
		if (stepDebugMode)
		{
			foreach (WorkflowStep item3 in workflow.Steps.Where((WorkflowStep step) => step.Enabled))
			{
				item3.Breakpoint = true;
			}
			this.InteractiveSessionStarted?.Invoke();
		}
		try
		{
			await Task.Run(() => _engine.RunAsync(context, _cts.Token), _cts.Token);
		}
		catch (OperationCanceledException)
		{
		}
		catch (Exception ex2)
		{
			Exception ex3 = ex2;
			Exception ex4 = ex3;
			Application.Current?.Dispatcher.BeginInvoke((Action)delegate
			{
				LogLines.Add(new LogLineViewModel
				{
					Message = "Lỗi hệ thống: " + ex4.Message,
					Level = AutoMakeLogLevel.Error,
					Timestamp = DateTime.Now
				});
			});
		}
		finally
		{
			StopElapsedTimer();
			IsRunning = false;
			IsPaused = false;
			_cts?.Dispose();
			_cts = null;
			_debugJobId = null;
			_debugContext = null;
			_debugWorkflow = null;
			_pausedStepId = null;
			IsStepDebugMode = false;
			if (!stepDebugMode)
			{
				this.NormalRunEnded?.Invoke();
			}
			foreach (var item4 in originalBreakpoints)
			{
				WorkflowStep item = item4.Step;
				bool item2 = item4.Breakpoint;
				item.Breakpoint = item2;
			}
			this.StepHighlightRequested?.Invoke(null, arg2: false);
			if (stepDebugMode)
			{
				this.InteractiveSessionEnded?.Invoke();
			}
			if (ShutdownAfterRun && (_cts == null || !_cts.IsCancellationRequested) && JobStatus != JobStatus.Cancelled)
			{
				TriggerPostExecutionShutdown();
			}
		}
	}

	private void TriggerPostExecutionShutdown()
	{
		_shutdownCountdownSeconds = 30;
		IsShutdownPending = true;
		ShutdownPendingText = $"Máy tính sẽ tự động TẮT NGUỒN (Shutdown) sau {_shutdownCountdownSeconds} giây...";
		Application.Current?.Dispatcher.BeginInvoke((Action)delegate
		{
			LogLines.Add(new LogLineViewModel
			{
				Message = $"⚡ [Tự động tắt nguồn] Workflow đã chạy xong. Máy tính sẽ tắt sau {_shutdownCountdownSeconds}s (Lệnh shutdown /s /t 30 đã kích hoạt).",
				Level = AutoMakeLogLevel.Warning,
				Timestamp = DateTime.Now
			});
		});
		try
		{
			Process.Start(new ProcessStartInfo
			{
				FileName = "shutdown",
				Arguments = $"/s /t {_shutdownCountdownSeconds} /c \"AutoMake: Workflow completed. PC will shut down in {_shutdownCountdownSeconds}s.\"",
				CreateNoWindow = true,
				UseShellExecute = false
			});
		}
		catch
		{
		}
		_shutdownCountdownTimer?.Stop();
		_shutdownCountdownTimer = new DispatcherTimer
		{
			Interval = TimeSpan.FromSeconds(1.0)
		};
		_shutdownCountdownTimer.Tick += delegate
		{
			_shutdownCountdownSeconds--;
			if (_shutdownCountdownSeconds <= 0)
			{
				_shutdownCountdownTimer?.Stop();
				ShutdownPendingText = "Đang thực hiện tắt máy tính...";
			}
			else
			{
				ShutdownPendingText = $"Máy tính sẽ tự động TẮT NGUỒN (Shutdown) sau {_shutdownCountdownSeconds} giây...";
			}
		};
		_shutdownCountdownTimer.Start();
	}
	public void CancelShutdown()
	{
		_shutdownCountdownTimer?.Stop();
		IsShutdownPending = false;
		try
		{
			Process.Start(new ProcessStartInfo
			{
				FileName = "shutdown",
				Arguments = "/a",
				CreateNoWindow = true,
				UseShellExecute = false
			});
		}
		catch
		{
		}
		Application.Current?.Dispatcher.BeginInvoke((Action)delegate
		{
			LogLines.Add(new LogLineViewModel
			{
				Message = "[Tự động tắt nguồn] ĐÃ HỦY LỆNH TẮT MÁY TÍNH (shutdown /a thành công).",
				Level = AutoMakeLogLevel.Info,
				Timestamp = DateTime.Now
			});
		});
	}
	public void StopWorkflow()
	{
		if (IsShutdownPending)
		{
			CancelShutdown();
		}
		_cts?.Cancel();
		StopElapsedTimer();
		IsRunning = false;
		IsPaused = false;
		StatusText = "Stopped";
		this.StepHighlightRequested?.Invoke(null, arg2: false);
	}
	public async Task PauseResumeAsync()
	{
		if (!IsPaused)
		{
			IsPaused = true;
			StatusText = "Paused";
			await _engine.PauseAsync(string.Empty);
		}
		else
		{
			IsPaused = false;
			StatusText = "Running";
			await _engine.ResumeAsync(string.Empty);
		}
	}
	public void ClearLog()
	{
		LogLines.Clear();
	}
	public async Task StepOverAsync()
	{
		if (_breakpoints.PausedAtStepId != null)
		{
			string stepId = _breakpoints.PausedAtStepId;
			await Task.Delay(120);
			_breakpoints.Continue(stepId);
			IsPaused = false;
			StatusText = "Running";
		}
		else if (IsPaused)
		{
			await Task.Delay(120);
			_engine.ResumeAsync(string.Empty);
			IsPaused = false;
			StatusText = "Running";
		}
	}
	public async Task RunAllDebugStepsAsync()
	{
		if (!IsStepDebugMode || !IsRunning || _debugWorkflow == null)
		{
			return;
		}
		foreach (WorkflowStep step in _debugWorkflow.Steps)
		{
			step.Breakpoint = false;
		}
		IsPaused = false;
		StatusText = "Running";
		await _engine.ResumeAsync(string.Empty);
	}

	public async Task<StepResult?> RerunPreviousStepAsync()
	{
		if (!IsStepDebugMode || !IsPaused || _debugContext == null || _debugWorkflow == null || string.IsNullOrWhiteSpace(_pausedStepId))
		{
			return null;
		}
		int currentIndex = _debugWorkflow.Steps.FindIndex((WorkflowStep step) => step.Id == _pausedStepId);
		WorkflowStep workflowStep = _debugWorkflow.Steps.Take(currentIndex).LastOrDefault((WorkflowStep step) => step.Enabled);
		if (workflowStep == null)
		{
			return null;
		}
		_isRerunningStep = true;
		try
		{
			StepResult result = await _engine.RunSingleStepAsync(_debugContext, workflowStep, _cts?.Token ?? default(CancellationToken));
			SetCurrentDebugStep(_pausedStepId, "Waiting");
			StatusText = "Paused before: " + _debugWorkflow.Steps[currentIndex].Name;
			return result;
		}
		finally
		{
			_isRerunningStep = false;
		}
	}

	public void OpenDebugStep(string stepId)
	{
		this.RunningStepFocusRequested?.Invoke(stepId);
	}

	private void OnBreakpointHit(object? sender, BreakpointHitEventArgs e)
	{
		if (!(e.Context.JobId != _debugJobId))
		{
			Application.Current?.Dispatcher.BeginInvoke((Action)delegate
			{
				IsPaused = true;
				StatusText = "Breakpoint: " + e.Step.Name;
				_pausedStepId = e.Step.Id;
				CurrentStepName = e.Step.Name;
				SetCurrentDebugStep(e.Step.Id, "Waiting");
			});
		}
	}

	private void OnLogEmitted(object? sender, LogEntryEventArgs e)
	{
		Application.Current?.Dispatcher.BeginInvoke((Action)delegate
		{
			LogLines.Add(LogLineViewModel.FromEntry(e.Entry));
		});
	}

	private void OnStepStarted(object? sender, StepStartedEventArgs e)
	{
		try
		{
			File.AppendAllText("C:\\Users\\hieu.hd\\Desktop\\automake_crash.log", $"[EVENT DEBUG] OnStepStarted: context={e.Context.JobId}, debug={_debugJobId}, step={e.Step.Name}\n");
		}
		catch
		{
		}
		if (_debugJobId == null)
		{
			_debugJobId = e.Context.JobId;
			_debugContext = e.Context;
			_debugWorkflow = e.Context.Workflow;
			Application.Current?.Dispatcher.BeginInvoke((Action)delegate
			{
				RunningWorkflowName = e.Context.Workflow.Name ?? "Workflow";
				TotalSteps = e.Context.Workflow.Steps.Count;
				Progress = 0;
				IsRunning = true;
				_sw.Restart();
				StartElapsedTimer();
			});
		}
		if (!(e.Context.JobId != _debugJobId))
		{
			_stepStartTimes[e.Step.Id] = DateTime.Now;
			Dispatcher dispatcher = Application.Current?.Dispatcher;
			if (dispatcher == null || dispatcher.CheckAccess())
			{
				UpdateCurrentStep();
			}
			else
			{
				dispatcher.Invoke(UpdateCurrentStep);
			}
		}
		void UpdateCurrentStep()
		{
			CurrentStepName = e.Step.Name;
			this.StepHighlightRequested?.Invoke(e.Step.Id, arg2: true);
			SetCurrentDebugStep(e.Step.Id, "Running");
		}
	}

	private void OnStepCompleted(object? sender, StepCompletedEventArgs e)
	{
		try
		{
			File.AppendAllText("C:\\Users\\hieu.hd\\Desktop\\automake_crash.log", $"[EVENT DEBUG] OnStepCompleted: context={e.Context.JobId}, debug={_debugJobId}, step={e.Step.Name}\n");
		}
		catch
		{
		}
		if (_debugJobId == null)
		{
			_debugJobId = e.Context.JobId;
			_debugContext = e.Context;
			_debugWorkflow = e.Context.Workflow;
			Application.Current?.Dispatcher.BeginInvoke((Action)delegate
			{
				RunningWorkflowName = e.Context.Workflow.Name ?? "Workflow";
				TotalSteps = e.Context.Workflow.Steps.Count;
				Progress = 0;
				IsRunning = true;
				_sw.Restart();
				StartElapsedTimer();
			});
		}
		if (e.Context.JobId != _debugJobId)
		{
			return;
		}
		bool isRerun = _isRerunningStep;
		Application.Current?.Dispatcher.BeginInvoke((Action)delegate
		{
			if (!isRerun)
			{
				int progress = Progress;
				Progress = progress + 1;
			}
			string duration = "";
			if (_stepStartTimes.TryRemove(e.Step.Id, out var value))
			{
				double totalSeconds = (DateTime.Now - value).TotalSeconds;
				duration = ((!(totalSeconds < 1.0)) ? $"{totalSeconds:F2}s" : $"{(int)(totalSeconds * 1000.0)}ms");
			}
			SetDebugStepStatus(e.Step.Id, e.Result.Success ? "Completed" : "Failed", duration);
			this.StepHighlightRequested?.Invoke(e.Step.Id, arg2: false);
		});
	}

	private void OnJobStatusChanged(object? sender, JobStatusChangedEventArgs e)
	{
		TrackAutomationActivity(e.Context);
		try
		{
			File.AppendAllText("C:\\Users\\hieu.hd\\Desktop\\automake_crash.log", $"[EVENT DEBUG] OnJobStatusChanged: context={e.Context.JobId}, debug={_debugJobId}, status={e.Context.Status}\n");
		}
		catch
		{
		}
		if (_debugJobId == null && e.Context.Status == JobStatus.Running)
		{
			_debugJobId = e.Context.JobId;
			_debugContext = e.Context;
			_debugWorkflow = e.Context.Workflow;
			Application.Current?.Dispatcher.BeginInvoke((Action)delegate
			{
				RunningWorkflowName = e.Context.Workflow.Name ?? "Workflow";
				TotalSteps = e.Context.Workflow.Steps.Count;
				Progress = 0;
				IsRunning = true;
				_sw.Restart();
				StartElapsedTimer();
			});
		}
		if (e.Context.JobId != _debugJobId)
		{
			return;
		}
		Application.Current?.Dispatcher.BeginInvoke((Action)delegate
		{
			JobStatus = e.Context.Status;
			StatusText = e.Context.Status.ToString();
			IsRunning = e.Context.Status == JobStatus.Running;
			if (!IsRunning)
			{
				IsPaused = false;
				StopElapsedTimer();
				this.StepHighlightRequested?.Invoke(null, arg2: false);
				if (e.Context.Status == JobStatus.Completed)
				{
					long elapsedMilliseconds = _sw.ElapsedMilliseconds;
					string duration = ((elapsedMilliseconds < 1000) ? $"{elapsedMilliseconds}ms" : $"{(double)elapsedMilliseconds / 1000.0:F2}s");
					string text = (App.Services?.GetService(typeof(WorkflowEditorViewModel)) as WorkflowEditorViewModel)?.ProjectPath;
					if (!string.IsNullOrEmpty(text))
					{
						(App.Services?.GetService(typeof(JobsLibraryViewModel)) as JobsLibraryViewModel)?.SaveJobDuration(text, duration);
					}
				}
				_debugJobId = null;
				_debugContext = null;
				_debugWorkflow = null;
			}
		});
	}

	private void AppendTactTimeSummaryTable()
	{
		try
		{
			if (DebugSteps == null || DebugSteps.Count == 0)
			{
				return;
			}
			List<string> sourceColumns = new List<string> { "Step No.", "Step Name", "Action Type", "Tact Time (Thời gian)" };
			List<List<string>> list = new List<List<string>>();
			foreach (DebugStepItemViewModel debugStep in DebugSteps)
			{
				if (debugStep.Status == "Completed" || debugStep.Status == "Failed" || !string.IsNullOrEmpty(debugStep.Duration))
				{
					List<string> item = new List<string>
					{
						debugStep.Number.ToString(),
						debugStep.Name,
						debugStep.ActionType,
						string.IsNullOrEmpty(debugStep.Duration) ? "-" : debugStep.Duration
					};
					list.Add(item);
				}
			}
			if (list.Count > 0)
			{
				LogLineViewModel logLineViewModel = new LogLineViewModel
				{
					Message = "Báo cáo thống kê thời gian chạy từng bước (Step Duration Report):",
					Level = AutoMakeLogLevel.Success,
					Timestamp = DateTime.Now,
					StepName = "Tact Time Summary"
				};
				logLineViewModel.SetTable(sourceColumns, ((IEnumerable<List<string>>)list).Select((Func<List<string>, IReadOnlyList<string>>)((List<string> r) => r)).ToList());
				LogLines.Add(logLineViewModel);
			}
		}
		catch (Exception)
		{
		}
	}

	private void TrackAutomationActivity(JobContext context)
	{
		bool? isActive = null;
		lock (_activeJobsLock)
		{
			bool flag = _activeJobIds.Count > 0;
			if (context.Status == JobStatus.Running)
			{
				_activeJobIds.Add(context.JobId);
			}
			else
			{
				JobStatus status = context.Status;
				if ((uint)(status - 3) <= 2u)
				{
					_activeJobIds.Remove(context.JobId);
				}
			}
			bool flag2 = _activeJobIds.Count > 0;
			if (flag != flag2)
			{
				isActive = flag2;
			}
		}
		if (isActive.HasValue)
		{
			Application.Current?.Dispatcher.BeginInvoke((Action)delegate
			{
				IsRunning = isActive.Value;
			});
			this.AutomationActivityChanged?.Invoke(isActive.Value);
		}
	}

	private void StartElapsedTimer()
	{
		_elapsedTimer?.Stop();
		_elapsedTimer = new DispatcherTimer
		{
			Interval = TimeSpan.FromSeconds(1.0)
		};
		_elapsedTimer.Tick += delegate
		{
			ElapsedTime = _sw.Elapsed.ToString("hh\\:mm\\:ss");
		};
		_elapsedTimer.Start();
	}

	private void StopElapsedTimer()
	{
		_elapsedTimer?.Stop();
		_elapsedTimer = null;
	}

	private void PrepareDebugSteps(WorkflowDefinition workflow)
	{
		DebugSteps = new ObservableCollection<DebugStepItemViewModel>(workflow.Steps.Select((WorkflowStep step, int index) => new DebugStepItemViewModel
		{
			StepId = step.Id,
			Number = index + 1,
			Name = step.Name,
			ActionType = step.Type.ToString(),
			Details = ((step.Type == StepType.TypeText) ? "***" : (StepNodeViewModel.FromWorkflowStep(step).Summary ?? "Preparing execution")),
			Status = (step.Enabled ? "Pending" : "Disabled")
		}));
		SelectedDebugStep = null;
	}

	private void SetCurrentDebugStep(string stepId, string status)
	{
		foreach (DebugStepItemViewModel debugStep in DebugSteps)
		{
			debugStep.IsCurrent = debugStep.StepId == stepId;
		}
		DebugStepItemViewModel debugStepItemViewModel = DebugSteps.FirstOrDefault((DebugStepItemViewModel item) => item.StepId == stepId);
		if (debugStepItemViewModel != null)
		{
			debugStepItemViewModel.Status = status;
			SelectedDebugStep = debugStepItemViewModel;
			this.CurrentDebugStepChanged?.Invoke(stepId);
		}
	}

	private void SetDebugStepStatus(string stepId, string status, string duration = "")
	{
		DebugStepItemViewModel debugStepItemViewModel = DebugSteps.FirstOrDefault((DebugStepItemViewModel item) => item.StepId == stepId);
		if (debugStepItemViewModel != null)
		{
			debugStepItemViewModel.Status = status;
			if (!string.IsNullOrEmpty(duration))
			{
				debugStepItemViewModel.Duration = duration;
			}
		}
	}
}
