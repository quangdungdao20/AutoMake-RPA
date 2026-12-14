using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Automation.Actions;

public sealed class ScrollingTextPopupExecutor(IVariableService variables) : IStepExecutor
{
	private sealed class StoryLineSetting
	{
		public bool Enabled { get; set; } = true;

		public string Text { get; set; } = "";
	}

	private sealed class SmoothScrollAnimator(ScrollViewer scroll)
	{
		private readonly Stopwatch _clock = new Stopwatch();

		private double _start;

		private double _target;

		private bool _running;

		public void AnimateToEnd()
		{
			Stop();
			_start = scroll.VerticalOffset;
			_target = scroll.ScrollableHeight;
			if (!(Math.Abs(_target - _start) < 0.5))
			{
				_clock.Restart();
				_running = true;
				CompositionTarget.Rendering += OnRendering;
			}
		}

		public void Stop()
		{
			if (_running)
			{
				_running = false;
				CompositionTarget.Rendering -= OnRendering;
				_clock.Stop();
			}
		}

		private void OnRendering(object? sender, EventArgs e)
		{
			double num = Math.Min(1.0, _clock.Elapsed.TotalMilliseconds / 760.0);
			double num2 = 1.0 - Math.Pow(1.0 - num, 4.0);
			scroll.ScrollToVerticalOffset(_start + (_target - _start) * num2);
			if (num >= 1.0)
			{
				Stop();
			}
		}
	}

	private sealed class SmoothScroller(TranslateTransform transform, double viewportWidth, double viewportHeight, double contentWidth, double contentHeight, bool horizontal, double speed, bool loop, Action? completed)
	{
		private readonly Stopwatch _clock = new Stopwatch();

		private bool _running;

		public void Start()
		{
			_clock.Restart();
			_running = true;
			CompositionTarget.Rendering += OnRendering;
		}

		public void Stop()
		{
			if (_running)
			{
				_running = false;
				CompositionTarget.Rendering -= OnRendering;
				_clock.Stop();
			}
		}

		private void OnRendering(object? sender, EventArgs e)
		{
			double num = (horizontal ? (viewportWidth + contentWidth) : (viewportHeight + contentHeight));
			double num2 = _clock.Elapsed.TotalSeconds * speed;
			if (!loop && num2 >= num)
			{
				Stop();
				completed?.Invoke();
				return;
			}
			double num3 = (loop ? (num2 % num) : num2);
			if (horizontal)
			{
				transform.X = viewportWidth - num3;
			}
			else
			{
				transform.Y = viewportHeight - num3;
			}
		}
	}

	public StepType SupportedType => StepType.ScrollingPopup;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		string title = variables.Resolve(Param(step, "title", "Scrolling Text"));
		string message = variables.Resolve(Param(step, "message", ""));
		string direction = Param(step, "direction", "HorizontalLed");
		List<string> storyLines = (from line in ParseStoryLines(Param(step, "storyLines", "[]"))
			where line.Enabled && !string.IsNullOrWhiteSpace(line.Text)
			select variables.Resolve(line.Text)).ToList();
		double result;
		double storyIntervalSeconds = (double.TryParse(Param(step, "storyIntervalSeconds", "2.5"), out result) ? Math.Clamp(result, 0.5, 30.0) : 2.5);
		bool loop = !Param(step, "loop", "true").Equals("false", StringComparison.OrdinalIgnoreCase);
		bool showCloseButton = !Param(step, "showCloseButton", "true").Equals("false", StringComparison.OrdinalIgnoreCase);
		int result2;
		int speed = (int.TryParse(Param(step, "speed", "60"), out result2) ? Math.Clamp(result2, 10, 500) : 60);
		int result3;
		int fontSize = (int.TryParse(Param(step, "fontSize", "28"), out result3) ? Math.Clamp(result3, 12, 72) : 28);
		int.TryParse(Param(step, "durationSeconds", "0"), out var durationSeconds);
		if (direction == "Story" && storyLines.Count == 0)
		{
			return StepResult.Fail(step.Id, step.Name, "At least one enabled story line is required");
		}
		if (direction != "Story" && string.IsNullOrWhiteSpace(message))
		{
			return StepResult.Fail(step.Id, step.Name, "Scrolling popup message is required");
		}
		bool flag;
		switch (direction)
		{
		case "HorizontalLed":
		case "VerticalUp":
		case "Story":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (!flag)
		{
			return StepResult.Fail(step.Id, step.Name, "Unsupported scrolling direction: '" + direction + "'");
		}
		if (durationSeconds <= 0)
		{
			Application.Current.Dispatcher.InvokeAsync(delegate
			{
				BuildWindow(title, message, direction, storyLines, storyIntervalSeconds, speed, fontSize, loop, showCloseButton, 0, delegate
				{
				}).Show();
			});
			return StepResult.Ok(step.Id, step.Name, stopwatch.Elapsed);
		}
		TaskCompletionSource<bool> completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
		await Application.Current.Dispatcher.InvokeAsync(delegate
		{
			BuildWindow(title, message, direction, storyLines, storyIntervalSeconds, speed, fontSize, loop, showCloseButton, durationSeconds, delegate
			{
				completion.TrySetResult(result: true);
			}).Show();
		});
		using (ct.Register(delegate
		{
			completion.TrySetCanceled(ct);
		}))
		{
			_ = 1;
			try
			{
				await completion.Task;
			}
			catch (OperationCanceledException)
			{
			}
			return StepResult.Ok(step.Id, step.Name, stopwatch.Elapsed);
		}
	}

	private static Window BuildWindow(string title, string message, string direction, IReadOnlyList<string> storyLines, double storyIntervalSeconds, int speed, int fontSize, bool loop, bool showCloseButton, int durationSeconds, Action onClosed)
	{
		if (direction == "Story")
		{
			return BuildStoryWindow(title, storyLines, storyIntervalSeconds, fontSize, loop, showCloseButton, durationSeconds, onClosed);
		}
		bool horizontal = direction == "HorizontalLed";
		Rect workArea = SystemParameters.WorkArea;
		double width = (horizontal ? Math.Min(1280.0, workArea.Width * 0.9) : Math.Min(900.0, workArea.Width * 0.72));
		double height = (horizontal ? 190.0 : Math.Min(640.0, workArea.Height * 0.75));
		Color color = Color.FromRgb(0, 229, byte.MaxValue);
		Window window = new Window
		{
			Width = width,
			Height = height,
			WindowStyle = WindowStyle.None,
			AllowsTransparency = true,
			Background = Brushes.Transparent,
			WindowStartupLocation = WindowStartupLocation.CenterScreen,
			Topmost = true,
			ResizeMode = ResizeMode.NoResize,
			ShowInTaskbar = false,
			Opacity = 0.0
		};
		LinearGradientBrush background = new LinearGradientBrush(Color.FromRgb(4, 10, 18), Color.FromRgb(10, 29, 42), (!horizontal) ? 90 : 0);
		Border border = new Border
		{
			Margin = new Thickness(18.0),
			CornerRadius = new CornerRadius(horizontal ? 18 : 24),
			Background = background,
			BorderBrush = new SolidColorBrush(Color.FromArgb(204, color.R, color.G, color.B)),
			BorderThickness = new Thickness(1.5),
			Effect = new DropShadowEffect
			{
				BlurRadius = 32.0,
				ShadowDepth = 0.0,
				Opacity = 0.75,
				Color = color
			}
		};
		Grid grid = new Grid
		{
			Margin = new Thickness(horizontal ? 20 : 30)
		};
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = new GridLength(1.0, GridUnitType.Star)
		});
		grid.Background = Brushes.Transparent;
		grid.MouseLeftButtonDown += delegate(object _, MouseButtonEventArgs e)
		{
			if (e.ChangedButton == System.Windows.Input.MouseButton.Left)
			{
				window.DragMove();
			}
		};
		Grid grid2 = new Grid
		{
			Margin = new Thickness(4.0, 0.0, 4.0, horizontal ? 8 : 16)
		};
		grid2.ColumnDefinitions.Add(new ColumnDefinition());
		grid2.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid2.Children.Add(new TextBlock
		{
			Text = title,
			Foreground = new SolidColorBrush(Color.FromRgb(215, 248, byte.MaxValue)),
			FontSize = (horizontal ? 14 : 20),
			FontWeight = FontWeights.SemiBold,
			VerticalAlignment = VerticalAlignment.Center
		});
		if (showCloseButton)
		{
			Button button = new Button
			{
				Content = "✕",
				Width = 32.0,
				Height = 32.0,
				Padding = new Thickness(0.0),
				Background = Brushes.Transparent,
				BorderBrush = Brushes.Transparent,
				Foreground = new SolidColorBrush(Color.FromRgb(144, 164, 174)),
				Cursor = Cursors.Hand
			};
			button.Click += delegate
			{
				window.Close();
			};
			Grid.SetColumn(button, 1);
			grid2.Children.Add(button);
		}
		Grid.SetRow(grid2, 0);
		grid.Children.Add(grid2);
		Canvas viewport = new Canvas
		{
			ClipToBounds = true,
			Background = new SolidColorBrush(Color.FromArgb(128, 2, 8, 13)),
			CacheMode = new BitmapCache()
		};
		Grid.SetRow(viewport, 1);
		grid.Children.Add(viewport);
		TextBlock text = new TextBlock
		{
			Text = message,
			Foreground = new SolidColorBrush(horizontal ? color : Color.FromRgb(227, 242, 253)),
			FontFamily = new FontFamily(horizontal ? "Consolas" : "Segoe UI"),
			FontSize = fontSize,
			FontWeight = (horizontal ? FontWeights.Bold : FontWeights.Normal),
			TextWrapping = (horizontal ? TextWrapping.NoWrap : TextWrapping.Wrap),
			TextAlignment = ((!horizontal) ? TextAlignment.Center : TextAlignment.Left),
			LineHeight = (double)fontSize * 1.45,
			LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
			CacheMode = new BitmapCache(),
			SnapsToDevicePixels = false,
			UseLayoutRounding = false,
			Effect = (horizontal ? new DropShadowEffect
			{
				BlurRadius = 16.0,
				ShadowDepth = 0.0,
				Opacity = 0.9,
				Color = color
			} : null)
		};
		TextOptions.SetTextFormattingMode(text, TextFormattingMode.Ideal);
		TextOptions.SetTextRenderingMode(text, TextRenderingMode.Grayscale);
		viewport.Children.Add(text);
		border.Child = grid;
		window.Content = border;
		SmoothScroller scroller = null;
		DispatcherTimer closeTimer = null;
		window.Loaded += delegate
		{
			viewport.UpdateLayout();
			double width2 = (horizontal ? double.PositiveInfinity : Math.Max(120.0, viewport.ActualWidth - 80.0));
			if (!horizontal)
			{
				text.Width = width2;
			}
			text.Measure(new Size(width2, double.PositiveInfinity));
			Canvas.SetLeft(text, (!horizontal) ? 40 : 0);
			TranslateTransform translateTransform = new TranslateTransform();
			text.RenderTransform = translateTransform;
			scroller = new SmoothScroller(translateTransform, viewport.ActualWidth, viewport.ActualHeight, text.DesiredSize.Width, text.DesiredSize.Height, horizontal, speed, loop, loop ? null : new Action(window.Close));
			scroller.Start();
			DoubleAnimation animation = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(220.0));
			window.BeginAnimation(UIElement.OpacityProperty, animation);
			if (durationSeconds > 0)
			{
				closeTimer = new DispatcherTimer
				{
					Interval = TimeSpan.FromSeconds(durationSeconds)
				};
				closeTimer.Tick += delegate
				{
					closeTimer.Stop();
					window.Close();
				};
				closeTimer.Start();
			}
		};
		window.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Escape)
			{
				window.Close();
			}
		};
		window.Closed += delegate
		{
			closeTimer?.Stop();
			scroller?.Stop();
			onClosed();
		};
		return window;
	}

	private static Window BuildStoryWindow(string title, IReadOnlyList<string> storyLines, double intervalSeconds, int fontSize, bool loop, bool showCloseButton, int durationSeconds, Action onClosed)
	{
		Rect workArea = SystemParameters.WorkArea;
		Color color = Color.FromRgb(124, 217, 184);
		Window window = new Window
		{
			Width = Math.Min(920.0, workArea.Width * 0.76),
			Height = Math.Min(650.0, workArea.Height * 0.78),
			WindowStyle = WindowStyle.None,
			AllowsTransparency = true,
			Background = Brushes.Transparent,
			WindowStartupLocation = WindowStartupLocation.CenterScreen,
			Topmost = true,
			ResizeMode = ResizeMode.NoResize,
			ShowInTaskbar = false,
			Opacity = 0.0
		};
		Border border = new Border
		{
			Margin = new Thickness(18.0),
			CornerRadius = new CornerRadius(26.0),
			Background = new LinearGradientBrush(Color.FromRgb(8, 19, 24), Color.FromRgb(16, 40, 42), 90.0),
			BorderBrush = new SolidColorBrush(Color.FromArgb(204, color.R, color.G, color.B)),
			BorderThickness = new Thickness(1.5),
			Effect = new DropShadowEffect
			{
				BlurRadius = 34.0,
				ShadowDepth = 0.0,
				Opacity = 0.65,
				Color = color
			}
		};
		Grid grid = new Grid
		{
			Margin = new Thickness(32.0, 26.0, 32.0, 30.0)
		};
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = new GridLength(1.0, GridUnitType.Star)
		});
		grid.MouseLeftButtonDown += delegate(object _, MouseButtonEventArgs e)
		{
			if (e.ChangedButton == System.Windows.Input.MouseButton.Left)
			{
				window.DragMove();
			}
		};
		Grid grid2 = new Grid
		{
			Margin = new Thickness(2.0, 0.0, 2.0, 18.0)
		};
		grid2.ColumnDefinitions.Add(new ColumnDefinition());
		grid2.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid2.Children.Add(new TextBlock
		{
			Text = title,
			Foreground = new SolidColorBrush(Color.FromRgb(217, byte.MaxValue, 242)),
			FontSize = 20.0,
			FontWeight = FontWeights.SemiBold,
			VerticalAlignment = VerticalAlignment.Center
		});
		if (showCloseButton)
		{
			Button button = new Button
			{
				Content = "✕",
				Width = 34.0,
				Height = 34.0,
				Padding = new Thickness(0.0),
				Background = Brushes.Transparent,
				BorderBrush = Brushes.Transparent,
				Foreground = new SolidColorBrush(Color.FromRgb(156, 197, 184)),
				Cursor = Cursors.Hand
			};
			button.Click += delegate
			{
				window.Close();
			};
			Grid.SetColumn(button, 1);
			grid2.Children.Add(button);
		}
		Grid.SetRow(grid2, 0);
		grid.Children.Add(grid2);
		StackPanel storyPanel = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Top,
			Margin = new Thickness(20.0, 16.0, 20.0, 20.0)
		};
		ScrollViewer scroll = new ScrollViewer
		{
			Content = storyPanel,
			VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			Background = new SolidColorBrush(Color.FromArgb(114, 2, 11, 13)),
			Padding = new Thickness(18.0)
		};
		Grid.SetRow(scroll, 1);
		grid.Children.Add(scroll);
		border.Child = grid;
		window.Content = border;
		int lineIndex = 0;
		DispatcherTimer storyTimer = null;
		DispatcherTimer closeTimer = null;
		SmoothScrollAnimator scrollAnimator = new SmoothScrollAnimator(scroll);
		window.Loaded += delegate
		{
			window.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(260.0)));
			ShowNextLine();
			storyTimer = new DispatcherTimer
			{
				Interval = TimeSpan.FromSeconds(intervalSeconds)
			};
			storyTimer.Tick += delegate
			{
				ShowNextLine();
			};
			storyTimer.Start();
			if (durationSeconds > 0)
			{
				closeTimer = new DispatcherTimer
				{
					Interval = TimeSpan.FromSeconds(durationSeconds)
				};
				closeTimer.Tick += delegate
				{
					window.Close();
				};
				closeTimer.Start();
			}
		};
		window.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Escape)
			{
				window.Close();
			}
		};
		window.Closed += delegate
		{
			storyTimer?.Stop();
			closeTimer?.Stop();
			scrollAnimator.Stop();
			onClosed();
		};
		return window;
		void ShowNextLine()
		{
			if (lineIndex >= storyLines.Count)
			{
				if (!loop)
				{
					storyTimer?.Stop();
				}
				else
				{
					storyTimer?.Stop();
					DoubleAnimation doubleAnimation = new DoubleAnimation(storyPanel.Opacity, 0.0, TimeSpan.FromMilliseconds(520.0))
					{
						EasingFunction = new SineEase
						{
							EasingMode = EasingMode.EaseInOut
						}
					};
					doubleAnimation.Completed += delegate
					{
						storyPanel.BeginAnimation(UIElement.OpacityProperty, null);
						storyPanel.Opacity = 1.0;
						storyPanel.Children.Clear();
						scroll.ScrollToTop();
						lineIndex = 0;
						ShowNextLine();
						storyTimer?.Start();
					};
					storyPanel.BeginAnimation(UIElement.OpacityProperty, doubleAnimation);
				}
			}
			else
			{
				foreach (UIElement child in storyPanel.Children)
				{
					child.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.42, TimeSpan.FromMilliseconds(620.0))
					{
						EasingFunction = new SineEase
						{
							EasingMode = EasingMode.EaseInOut
						}
					});
				}
				TranslateTransform translateTransform = new TranslateTransform();
				TextBlock textBlock = new TextBlock
				{
					Text = storyLines[lineIndex++],
					Foreground = new SolidColorBrush(Color.FromRgb(236, byte.MaxValue, 248)),
					FontFamily = new FontFamily("Segoe UI"),
					FontSize = fontSize,
					FontWeight = FontWeights.Normal,
					TextWrapping = TextWrapping.Wrap,
					LineHeight = (double)fontSize * 1.42,
					LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
					Margin = new Thickness(0.0, 0.0, 0.0, 16.0),
					Opacity = 1.0,
					RenderTransform = translateTransform,
					CacheMode = new BitmapCache()
				};
				TextOptions.SetTextFormattingMode(textBlock, TextFormattingMode.Ideal);
				TextOptions.SetTextRenderingMode(textBlock, TextRenderingMode.Grayscale);
				storyPanel.Children.Add(textBlock);
				QuarticEase easingFunction = new QuarticEase
				{
					EasingMode = EasingMode.EaseOut
				};
				textBlock.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(900.0))
				{
					EasingFunction = easingFunction
				});
				translateTransform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(28.0, 0.0, TimeSpan.FromMilliseconds(900.0))
				{
					EasingFunction = easingFunction
				});
				scroll.Dispatcher.BeginInvoke(DispatcherPriority.Render, (Action)delegate
				{
					scroll.UpdateLayout();
					scrollAnimator.AnimateToEnd();
				});
			}
		}
	}

	private static string Param(WorkflowStep step, string key, string defaultValue)
	{
		if (!step.Parameters.TryGetValue(key, out object value))
		{
			return defaultValue;
		}
		return value?.ToString() ?? defaultValue;
	}

	private static List<StoryLineSetting> ParseStoryLines(string json)
	{
		try
		{
			return JsonSerializer.Deserialize<List<StoryLineSetting>>(json) ?? new List<StoryLineSetting>();
		}
		catch (JsonException)
		{
			return new List<StoryLineSetting>();
		}
	}
}
