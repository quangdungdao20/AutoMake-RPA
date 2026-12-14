using System;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace AutoMake.Automation.Actions;

internal sealed class SerialProgressPopup
{
	private static SerialProgressPopup? _current;

	private readonly Window _win;

	private readonly TextBlock _status;

	private readonly ProgressBar _bar;

	private readonly DataGrid _grid;

	private readonly ObservableCollection<SerialSendEntry> _entries;

	private SerialProgressPopup(Window win, TextBlock status, ProgressBar bar, DataGrid grid, ObservableCollection<SerialSendEntry> entries)
	{
		_win = win;
		_status = status;
		_bar = bar;
		_grid = grid;
		_entries = entries;
	}

	public static SerialProgressPopup? TryCreate(string portName, int total)
	{
		Application current = Application.Current;
		if (current == null)
		{
			return null;
		}
		SerialProgressPopup popup = null;
		current.Dispatcher.Invoke(() => popup = Build(portName, total));
		return popup;
	}

	public void Report(int current, int total, string sent, string? received)
	{
		_win.Dispatcher.InvokeAsync(delegate
		{
			double value = ((total > 0) ? ((double)current * 100.0 / (double)total) : 0.0);
			_status.Text = ((current >= total) ? $"Sent {current}/{total}   ({value:0.#}%)" : $"Sending {current}/{total}   ({total - current} left)   —   {value:0.#}%");
			_bar.Value = value;
			SerialSendEntry item = new SerialSendEntry
			{
				No = $"#{current}",
				Time = DateTime.Now.ToString("HH:mm:ss.fff"),
				Data = sent,
				Result = (received ?? "✓")
			};
			_entries.Add(item);
			if (_entries.Count > 500)
			{
				_entries.RemoveAt(0);
			}
			_grid.ScrollIntoView(item);
		});
	}

	public void Finish(int total)
	{
		_win.Dispatcher.InvokeAsync(delegate
		{
			_status.Text = $"✓ Done — {total}/{total} (100%)";
			_status.Foreground = new SolidColorBrush(Color.FromRgb(76, 217, 100));
			_bar.Value = 100.0;
		});
	}

	public void Close()
	{
		_win.Dispatcher.InvokeAsync(_win.Close);
	}

	private static SerialProgressPopup Build(string portName, int total)
	{
		_current?._win.Close();
		TextBlock element = new TextBlock
		{
			Text = "Serial send — " + portName,
			Foreground = Scb(128, 222, 234),
			FontSize = 13.0,
			FontWeight = FontWeights.SemiBold,
			VerticalAlignment = VerticalAlignment.Center
		};
		TextBlock child = new TextBlock
		{
			Text = "✕",
			FontSize = 13.0,
			Foreground = Scb(144, 164, 180),
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		};
		Border border = new Border
		{
			Width = 26.0,
			Height = 26.0,
			CornerRadius = new CornerRadius(13.0),
			Background = Scb(27, 42, 58),
			Child = child,
			Cursor = Cursors.Hand,
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Center
		};
		Grid grid = new Grid
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
		};
		grid.Children.Add(element);
		grid.Children.Add(border);
		TextBlock textBlock = new TextBlock
		{
			Text = $"Preparing… (0/{total})",
			Foreground = Scb(242, 246, 252),
			FontSize = 14.0,
			FontWeight = FontWeights.Bold,
			Margin = new Thickness(0.0, 0.0, 0.0, 6.0)
		};
		ProgressBar progressBar = new ProgressBar
		{
			Minimum = 0.0,
			Maximum = 100.0,
			Value = 0.0,
			Height = 8.0,
			Foreground = Scb(0, 229, byte.MaxValue),
			Background = Scb(27, 42, 58),
			BorderThickness = new Thickness(0.0),
			Margin = new Thickness(0.0, 0.0, 0.0, 10.0)
		};
		ObservableCollection<SerialSendEntry> entries = new ObservableCollection<SerialSendEntry>();
		DataGrid dataGrid = BuildGrid(entries, Scb);
		StackPanel stackPanel = new StackPanel
		{
			Background = Brushes.Transparent
		};
		stackPanel.Children.Add(grid);
		stackPanel.Children.Add(textBlock);
		stackPanel.Children.Add(progressBar);
		StackPanel stackPanel2 = new StackPanel
		{
			Margin = new Thickness(18.0, 14.0, 18.0, 16.0)
		};
		stackPanel2.Children.Add(stackPanel);
		stackPanel2.Children.Add(dataGrid);
		Border content = new Border
		{
			CornerRadius = new CornerRadius(12.0),
			Background = Scb(11, 22, 36),
			BorderBrush = Scb(0, 184, 212),
			BorderThickness = new Thickness(1.0),
			Child = stackPanel2
		};
		Window win = new Window
		{
			Width = 720.0,
			SizeToContent = SizeToContent.Height,
			WindowStyle = WindowStyle.None,
			AllowsTransparency = true,
			Background = Brushes.Transparent,
			Topmost = true,
			ResizeMode = ResizeMode.NoResize,
			ShowInTaskbar = false,
			Content = content
		};
		border.MouseLeftButtonDown += delegate(object _, MouseButtonEventArgs e)
		{
			e.Handled = true;
			win.Close();
		};
		stackPanel.MouseLeftButtonDown += delegate
		{
			try
			{
				win.DragMove();
			}
			catch
			{
			}
		};
		win.Loaded += delegate
		{
			Rect workArea = SystemParameters.WorkArea;
			win.Left = workArea.Right - win.ActualWidth - 24.0;
			win.Top = workArea.Bottom - win.ActualHeight - 24.0;
		};
		SerialProgressPopup popup = new SerialProgressPopup(win, textBlock, progressBar, dataGrid, entries);
		_current = popup;
		win.Closed += delegate
		{
			if (_current == popup)
			{
				_current = null;
			}
		};
		win.Show();
		return popup;
		static SolidColorBrush Scb(byte r, byte g, byte b)
		{
			return new SolidColorBrush(Color.FromRgb(r, g, b));
		}
	}

	private static DataGrid BuildGrid(ObservableCollection<SerialSendEntry> entries, Func<byte, byte, byte, SolidColorBrush> scb)
	{
		return new DataGrid
		{
			ItemsSource = entries,
			AutoGenerateColumns = false,
			IsReadOnly = true,
			CanUserAddRows = false,
			CanUserResizeRows = false,
			CanUserSortColumns = false,
			HeadersVisibility = DataGridHeadersVisibility.Column,
			RowHeaderWidth = 0.0,
			SelectionMode = DataGridSelectionMode.Single,
			SelectionUnit = DataGridSelectionUnit.FullRow,
			GridLinesVisibility = DataGridGridLinesVisibility.All,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
			Height = 320.0,
			FontFamily = new FontFamily("Consolas"),
			FontSize = 12.5,
			Background = scb(7, 16, 27),
			Foreground = scb(200, 214, 226),
			RowBackground = scb(11, 22, 36),
			AlternatingRowBackground = scb(14, 28, 44),
			BorderBrush = scb(27, 42, 58),
			BorderThickness = new Thickness(1.0),
			HorizontalGridLinesBrush = scb(27, 42, 58),
			VerticalGridLinesBrush = scb(27, 42, 58),
			ColumnHeaderStyle = new Style(typeof(DataGridColumnHeader))
			{
				Setters = 
				{
					(SetterBase)new Setter(Control.BackgroundProperty, scb(18, 34, 51)),
					(SetterBase)new Setter(Control.ForegroundProperty, scb(158, 180, 198)),
					(SetterBase)new Setter(Control.FontWeightProperty, FontWeights.SemiBold),
					(SetterBase)new Setter(Control.PaddingProperty, new Thickness(6.0, 5.0, 6.0, 5.0)),
					(SetterBase)new Setter(Control.BorderBrushProperty, scb(27, 42, 58)),
					(SetterBase)new Setter(Control.BorderThicknessProperty, new Thickness(0.0, 0.0, 1.0, 1.0))
				}
			},
			Columns = 
			{
				(DataGridColumn)Col("#", "No", 44.0),
				(DataGridColumn)Col("Time", "Time", 96.0),
				(DataGridColumn)Col("Data", "Data", 140.0),
				(DataGridColumn)Col("Result", "Result", 100.0)
			}
		};
		static DataGridTextColumn Col(string headerText, string path, double minWidth)
		{
			return new DataGridTextColumn
			{
				Header = headerText,
				Binding = new Binding(path),
				Width = new DataGridLength(1.0, DataGridLengthUnitType.Auto),
				MinWidth = minWidth,
				ElementStyle = new Style(typeof(TextBlock))
				{
					Setters = 
					{
						(SetterBase)new Setter(TextBlock.PaddingProperty, new Thickness(8.0, 2.0, 8.0, 2.0)),
						(SetterBase)new Setter(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center)
					}
				}
			};
		}
	}
}
