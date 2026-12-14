using System.Windows.Controls;
using System.Windows;
using System.Windows.Media;
using AutoMake.App.ViewModels;

namespace AutoMake.App.Views;

public partial class WorkflowEditorTabsView : UserControl
{
	public WorkflowEditorTabsView()
	{
		InitializeComponent();
	}

	public void FocusRunningStep(string stepId)
	{
		UpdateLayout();
		if (FindVisualChild<WorkflowEditorView>(EditorContent) is { } editorView)
		{
			editorView.FocusRunningStep(stepId);
		}
	}

	private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
	{
		for (int index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(parent, index);
			if (child is T result)
			{
				return result;
			}

			if (FindVisualChild<T>(child) is { } descendant)
			{
				return descendant;
			}
		}

		return null;
	}
}
