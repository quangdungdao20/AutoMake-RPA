using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace AutoMake.App.Infrastructure;

public static class LiveStreamPopupManager
{
	private static Window? _currentWindow;

	private static TextBox? _currentTextBox;

	public static void Reset()
	{
		if (Application.Current == null)
		{
			return;
		}
		Application.Current.Dispatcher.Invoke(delegate
		{
			if (_currentWindow != null)
			{
				try
				{
					_currentWindow.Close();
				}
				catch
				{
				}
				_currentWindow = null;
				_currentTextBox = null;
			}
		});
	}

	public static void Append(string token)
	{
		if (Application.Current == null)
		{
			return;
		}
		Application.Current.Dispatcher.Invoke(delegate
		{
			if (_currentWindow == null)
			{
				Window obj = new Window
				{
					Title = "⚡ Real-time AI Stream Output",
					Width = 640.0,
					Height = 440.0,
					WindowStartupLocation = WindowStartupLocation.CenterScreen,
					Background = new SolidColorBrush(Color.FromRgb(15, 23, 42)),
					Foreground = Brushes.White,
					Topmost = true
				};
				Grid grid = new Grid
				{
					Margin = new Thickness(14.0)
				};
				grid.RowDefinitions.Add(new RowDefinition
				{
					Height = GridLength.Auto
				});
				grid.RowDefinitions.Add(new RowDefinition
				{
					Height = new GridLength(1.0, GridUnitType.Star)
				});
				grid.RowDefinitions.Add(new RowDefinition
				{
					Height = GridLength.Auto
				});
				TextBlock element = new TextBlock
				{
					Text = "⚡ Real-time AI Stream (Đang nhận dữ liệu thời gian thực...)",
					FontWeight = FontWeights.Bold,
					FontSize = 12.5,
					Foreground = new SolidColorBrush(Color.FromRgb(56, 189, 248)),
					Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
				};
				Grid.SetRow(element, 0);
				grid.Children.Add(element);
				_currentTextBox = new TextBox
				{
					IsReadOnly = true,
					TextWrapping = TextWrapping.Wrap,
					Background = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
					Foreground = Brushes.White,
					FontFamily = new FontFamily("Consolas"),
					FontSize = 11.5,
					Padding = new Thickness(8.0),
					VerticalScrollBarVisibility = ScrollBarVisibility.Auto
				};
				Grid.SetRow(_currentTextBox, 1);
				grid.Children.Add(_currentTextBox);
				Button copyBtn = new Button
				{
					Content = "\ud83d\udccb Copy to Clipboard",
					Background = new SolidColorBrush(Color.FromRgb(2, 132, 199)),
					Foreground = Brushes.White,
					BorderThickness = new Thickness(0.0),
					Padding = new Thickness(12.0, 5.0, 12.0, 5.0),
					FontSize = 11.0,
					FontWeight = FontWeights.SemiBold,
					HorizontalAlignment = HorizontalAlignment.Right,
					Margin = new Thickness(0.0, 8.0, 0.0, 0.0),
					Cursor = Cursors.Hand
				};
				copyBtn.Click += delegate
				{
					if (!string.IsNullOrEmpty(_currentTextBox.Text))
					{
						Clipboard.SetText(_currentTextBox.Text);
						copyBtn.Content = "✓ Copied!";
					}
				};
				Grid.SetRow(copyBtn, 2);
				grid.Children.Add(copyBtn);
				obj.Content = grid;
				obj.Closed += delegate
				{
					_currentWindow = null;
					_currentTextBox = null;
				};
				obj.Show();
				_currentWindow = obj;
			}
			if (_currentTextBox != null)
			{
				_currentTextBox.AppendText(token);
				_currentTextBox.ScrollToEnd();
			}
		});
	}
}
