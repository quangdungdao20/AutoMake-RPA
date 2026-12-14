using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Automation.Actions;

public class ShowPopupExecutor(IVariableService variables) : IStepExecutor
{
	private sealed class NodeField : FrameworkElement
	{
		private readonly double _w;

		private readonly double _h;

		private readonly double _linkDist;

		private readonly int _n;

		private readonly double[] _x;

		private readonly double[] _y;

		private readonly double[] _vx;

		private readonly double[] _vy;

		private readonly Brush _dotCore;

		private readonly Brush _dotHalo;

		private readonly Pen[] _linkPens;

		private readonly EventHandler _frame;

		private TimeSpan _last = TimeSpan.Zero;

		public NodeField(double w, double h, Color accent, int n = 46, double linkDist = 150.0)
		{
			_w = w;
			_h = h;
			_n = n;
			_linkDist = linkDist;
			base.Width = w;
			base.Height = h;
			base.IsHitTestVisible = false;
			Random random = new Random();
			_x = new double[n];
			_y = new double[n];
			_vx = new double[n];
			_vy = new double[n];
			for (int i = 0; i < n; i++)
			{
				_x[i] = random.NextDouble() * w;
				_y[i] = random.NextDouble() * h;
				double num = random.NextDouble() * Math.PI * 2.0;
				double num2 = 10.0 + random.NextDouble() * 16.0;
				_vx[i] = Math.Cos(num) * num2;
				_vy[i] = Math.Sin(num) * num2;
			}
			_dotHalo = new SolidColorBrush(Color.FromArgb(51, accent.R, accent.G, accent.B));
			_dotCore = new SolidColorBrush(Color.FromArgb(221, accent.R, accent.G, accent.B));
			_dotHalo.Freeze();
			_dotCore.Freeze();
			_linkPens = new Pen[81];
			for (int j = 0; j < _linkPens.Length; j++)
			{
				SolidColorBrush solidColorBrush = new SolidColorBrush(Color.FromArgb((byte)j, accent.R, accent.G, accent.B));
				solidColorBrush.Freeze();
				Pen pen = new Pen(solidColorBrush, 1.0);
				pen.Freeze();
				_linkPens[j] = pen;
			}
			_frame = OnFrame;
			CompositionTarget.Rendering += _frame;
		}

		public void Stop()
		{
			CompositionTarget.Rendering -= _frame;
		}

		private void OnFrame(object? sender, EventArgs e)
		{
			TimeSpan renderingTime = ((RenderingEventArgs)e).RenderingTime;
			double num = ((_last == TimeSpan.Zero) ? 0.016 : (renderingTime - _last).TotalSeconds);
			_last = renderingTime;
			if (num > 0.1)
			{
				num = 0.1;
			}
			for (int i = 0; i < _n; i++)
			{
				_x[i] += _vx[i] * num;
				_y[i] += _vy[i] * num;
				if (_x[i] < 0.0)
				{
					_x[i] = 0.0;
					_vx[i] = 0.0 - _vx[i];
				}
				else if (_x[i] > _w)
				{
					_x[i] = _w;
					_vx[i] = 0.0 - _vx[i];
				}
				if (_y[i] < 0.0)
				{
					_y[i] = 0.0;
					_vy[i] = 0.0 - _vy[i];
				}
				else if (_y[i] > _h)
				{
					_y[i] = _h;
					_vy[i] = 0.0 - _vy[i];
				}
			}
			InvalidateVisual();
		}

		protected override void OnRender(DrawingContext dc)
		{
			double num = _linkDist * _linkDist;
			for (int i = 0; i < _n; i++)
			{
				for (int j = i + 1; j < _n; j++)
				{
					double num2 = _x[i] - _x[j];
					double num3 = _y[i] - _y[j];
					double num4 = num2 * num2 + num3 * num3;
					if (!(num4 > num))
					{
						byte b = (byte)((1.0 - Math.Sqrt(num4) / _linkDist) * 80.0);
						dc.DrawLine(_linkPens[b], new Point(_x[i], _y[i]), new Point(_x[j], _y[j]));
					}
				}
			}
			for (int k = 0; k < _n; k++)
			{
				dc.DrawEllipse(_dotHalo, null, new Point(_x[k], _y[k]), 5.0, 5.0);
				dc.DrawEllipse(_dotCore, null, new Point(_x[k], _y[k]), 2.1, 2.1);
			}
		}
	}

	public StepType SupportedType => StepType.ShowPopup;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		string title = RepairMojibake(variables.Resolve(Param(step, "title", "Thông báo")));
		string message = RepairMojibake(variables.Resolve(Param(step, "message", "")));
		string contentType = Param(step, "contentType", "Auto");
		(string? title, List<string>? columns, List<List<string?>>? rows) tableData = variables.GetTableData();
		int.TryParse(Param(step, "durationSeconds", "0"), out var durationSecs);
		string theme = Param(step, "theme", "info");
		bool showCloseBtn = !Param(step, "showCloseButton", "true").Equals("false", StringComparison.OrdinalIgnoreCase);
		string scrollMode = Param(step, "scrollMode", "Static");
		bool scrollLoop = !Param(step, "scrollLoop", "true").Equals("false", StringComparison.OrdinalIgnoreCase);
		int result;
		int scrollSpeed = (int.TryParse(Param(step, "scrollSpeed", "60"), out result) ? Math.Clamp(result, 10, 500) : 60);
		string text = RepairMojibake(variables.Resolve(Param(step, "choices", "")));
		string resultVar = Param(step, "resultVariable", "popupResult");
		string[] choices = (string.IsNullOrWhiteSpace(text) ? Array.Empty<string>() : text.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
		if (durationSecs <= 0 && choices.Length == 0)
		{
			Application.Current.Dispatcher.InvokeAsync(delegate
			{
				BuildWindow(title, message, contentType, tableData, variables.Get<bool>("excelGeneratedColumnLabels"), 0, theme, showCloseBtn, scrollMode, scrollSpeed, scrollLoop, choices, resultVar, variables, delegate
				{
				}).Show();
			});
			return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
		}
		TaskCompletionSource<bool> tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
		await Application.Current.Dispatcher.InvokeAsync(delegate
		{
			BuildWindow(title, message, contentType, tableData, variables.Get<bool>("excelGeneratedColumnLabels"), durationSecs, theme, showCloseBtn, scrollMode, scrollSpeed, scrollLoop, choices, resultVar, variables, delegate
			{
				tcs.TrySetResult(result: true);
			}).Show();
		});
		using (ct.Register(delegate
		{
			tcs.TrySetCanceled();
		}))
		{
			_ = 1;
			try
			{
				await tcs.Task;
			}
			catch (OperationCanceledException)
			{
			}
			return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
		}
	}

	private static (Color Accent, string Glyph) GetTheme(string name)
	{
		return name.Trim().ToLowerInvariant() switch
		{
			"success" => (Accent: Rgb(76, 217, 100), Glyph: "✓"), 
			"warning" => (Accent: Rgb(byte.MaxValue, 193, 7), Glyph: "!"), 
			"error" => (Accent: Rgb(byte.MaxValue, 82, 82), Glyph: "✕"), 
			"dark" => (Accent: Rgb(138, 155, 176), Glyph: "i"), 
			"cyber" => (Accent: Rgb(0, 229, byte.MaxValue), Glyph: "◆"), 
			_ => (Accent: Rgb(66, 165, 245), Glyph: "i"), 
		};
	}

	private static Window BuildWindow(string title, string message, string contentType, (string? Title, List<string>? Columns, List<List<string?>>? Rows) tableData, bool hideGeneratedHeaders, int durationSecs, string themeName, bool showCloseBtn, string scrollMode, int scrollSpeed, bool scrollLoop, string[] choices, string resultVar, IVariableService variables, Action onClosed)
	{
		(Color Accent, string Glyph) theme = GetTheme(themeName);
		Color item = theme.Accent;
		string item2 = theme.Glyph;
		bool flag = choices.Length != 0;
		double width = SystemParameters.WorkArea.Width;
		double height = SystemParameters.WorkArea.Height;
		double num = Math.Min(940.0, width * 0.66);
		double num2 = Math.Min(560.0, height * 0.66);
		Window win = new Window
		{
			Width = num,
			Height = num2,
			WindowStyle = WindowStyle.None,
			AllowsTransparency = true,
			Background = Brushes.Transparent,
			WindowStartupLocation = WindowStartupLocation.CenterScreen,
			Topmost = true,
			ResizeMode = ResizeMode.NoResize,
			ShowInTaskbar = false,
			Opacity = 0.0
		};
		RadialGradientBrush radialGradientBrush = new RadialGradientBrush
		{
			GradientOrigin = new Point(0.5, 0.42),
			Center = new Point(0.5, 0.42),
			RadiusX = 0.85,
			RadiusY = 0.9
		};
		radialGradientBrush.GradientStops.Add(new GradientStop(Rgb(14, 31, 51), 0.0));
		radialGradientBrush.GradientStops.Add(new GradientStop(Rgb(9, 20, 34), 0.6));
		radialGradientBrush.GradientStops.Add(new GradientStop(Rgb(5, 12, 22), 1.0));
		ScaleTransform scale = new ScaleTransform(0.95, 0.95);
		Border border = new Border
		{
			Margin = new Thickness(20.0),
			CornerRadius = new CornerRadius(18.0),
			Background = radialGradientBrush,
			BorderBrush = Scb(WithAlpha(item, 136)),
			BorderThickness = new Thickness(1.4),
			RenderTransformOrigin = new Point(0.5, 0.5),
			RenderTransform = scale,
			Effect = new DropShadowEffect
			{
				BlurRadius = 40.0,
				ShadowDepth = 0.0,
				Opacity = 0.7,
				Color = Rgb(0, 0, 0)
			}
		};
		Grid grid = new Grid();
		double num3 = num - 40.0;
		double num4 = num2 - 40.0;
		grid.Clip = new RectangleGeometry(new Rect(0.0, 0.0, num3, num4), 17.0, 17.0);
		NodeField nodeField = new NodeField(num3, num4, item);
		grid.Children.Add(nodeField);
		Border border2 = new Border();
		RadialGradientBrush radialGradientBrush2 = new RadialGradientBrush
		{
			RadiusX = 0.7,
			RadiusY = 0.7,
			Center = new Point(0.5, 0.5),
			GradientOrigin = new Point(0.5, 0.5)
		};
		radialGradientBrush2.GradientStops.Add(new GradientStop(Color.FromArgb(85, 5, 12, 22), 0.0));
		radialGradientBrush2.GradientStops.Add(new GradientStop(Color.FromArgb(0, 5, 12, 22), 1.0));
		border2.Background = radialGradientBrush2;
		border2.IsHitTestVisible = false;
		grid.Children.Add(border2);
		Grid grid2 = new Grid
		{
			Margin = new Thickness(36.0, 28.0, 36.0, 28.0)
		};
		grid2.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		grid2.RowDefinitions.Add(new RowDefinition
		{
			Height = new GridLength(1.0, GridUnitType.Star)
		});
		grid2.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		grid2.Background = Brushes.Transparent;
		grid2.MouseLeftButtonDown += delegate(object _, MouseButtonEventArgs e)
		{
			if (e.ChangedButton == System.Windows.Input.MouseButton.Left)
			{
				win.DragMove();
			}
		};
		if (showCloseBtn)
		{
			TextBlock closeText = new TextBlock
			{
				Text = "✕",
				FontSize = 15.0,
				Foreground = Scb(Rgb(144, 164, 180)),
				FontFamily = new FontFamily("Segoe UI"),
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			};
			SolidColorBrush closeBg = new SolidColorBrush(WithAlpha(Rgb(byte.MaxValue, byte.MaxValue, byte.MaxValue), 20));
			Border border3 = new Border
			{
				Width = 34.0,
				Height = 34.0,
				CornerRadius = new CornerRadius(17.0),
				Background = closeBg,
				Child = closeText,
				Cursor = Cursors.Hand,
				HorizontalAlignment = HorizontalAlignment.Right,
				VerticalAlignment = VerticalAlignment.Top
			};
			border3.MouseEnter += delegate
			{
				closeBg.Color = WithAlpha(Rgb(byte.MaxValue, 82, 82), 68);
				closeText.Foreground = Scb(Rgb(byte.MaxValue, 138, 138));
			};
			border3.MouseLeave += delegate
			{
				closeBg.Color = WithAlpha(Rgb(byte.MaxValue, byte.MaxValue, byte.MaxValue), 20);
				closeText.Foreground = Scb(Rgb(144, 164, 180));
			};
			border3.MouseLeftButtonDown += delegate(object _, MouseButtonEventArgs e)
			{
				e.Handled = true;
				win.Close();
			};
			Grid.SetRow(border3, 0);
			grid2.Children.Add(border3);
		}
		StackPanel stackPanel = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center,
			HorizontalAlignment = HorizontalAlignment.Center
		};
		Grid.SetRow(stackPanel, 1);
		TextBlock child = new TextBlock
		{
			Text = item2,
			Foreground = Scb(item),
			FontSize = 30.0,
			FontWeight = FontWeights.Bold,
			FontFamily = new FontFamily("Segoe UI"),
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		};
		Border element = new Border
		{
			Width = 68.0,
			Height = 68.0,
			CornerRadius = new CornerRadius(34.0),
			Background = Scb(WithAlpha(item, 31)),
			BorderBrush = Scb(WithAlpha(item, 119)),
			BorderThickness = new Thickness(1.4),
			HorizontalAlignment = HorizontalAlignment.Center,
			Margin = new Thickness(0.0, 0.0, 0.0, 18.0),
			Child = child,
			Effect = new DropShadowEffect
			{
				BlurRadius = 26.0,
				ShadowDepth = 0.0,
				Opacity = 0.8,
				Color = item
			}
		};
		stackPanel.Children.Add(element);
		FrameworkElement frameworkElement = BuildContentPanel(contentType, message, tableData, hideGeneratedHeaders, scrollMode, scrollSpeed, scrollLoop, item, num, num2);
		stackPanel.Children.Add(new TextBlock
		{
			Text = title,
			Foreground = Scb(Rgb(242, 246, 252)),
			FontSize = 24.0,
			FontWeight = FontWeights.Bold,
			FontFamily = new FontFamily("Segoe UI"),
			TextAlignment = TextAlignment.Center,
			TextWrapping = TextWrapping.Wrap,
			MaxWidth = num * 0.78,
			HorizontalAlignment = HorizontalAlignment.Center,
			Margin = new Thickness(0.0, 0.0, 0.0, (frameworkElement != null) ? 14 : 0),
			Effect = new DropShadowEffect
			{
				BlurRadius = 14.0,
				ShadowDepth = 0.0,
				Opacity = 0.5,
				Color = item
			}
		});
		if (frameworkElement != null)
		{
			stackPanel.Children.Add(frameworkElement);
		}
		if (flag)
		{
			WrapPanel wrapPanel = new WrapPanel
			{
				HorizontalAlignment = HorizontalAlignment.Center,
				Margin = new Thickness(0.0, 24.0, 0.0, 0.0)
			};
			for (int num5 = 0; num5 < choices.Length; num5++)
			{
				string label = RepairMojibake(choices[num5]);
				wrapPanel.Children.Add(MakeChoiceButton(label, num5 == 0, item, delegate
				{
					variables.Set(resultVar, label);
					win.Close();
				}));
			}
			stackPanel.Children.Add(wrapPanel);
		}
		grid2.Children.Add(stackPanel);
		if (!flag && durationSecs > 0)
		{
			TextBlock countdown = new TextBlock
			{
				Text = $"Tự đóng sau {durationSecs}s",
				Foreground = Scb(Rgb(96, 125, 139)),
				FontSize = 12.0,
				FontFamily = new FontFamily("Segoe UI"),
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Bottom
			};
			Grid.SetRow(countdown, 2);
			grid2.Children.Add(countdown);
			win.Loaded += delegate
			{
				int remaining = durationSecs;
				DispatcherTimer timer = new DispatcherTimer
				{
					Interval = TimeSpan.FromSeconds(1.0)
				};
				timer.Tick += delegate
				{
					remaining--;
					countdown.Text = ((remaining > 0) ? $"Tự đóng sau {remaining}s" : "Đang đóng…");
					if (remaining <= 0)
					{
						timer.Stop();
						win.Close();
					}
				};
				timer.Start();
			};
		}
		grid.Children.Add(grid2);
		border.Child = grid;
		win.Content = border;
		win.Loaded += delegate
		{
			CubicEase easingFunction = new CubicEase
			{
				EasingMode = EasingMode.EaseOut
			};
			Duration duration = new Duration(TimeSpan.FromSeconds(0.22));
			win.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, duration)
			{
				EasingFunction = easingFunction
			});
			scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.95, 1.0, duration)
			{
				EasingFunction = easingFunction
			});
			scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.95, 1.0, duration)
			{
				EasingFunction = easingFunction
			});
		};
		win.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Escape)
			{
				win.Close();
			}
		};
		win.Closed += delegate
		{
			nodeField.Stop();
			onClosed();
		};
		return win;
	}

	private static FrameworkElement? BuildContentPanel(string contentType, string message, (string? Title, List<string>? Columns, List<List<string?>>? Rows) tableData, bool hideGeneratedHeaders, string scrollMode, int scrollSpeed, bool scrollLoop, Color accent, double windowWidth, double windowHeight)
	{
		string text = ResolveContentType(contentType, message, tableData);
		if (!(text == "Table"))
		{
			if (text == "Image")
			{
				return BuildImagePanel(message, accent, windowWidth, windowHeight);
			}
			if (string.IsNullOrWhiteSpace(message))
			{
				return null;
			}
			return BuildMessagePanel(message, scrollMode, scrollSpeed, scrollLoop, accent, windowWidth, windowHeight, TextAlignment.Left);
		}
		return BuildTablePanel(message, tableData, hideGeneratedHeaders, accent, windowWidth, windowHeight);
	}

	private static string ResolveContentType(string contentType, string message, (string? Title, List<string>? Columns, List<List<string?>>? Rows) tableData)
	{
		if (contentType.Equals("Text", StringComparison.OrdinalIgnoreCase))
		{
			return "Text";
		}
		if (contentType.Equals("Table", StringComparison.OrdinalIgnoreCase))
		{
			return "Table";
		}
		if (contentType.Equals("Image", StringComparison.OrdinalIgnoreCase))
		{
			return "Image";
		}
		if (IsImagePath(message))
		{
			return "Image";
		}
		List<string>? item = tableData.Columns;
		if (item != null && item.Count > 0)
		{
			List<List<string?>>? item2 = tableData.Rows;
			if (item2 != null && item2.Count > 0 && (string.IsNullOrWhiteSpace(message) || message.Contains('\t')))
			{
				return "Table";
			}
		}
		return "Text";
	}

	private static bool IsImagePath(string value)
	{
		string path = value.Trim().Trim('"');
		if (!File.Exists(path))
		{
			return false;
		}
		switch (Path.GetExtension(path).ToLowerInvariant())
		{
		case ".png":
		case ".jpg":
		case ".jpeg":
		case ".bmp":
		case ".gif":
			return true;
		default:
			return false;
		}
	}

	private static Border BuildTablePanel(string message, (string? Title, List<string>? Columns, List<List<string?>>? Rows) tableData, bool hideGeneratedHeaders, Color accent, double windowWidth, double windowHeight)
	{
		DataTable dataTable = BuildDataTable(message, tableData);
		DataGrid dataGrid = new DataGrid
		{
			AutoGenerateColumns = true,
			IsReadOnly = true,
			CanUserAddRows = false,
			CanUserDeleteRows = false,
			CanUserReorderColumns = true,
			HeadersVisibility = ((!hideGeneratedHeaders) ? DataGridHeadersVisibility.Column : DataGridHeadersVisibility.None),
			GridLinesVisibility = DataGridGridLinesVisibility.All,
			SelectionMode = DataGridSelectionMode.Single,
			Background = Scb(Rgb(247, 250, 252)),
			Foreground = Scb(Rgb(18, 26, 36)),
			FontFamily = new FontFamily("Segoe UI"),
			FontSize = 14.0,
			MaxWidth = windowWidth * 0.86,
			MaxHeight = windowHeight * 0.52,
			ItemsSource = dataTable.DefaultView
		};
		Style cellStyle = new Style(typeof(TextBlock));
		cellStyle.Setters.Add(new Setter(TextBlock.TextWrappingProperty, TextWrapping.Wrap));
		cellStyle.Setters.Add(new Setter(TextBlock.TextAlignmentProperty, TextAlignment.Left));
		Style headerStyle = new Style(typeof(DataGridColumnHeader));
		headerStyle.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Left));
		headerStyle.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty, VerticalAlignment.Center));
		headerStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(6.0, 4.0, 6.0, 4.0)));
		dataGrid.ColumnHeaderStyle = headerStyle;
		dataGrid.AutoGeneratingColumn += delegate(object? _, DataGridAutoGeneratingColumnEventArgs args)
		{
			if (args.Column is DataGridTextColumn dataGridTextColumn)
			{
				dataGridTextColumn.ElementStyle = cellStyle;
				dataGridTextColumn.HeaderStyle = headerStyle;
			}
		};
		return new Border
		{
			Background = Scb(Rgb(247, 250, 252)),
			BorderBrush = Scb(WithAlpha(accent, 170)),
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(10.0),
			Padding = new Thickness(6.0),
			MaxWidth = windowWidth * 0.88,
			MaxHeight = windowHeight * 0.56,
			Child = dataGrid
		};
	}

	private static DataTable BuildDataTable(string message, (string? Title, List<string>? Columns, List<List<string?>>? Rows) tableData)
	{
		List<string> list = tableData.Columns?.Select(RepairMojibake).ToList() ?? new List<string>();
		List<List<string>> list2 = tableData.Rows?.Select((List<string> row) => row.Select((string value) => (value != null) ? RepairMojibake(value) : null).ToList()).ToList() ?? new List<List<string>>();
		if (list.Count == 0 || list2.Count == 0)
		{
			List<List<string>> list3 = (from line in message.Split(new char[2] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
				select (from value in line.Split('\t')
					select (value)).ToList()).ToList();
			if (list3.Count > 0)
			{
				list = ((list3.Count > 1) ? list3[0].Select((string value) => value ?? string.Empty).ToList() : (from index in Enumerable.Range(1, list3[0].Count)
					select $"Column {index}").ToList());
				list2 = ((list3.Count > 1) ? list3.Skip(1).ToList() : list3);
			}
		}
		int num = Math.Max(1, Math.Max(list.Count, list2.Select((List<string> row) => row.Count).DefaultIfEmpty(0).Max()));
		DataTable dataTable = new DataTable();
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		for (int num2 = 0; num2 < num; num2++)
		{
			string text = ((num2 < list.Count && !string.IsNullOrWhiteSpace(list[num2])) ? list[num2].Trim() : $"Column {num2 + 1}");
			string text2 = text;
			int num3 = 2;
			while (!hashSet.Add(text2))
			{
				text2 = $"{text} ({num3++})";
			}
			dataTable.Columns.Add(text2, typeof(string));
		}
		foreach (List<string> item in list2)
		{
			DataRow dataRow = dataTable.NewRow();
			for (int num4 = 0; num4 < Math.Min(num, item.Count); num4++)
			{
				dataRow[num4] = item[num4] ?? string.Empty;
			}
			dataTable.Rows.Add(dataRow);
		}
		return dataTable;
	}

	private static Border BuildImagePanel(string pathValue, Color accent, double windowWidth, double windowHeight)
	{
		string text = pathValue.Trim().Trim('"');
		if (!File.Exists(text))
		{
			return BuildMessagePanel("Image file not found: " + text, "Static", 60, scrollLoop: false, accent, windowWidth, windowHeight);
		}
		try
		{
			BitmapImage bitmapImage = new BitmapImage();
			bitmapImage.BeginInit();
			bitmapImage.UriSource = new Uri(Path.GetFullPath(text), UriKind.Absolute);
			bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
			bitmapImage.EndInit();
			bitmapImage.Freeze();
			Image child = new Image
			{
				Source = bitmapImage,
				Stretch = Stretch.Uniform,
				MaxWidth = windowWidth * 0.84,
				MaxHeight = windowHeight * 0.52,
				SnapsToDevicePixels = true
			};
			return new Border
			{
				Background = Brushes.Transparent,
				BorderThickness = new Thickness(0.0),
				Padding = new Thickness(0.0),
				MaxWidth = windowWidth * 0.88,
				MaxHeight = windowHeight * 0.56,
				Child = child
			};
		}
		catch (Exception ex)
		{
			return BuildMessagePanel("Unable to load image: " + ex.Message, "Static", 60, scrollLoop: false, accent, windowWidth, windowHeight);
		}
	}

	private static string RepairMojibake(string value)
	{
		if (string.IsNullOrEmpty(value))
		{
			return value;
		}
		try
		{
			Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
			Encoding encoding = Encoding.GetEncoding(1252);
			UTF8Encoding uTF8Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
			for (int i = 0; i < 5; i++)
			{
				if (!LooksLikeMojibake(value))
				{
					break;
				}
				string text = uTF8Encoding.GetString(encoding.GetBytes(value));
				if (!(text == value) && !text.Contains('\ufffd'))
				{
					value = text;
					continue;
				}
				break;
			}
		}
		catch
		{
		}
		return value;
	}

	private static bool LooksLikeMojibake(string value)
	{
		if (!value.Contains('Ã') && !value.Contains('Â') && !value.Contains('â') && !value.Contains('Ä') && !value.Contains('Æ') && !value.Contains('Ð') && !value.Contains('ƒ'))
		{
			return value.Contains('\ufffd');
		}
		return true;
	}

	private static Border BuildMessagePanel(string message, string scrollMode, int scrollSpeed, bool scrollLoop, Color accent, double windowWidth, double windowHeight, TextAlignment textAlignment = TextAlignment.Center)
	{
		Border border = new Border
		{
			Background = Scb(WithAlpha(Rgb(10, 22, 38), 176)),
			BorderBrush = Scb(WithAlpha(Rgb(byte.MaxValue, byte.MaxValue, byte.MaxValue), 20)),
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(12.0),
			MaxWidth = windowWidth * 0.78,
			HorizontalAlignment = HorizontalAlignment.Center
		};
		if (scrollMode.Equals("Static", StringComparison.OrdinalIgnoreCase))
		{
			border.Padding = new Thickness(24.0, 16.0, 24.0, 16.0);
			border.Child = new TextBlock
			{
				Text = message,
				Foreground = Scb(Rgb(200, 214, 226)),
				FontSize = 18.0,
				FontFamily = new FontFamily("Segoe UI"),
				TextAlignment = textAlignment,
				TextWrapping = TextWrapping.Wrap,
				LineHeight = 27.0,
				LineStackingStrategy = LineStackingStrategy.BlockLineHeight
			};
			return border;
		}
		bool horizontal = scrollMode.Equals("HorizontalLed", StringComparison.OrdinalIgnoreCase);
		double viewportWidth = windowWidth * 0.72;
		double viewportHeight = (horizontal ? 76.0 : Math.Min(230.0, windowHeight * 0.4));
		Canvas canvas = new Canvas
		{
			Width = viewportWidth,
			Height = viewportHeight,
			ClipToBounds = true
		};
		TextBlock text = new TextBlock
		{
			Text = message,
			Foreground = (horizontal ? Scb(accent) : Scb(Rgb(200, 214, 226))),
			FontSize = (horizontal ? 24 : 18),
			FontWeight = (horizontal ? FontWeights.SemiBold : FontWeights.Normal),
			FontFamily = new FontFamily(horizontal ? "Consolas" : "Segoe UI"),
			TextWrapping = (horizontal ? TextWrapping.NoWrap : TextWrapping.Wrap),
			TextAlignment = ((!horizontal) ? textAlignment : TextAlignment.Left),
			LineHeight = 27.0,
			LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
			Width = (horizontal ? double.NaN : (viewportWidth - 48.0)),
			Effect = (horizontal ? new DropShadowEffect
			{
				BlurRadius = 12.0,
				ShadowDepth = 0.0,
				Opacity = 0.8,
				Color = accent
			} : null),
			CacheMode = new BitmapCache(),
			SnapsToDevicePixels = false,
			UseLayoutRounding = false
		};
		TextOptions.SetTextFormattingMode(text, TextFormattingMode.Ideal);
		TextOptions.SetTextRenderingMode(text, TextRenderingMode.Grayscale);
		TranslateTransform translate = new TranslateTransform();
		text.RenderTransform = translate;
		Canvas.SetLeft(text, (!horizontal) ? 24 : 0);
		canvas.Children.Add(text);
		border.Padding = new Thickness(0.0);
		border.Child = canvas;
		text.Loaded += delegate
		{
			text.Measure(new Size(horizontal ? double.PositiveInfinity : (viewportWidth - 48.0), double.PositiveInfinity));
			DoubleAnimation doubleAnimation = (horizontal ? new DoubleAnimation(viewportWidth, 0.0 - text.DesiredSize.Width, TimeSpan.FromSeconds((viewportWidth + text.DesiredSize.Width) / (double)scrollSpeed)) : new DoubleAnimation(viewportHeight, 0.0 - text.DesiredSize.Height, TimeSpan.FromSeconds((viewportHeight + text.DesiredSize.Height) / (double)scrollSpeed)));
			doubleAnimation.RepeatBehavior = (scrollLoop ? RepeatBehavior.Forever : new RepeatBehavior(1.0));
			if (horizontal)
			{
				Canvas.SetTop(text, Math.Max(0.0, (viewportHeight - text.DesiredSize.Height) / 2.0));
				translate.BeginAnimation(TranslateTransform.XProperty, doubleAnimation);
			}
			else
			{
				translate.BeginAnimation(TranslateTransform.YProperty, doubleAnimation);
			}
		};
		return border;
	}

	private static Border MakeChoiceButton(string label, bool primary, Color accent, Action onClick)
	{
		Color c = (primary ? Rgb(6, 16, 26) : Rgb(221, 230, 238));
		Color bgColor = (primary ? accent : WithAlpha(Rgb(byte.MaxValue, byte.MaxValue, byte.MaxValue), 16));
		SolidColorBrush bg = new SolidColorBrush(bgColor);
		Border border = new Border
		{
			CornerRadius = new CornerRadius(10.0),
			Background = bg,
			BorderBrush = Scb(primary ? accent : WithAlpha(accent, 102)),
			BorderThickness = new Thickness(1.2),
			Padding = new Thickness(26.0, 11.0, 26.0, 11.0),
			Margin = new Thickness(7.0, 7.0, 7.0, 0.0),
			Cursor = Cursors.Hand,
			Child = new TextBlock
			{
				Text = label,
				Foreground = Scb(c),
				FontSize = 14.0,
				FontWeight = FontWeights.SemiBold,
				FontFamily = new FontFamily("Segoe UI"),
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			}
		};
		if (primary)
		{
			border.Effect = new DropShadowEffect
			{
				BlurRadius = 16.0,
				ShadowDepth = 0.0,
				Opacity = 0.6,
				Color = accent
			};
		}
		border.MouseEnter += delegate
		{
			bg.Color = (primary ? Lighten(accent) : WithAlpha(accent, 51));
		};
		border.MouseLeave += delegate
		{
			bg.Color = bgColor;
		};
		border.MouseLeftButtonDown += delegate(object _, MouseButtonEventArgs e)
		{
			e.Handled = true;
			onClick();
		};
		return border;
	}

	private static string Param(WorkflowStep step, string key, string def)
	{
		if (!step.Parameters.TryGetValue(key, out object value))
		{
			return def;
		}
		return value?.ToString() ?? def;
	}

	private static Color Rgb(byte r, byte g, byte b)
	{
		return Color.FromRgb(r, g, b);
	}

	private static SolidColorBrush Scb(Color c)
	{
		return new SolidColorBrush(c);
	}

	private static Color WithAlpha(Color c, byte a)
	{
		return Color.FromArgb(a, c.R, c.G, c.B);
	}

	private static Color Lighten(Color c)
	{
		return Color.FromRgb((byte)Math.Min(255, c.R + 26), (byte)Math.Min(255, c.G + 26), (byte)Math.Min(255, c.B + 26));
	}
}
