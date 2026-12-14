using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel.__Internals;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Core.Project;
using AutoMake.App.Services;

namespace AutoMake.App.ViewModels;

public class WorkflowEditorViewModel : ObservableObject
{
	private sealed record WorkflowSnapshot(string WorkflowName, string StepsJson);

	private readonly IProjectManager _projectManager;

	private readonly WorkflowTemplateService _templates;

	private readonly IWorkflowEngine? _engine;

	private readonly Dictionary<string, (string StepId, string StepName, string? Error)> _lastFailedStepsByWorkflow = new Dictionary<string, (string, string, string)>(StringComparer.OrdinalIgnoreCase);
	private ObservableCollection<StepNodeViewModel> _nodes = new ObservableCollection<StepNodeViewModel>();
	private readonly HashSet<StepNodeViewModel> _subscribedNodes = new();
	private readonly List<WorkflowSnapshot> _undoHistory = new();
	private readonly DispatcherTimer _undoSnapshotTimer;
	private int _undoHistoryIndex = -1;
	private bool _isRestoringUndoSnapshot;
	private const int MaxUndoHistory = 100;
	private StepNodeViewModel? _selectedNode;
	private WorkflowDefinition _workflow = new WorkflowDefinition();
	private string _projectPath = string.Empty;
	private bool _isDirty;
	private string _workflowName = "New Workflow";

	private static List<StepNodeViewModel> _clipboard = new List<StepNodeViewModel>();

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? deleteSelectedNodeCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? deleteSelectedNodesCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? toggleDisableSelectedCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? selectAllCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? deselectAllCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? duplicateSelectedCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? copySelectedNodeCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? pasteNodeCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private AsyncRelayCommand? saveCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private AsyncRelayCommand? exportCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private AsyncRelayCommand? newWorkflowCommand;

	private RelayCommand? undoCommand;

	private RelayCommand? redoCommand;


	public IReadOnlyList<WorkflowTemplate> Templates => _templates.GetTemplates();

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public ObservableCollection<StepNodeViewModel> Nodes
	{
		get
		{
			return _nodes;
		}
		[MemberNotNull("_nodes")]
		set
		{
			if (!EqualityComparer<ObservableCollection<StepNodeViewModel>>.Default.Equals(_nodes, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.Nodes);
				_nodes.CollectionChanged -= Nodes_CollectionChanged;
				UnsubscribeFromNodes();
				_nodes = value;
				_nodes.CollectionChanged += Nodes_CollectionChanged;
				SubscribeToNodes(_nodes);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.Nodes);
				ScheduleUndoSnapshot();
			}
		}
	}

	public bool CanUndo => _undoHistoryIndex > 0;

	public bool CanRedo => _undoHistoryIndex >= 0 && _undoHistoryIndex < _undoHistory.Count - 1;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public StepNodeViewModel? SelectedNode
	{
		get
		{
			return _selectedNode;
		}
		set
		{
			if (!EqualityComparer<StepNodeViewModel>.Default.Equals(_selectedNode, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.SelectedNode);
				_selectedNode = value;
				OnSelectedNodeChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.SelectedNode);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public WorkflowDefinition Workflow
	{
		get
		{
			return _workflow;
		}
		[MemberNotNull("_workflow")]
		set
		{
			if (!EqualityComparer<WorkflowDefinition>.Default.Equals(_workflow, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.Workflow);
				_workflow = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.Workflow);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string ProjectPath
	{
		get
		{
			return _projectPath;
		}
		[MemberNotNull("_projectPath")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_projectPath, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ProjectPath);
				_projectPath = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ProjectPath);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsDirty
	{
		get
		{
			return _isDirty;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isDirty, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsDirty);
				_isDirty = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsDirty);
			}
			if (value)
			{
				ScheduleUndoSnapshot();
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

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand DeleteSelectedNodeCommand => deleteSelectedNodeCommand ?? (deleteSelectedNodeCommand = new RelayCommand(DeleteSelectedNode));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand DeleteSelectedNodesCommand => deleteSelectedNodesCommand ?? (deleteSelectedNodesCommand = new RelayCommand(DeleteSelectedNodes));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand ToggleDisableSelectedCommand => toggleDisableSelectedCommand ?? (toggleDisableSelectedCommand = new RelayCommand(ToggleDisableSelected));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand SelectAllCommand => selectAllCommand ?? (selectAllCommand = new RelayCommand(SelectAll));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand DeselectAllCommand => deselectAllCommand ?? (deselectAllCommand = new RelayCommand(DeselectAll));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand DuplicateSelectedCommand => duplicateSelectedCommand ?? (duplicateSelectedCommand = new RelayCommand(DuplicateSelected));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand CopySelectedNodeCommand => copySelectedNodeCommand ?? (copySelectedNodeCommand = new RelayCommand(CopySelectedNode));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand PasteNodeCommand => pasteNodeCommand ?? (pasteNodeCommand = new RelayCommand(PasteNode));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand SaveCommand => saveCommand ?? (saveCommand = new AsyncRelayCommand(SaveAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand ExportCommand => exportCommand ?? (exportCommand = new AsyncRelayCommand(ExportAsync));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand NewWorkflowCommand => newWorkflowCommand ?? (newWorkflowCommand = new AsyncRelayCommand(NewWorkflowAsync));

	public IRelayCommand UndoCommand => undoCommand ?? (undoCommand = new RelayCommand(Undo, () => CanUndo));

	public IRelayCommand RedoCommand => redoCommand ?? (redoCommand = new RelayCommand(Redo, () => CanRedo));

	public event EventHandler<StepNodeViewModel>? StepExecutionFinished;

	public WorkflowEditorViewModel(IProjectManager projectManager, WorkflowTemplateService templates, IWorkflowEngine? engine = null)
	{
		_projectManager = projectManager;
		_templates = templates;
		_engine = engine;
		_undoSnapshotTimer = new DispatcherTimer(DispatcherPriority.Background)
		{
			Interval = TimeSpan.FromMilliseconds(300)
		};
		_undoSnapshotTimer.Tick += UndoSnapshotTimer_Tick;
		_nodes.CollectionChanged += Nodes_CollectionChanged;
		ResetUndoHistory();
		if (_engine == null)
		{
			return;
		}
		_engine.JobStatusChanged += delegate(object? s, JobStatusChangedEventArgs e)
		{
			string wfName = e.Context.Workflow?.Name ?? WorkflowName;
			JobStatus status = e.Context.Status;
			if ((status == JobStatus.Running || status == JobStatus.Completed) ? true : false)
			{
				Application.Current?.Dispatcher.BeginInvoke((Action)delegate
				{
					ClearFailedSteps(wfName);
				});
			}
		};
		_engine.StepCompleted += delegate(object? s, StepCompletedEventArgs e)
		{
			StepNodeViewModel node = Nodes.FirstOrDefault((StepNodeViewModel n) => n.Id == e.Step.Id);
			if (node != null)
			{
				bool flag = false;
				if (e.Result.Outputs.TryGetValue("lastCapturedImage", out object value) && value is string value2 && !string.IsNullOrWhiteSpace(value2))
				{
					node.Parameters["lastCapturedImage"] = value2;
					flag = true;
				}
				if (e.Result.Outputs.TryGetValue("lastMatchScore", out object value3) && value3 != null)
				{
					node.Parameters["lastMatchScore"] = ((value3 is double num) ? $"{num * 100.0:F1}%" : (value3.ToString() ?? ""));
					flag = true;
				}
				if (e.Result.Outputs.TryGetValue("lastMatchStatus", out object value4) && value4 != null)
				{
					node.Parameters["lastMatchStatus"] = value4.ToString() ?? "";
					flag = true;
				}
				if (flag)
				{
					Application.Current?.Dispatcher.BeginInvoke((Action)delegate
					{
						node.RaiseSummaryChanged();
						this.StepExecutionFinished?.Invoke(this, node);
					});
				}
			}
			if (!e.Result.Success)
			{
				string key = e.Context.Workflow?.Name ?? WorkflowName;
				_lastFailedStepsByWorkflow[key] = (e.Step.Id, e.Step.Name, e.Result.ErrorMessage);
				Application.Current?.Dispatcher.BeginInvoke((Action)delegate
				{
					MarkFailedStep(e.Step.Id, e.Step.Name, e.Result.ErrorMessage);
				});
			}
		};
	}

	private void Nodes_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
	{
		if (e.Action == NotifyCollectionChangedAction.Reset)
		{
			UnsubscribeFromNodes();
			SubscribeToNodes(Nodes);
		}
		else
		{
			if (e.OldItems != null)
			{
				foreach (StepNodeViewModel node in e.OldItems)
				{
					node.PropertyChanged -= Node_PropertyChanged;
					_subscribedNodes.Remove(node);
				}
			}
			if (e.NewItems != null)
			{
				foreach (StepNodeViewModel node in e.NewItems)
				{
					node.PropertyChanged += Node_PropertyChanged;
					_subscribedNodes.Add(node);
				}
			}
		}
		ScheduleUndoSnapshot();
	}

	private void SubscribeToNodes(IEnumerable<StepNodeViewModel> nodes)
	{
		foreach (StepNodeViewModel node in nodes)
		{
			if (_subscribedNodes.Add(node))
			{
				node.PropertyChanged += Node_PropertyChanged;
			}
		}
	}

	private void UnsubscribeFromNodes()
	{
		foreach (StepNodeViewModel node in _subscribedNodes)
		{
			node.PropertyChanged -= Node_PropertyChanged;
		}
		_subscribedNodes.Clear();
	}

	private void Node_PropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName is nameof(StepNodeViewModel.Name)
			or nameof(StepNodeViewModel.StepType)
			or nameof(StepNodeViewModel.IsEnabled)
			or nameof(StepNodeViewModel.HasBreakpoint)
			or nameof(StepNodeViewModel.Location)
			or "Summary")
		{
			ScheduleUndoSnapshot();
		}
	}

	private void ScheduleUndoSnapshot()
	{
		if (_isRestoringUndoSnapshot)
		{
			return;
		}

		if (Application.Current?.Dispatcher.CheckAccess() == false)
		{
			Application.Current.Dispatcher.BeginInvoke(new Action(ScheduleUndoSnapshot));
			return;
		}

		_undoSnapshotTimer.Stop();
		_undoSnapshotTimer.Start();
	}

	private void UndoSnapshotTimer_Tick(object? sender, EventArgs e)
	{
		_undoSnapshotTimer.Stop();
		CommitUndoSnapshot();
	}

	private void CommitUndoSnapshot()
	{
		if (_isRestoringUndoSnapshot)
		{
			return;
		}

		WorkflowSnapshot snapshot = CaptureUndoSnapshot();
		if (_undoHistoryIndex >= 0 && _undoHistory[_undoHistoryIndex] == snapshot)
		{
			return;
		}

		if (_undoHistoryIndex + 1 < _undoHistory.Count)
		{
			_undoHistory.RemoveRange(_undoHistoryIndex + 1, _undoHistory.Count - _undoHistoryIndex - 1);
		}
		_undoHistory.Add(snapshot);
		if (_undoHistory.Count > MaxUndoHistory)
		{
			_undoHistory.RemoveAt(0);
		}
		_undoHistoryIndex = _undoHistory.Count - 1;
		NotifyUndoRedoStateChanged();
	}

	private WorkflowSnapshot CaptureUndoSnapshot()
	{
		return new WorkflowSnapshot(
			WorkflowName,
			JsonSerializer.Serialize(Nodes.Select(node => node.ToWorkflowStep()).ToList()));
	}

	private void ResetUndoHistory()
	{
		_undoSnapshotTimer?.Stop();
		_undoHistory.Clear();
		_undoHistory.Add(CaptureUndoSnapshot());
		_undoHistoryIndex = 0;
		NotifyUndoRedoStateChanged();
	}

	public void Undo()
	{
		_undoSnapshotTimer.Stop();
		CommitUndoSnapshot();
		if (!CanUndo)
		{
			return;
		}

		_undoHistoryIndex--;
		RestoreUndoSnapshot(_undoHistory[_undoHistoryIndex]);
	}

	public void Redo()
	{
		_undoSnapshotTimer.Stop();
		CommitUndoSnapshot();
		if (!CanRedo)
		{
			return;
		}

		_undoHistoryIndex++;
		RestoreUndoSnapshot(_undoHistory[_undoHistoryIndex]);
	}

	private void RestoreUndoSnapshot(WorkflowSnapshot snapshot)
	{
		List<WorkflowStep> steps = JsonSerializer.Deserialize<List<WorkflowStep>>(snapshot.StepsJson)
			?? throw new InvalidDataException("Unable to restore the workflow undo snapshot.");

		_isRestoringUndoSnapshot = true;
		try
		{
			WorkflowName = snapshot.WorkflowName;
			Nodes.Clear();
			foreach (WorkflowStep step in steps)
			{
				Nodes.Add(StepNodeViewModel.FromWorkflowStep(step));
			}
			SelectedNode = null;
			IsDirty = true;
			SyncToWorkflow();
		}
		finally
		{
			_isRestoringUndoSnapshot = false;
		}

		NotifyUndoRedoStateChanged();
	}

	private void NotifyUndoRedoStateChanged()
	{
		OnPropertyChanged(nameof(CanUndo));
		OnPropertyChanged(nameof(CanRedo));
		undoCommand?.NotifyCanExecuteChanged();
		redoCommand?.NotifyCanExecuteChanged();
	}

	public void ClearFailedSteps(string? wfName = null)
	{
		if (string.IsNullOrEmpty(wfName) || string.Equals(wfName, WorkflowName, StringComparison.OrdinalIgnoreCase))
		{
			foreach (StepNodeViewModel node in Nodes)
			{
				if (node.HasError)
				{
					node.HasError = false;
					node.ErrorMessage = null;
				}
			}
		}
		if (!string.IsNullOrEmpty(wfName))
		{
			_lastFailedStepsByWorkflow.Remove(wfName);
		}
		else
		{
			_lastFailedStepsByWorkflow.Remove(WorkflowName);
		}
	}

	public void MarkFailedStep(string stepId, string stepName, string? error)
	{
		StepNodeViewModel stepNodeViewModel = Nodes.FirstOrDefault((StepNodeViewModel n) => n.Id == stepId) ?? Nodes.FirstOrDefault((StepNodeViewModel n) => n.Name == stepName);
		if (stepNodeViewModel != null)
		{
			stepNodeViewModel.HasError = true;
			stepNodeViewModel.ErrorMessage = error ?? "Execution failed at this step";
		}
	}

	public void CheckAndApplyFailedStep()
	{
		if (_lastFailedStepsByWorkflow.TryGetValue(WorkflowName, out (string, string, string) value))
		{
			MarkFailedStep(value.Item1, value.Item2, value.Item3);
		}
	}

	public void LoadTemplate(WorkflowTemplate template)
	{
		WorkflowDefinition workflow = template.Workflow;
		Workflow = new WorkflowDefinition
		{
			Name = workflow.Name,
			Steps = workflow.Steps.ToList()
		};
		WorkflowName = Workflow.Name;
		ProjectPath = string.Empty;
		IsDirty = true;
		Nodes.Clear();
		int num = 80;
		foreach (WorkflowStep step in Workflow.Steps)
		{
			StepNodeViewModel stepNodeViewModel = StepNodeViewModel.FromWorkflowStep(step);
			if (stepNodeViewModel.Location.X == 0.0 && stepNodeViewModel.Location.Y == 0.0)
			{
				stepNodeViewModel.Location = new Point(300.0, num += 160);
			}
			Nodes.Add(stepNodeViewModel);
		}
		ScheduleUndoSnapshot();
		CheckAndApplyFailedStep();
	}

	public void AddStep(StepType stepType, Point location)
	{
		string name = GetDefaultName(stepType);
		Dictionary<string, object> defaultParameters = StepNodeViewModel.GetDefaultParameters(stepType);
		if (stepType == StepType.ReadScreenText)
		{
			int nextGetDataNumber = GetNextGetDataNumber(Nodes);
			name = $"GetData{nextGetDataNumber}";
			defaultParameters["captureMode"] = "MultiData";
			defaultParameters["multiItemCount"] = "0";
			defaultParameters["multiDataItems"] = "[]";
			defaultParameters["outputVariable"] = $"GetData{nextGetDataNumber}_Data1";
			defaultParameters["fileVariable"] = $"GetData{nextGetDataNumber}_File1";
			defaultParameters["filePath"] = $"Outputs/GetData{nextGetDataNumber}_Data1.txt";
			defaultParameters["exportToFile"] = "true";
		}
		StepNodeViewModel stepNodeViewModel = new StepNodeViewModel
		{
			StepType = stepType,
			Name = name,
			Location = location,
			Parameters = defaultParameters
		};
		foreach (StepNodeViewModel node in Nodes)
		{
			node.IsSelected = false;
		}
		stepNodeViewModel.IsSelected = true;
		Nodes.Add(stepNodeViewModel);
		SelectedNode = stepNodeViewModel;
		switch (stepType)
		{
		case StepType.If:
		{
			StepNodeViewModel item4 = new StepNodeViewModel
			{
				StepType = StepType.Else,
				Name = GetDefaultName(StepType.Else),
				Location = new Point(location.X, location.Y + 160.0),
				Parameters = StepNodeViewModel.GetDefaultParameters(StepType.Else)
			};
			Nodes.Add(item4);
			StepNodeViewModel item5 = new StepNodeViewModel
			{
				StepType = StepType.EndIf,
				Name = GetDefaultName(StepType.EndIf),
				Location = new Point(location.X, location.Y + 320.0),
				Parameters = StepNodeViewModel.GetDefaultParameters(StepType.EndIf)
			};
			Nodes.Add(item5);
			break;
		}
		case StepType.Loop:
		{
			StepNodeViewModel item3 = new StepNodeViewModel
			{
				StepType = StepType.EndLoop,
				Name = GetDefaultName(StepType.EndLoop),
				Location = new Point(location.X, location.Y + 160.0),
				Parameters = StepNodeViewModel.GetDefaultParameters(StepType.EndLoop)
			};
			Nodes.Add(item3);
			break;
		}
		case StepType.ForEach:
		{
			Nodes.Add(CreateEndBlockNode(StepType.EndForEach, location));
			break;
		}
		case StepType.RetryBlock:
		{
			Nodes.Add(CreateEndBlockNode(StepType.EndRetry, location));
			break;
		}
		case StepType.Switch:
		{
			StepNodeViewModel stepNodeViewModel2 = new StepNodeViewModel
			{
				StepType = StepType.Case,
				Name = GetDefaultName(StepType.Case),
				Location = new Point(location.X, location.Y + 160.0),
				Parameters = StepNodeViewModel.GetDefaultParameters(StepType.Case)
			};
			stepNodeViewModel2.Parameters["caseValue"] = "value1";
			stepNodeViewModel2.RaiseSummaryChanged();
			Nodes.Add(stepNodeViewModel2);
			StepNodeViewModel stepNodeViewModel3 = new StepNodeViewModel
			{
				StepType = StepType.Case,
				Name = GetDefaultName(StepType.Case),
				Location = new Point(location.X, location.Y + 320.0),
				Parameters = StepNodeViewModel.GetDefaultParameters(StepType.Case)
			};
			stepNodeViewModel3.Parameters["caseValue"] = "value2";
			stepNodeViewModel3.RaiseSummaryChanged();
			Nodes.Add(stepNodeViewModel3);
			StepNodeViewModel item = new StepNodeViewModel
			{
				StepType = StepType.Default,
				Name = GetDefaultName(StepType.Default),
				Location = new Point(location.X, location.Y + 480.0),
				Parameters = StepNodeViewModel.GetDefaultParameters(StepType.Default)
			};
			Nodes.Add(item);
			StepNodeViewModel item2 = new StepNodeViewModel
			{
				StepType = StepType.EndSwitch,
				Name = GetDefaultName(StepType.EndSwitch),
				Location = new Point(location.X, location.Y + 640.0),
				Parameters = StepNodeViewModel.GetDefaultParameters(StepType.EndSwitch)
			};
			Nodes.Add(item2);
			break;
		}
		}
		IsDirty = true;
		SyncToWorkflow();
	}

	private static StepNodeViewModel CreateEndBlockNode(StepType type, Point location)
	{
		return new StepNodeViewModel
		{
			StepType = type,
			Name = GetDefaultName(type),
			Location = new Point(location.X, location.Y + 160.0),
			Parameters = StepNodeViewModel.GetDefaultParameters(type)
		};
	}

	public void MoveStep(int from, int to)
	{
		to = Math.Clamp(to, 0, Nodes.Count - 1);
		if (from >= 0 && from < Nodes.Count && from != to)
		{
			Nodes.Move(from, to);
			IsDirty = true;
			SyncToWorkflow();
		}
	}

	public void InsertStep(StepType stepType, int index)
	{
		string name = GetDefaultName(stepType);
		Dictionary<string, object> defaultParameters = StepNodeViewModel.GetDefaultParameters(stepType);
		if (stepType == StepType.ReadScreenText)
		{
			int nextGetDataNumber = GetNextGetDataNumber(Nodes);
			name = $"GetData{nextGetDataNumber}";
			defaultParameters["captureMode"] = "MultiData";
			defaultParameters["multiItemCount"] = "0";
			defaultParameters["multiDataItems"] = "[]";
			defaultParameters["outputVariable"] = $"GetData{nextGetDataNumber}_Data1";
			defaultParameters["fileVariable"] = $"GetData{nextGetDataNumber}_File1";
			defaultParameters["filePath"] = $"Outputs/GetData{nextGetDataNumber}_Data1.txt";
			defaultParameters["exportToFile"] = "true";
		}
		StepNodeViewModel stepNodeViewModel = new StepNodeViewModel
		{
			StepType = stepType,
			Name = name,
			Location = new Point(300.0, 100.0),
			Parameters = defaultParameters
		};
		foreach (StepNodeViewModel node in Nodes)
		{
			node.IsSelected = false;
		}
		stepNodeViewModel.IsSelected = true;
		int num = Math.Clamp(index, 0, Nodes.Count);
		Nodes.Insert(num, stepNodeViewModel);
		SelectedNode = stepNodeViewModel;
		switch (stepType)
		{
		case StepType.If:
		{
			Point location3 = stepNodeViewModel.Location;
			StepNodeViewModel item4 = new StepNodeViewModel
			{
				StepType = StepType.Else,
				Name = GetDefaultName(StepType.Else),
				Location = new Point(location3.X, location3.Y + 160.0),
				Parameters = StepNodeViewModel.GetDefaultParameters(StepType.Else)
			};
			Nodes.Insert(Math.Clamp(num + 1, 0, Nodes.Count), item4);
			StepNodeViewModel item5 = new StepNodeViewModel
			{
				StepType = StepType.EndIf,
				Name = GetDefaultName(StepType.EndIf),
				Location = new Point(location3.X, location3.Y + 320.0),
				Parameters = StepNodeViewModel.GetDefaultParameters(StepType.EndIf)
			};
			Nodes.Insert(Math.Clamp(num + 2, 0, Nodes.Count), item5);
			break;
		}
		case StepType.Loop:
		{
			Point location2 = stepNodeViewModel.Location;
			StepNodeViewModel item3 = new StepNodeViewModel
			{
				StepType = StepType.EndLoop,
				Name = GetDefaultName(StepType.EndLoop),
				Location = new Point(location2.X, location2.Y + 160.0),
				Parameters = StepNodeViewModel.GetDefaultParameters(StepType.EndLoop)
			};
			Nodes.Insert(Math.Clamp(num + 1, 0, Nodes.Count), item3);
			break;
		}
		case StepType.ForEach:
		{
			Nodes.Insert(Math.Clamp(num + 1, 0, Nodes.Count), CreateEndBlockNode(StepType.EndForEach, stepNodeViewModel.Location));
			break;
		}
		case StepType.RetryBlock:
		{
			Nodes.Insert(Math.Clamp(num + 1, 0, Nodes.Count), CreateEndBlockNode(StepType.EndRetry, stepNodeViewModel.Location));
			break;
		}
		case StepType.Switch:
		{
			Point location = stepNodeViewModel.Location;
			StepNodeViewModel stepNodeViewModel2 = new StepNodeViewModel
			{
				StepType = StepType.Case,
				Name = GetDefaultName(StepType.Case),
				Location = new Point(location.X, location.Y + 160.0),
				Parameters = StepNodeViewModel.GetDefaultParameters(StepType.Case)
			};
			stepNodeViewModel2.Parameters["caseValue"] = "value1";
			stepNodeViewModel2.RaiseSummaryChanged();
			Nodes.Insert(Math.Clamp(num + 1, 0, Nodes.Count), stepNodeViewModel2);
			StepNodeViewModel stepNodeViewModel3 = new StepNodeViewModel
			{
				StepType = StepType.Case,
				Name = GetDefaultName(StepType.Case),
				Location = new Point(location.X, location.Y + 320.0),
				Parameters = StepNodeViewModel.GetDefaultParameters(StepType.Case)
			};
			stepNodeViewModel3.Parameters["caseValue"] = "value2";
			stepNodeViewModel3.RaiseSummaryChanged();
			Nodes.Insert(Math.Clamp(num + 2, 0, Nodes.Count), stepNodeViewModel3);
			StepNodeViewModel item = new StepNodeViewModel
			{
				StepType = StepType.Default,
				Name = GetDefaultName(StepType.Default),
				Location = new Point(location.X, location.Y + 480.0),
				Parameters = StepNodeViewModel.GetDefaultParameters(StepType.Default)
			};
			Nodes.Insert(Math.Clamp(num + 3, 0, Nodes.Count), item);
			StepNodeViewModel item2 = new StepNodeViewModel
			{
				StepType = StepType.EndSwitch,
				Name = GetDefaultName(StepType.EndSwitch),
				Location = new Point(location.X, location.Y + 640.0),
				Parameters = StepNodeViewModel.GetDefaultParameters(StepType.EndSwitch)
			};
			Nodes.Insert(Math.Clamp(num + 4, 0, Nodes.Count), item2);
			break;
		}
		}
		IsDirty = true;
		SyncToWorkflow();
	}

	public void CreateWorkflowFromAssistant(AssistantWorkflowProposal proposal)
	{
		Workflow = new WorkflowDefinition
		{
			Name = proposal.Name,
			Description = proposal.Description
		};
		WorkflowName = proposal.Name;
		ProjectPath = string.Empty;
		Nodes.Clear();
		double num = 80.0;
		foreach (AssistantStepSuggestion step in proposal.Steps)
		{
			Nodes.Add(new StepNodeViewModel
			{
				StepType = step.StepType,
				Name = GetDefaultName(step.StepType),
				Location = new Point(300.0, num),
				Parameters = new Dictionary<string, object>(step.Parameters)
			});
			num += 160.0;
		}
		SelectedNode = Nodes.FirstOrDefault();
		IsDirty = true;
		SyncToWorkflow();
	}
	public void DeleteSelectedNode()
	{
		if (SelectedNode != null)
		{
			Nodes.Remove(SelectedNode);
			SelectedNode = null;
			IsDirty = true;
			SyncToWorkflow();
		}
	}
	public void DeleteSelectedNodes()
	{
		List<StepNodeViewModel> list = Nodes.Where((StepNodeViewModel n) => n.IsSelected).ToList();
		if (list.Count == 0)
		{
			return;
		}
		foreach (StepNodeViewModel item in list)
		{
			Nodes.Remove(item);
		}
		SelectedNode = null;
		IsDirty = true;
		SyncToWorkflow();
	}
	public void ToggleDisableSelected()
	{
		List<StepNodeViewModel> list = Nodes.Where((StepNodeViewModel n) => n.IsSelected).ToList();
		if (list.Count == 0)
		{
			return;
		}
		bool flag = list.Any((StepNodeViewModel n) => n.IsEnabled);
		foreach (StepNodeViewModel item in list)
		{
			item.IsEnabled = !flag;
		}
		IsDirty = true;
		SyncToWorkflow();
	}
	public void SelectAll()
	{
		foreach (StepNodeViewModel node in Nodes)
		{
			node.IsSelected = true;
		}
		SelectedNode = Nodes.LastOrDefault();
	}
	public void DeselectAll()
	{
		foreach (StepNodeViewModel node in Nodes)
		{
			node.IsSelected = false;
		}
		SelectedNode = null;
	}
	public void DuplicateSelected()
	{
		List<StepNodeViewModel> list = Nodes.Where((StepNodeViewModel n) => n.IsSelected).ToList();
		if (list.Count == 0)
		{
			return;
		}
		int num = Nodes.IndexOf(list[list.Count - 1]) + 1;
		List<StepNodeViewModel> list2 = list.Select((StepNodeViewModel n) => n.DeepClone()).ToList();
		foreach (StepNodeViewModel item in list2)
		{
			Nodes.Insert(num++, item);
		}
		foreach (StepNodeViewModel node in Nodes)
		{
			node.IsSelected = false;
		}
		foreach (StepNodeViewModel item2 in list2)
		{
			item2.IsSelected = true;
		}
		SelectedNode = list2[list2.Count - 1];
		IsDirty = true;
		SyncToWorkflow();
	}
	public void CopySelectedNode()
	{
		List<StepNodeViewModel> list = Nodes.Where((StepNodeViewModel node) => node.IsSelected).ToList();
		if (list.Count == 0 && SelectedNode != null)
		{
			list.Add(SelectedNode);
		}
		if (list.Count != 0)
		{
			_clipboard = list.Select((StepNodeViewModel node) => node.DeepClone(appendCopySuffix: false)).ToList();
		}
	}
	public void PasteNode()
	{
		if (_clipboard.Count == 0)
		{
			return;
		}
		StepNodeViewModel stepNodeViewModel = Nodes.Where((StepNodeViewModel node) => node.IsSelected).ToList().LastOrDefault() ?? SelectedNode;
		int num = ((stepNodeViewModel == null) ? Nodes.Count : (Nodes.IndexOf(stepNodeViewModel) + 1));
		List<StepNodeViewModel> list = _clipboard.Select((StepNodeViewModel node) => node.DeepClone()).ToList();
		foreach (StepNodeViewModel node in Nodes)
		{
			node.IsSelected = false;
		}
		foreach (StepNodeViewModel item in list)
		{
			item.IsSelected = true;
			Nodes.Insert(num++, item);
		}
		SelectedNode = list[list.Count - 1];
		IsDirty = true;
		SyncToWorkflow();
	}
	public async Task SaveAsync()
	{
		SyncToWorkflow();
		if (!string.IsNullOrEmpty(ProjectPath))
		{
			await _projectManager.SaveProjectAsync(Workflow, ProjectPath);
		}
		IsDirty = false;
	}
	public async Task ExportAsync()
	{
		SyncToWorkflow();
		SaveFileDialog dlg = new SaveFileDialog
		{
			Title = "Export Workflow",
			Filter = "ZIP Archive (*.zip)|*.zip",
			FileName = $"{WorkflowName}_{DateTime.Now:yyyyMMdd_HHmmss}.zip",
			DefaultExt = ".zip"
		};
		if (dlg.ShowDialog() != true)
		{
			return;
		}
		string tempDir = Path.Combine(Path.GetTempPath(), $"automake_export_{Guid.NewGuid():N}");
		try
		{
			Directory.CreateDirectory(tempDir);
			await _projectManager.SaveProjectAsync(Workflow, Path.Combine(tempDir, "workflow.json"));
			await _projectManager.ExportProjectAsync(tempDir, dlg.FileName);
			MessageBox.Show("Đã export thành công:\n" + dlg.FileName, "Export xong", MessageBoxButton.OK, MessageBoxImage.Asterisk);
		}
		catch (Exception ex)
		{
			MessageBox.Show("Export thất bại: " + ex.Message, "Lỗi", MessageBoxButton.OK, MessageBoxImage.Hand);
		}
		finally
		{
			try
			{
				Directory.Delete(tempDir, recursive: true);
			}
			catch
			{
			}
		}
	}
	public Task NewWorkflowAsync()
	{
		Workflow = new WorkflowDefinition
		{
			Name = "New Workflow"
		};
		WorkflowName = Workflow.Name;
		Nodes.Clear();
		SelectedNode = null;
		IsDirty = false;
		ProjectPath = string.Empty;
		ResetUndoHistory();
		return Task.CompletedTask;
	}

	public async Task OpenWorkflowAsync(string path)
	{
		WorkflowDefinition workflowDefinition = await _projectManager.OpenProjectAsync(path);
		if (workflowDefinition == null)
		{
			return;
		}
		Workflow = workflowDefinition;
		WorkflowName = workflowDefinition.Name;
		ProjectPath = path;
		IsDirty = false;
		Nodes.Clear();
		int num = 80;
		foreach (WorkflowStep step in workflowDefinition.Steps)
		{
			StepNodeViewModel stepNodeViewModel = StepNodeViewModel.FromWorkflowStep(step);
			if (stepNodeViewModel.Location.X == 0.0 && stepNodeViewModel.Location.Y == 0.0)
			{
				stepNodeViewModel.Location = new Point(300.0, num += 160);
			}
			Nodes.Add(stepNodeViewModel);
		}
		ResetUndoHistory();
		CheckAndApplyFailedStep();
	}

	public void SyncToWorkflow()
	{
		Workflow.Name = WorkflowName;
		Workflow.Steps = Nodes.Select((StepNodeViewModel n) => n.ToWorkflowStep()).ToList();
	}

	public WorkflowDefinition GetWorkflow()
	{
		SyncToWorkflow();
		return Workflow;
	}

	public static int GetNextGetDataNumber(IEnumerable<StepNodeViewModel> nodes)
	{
		int num = 0;
		foreach (StepNodeViewModel node in nodes)
		{
			if (node.StepType != StepType.ReadScreenText && !node.Name.StartsWith("GetData", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			Match match = Regex.Match(node.Name, "GetData(\\d+)", RegexOptions.IgnoreCase);
			if (match.Success && int.TryParse(match.Groups[1].Value, out var result))
			{
				if (result > num)
				{
					num = result;
				}
			}
			else if (num == 0)
			{
				num = 1;
			}
		}
		return num + 1;
	}

	internal static string GetDefaultName(StepType type)
	{
		return type switch
		{
			StepType.Click => "Click Element", 
			StepType.ClickContinues => "Click continues", 
			StepType.DoubleClick => "Double Click", 
			StepType.RightClick => "Right Click", 
			StepType.MouseMove => "Mouse Move", 
			StepType.MouseScroll => "Mouse Scroll", 
			StepType.DragDrop => "Drag & Drop", 
			StepType.TypeText => "Type Text", 
			StepType.KeyPress => "Key Press", 
			StepType.HotKey => "Hotkey", 
			StepType.Delay => "Wait / Delay", 
			StepType.OpenApp => "Open Application", 
			StepType.FocusWindow => "Focus Window", 
			StepType.CloseWindow => "Close Window", 
			StepType.MinimizeWindow => "Minimize Window", 
			StepType.MaximizeWindow => "Maximize Window", 
			StepType.FindElement => "Find Element", 
			StepType.GetUiValue => "Get UI Value", 
			StepType.SetUiValue => "Set UI Value", 
			StepType.SelectUiOption => "Select UI Option", 
			StepType.SetUiChecked => "Set UI Checked", 
			StepType.WaitForUiElementDisappear => "Wait UI Element Disappear", 
			StepType.Screenshot => "Take Screenshot", 
			StepType.RecordScreen => "Record Screen Video", 
			StepType.If => "If / Else", 
			StepType.Switch => "Switch", 
			StepType.Case => "Case", 
			StepType.Default => "Default", 
			StepType.EndSwitch => "End Switch", 
			StepType.Loop => "Loop", 
			StepType.MonitorUntil => "Monitor Until", 
			StepType.EndLoop => "End Loop", 
			StepType.ForEach => "For Each",
			StepType.EndForEach => "End For Each",
			StepType.RetryBlock => "Retry Block",
			StepType.EndRetry => "End Retry",
			StepType.Else => "Else", 
			StepType.EndIf => "End If", 
			StepType.Break => "Break", 
			StepType.TryCatchFinally => "Try / Catch / Finally", 
			StepType.WaitUntil => "Wait Until", 
			StepType.SetVariable => "Set Variable", 
			StepType.GetVariable => "Get Variable", 
			StepType.DateTime => "Date Time", 
			StepType.Math => "Math", 
			StepType.Text => "Text", 
			StepType.PlcPanasonic => "PLC Panasonic", 
			StepType.Log => "Log Message", 
			StepType.Comment => "Comment", 
			StepType.ReadFile => "Read File", 
			StepType.WriteFile => "Write File", 
			StepType.AppendFile => "Append File", 
			StepType.SetClipboard => "Set Clipboard", 
			StepType.GetClipboard => "Get Clipboard", 
			StepType.OpenBrowser => "Open Browser", 
			StepType.StartNetworkCapture => "Start Network Capture",
			StepType.StopNetworkCapture => "Stop Network Capture",
			StepType.ReadNetworkCapture => "Read Network Capture",
			StepType.CloseBrowser => "Close Browser", 
			StepType.NavigateTo => "Navigate To", 
			StepType.WebClick => "Web Click", 
			StepType.WebDoubleClick => "Web Double Click", 
			StepType.WebRightClick => "Web Right Click", 
			StepType.WebType => "Web Type", 
			StepType.WebGetText => "Web Get Text", 
			StepType.WebGetAttribute => "Web Get Attribute", 
			StepType.WebWaitForElement => "Web Wait Element", 
			StepType.WebRunScript => "Run JS Script", 
			StepType.WebTakeScreenshot => "Web Screenshot", 
			StepType.WebSwitchFrame => "Web Switch Frame", 
			StepType.WebSwitchTab => "Web Switch Tab", 
			StepType.WebDismissPopup => "Web Dismiss Popup", 
			StepType.SendEmail => "Send Email", 
			StepType.ShowPopup => "Show Popup", 
			StepType.ScrollingPopup => "Scrolling Text Popup", 
			StepType.HttpRequest => "HTTP Request", 
			StepType.ParseApiResponse => "Parse API Response", 
			StepType.ReadExcel => "Read Excel", 
			StepType.WriteExcel => "Write Excel", 
			StepType.AppendExcelRow => "Append Excel Row", 
			StepType.ExecuteMacro => "Execute Macro", 
			StepType.ReadCsv => "Read CSV", 
			StepType.WriteCsv => "Write CSV", 
			StepType.DatabaseQuery => "Database Query", 
			StepType.SerialPort => "Serial / COM Port", 
			StepType.TcpCommunication => "TCP/IP Communication", 
			StepType.ImageClick => "Image Click", 
			StepType.WaitForImage => "Wait For Image", 
			StepType.ReadScreenText => "GetData", 
			StepType.SetData => "SetData", 
			StepType.ReadBarcode => "Read Barcode / QR Code", 
			StepType.GetTriggerVariable => "Get Trigger Content", 
			StepType.PasteToWindow => "Paste To Window", 
			StepType.RunCommand => "Run Command", 
			StepType.RunScript => "Run Script", 
			StepType.CallJob => "Call Job", 
			StepType.ShutdownPC => "Shutdown PC", 
			_ => type.ToString(), 
		};
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	private void OnSelectedNodeChanged(StepNodeViewModel? value)
	{
		if (value != null && value.HasError)
		{
			value.HasError = false;
			value.ErrorMessage = null;
			if (_lastFailedStepsByWorkflow.TryGetValue(WorkflowName, out (string, string, string) value2) && (value2.Item1 == value.Id || value2.Item2 == value.Name))
			{
				_lastFailedStepsByWorkflow.Remove(WorkflowName);
			}
		}
	}
}
