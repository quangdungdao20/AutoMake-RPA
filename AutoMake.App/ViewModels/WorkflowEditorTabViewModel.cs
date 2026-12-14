using System;
using System.ComponentModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AutoMake.App.ViewModels;

public sealed class WorkflowEditorTabViewModel : ObservableObject
{
	private bool _isSelected;

	public WorkflowEditorViewModel Editor { get; }

	public bool IsSelected
	{
		get => _isSelected;
		set => SetProperty(ref _isSelected, value);
	}

	public string Title
	{
		get
		{
			string title = string.IsNullOrWhiteSpace(Editor.ProjectPath)
				? Editor.WorkflowName
				: Path.GetFileName(Editor.ProjectPath);
			return Editor.IsDirty ? title + " *" : title;
		}
	}

	public string ToolTip => string.IsNullOrWhiteSpace(Editor.ProjectPath) ? Editor.WorkflowName : Editor.ProjectPath;

	public WorkflowEditorTabViewModel(WorkflowEditorViewModel editor)
	{
		Editor = editor ?? throw new ArgumentNullException(nameof(editor));
		Editor.PropertyChanged += Editor_PropertyChanged;
	}

	private void Editor_PropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName is nameof(WorkflowEditorViewModel.WorkflowName)
			or nameof(WorkflowEditorViewModel.ProjectPath)
			or nameof(WorkflowEditorViewModel.IsDirty))
		{
			OnPropertyChanged(nameof(Title));
			OnPropertyChanged(nameof(ToolTip));
		}
	}
}
