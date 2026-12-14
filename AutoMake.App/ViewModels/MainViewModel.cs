using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel.__Internals;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Core.Project;
using AutoMake.App.Services;

namespace AutoMake.App.ViewModels;

public class MainViewModel : ObservableObject
{
	private readonly WorkflowEditorViewModel _editor;

	private readonly ExecutionViewModel _execution;
	private readonly Func<WorkflowEditorViewModel> _createEditor;
	private WorkflowEditorTabViewModel? _selectedWorkflowTab;
	private object? _currentView;
	private string _selectedNav = "Editor";
	private string _workflowName = "New Workflow";
	private bool _isProjectOpen;
	private string _statusMessage = "Ready";
	private bool _isSaved;
	private bool _keepAwake;
	private bool _statusIsError;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand<string>? navigateCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private AsyncRelayCommand? newWorkflowCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private AsyncRelayCommand? openWorkflowCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private AsyncRelayCommand? saveWorkflowCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private AsyncRelayCommand? runWorkflowCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private AsyncRelayCommand? debugWorkflowCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? stopWorkflowCommand;
	private RelayCommand? openManualCommand;
	private RelayCommand<WorkflowEditorTabViewModel>? selectWorkflowTabCommand;
	private AsyncRelayCommand<WorkflowEditorTabViewModel>? closeWorkflowTabCommand;

	public WorkflowEditorViewModel Editor => SelectedWorkflowTab?.Editor ?? _editor;

	public ObservableCollection<WorkflowEditorTabViewModel> WorkflowTabs { get; } = new();

	public WorkflowEditorTabViewModel? SelectedWorkflowTab
	{
		get => _selectedWorkflowTab;
		set
		{
			if (ReferenceEquals(_selectedWorkflowTab, value))
			{
				// Re-assert the visual selection when a workflow is opened from
				// another view (for example, Jobs Library).
				if (value != null)
				{
					value.IsSelected = true;
				}
				OnPropertyChanged(nameof(SelectedWorkflowTab));
				OnPropertyChanged(nameof(Editor));
				return;
			}

			if (_selectedWorkflowTab != null)
			{
				_selectedWorkflowTab.IsSelected = false;
			}

			_selectedWorkflowTab = value;
			if (_selectedWorkflowTab != null)
			{
				_selectedWorkflowTab.IsSelected = true;
			}

			OnPropertyChanged(nameof(SelectedWorkflowTab));
			OnPropertyChanged(nameof(Editor));
			WorkflowName = Editor.WorkflowName;
			IsProjectOpen = !string.IsNullOrWhiteSpace(Editor.ProjectPath);
			Editor.CheckAndApplyFailedStep();
		}
	}

	public ExecutionViewModel Execution => _execution;

	public JobQueueViewModel JobQueue { get; }

	public JobsLibraryViewModel JobsLibrary { get; }

	public TriggerManagerViewModel TriggerManager { get; }

	public SettingsViewModel Settings { get; }

	public JobHistoryViewModel JobHistory { get; }

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public object? CurrentView
	{
		get
		{
			return _currentView;
		}
		set
		{
			if (!EqualityComparer<object>.Default.Equals(_currentView, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.CurrentView);
				_currentView = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.CurrentView);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string SelectedNav
	{
		get
		{
			return _selectedNav;
		}
		[MemberNotNull("_selectedNav")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_selectedNav, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.SelectedNav);
				_selectedNav = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.SelectedNav);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string WorkflowName
	{
		get
		{
			return _workflowName;
		}
		[MemberNotNull("_workflowName")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_workflowName, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.WorkflowName);
				_workflowName = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.WorkflowName);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsProjectOpen
	{
		get
		{
			return _isProjectOpen;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isProjectOpen, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsProjectOpen);
				_isProjectOpen = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsProjectOpen);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string StatusMessage
	{
		get
		{
			return _statusMessage;
		}
		[MemberNotNull("_statusMessage")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_statusMessage, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.StatusMessage);
				_statusMessage = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.StatusMessage);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsSaved
	{
		get
		{
			return _isSaved;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isSaved, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsSaved);
				_isSaved = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsSaved);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public bool KeepAwake
	{
		get
		{
			return _keepAwake;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_keepAwake, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.KeepAwake);
				_keepAwake = value;
				OnKeepAwakeChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.KeepAwake);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public bool StatusIsError
	{
		get
		{
			return _statusIsError;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_statusIsError, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.StatusIsError);
				_statusIsError = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.StatusIsError);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand<string> NavigateCommand => navigateCommand ?? (navigateCommand = new RelayCommand<string>(Navigate));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand NewWorkflowCommand => newWorkflowCommand ?? (newWorkflowCommand = new AsyncRelayCommand(NewWorkflowAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand OpenWorkflowCommand => openWorkflowCommand ?? (openWorkflowCommand = new AsyncRelayCommand(OpenWorkflowAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand SaveWorkflowCommand => saveWorkflowCommand ?? (saveWorkflowCommand = new AsyncRelayCommand(SaveWorkflowAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand RunWorkflowCommand => runWorkflowCommand ?? (runWorkflowCommand = new AsyncRelayCommand(RunWorkflowAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand DebugWorkflowCommand => debugWorkflowCommand ?? (debugWorkflowCommand = new AsyncRelayCommand(DebugWorkflowAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand StopWorkflowCommand => stopWorkflowCommand ?? (stopWorkflowCommand = new RelayCommand(StopWorkflow));

	public IRelayCommand OpenManualCommand => openManualCommand ?? (openManualCommand = new RelayCommand(OpenManual));

	public IRelayCommand<WorkflowEditorTabViewModel> SelectWorkflowTabCommand =>
		selectWorkflowTabCommand ?? (selectWorkflowTabCommand = new RelayCommand<WorkflowEditorTabViewModel>(SelectWorkflowTab));

	public IAsyncRelayCommand<WorkflowEditorTabViewModel> CloseWorkflowTabCommand =>
		closeWorkflowTabCommand ?? (closeWorkflowTabCommand = new AsyncRelayCommand<WorkflowEditorTabViewModel>(CloseWorkflowTabAsync));

	public MainViewModel(WorkflowEditorViewModel editor, ExecutionViewModel execution, JobQueueViewModel jobQueue, JobsLibraryViewModel jobsLibrary, TriggerManagerViewModel triggerManager, SettingsViewModel settings, JobHistoryViewModel jobHistory, IProjectManager projectManager, WorkflowTemplateService templates, IWorkflowEngine engine)
	{
		MainViewModel mainViewModel = this;
		_editor = editor;
		_createEditor = () => new WorkflowEditorViewModel(projectManager, templates, engine);
		_execution = execution;
		JobQueue = jobQueue;
		JobsLibrary = jobsLibrary;
		JobsLibrary.SetEditorProvider(() => Editor);
		TriggerManager = triggerManager;
		Settings = settings;
		JobHistory = jobHistory;
		WorkflowEditorTabViewModel initialTab = new WorkflowEditorTabViewModel(editor);
		WorkflowTabs.Add(initialTab);
		SubscribeToTab(initialTab);
		SelectedWorkflowTab = initialTab;
		CurrentView = WorkflowTabs;
		if (settings.KeepAwakeEnabled)
		{
			KeepAwake = true;
		}

		settings.PropertyChanged += delegate(object? _, PropertyChangedEventArgs e)
		{
			if (e.PropertyName == "KeepAwakeEnabled")
			{
				mainViewModel.KeepAwake = settings.KeepAwakeEnabled;
			}
			if (e.PropertyName == "KeepAwakeIntervalSeconds" && mainViewModel.KeepAwake)
			{
				KeepAwakeService.Enable(settings.KeepAwakeIntervalSeconds);
			}
		};
		JobsLibrary.NavigationRequested += delegate(string view)
		{
			Application current = Application.Current;
			if (current != null && current.Dispatcher.CheckAccess())
			{
				mainViewModel.Navigate(view);
				mainViewModel.SelectedWorkflowTab = mainViewModel.SelectedWorkflowTab;
			}
			else
			{
				Application.Current?.Dispatcher.BeginInvoke((Action)delegate
				{
					mainViewModel.Navigate(view);
					mainViewModel.SelectedWorkflowTab = mainViewModel.SelectedWorkflowTab;
				});
			}
		};
	}

	private void SubscribeToTab(WorkflowEditorTabViewModel tab)
	{
		tab.Editor.PropertyChanged += (_, args) =>
		{
			if (!ReferenceEquals(SelectedWorkflowTab, tab))
			{
				return;
			}

			if (args.PropertyName == nameof(WorkflowEditorViewModel.WorkflowName))
			{
				WorkflowName = tab.Editor.WorkflowName;
			}
			else if (args.PropertyName == nameof(WorkflowEditorViewModel.ProjectPath))
			{
				IsProjectOpen = !string.IsNullOrWhiteSpace(tab.Editor.ProjectPath);
			}
		};
	}

	private WorkflowEditorTabViewModel CreateWorkflowTab()
	{
		WorkflowEditorTabViewModel tab = new WorkflowEditorTabViewModel(_createEditor());
		SubscribeToTab(tab);
		WorkflowTabs.Add(tab);
		SelectedWorkflowTab = tab;
		return tab;
	}

	private void SelectWorkflowTab(WorkflowEditorTabViewModel? tab)
	{
		if (tab != null && WorkflowTabs.Contains(tab))
		{
			SelectedWorkflowTab = tab;
			Navigate("Editor");
		}
	}

	private async Task CloseWorkflowTabAsync(WorkflowEditorTabViewModel? tab)
	{
		if (tab == null || !WorkflowTabs.Contains(tab))
		{
			return;
		}

		if (tab.Editor.IsDirty)
		{
			MessageBoxResult result = MessageBox.Show(
				$"Save changes to '{tab.Editor.WorkflowName}' before closing?",
				"Unsaved workflow",
				MessageBoxButton.YesNoCancel,
				MessageBoxImage.Warning);
			if (result == MessageBoxResult.Cancel)
			{
				return;
			}
			if (result == MessageBoxResult.Yes)
			{
				SelectedWorkflowTab = tab;
				await SaveWorkflowAsync();
				if (tab.Editor.IsDirty)
				{
					return;
				}
			}
		}

		int closingIndex = WorkflowTabs.IndexOf(tab);
		bool wasSelected = ReferenceEquals(SelectedWorkflowTab, tab);
		WorkflowTabs.Remove(tab);
		if (WorkflowTabs.Count == 0)
		{
			CreateWorkflowTab();
		}
		else if (wasSelected)
		{
			SelectedWorkflowTab = WorkflowTabs[Math.Min(closingIndex, WorkflowTabs.Count - 1)];
		}
	}

	private static void OpenManual()
	{
		string manualPath = Path.Combine(AppContext.BaseDirectory, "manual", "user-guide.md");
		if (!File.Exists(manualPath))
		{
			MessageBox.Show($"Không tìm thấy tài liệu hướng dẫn: {manualPath}", "Không tìm thấy Manual", MessageBoxButton.OK, MessageBoxImage.Error);
			return;
		}

		try
		{
			Process.Start(new ProcessStartInfo(manualPath) { UseShellExecute = true });
		}
		catch (Exception exception)
		{
			MessageBox.Show($"Không thể mở tài liệu hướng dẫn: {exception.Message}", "Không thể mở Manual", MessageBoxButton.OK, MessageBoxImage.Error);
		}
	}

	public void Navigate(string view)
	{
		SelectedNav = view;
		if (view == "Editor")
		{
			Editor.CheckAndApplyFailedStep();
		}
		CurrentView = view switch
		{
			"Editor" => WorkflowTabs,
			"Run" => Execution, 
			"Jobs" => JobsLibrary, 
			"Queue" => JobQueue, 
			"Triggers" => TriggerManager, 
			"Settings" => Settings, 
			"History" => JobHistory, 
			_ => Editor, 
		};
	}
	public Task NewWorkflowAsync()
	{
		CreateWorkflowTab();
		Navigate("Editor");
		return Task.CompletedTask;
	}
	public async Task OpenWorkflowAsync()
	{
		OpenFileDialog dlg = new OpenFileDialog
		{
			Title = "Open Workflow",
			Filter = "Workflow Files (*.json)|*.json|All Files (*.*)|*.*"
		};
		if (dlg.ShowDialog() == true)
		{
			WorkflowEditorTabViewModel? openTab = WorkflowTabs.FirstOrDefault(tab =>
				!string.IsNullOrWhiteSpace(tab.Editor.ProjectPath)
				&& string.Equals(Path.GetFullPath(tab.Editor.ProjectPath), Path.GetFullPath(dlg.FileName), StringComparison.OrdinalIgnoreCase));
			WorkflowEditorTabViewModel tab = openTab ?? CreateWorkflowTab();
			SelectedWorkflowTab = tab;
			if (openTab == null)
			{
				await tab.Editor.OpenWorkflowAsync(dlg.FileName);
			}
			Navigate("Editor");
			ShowStatus("Đã mở: " + Path.GetFileName(dlg.FileName));
		}
	}
	public async Task SaveWorkflowAsync()
	{
		await SaveWorkflowAsync(Editor);
	}

	private async Task SaveWorkflowAsync(WorkflowEditorViewModel editor)
	{
		editor.SyncToWorkflow();
		WorkflowDefinition workflow = editor.Workflow;
		if (string.IsNullOrEmpty(editor.ProjectPath))
		{
			if (string.IsNullOrWhiteSpace(workflow.Name) || workflow.Name == "New Workflow")
			{
				string text = JobsLibraryViewModel.PromptWorkflowName(workflow.Name);
				if (string.IsNullOrWhiteSpace(text))
				{
					return;
				}
				workflow.Name = text;
				editor.WorkflowName = text;
			}
			string jobsFolder = JobsLibrary.JobsFolder;
			Directory.CreateDirectory(jobsFolder);
			string projectPath = Path.Combine(jobsFolder, JobsLibraryViewModel.SanitizeName(workflow.Name) + ".json");
			editor.ProjectPath = projectPath;
		}
		await editor.SaveAsync();
		await JobsLibrary.RefreshAsync();
		ShowStatus("Đã lưu vào Jobs Library: " + Path.GetFileName(editor.ProjectPath));
	}
	public async Task RunWorkflowAsync()
	{
		Editor.ClearFailedSteps();
		Navigate("Run");
		WorkflowDefinition workflow = Editor.GetWorkflow();
		await _execution.RunWorkflowAsync(workflow);
	}

	public async Task RunWorkflowRangeAsync(int startIndex, int endIndex, string runName)
	{
		WorkflowDefinition workflow = Editor.GetWorkflow();
		if (!_execution.IsRunning && workflow.Steps.Count != 0)
		{
			Editor.ClearFailedSteps();
			startIndex = Math.Clamp(startIndex, 0, workflow.Steps.Count - 1);
			endIndex = Math.Clamp(endIndex, startIndex, workflow.Steps.Count - 1);
			WorkflowDefinition workflow2 = new WorkflowDefinition
			{
				Id = workflow.Id,
				Name = workflow.Name + " - " + runName,
				Description = workflow.Description,
				Version = workflow.Version,
				Author = workflow.Author,
				CreatedAt = workflow.CreatedAt,
				ModifiedAt = DateTime.UtcNow,
				Tags = workflow.Tags.ToList(),
				Settings = CloneSettings(workflow.Settings),
				Variables = workflow.Variables.Select(CloneVariable).ToList(),
				Steps = workflow.Steps.Skip(startIndex).Take(endIndex - startIndex + 1).Select(CloneStepForRangeRun)
					.ToList()
			};
			Navigate("Run");
			await _execution.RunWorkflowAsync(workflow2);
		}
	}
	public async Task DebugWorkflowAsync()
	{
		Editor.ClearFailedSteps();
		Navigate("Run");
		WorkflowDefinition workflow = Editor.GetWorkflow();
		await _execution.DebugWorkflowAsync(workflow);
	}
	public void StopWorkflow()
	{
		_execution.StopWorkflow();
		JobQueue.CancelAll();
	}

	private static WorkflowSettings CloneSettings(WorkflowSettings settings)
	{
		return new WorkflowSettings
		{
			DefaultTimeoutMs = settings.DefaultTimeoutMs,
			DefaultRetryCount = settings.DefaultRetryCount,
			DefaultRetryDelayMs = settings.DefaultRetryDelayMs,
			StopOnFirstError = settings.StopOnFirstError,
			ScreenshotOnError = settings.ScreenshotOnError,
			NotifyOnComplete = settings.NotifyOnComplete,
			NotifyOnFailure = settings.NotifyOnFailure,
			NotifyEmail = settings.NotifyEmail
		};
	}

	private static WorkflowVariable CloneVariable(WorkflowVariable variable)
	{
		return new WorkflowVariable
		{
			Name = variable.Name,
			Type = variable.Type,
			DefaultValue = variable.DefaultValue,
			Description = variable.Description
		};
	}

	private static WorkflowStep CloneStepForRangeRun(WorkflowStep step)
	{
		return new WorkflowStep
		{
			Id = step.Id,
			Name = step.Name,
			Type = step.Type,
			Enabled = step.Enabled,
			Breakpoint = false,
			ContinueOnError = step.ContinueOnError,
			TimeoutMs = step.TimeoutMs,
			RetryCount = step.RetryCount,
			RetryDelayMs = step.RetryDelayMs,
			Comment = step.Comment,
			CanvasX = step.CanvasX,
			CanvasY = step.CanvasY,
			Parameters = new Dictionary<string, object>(step.Parameters),
			ThenSteps = step.ThenSteps.Select(CloneStepForRangeRun).ToList(),
			ElseSteps = step.ElseSteps.Select(CloneStepForRangeRun).ToList(),
			LoopSteps = step.LoopSteps.Select(CloneStepForRangeRun).ToList()
		};
	}

	public void ShowTriggerStatus(string message, bool success)
	{
		StatusMessage = message;
		StatusIsError = !success;
		IsSaved = false;
		ClearStatusAfterAsync(message, success ? 5000 : 8000);
	}

	private async void ShowStatus(string message)
	{
		IsSaved = message.StartsWith("Đã lưu");
		StatusMessage = message;
		await Task.Delay(4000);
		if (StatusMessage == message)
		{
			StatusMessage = "Ready";
			IsSaved = false;
		}
	}

	private async Task ClearStatusAfterAsync(string snapshot, int delayMs)
	{
		await Task.Delay(delayMs);
		if (StatusMessage == snapshot)
		{
			StatusMessage = "Ready";
			StatusIsError = false;
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	private void OnKeepAwakeChanged(bool value)
	{
		if (value)
		{
			KeepAwakeService.Enable(Settings.KeepAwakeIntervalSeconds);
		}
		else
		{
			KeepAwakeService.Disable();
		}
	}
}
