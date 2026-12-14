using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using AutoMake.Abstractions.Interfaces;

namespace AutoMake.Automation.Actions;

public sealed class HttpProcessingPopup : IHttpProcessingPopup, IDisposable
{
	private readonly Window _window;

	private readonly TextBlock _statusText;

	private readonly TextBlock _elapsedText;

	private readonly RotateTransform _ringRotation;

	private readonly TaskCompletionSource<bool> _closed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

	private readonly Stopwatch _stopwatch = Stopwatch.StartNew();

	private readonly DispatcherTimer _timer;

	private bool _isDisposed;

	private HttpProcessingPopup(Window window, TextBlock statusText, TextBlock elapsedText, RotateTransform ringRotation)
	{
		_window = window;
		_statusText = statusText;
		_elapsedText = elapsedText;
		_ringRotation = ringRotation;
		_timer = new DispatcherTimer(DispatcherPriority.Background, window.Dispatcher)
		{
			Interval = TimeSpan.FromMilliseconds(50)
		};
		_timer.Tick += UpdateElapsed;
		_timer.Start();
		_window.Closed += (_, _) =>
		{
			_timer.Stop();
			_isDisposed = true;
			_closed.TrySetResult(true);
		};
	}

	public static HttpProcessingPopup? TryCreate(string method, string url, string stepName, int delayAfterMs, int? targetX = null, int? targetY = null)
	{
		Application? application = Application.Current;
		if (application is null)
		{
			return null;
		}

		HttpProcessingPopup? popup = null;
		void Show()
		{
			popup = Build(method, url, stepName, targetX, targetY);
			popup._window.Show();
		}

		if (application.Dispatcher.CheckAccess())
		{
			Show();
		}
		else
		{
			application.Dispatcher.Invoke(Show);
		}

		return popup;
	}

	private static HttpProcessingPopup Build(string method, string url, string stepName, int? targetX, int? targetY)
	{
		Window window = new Window
		{
			Width = 390,
			Height = 390,
			WindowStyle = WindowStyle.None,
			AllowsTransparency = true,
			Background = Brushes.Transparent,
			WindowStartupLocation = WindowStartupLocation.Manual,
			Topmost = true,
			ResizeMode = ResizeMode.NoResize,
			ShowInTaskbar = false,
			ShowActivated = false,
			Focusable = false
		};

		window.Left = targetX.HasValue ? targetX.Value - 195 : (SystemParameters.PrimaryScreenWidth - window.Width) / 2;
		window.Top = targetY.HasValue ? targetY.Value - 195 : (SystemParameters.PrimaryScreenHeight - window.Height) / 2;

		RotateTransform rotation = new RotateTransform();
		TextBlock elapsedText = new TextBlock
		{
			Text = "0.0s",
			Foreground = new SolidColorBrush(Color.FromRgb(101, 249, 230)),
			FontFamily = new FontFamily("Consolas"),
			FontSize = 14,
			FontWeight = FontWeights.Bold,
			HorizontalAlignment = HorizontalAlignment.Center
		};
		TextBlock statusText = new TextBlock
		{
			Text = "CONNECTING",
			Foreground = Brushes.White,
			FontSize = 12,
			FontWeight = FontWeights.SemiBold,
			HorizontalAlignment = HorizontalAlignment.Center
		};

		Grid content = new Grid
		{
			Background = new SolidColorBrush(Color.FromArgb(245, 5, 14, 20))
		};
		Ellipse outerRing = new Ellipse
		{
			Width = 250,
			Height = 250,
			Stroke = new SolidColorBrush(Color.FromArgb(200, 0, 255, 213)),
			StrokeThickness = 2,
			StrokeDashArray = new DoubleCollection { 2, 1 },
			RenderTransform = rotation,
			RenderTransformOrigin = new Point(0.5, 0.5)
		};
		Ellipse innerRing = new Ellipse
		{
			Width = 200,
			Height = 200,
			Stroke = new SolidColorBrush(Color.FromArgb(150, 0, 217, 255)),
			StrokeThickness = 1,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		};
		StackPanel details = new StackPanel
		{
			Width = 300,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		};
		details.Children.Add(new TextBlock
		{
			Text = "AUTO MAKE",
			Foreground = new SolidColorBrush(Color.FromRgb(0, 255, 213)),
			FontSize = 16,
			FontWeight = FontWeights.Bold,
			HorizontalAlignment = HorizontalAlignment.Center
		});
		details.Children.Add(new TextBlock
		{
			Text = stepName,
			Foreground = Brushes.White,
			FontSize = 13,
			FontWeight = FontWeights.SemiBold,
			HorizontalAlignment = HorizontalAlignment.Center,
			Margin = new Thickness(0, 12, 0, 4),
			TextTrimming = TextTrimming.CharacterEllipsis
		});
		details.Children.Add(new TextBlock
		{
			Text = $"{method.ToUpperInvariant()}  {url}",
			Foreground = new SolidColorBrush(Color.FromRgb(144, 164, 174)),
			FontSize = 10,
			HorizontalAlignment = HorizontalAlignment.Center,
			TextAlignment = TextAlignment.Center,
			TextWrapping = TextWrapping.Wrap,
			MaxHeight = 52
		});
		details.Children.Add(statusText);
		details.Children.Add(elapsedText);

		Button closeButton = new Button
		{
			Content = "×",
			Width = 30,
			Height = 30,
			FontSize = 18,
			Foreground = Brushes.White,
			Background = new SolidColorBrush(Color.FromArgb(35, 255, 255, 255)),
			BorderThickness = new Thickness(0),
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Top,
			Margin = new Thickness(0, 14, 14, 0),
			Focusable = false
		};
		closeButton.Click += (_, _) => window.Close();

		content.Children.Add(outerRing);
		content.Children.Add(innerRing);
		content.Children.Add(details);
		content.Children.Add(closeButton);

		Border frame = new Border
		{
			CornerRadius = new CornerRadius(195),
			Background = new SolidColorBrush(Color.FromArgb(242, 3, 10, 15)),
			BorderBrush = new SolidColorBrush(Color.FromArgb(120, 0, 255, 213)),
			BorderThickness = new Thickness(1),
			Child = content
		};
		window.Content = frame;
		window.MouseLeftButtonDown += (_, e) =>
		{
			if (e.ButtonState == MouseButtonState.Pressed)
			{
				window.DragMove();
			}
		};
		window.KeyDown += (_, e) =>
		{
			if (e.Key == Key.Escape)
			{
				window.Close();
			}
		};

		return new HttpProcessingPopup(window, statusText, elapsedText, rotation);
	}

	private void UpdateElapsed(object? sender, EventArgs e)
	{
		_elapsedText.Text = $"{_stopwatch.Elapsed.TotalSeconds:0.0}s";
		_ringRotation.Angle = (_ringRotation.Angle + 3) % 360;
	}

	public void NotifyStreaming()
	{
		if (!_isDisposed)
		{
			_window.Dispatcher.BeginInvoke(() =>
			{
				_statusText.Text = "STREAMING";
				_statusText.Foreground = new SolidColorBrush(Color.FromRgb(56, 189, 248));
			});
		}
	}

	public void ReportResult(int statusCode, bool isSuccess, long elapsedMs, string? message = null)
	{
		if (!_isDisposed)
		{
			_window.Dispatcher.BeginInvoke(() =>
			{
				_statusText.Text = isSuccess ? $"COMPLETED ({statusCode})" : $"FAILED ({statusCode})";
				_statusText.Foreground = isSuccess ? new SolidColorBrush(Color.FromRgb(0, 255, 213)) : new SolidColorBrush(Color.FromRgb(239, 83, 80));
				_elapsedText.Text = $"{elapsedMs / 1000.0:0.0}s";
				if (!string.IsNullOrWhiteSpace(message))
				{
					_statusText.ToolTip = message;
				}
			});
		}
	}

	public async Task WaitForCompletionAsync(int delayAfterMs, CancellationToken ct = default)
	{
		if (_isDisposed)
		{
			return;
		}

		try
		{
			if (delayAfterMs > 0)
			{
				await Task.Delay(delayAfterMs, ct);
			}
		}
		catch (OperationCanceledException) when (ct.IsCancellationRequested)
		{
		}
		finally
		{
			Close();
		}
		await _closed.Task;
	}

	public void Close()
	{
		if (!_isDisposed)
		{
			_isDisposed = true;
			_window.Dispatcher.BeginInvoke(_window.Close);
		}
	}

	public void Dispose()
	{
		Close();
	}
}
