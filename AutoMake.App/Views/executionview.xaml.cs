using System;
using System.CodeDom.Compiler;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using AutoMake.Abstractions.Models;
using AutoMake.App.ViewModels;

namespace AutoMake.App.Views;

public partial class ExecutionView : UserControl
{
	private sealed class SafeDataRowValueConverter : IValueConverter
	{
		private readonly string _columnName;

		public SafeDataRowValueConverter(string columnName)
		{
			_columnName = columnName;
		}

		public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
		{
			if (value is DataRowView dataRowView)
			{
				try
				{
					return dataRowView[_columnName];
				}
				catch
				{
					return "";
				}
			}
			if (value is DataRow dataRow)
			{
				try
				{
					return dataRow[_columnName];
				}
				catch
				{
					return "";
				}
			}
			return "";
		}

		public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
		{
			throw new NotImplementedException();
		}
	}

	private WorkflowEditorViewModel? _editorVm;

	private ExecutionViewModel? _execVm;



	public ExecutionView()
	{
		InitializeComponent();
		base.DataContextChanged += OnDataContextChanged;
	}

	private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
	{
		if (_execVm != null)
		{
			((INotifyCollectionChanged)_execVm.LogLines).CollectionChanged -= OnLogChanged;
			_execVm.StepHighlightRequested -= OnStepHighlightRequested;
			_execVm.CurrentDebugStepChanged -= OnCurrentDebugStepChanged;
		}
		_execVm = e.NewValue as ExecutionViewModel;
		if (_execVm != null)
		{
			((INotifyCollectionChanged)_execVm.LogLines).CollectionChanged += OnLogChanged;
			_execVm.StepHighlightRequested += OnStepHighlightRequested;
			_execVm.CurrentDebugStepChanged += OnCurrentDebugStepChanged;
		}
	}

	public void SetEditorViewModel(WorkflowEditorViewModel editorVm)
	{
		_editorVm = editorVm;
	}

	private async void RunButton_Click(object sender, RoutedEventArgs e)
	{
		if (_execVm == null || _editorVm == null)
		{
			return;
		}
		foreach (StepNodeViewModel node in _editorVm.Nodes)
		{
			node.IsExecuting = false;
		}
		WorkflowDefinition workflow = _editorVm.GetWorkflow();
		await _execVm.RunWorkflowAsync(workflow);
	}

	private async void DebugButton_Click(object sender, RoutedEventArgs e)
	{
		if (_execVm == null || _editorVm == null)
		{
			return;
		}
		foreach (StepNodeViewModel node in _editorVm.Nodes)
		{
			node.IsExecuting = false;
		}
		WorkflowDefinition workflow = _editorVm.GetWorkflow();
		await _execVm.DebugWorkflowAsync(workflow);
	}

	private async void BackStepButton_Click(object sender, RoutedEventArgs e)
	{
		DebugStepItemViewModel debugStepItemViewModel = _execVm?.SelectedDebugStep;
		if (debugStepItemViewModel == null)
		{
			return;
		}
		int count = _execVm.DebugSteps.IndexOf(debugStepItemViewModel);
		DebugStepItemViewModel debugStepItemViewModel2 = _execVm.DebugSteps.Take(count).LastOrDefault((DebugStepItemViewModel item) => item.Status != "Disabled");
		if (debugStepItemViewModel2 == null)
		{
			MessageBox.Show("Không có Action trước để chạy lại.", "Back Step", MessageBoxButton.OK, MessageBoxImage.Asterisk);
		}
		else if (MessageBox.Show($"Chạy lại Action #{debugStepItemViewModel2.Number}: {debugStepItemViewModel2.Name}?\n\n" + "Action sẽ chạy lại thật và có thể lặp click, gửi mail hoặc thay đổi file.", "Xác nhận Back Step", MessageBoxButton.YesNo, MessageBoxImage.Exclamation) == MessageBoxResult.Yes)
		{
			StepResult stepResult = await _execVm.RerunPreviousStepAsync();
			if (stepResult != null && !stepResult.Success)
			{
				MessageBox.Show(stepResult.ErrorMessage, "Back Step thất bại", MessageBoxButton.OK, MessageBoxImage.Hand);
			}
		}
	}

	private void DebugStep_Click(object sender, RoutedEventArgs e)
	{
		if (_execVm != null && sender is Button { Tag: string tag })
		{
			_execVm.OpenDebugStep(tag);
		}
	}

	private void OnStepHighlightRequested(string? stepId, bool isExecuting)
	{
		if (_editorVm == null)
		{
			return;
		}
		if (stepId == null)
		{
			foreach (StepNodeViewModel node in _editorVm.Nodes)
			{
				node.IsExecuting = false;
			}
			return;
		}
		StepNodeViewModel stepNodeViewModel = _editorVm.Nodes.FirstOrDefault((StepNodeViewModel n) => n.Id == stepId);
		if (stepNodeViewModel != null)
		{
			stepNodeViewModel.IsExecuting = isExecuting;
		}
	}

	private void OnLogChanged(object? sender, NotifyCollectionChangedEventArgs e)
	{
		base.Dispatcher.BeginInvoke((Action)delegate
		{
			if (LogListBox.Items.Count > 0)
			{
				ListBox logListBox = LogListBox;
				ItemCollection items = LogListBox.Items;
				logListBox.ScrollIntoView(items[items.Count - 1]);
			}
		});
	}

	private void LogListBox_PreviewKeyDown(object sender, KeyEventArgs e)
	{
		if (e.Key == Key.C && Keyboard.Modifiers == ModifierKeys.Control && FindAncestor<DataGrid>(e.OriginalSource as DependencyObject) == null)
		{
			CopySelectedLog();
			e.Handled = true;
		}
	}

	private static T? FindAncestor<T>(DependencyObject? source) where T : DependencyObject
	{
		while (source != null)
		{
			if (source is T result)
			{
				return result;
			}
			source = VisualTreeHelper.GetParent(source);
		}
		return null;
	}

	private void GetDataTable_AutoGeneratingColumn(object? sender, DataGridAutoGeneratingColumnEventArgs e)
	{
		if (!string.IsNullOrWhiteSpace(e.PropertyName))
		{
			e.Column = new DataGridTextColumn
			{
				Header = (e.Column.Header ?? e.PropertyName),
				Binding = new Binding
				{
					Converter = new SafeDataRowValueConverter(e.PropertyName),
					Mode = BindingMode.OneWay
				}
			};
		}
	}

	private void CopySelectedLog_Click(object sender, RoutedEventArgs e)
	{
		CopySelectedLog();
	}

	private void CopyAllLog_Click(object sender, RoutedEventArgs e)
	{
		if (_execVm != null && _execVm.LogLines.Count != 0)
		{
			Clipboard.SetText(string.Join(Environment.NewLine, _execVm.LogLines.Select((LogLineViewModel l) => l.FormattedMessage)));
		}
	}

	private void CopySelectedLog()
	{
		if (LogListBox.SelectedItems.Count != 0)
		{
			Clipboard.SetText(string.Join(Environment.NewLine, from LogLineViewModel l in LogListBox.SelectedItems
				select l.FormattedMessage));
		}
	}

	private void OnCurrentDebugStepChanged(string stepId)
	{
		base.Dispatcher.BeginInvoke((Action)delegate
		{
			DebugStepItemViewModel debugStepItemViewModel = _execVm?.DebugSteps.FirstOrDefault((DebugStepItemViewModel step) => step.StepId == stepId);
			if (debugStepItemViewModel != null)
			{
				DebugStepList.UpdateLayout();
				if (DebugStepList.ItemContainerGenerator.ContainerFromItem(debugStepItemViewModel) is FrameworkElement frameworkElement)
				{
					frameworkElement.BringIntoView();
				}
			}
		});
	}

	private void CopyTactTimeTable_Click(object sender, RoutedEventArgs e)
	{
		try
		{
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.AppendLine("No.\tStep Name\tAction Type\tTact Time");
			if (_execVm != null && _execVm.DebugSteps != null)
			{
				StringBuilder stringBuilder2;
				StringBuilder.AppendInterpolatedStringHandler handler;
				foreach (DebugStepItemViewModel debugStep in _execVm.DebugSteps)
				{
					if (debugStep.Status == "Completed" || debugStep.Status == "Failed" || !string.IsNullOrEmpty(debugStep.Duration))
					{
						stringBuilder2 = stringBuilder;
						StringBuilder stringBuilder3 = stringBuilder2;
						handler = new StringBuilder.AppendInterpolatedStringHandler(3, 4, stringBuilder2);
						handler.AppendFormatted(debugStep.Number);
						handler.AppendLiteral("\t");
						handler.AppendFormatted(debugStep.Name);
						handler.AppendLiteral("\t");
						handler.AppendFormatted(debugStep.ActionType);
						handler.AppendLiteral("\t");
						handler.AppendFormatted(string.IsNullOrEmpty(debugStep.Duration) ? "-" : debugStep.Duration);
						stringBuilder3.AppendLine(ref handler);
					}
				}
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder4 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(11, 1, stringBuilder2);
				handler.AppendLiteral("\tDuration\t\t");
				handler.AppendFormatted(_execVm.ElapsedTime);
				stringBuilder4.AppendLine(ref handler);
			}
			Clipboard.SetText(stringBuilder.ToString());
			string oldStatus = _execVm?.StatusText;
			if (_execVm != null)
			{
				_execVm.StatusText = "Table copied!";
			}
			Task.Delay(1500).ContinueWith(delegate
			{
				if (_execVm != null && _execVm.StatusText == "Table copied!")
				{
					_execVm.StatusText = oldStatus;
				}
			});
		}
		catch (Exception)
		{
		}
	}

}
