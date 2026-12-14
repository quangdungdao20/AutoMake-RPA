using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using AutoMake.Abstractions.Models;
using AutoMake.Automation.Actions;
using AutoMake.Automation.Helpers;
using AutoMake.App.Infrastructure;

namespace AutoMake.App.Views;

public sealed class RegionPreviewWindow : Window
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

	private readonly MultiDataItem _item;

	public RegionPreviewWindow(MultiDataItem item, Window? owner = null)
	{
		_item = item;
		if (owner != null)
		{
			base.Owner = owner;
		}
		base.Title = $"\ud83d\udc41 Region Preview - {item.Name} ({item.Width}x{item.Height})";
		base.Width = 940.0;
		base.Height = 650.0;
		base.MinWidth = 650.0;
		base.MinHeight = 450.0;
		base.WindowStartupLocation = WindowStartupLocation.CenterScreen;
		base.ResizeMode = ResizeMode.CanResizeWithGrip;
		base.Background = Brush("#EEF2F6");
		base.Foreground = Brush("#0F172A");
		try
		{
			base.Resources.MergedDictionaries.Add(new ResourceDictionary
			{
				Source = new Uri("pack://application:,,,/AutoMake.App;component/Themes/Colors.xaml", UriKind.RelativeOrAbsolute)
			});
		}
		catch
		{
		}
		base.Resources["PendingBrush"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(158, 158, 158));
		base.Resources["RunningBrush"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(33, 150, 243));
		base.Resources["CompletedBrush"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(76, 175, 80));
		base.Resources["FailedBrush"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(244, 67, 54));
		base.Resources["PausedBrush"] = new SolidColorBrush(System.Windows.Media.Color.FromRgb(byte.MaxValue, 152, 0));
		InitializeUI();
	}

	private void InitializeUI()
	{
		Grid grid = new Grid
		{
			Margin = new Thickness(18.0)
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
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 14.0),
			LastChildFill = false
		};
		StackPanel stackPanel = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center
		};
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		stackPanel2.Children.Add(new TextBlock
		{
			Text = "\ud83d\udc41 Region Preview:",
			FontSize = 16.0,
			FontWeight = FontWeights.Bold,
			Foreground = Brush("#1D4ED8"),
			Margin = new Thickness(0.0, 0.0, 8.0, 0.0)
		});
		stackPanel2.Children.Add(new TextBlock
		{
			Text = _item.Name,
			FontSize = 16.0,
			FontWeight = FontWeights.Bold,
			Foreground = Brush("#6D28D9")
		});
		stackPanel.Children.Add(stackPanel2);
		stackPanel.Children.Add(new TextBlock
		{
			Text = $"Coordinates: X={_item.X}, Y={_item.Y}  |  Dimensions: {_item.Width} × {_item.Height} px  |  Output: {_item.OutputVariable}",
			FontSize = 11.5,
			Foreground = Brush("#475569"),
			Margin = new Thickness(0.0, 3.0, 0.0, 0.0)
		});
		DockPanel.SetDock(stackPanel, Dock.Left);
		dockPanel.Children.Add(stackPanel);
		grid.Children.Add(dockPanel);
		Bitmap bmp = null;
		byte[] array = null;
		if (!string.IsNullOrEmpty(_item.ImageData))
		{
			try
			{
				array = Convert.FromBase64String(_item.ImageData);
				using MemoryStream stream = new MemoryStream(array);
				using Bitmap bitmap = new Bitmap(stream);
				bmp = new Bitmap(bitmap.Width, bitmap.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
				using Graphics graphics = Graphics.FromImage(bmp);
				graphics.DrawImage(bitmap, 0, 0, bitmap.Width, bitmap.Height);
			}
			catch
			{
			}
		}
		if (bmp == null && _item.Width > 2 && _item.Height > 2)
		{
			try
			{
				using Bitmap bitmap2 = ScreenCapture.CaptureRegion(_item.X, _item.Y, _item.Width, _item.Height);
				if (bitmap2 != null)
				{
					bmp = new Bitmap(bitmap2.Width, bitmap2.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
					using Graphics graphics2 = Graphics.FromImage(bmp);
					graphics2.DrawImage(bitmap2, 0, 0, bitmap2.Width, bitmap2.Height);
					using MemoryStream memoryStream = new MemoryStream();
					bmp.Save(memoryStream, ImageFormat.Png);
					array = memoryStream.ToArray();
				}
			}
			catch
			{
			}
		}
		bool flag = _item.ConvertImage;
		bool flag2 = _item.ConvertText;
		bool flag3 = _item.ConvertDataTable;
		if (!flag && !flag2 && !flag3)
		{
			flag = true;
			flag2 = true;
			flag3 = true;
		}
		TabControl tabControl = new TabControl
		{
			Background = Brush("#FFFFFF"),
			BorderBrush = Brush("#CBD5E1"),
			BorderThickness = new Thickness(1.0),
			Margin = new Thickness(0.0, 0.0, 0.0, 14.0)
		};
		Grid.SetRow(tabControl, 1);
		Style style = new Style(typeof(TabItem));
		style.Setters.Add(new Setter(Control.BackgroundProperty, Brush("#E2E8F0")));
		style.Setters.Add(new Setter(Control.ForegroundProperty, Brush("#334155")));
		style.Setters.Add(new Setter(Control.FontSizeProperty, 12.0));
		style.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.Bold));
		style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(14.0, 8.0, 14.0, 8.0)));
		style.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(0.0, 0.0, 4.0, 0.0)));
		style.Setters.Add(new Setter(Control.BorderBrushProperty, Brush("#CBD5E1")));
		style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1.0, 1.0, 1.0, 0.0)));
		style.Setters.Add(new Setter(FrameworkElement.CursorProperty, Cursors.Hand));
		Trigger trigger = new Trigger
		{
			Property = TabItem.IsSelectedProperty,
			Value = true
		};
		trigger.Setters.Add(new Setter(Control.BackgroundProperty, Brush("#FFFFFF")));
		trigger.Setters.Add(new Setter(Control.ForegroundProperty, Brush("#1D4ED8")));
		trigger.Setters.Add(new Setter(Control.BorderBrushProperty, Brush("#1D4ED8")));
		style.Triggers.Add(trigger);
		tabControl.ItemContainerStyle = style;
		TabItem tabItem = null;
		TabItem tabItem2 = null;
		TabItem tabItem3 = null;
		TextBox textBox = null;
		TextBlock textStatus = null;
		DataGrid dataGrid = null;
		TextBlock tableStatus = null;
		string tsvResult = "";
		if (flag)
		{
			tabItem = CreateImageTab(array);
			tabControl.Items.Add(tabItem);
		}
		if (flag2)
		{
			tabItem2 = CreateTextTab(out textBox, out textStatus);
			tabControl.Items.Add(tabItem2);
		}
		if (flag3)
		{
			tabItem3 = CreateTableTab(out dataGrid, out tableStatus);
			tabControl.Items.Add(tabItem3);
		}
		if (flag3 && tabItem3 != null)
		{
			tabControl.SelectedItem = tabItem3;
		}
		else if (flag2 && tabItem2 != null)
		{
			tabControl.SelectedItem = tabItem2;
		}
		else if (tabItem != null)
		{
			tabControl.SelectedItem = tabItem;
		}
		grid.Children.Add(tabControl);
		bool flag4 = !string.IsNullOrWhiteSpace(_item.ValuePreview) && _item.ValuePreview.Contains('\t') && _item.ValuePreview.Contains('\n');
		if (flag4 && dataGrid != null && tableStatus != null)
		{
			(DataTable Table, string Tsv) tuple = BuildDataTableFromTsv(_item.ValuePreview);
			DataTable item = tuple.Table;
			string item2 = tuple.Tsv;
			tsvResult = item2;
			if (item.Rows.Count > 0)
			{
				PopulateDataGrid(dataGrid, item);
				tableStatus.Text = $"Table Data: {item.Rows.Count} row(s), {item.Columns.Count} column(s)";
			}
			if (textBox != null && textStatus != null)
			{
				textBox.Text = _item.ValuePreview;
				textStatus.Text = $"Characters: {_item.ValuePreview.Length}  |  Lines: {textBox.LineCount}";
			}
		}
		else
		{
			if (tableStatus != null)
			{
				tableStatus.Text = "⏳ Extracting table from image...";
			}
			if (textStatus != null)
			{
				textStatus.Text = "⏳ Processing OCR...";
			}
		}
		DockPanel dockPanel2 = new DockPanel
		{
			LastChildFill = false
		};
		Grid.SetRow(dockPanel2, 2);
		Button button = new Button
		{
			Content = "Close",
			Width = 90.0,
			Height = 32.0,
			FontSize = 12.0,
			FontWeight = FontWeights.SemiBold,
			Background = Brush("#E2E8F0"),
			Foreground = Brush("#1E293B"),
			BorderBrush = Brush("#CBD5E1"),
			BorderThickness = new Thickness(1.0),
			Cursor = Cursors.Hand,
			IsCancel = true
		};
		button.Click += delegate
		{
			Close();
		};
		DockPanel.SetDock(button, Dock.Right);
		dockPanel2.Children.Add(button);
		if (bmp != null)
		{
			Button rescanBtn = new Button
			{
				Content = "\ud83d\udd04 Re-extract with OCR",
				Height = 32.0,
				Padding = new Thickness(14.0, 2.0, 14.0, 2.0),
				Margin = new Thickness(0.0, 0.0, 10.0, 0.0),
				FontSize = 11.0,
				FontWeight = FontWeights.SemiBold,
				Background = Brush("#F0F9FF"),
				Foreground = Brush("#0284C7"),
				BorderBrush = Brush("#38BDF8"),
				BorderThickness = new Thickness(1.0),
				Cursor = Cursors.Hand,
				ToolTip = "Force re-extract text and table layout using OCR"
			};
			rescanBtn.Click += delegate
			{
				rescanBtn.IsEnabled = false;
				rescanBtn.Content = "⏳ Extracting...";
				Task.Run(delegate
				{
					try
					{
						(string Text, OcrTableLayout? TableLayout, List<(int Left, int Top, int Right, int Bottom, string Word)> Words) ocrRes = ReadScreenTextExecutor.RecognizeContent(bmp);
						var (dt, text) = BuildDataTableFromOcr(ocrRes.Text, ocrRes.TableLayout, ocrRes.Words);
						tsvResult = text;
						base.Dispatcher.BeginInvoke((Action)delegate
						{
							if (textBox != null && textStatus != null)
							{
								textBox.Text = ocrRes.Text;
								textStatus.Text = $"Characters: {ocrRes.Text.Length}  |  Lines: {textBox.LineCount}";
							}
							if (dataGrid != null && tableStatus != null)
							{
								PopulateDataGrid(dataGrid, dt);
								tableStatus.Text = $"Detected: {dt.Rows.Count} row(s), {dt.Columns.Count} column(s)";
							}
							rescanBtn.IsEnabled = true;
							rescanBtn.Content = "\ud83d\udd04 Re-extract with OCR";
						});
					}
					catch (Exception ex)
					{
						Exception ex2 = ex;
						Exception ex3 = ex2;
						base.Dispatcher.BeginInvoke((Action)delegate
						{
							rescanBtn.IsEnabled = true;
							rescanBtn.Content = "\ud83d\udd04 Re-extract with OCR";
							MessageBox.Show("OCR error: " + ex3.Message, "OCR", MessageBoxButton.OK, MessageBoxImage.Exclamation);
						});
					}
				});
			};
			DockPanel.SetDock(rescanBtn, Dock.Left);
			dockPanel2.Children.Add(rescanBtn);
		}
		grid.Children.Add(dockPanel2);
		base.Content = grid;
		if (!(flag2 || flag3) || flag4 || bmp == null)
		{
			return;
		}
		Task.Run(delegate
		{
			try
			{
				(string Text, OcrTableLayout? TableLayout, List<(int Left, int Top, int Right, int Bottom, string Word)> Words) ocrRes = ReadScreenTextExecutor.RecognizeContent(bmp);
				(DataTable, string) tuple2 = BuildDataTableFromOcr(ocrRes.Text, ocrRes.TableLayout, ocrRes.Words);
				DataTable dt = tuple2.Item1;
				string item3 = tuple2.Item2;
				tsvResult = item3;
				base.Dispatcher.BeginInvoke((Action)delegate
				{
					if (textBox != null && textStatus != null)
					{
						textBox.Text = (string.IsNullOrWhiteSpace(ocrRes.Text) ? "(No text recognized in this region)" : ocrRes.Text);
						textStatus.Text = $"Characters: {textBox.Text.Length}  |  Lines: {textBox.LineCount}";
					}
					if (dataGrid != null && tableStatus != null)
					{
						if (dt.Rows.Count > 0 || dt.Columns.Count > 0)
						{
							PopulateDataGrid(dataGrid, dt);
							tableStatus.Text = $"Detected: {dt.Rows.Count} row(s), {dt.Columns.Count} column(s)";
						}
						else
						{
							tableStatus.Text = "(No tabular structure detected in this region)";
						}
					}
				});
			}
			catch (Exception ex)
			{
				Exception ex2 = ex;
				Exception ex3 = ex2;
				base.Dispatcher.BeginInvoke((Action)delegate
				{
					if (textBox != null && string.IsNullOrWhiteSpace(textBox.Text))
					{
						textBox.Text = "OCR Error: " + ex3.Message;
					}
					if (tableStatus != null)
					{
						tableStatus.Text = "Table parsing error: " + ex3.Message;
					}
				});
			}
		});
	}

	private static object CreateTabHeader(string icon, string title)
	{
		return new StackPanel
		{
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VerticalAlignment.Center,
			Children = 
			{
				(UIElement)new TextBlock
				{
					Text = icon,
					FontSize = 13.5,
					Margin = new Thickness(0.0, 0.0, 7.0, 0.0),
					VerticalAlignment = VerticalAlignment.Center
				},
				(UIElement)new TextBlock
				{
					Text = title,
					FontSize = 12.0,
					FontWeight = FontWeights.Bold,
					Foreground = Brush("#0F172A"),
					VerticalAlignment = VerticalAlignment.Center
				}
			}
		};
	}

	private static void PopulateDataGrid(DataGrid grid, DataTable dt)
	{
		grid.Columns.Clear();
		Style style = new Style(typeof(DataGridRow));
		style.Setters.Add(new Setter(Control.BackgroundProperty, Brush("#FFFFFF")));
		style.Setters.Add(new Setter(Control.ForegroundProperty, Brush("#0F172A")));
		style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0.0)));
		Trigger trigger = new Trigger
		{
			Property = UIElement.IsMouseOverProperty,
			Value = true
		};
		trigger.Setters.Add(new Setter(Control.BackgroundProperty, Brush("#E0F2FE")));
		trigger.Setters.Add(new Setter(Control.ForegroundProperty, Brush("#0C4A6E")));
		style.Triggers.Add(trigger);
		Trigger trigger2 = new Trigger
		{
			Property = DataGridRow.IsSelectedProperty,
			Value = true
		};
		trigger2.Setters.Add(new Setter(Control.BackgroundProperty, Brush("#BAE6FD")));
		trigger2.Setters.Add(new Setter(Control.ForegroundProperty, Brush("#0C4A6E")));
		style.Triggers.Add(trigger2);
		grid.RowStyle = style;
		Style style2 = new Style(typeof(DataGridCell));
		style2.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(6.0, 4.0, 6.0, 4.0)));
		style2.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0.0)));
		style2.Setters.Add(new Setter(Control.BackgroundProperty, System.Windows.Media.Brushes.Transparent));
		style2.Setters.Add(new Setter(Control.ForegroundProperty, Brush("#0F172A")));
		style2.Setters.Add(new Setter(FrameworkElement.FocusVisualStyleProperty, null));
		Trigger trigger3 = new Trigger
		{
			Property = DataGridCell.IsSelectedProperty,
			Value = true
		};
		trigger3.Setters.Add(new Setter(Control.BackgroundProperty, Brush("#BAE6FD")));
		trigger3.Setters.Add(new Setter(Control.ForegroundProperty, Brush("#0C4A6E")));
		style2.Triggers.Add(trigger3);
		grid.CellStyle = style2;
		Style style3 = new Style(typeof(TextBlock));
		style3.Setters.Add(new Setter(TextBlock.TextWrappingProperty, TextWrapping.Wrap));
		style3.Setters.Add(new Setter(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center));
		style3.Setters.Add(new Setter(TextBlock.PaddingProperty, new Thickness(4.0, 2.0, 4.0, 2.0)));
		foreach (DataColumn column in dt.Columns)
		{
			string text = column.Caption;
			if (string.IsNullOrWhiteSpace(text))
			{
				text = " ";
			}
			object header = text;
			if (text.Contains("(Merged)"))
			{
				header = new TextBlock
				{
					Text = text,
					Foreground = Brush("#0D9488"),
					FontStyle = FontStyles.Italic,
					FontWeight = FontWeights.Bold
				};
			}
			SafeDataRowValueConverter converter = new SafeDataRowValueConverter(column.ColumnName);
			Style style4 = new Style(typeof(TextBlock), style3);
			style4.Setters.Add(new Setter(FrameworkElement.ToolTipProperty, new Binding
			{
				Converter = converter,
				Mode = BindingMode.OneWay
			}));
			DataGridTextColumn item = new DataGridTextColumn
			{
				Header = header,
				Width = new DataGridLength(1.0, DataGridLengthUnitType.Auto),
				MinWidth = 85.0,
				ElementStyle = style4,
				Binding = new Binding
				{
					Converter = converter,
					Mode = BindingMode.OneWay
				}
			};
			grid.Columns.Add(item);
		}
		grid.ItemsSource = dt.DefaultView;
	}

	private static (DataTable Table, string Tsv) BuildDataTableFromTsv(string tsvText)
	{
		DataTable dataTable = new DataTable();
		string[] array = tsvText.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n', StringSplitOptions.RemoveEmptyEntries);
		if (array.Length == 0)
		{
			return (Table: dataTable, Tsv: tsvText);
		}
		List<string> list = (from p in array[0].Split('\t')
			select p.Trim()).ToList();
		int num = Math.Max(1, list.Count);
		string[] array2 = new string[num];
		for (int num2 = 0; num2 < num; num2++)
		{
			string text = ((num2 < list.Count && !string.IsNullOrWhiteSpace(list[num2])) ? list[num2] : ((num2 > 0 && !string.IsNullOrWhiteSpace(array2[num2 - 1])) ? (array2[num2 - 1] + " (Merged)") : " "));
			array2[num2] = text;
		}
		for (int num3 = 0; num3 < num; num3++)
		{
			dataTable.Columns.Add($"col_{num3}").Caption = array2[num3];
		}
		for (int num4 = ((array.Length > 1) ? 1 : 0); num4 < array.Length; num4++)
		{
			string[] array3 = array[num4].Split('\t');
			DataRow dataRow = dataTable.NewRow();
			for (int num5 = 0; num5 < Math.Min(num, array3.Length); num5++)
			{
				dataRow[num5] = array3[num5]?.Trim() ?? "";
			}
			dataTable.Rows.Add(dataRow);
		}
		return (Table: dataTable, Tsv: tsvText);
	}

	private static (DataTable Table, string Tsv) BuildDataTableFromOcr(string recognizedText, OcrTableLayout? tableLayout, List<(int Left, int Top, int Right, int Bottom, string Word)>? words)
	{
		DataTable dataTable = new DataTable();
		string item = "";
		if (tableLayout != null && tableLayout.Rows.Count > 0)
		{
			item = tableLayout.ToTsv();
			List<List<string>> list = tableLayout.ToRows();
			int num = Math.Max(1, tableLayout.ColumnCount);
			if (list.Count > 0)
			{
				List<string> list2 = list[0];
				string[] array = new string[num];
				for (int i = 0; i < num; i++)
				{
					string text = ((i < list2.Count && !string.IsNullOrWhiteSpace(list2[i])) ? list2[i].Trim() : "");
					if (string.IsNullOrWhiteSpace(text))
					{
						text = ((i <= 0 || string.IsNullOrWhiteSpace(array[i - 1])) ? " " : (array[i - 1] + " (Merged)"));
					}
					array[i] = text;
				}
				for (int j = 0; j < num; j++)
				{
					dataTable.Columns.Add($"col_{j}").Caption = array[j];
				}
				for (int k = ((list.Count > 1) ? 1 : 0); k < list.Count; k++)
				{
					List<string> list3 = list[k];
					DataRow dataRow = dataTable.NewRow();
					for (int l = 0; l < Math.Min(num, list3.Count); l++)
					{
						dataRow[l] = list3[l] ?? "";
					}
					dataTable.Rows.Add(dataRow);
				}
			}
			return (Table: dataTable, Tsv: item);
		}
		if (!string.IsNullOrWhiteSpace(recognizedText) && recognizedText.Contains('\t'))
		{
			return BuildDataTableFromTsv(recognizedText);
		}
		if (words != null && words.Count >= 2)
		{
			var list4 = (from w in words
				where w.Right > w.Left && w.Bottom > w.Top && !string.IsNullOrWhiteSpace(w.Word)
				select new
				{
					Left = w.Left,
					Top = w.Top,
					Right = w.Right,
					Bottom = w.Bottom,
					Text = w.Word.Trim()
				}).ToList();
			if (list4.Count > 0)
			{
				int avgHeight = Math.Max(8, (int)Math.Round(list4.Average(w => w.Bottom - w.Top)));
				var list5 = (from w in list4
					orderby w.Top, w.Left
					select w).ToList();
				List<List<object>> list6 = new List<List<object>>();
				foreach (var item2 in list5)
				{
					int centerY = (item2.Top + item2.Bottom) / 2;
					List<object> list7 = list6.FirstOrDefault((List<dynamic> source) => (double)Math.Abs((int)source.Average((dynamic val) => (val.Top + val.Bottom) / 2) - centerY) <= (double)avgHeight * 0.6);
					if (list7 != null)
					{
						list7.Add(item2);
						continue;
					}
					list6.Add(new List<object> { item2 });
				}
				list6 = list6.OrderBy((List<dynamic> source) => (int)source.Average((dynamic w) => (w.Top + w.Bottom) / 2)).ToList();
				foreach (List<object> item3 in list6)
				{
					item3.Sort((dynamic a, dynamic b) => a.Left.CompareTo(b.Left));
				}
				if (list6.Count > 0)
				{
					List<object> list8 = list6[0];
					int num2 = Math.Max(22, (int)Math.Round((double)avgHeight * 1.8));
					List<(string, int, int)> list9 = new List<(string, int, int)>();
					List<object> list10 = new List<object>();
					list10.Add((dynamic)list8[0]);
					List<object> list11 = list10;
					for (int num3 = 1; num3 < list8.Count; num3++)
					{
						if (((dynamic)list8[num3]).Left - ((dynamic)list8[num3 - 1]).Right > num2)
						{
							list9.Add((string.Join(" ", list11.Select((dynamic w) => (string)w.Text)), list11.Min((dynamic w) => (int)w.Left), list11.Max((dynamic w) => (int)w.Right)));
							list11.Clear();
						}
						list11.Add((dynamic)list8[num3]);
					}
					if (list11.Count > 0)
					{
						list9.Add((string.Join(" ", list11.Select((dynamic w) => (string)w.Text)), list11.Min((dynamic w) => (int)w.Left), list11.Max((dynamic w) => (int)w.Right)));
					}
					if (list9.Count > 0)
					{
						int[] array2 = new int[list9.Count];
						for (int num4 = 0; num4 < list9.Count; num4++)
						{
							array2[num4] = ((num4 == list9.Count - 1) ? int.MaxValue : ((list9[num4].Item3 + list9[num4 + 1].Item2) / 2));
						}
						for (int num5 = 0; num5 < list9.Count; num5++)
						{
							dataTable.Columns.Add($"col_{num5}").Caption = (string.IsNullOrWhiteSpace(list9[num5].Item1) ? " " : list9[num5].Item1);
						}
						for (int num6 = ((list6.Count > 1) ? 1 : 0); num6 < list6.Count; num6++)
						{
							List<object> list12 = list6[num6];
							string[] array3 = new string[list9.Count];
							List<string>[] array4 = new List<string>[list9.Count];
							for (int num7 = 0; num7 < list9.Count; num7++)
							{
								array4[num7] = new List<string>();
							}
							foreach (dynamic item4 in list12)
							{
								int num8 = (item4.Left + item4.Right) / 2;
								int num9 = 0;
								for (int num10 = 0; num10 < array2.Length; num10++)
								{
									if (num8 < array2[num10])
									{
										num9 = num10;
										break;
									}
								}
								array4[num9].Add((string)item4.Text);
							}
							for (int num11 = 0; num11 < list9.Count; num11++)
							{
								array3[num11] = string.Join(" ", array4[num11]);
							}
							DataRow dataRow2 = dataTable.NewRow();
							for (int num12 = 0; num12 < list9.Count; num12++)
							{
								dataRow2[num12] = array3[num12];
							}
							dataTable.Rows.Add(dataRow2);
						}
						item = string.Join(Environment.NewLine, new string[1] { string.Join("\t", list9.Select<(string, int, int), string>(((string Header, int Left, int Right) c) => c.Header)) }.Concat(from DataRow r in dataTable.Rows
							select string.Join("\t", r.ItemArray)));
						return (Table: dataTable, Tsv: item);
					}
				}
			}
		}
		return (Table: dataTable, Tsv: item);
	}

	private TabItem CreateImageTab(byte[]? pngBytes)
	{
		TabItem tabItem = new TabItem
		{
			Header = CreateTabHeader("\ud83d\uddbc", "Image"),
			FontSize = 12.0
		};
		Grid grid = new Grid
		{
			Margin = new Thickness(14.0)
		};
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = new GridLength(1.0, GridUnitType.Star)
		});
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		if (pngBytes != null && pngBytes.Length != 0)
		{
			try
			{
				BitmapImage bitmapImage = new BitmapImage();
				bitmapImage.BeginInit();
				bitmapImage.StreamSource = new MemoryStream(pngBytes);
				bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
				bitmapImage.EndInit();
				bitmapImage.Freeze();
				ScrollViewer scrollViewer = new ScrollViewer
				{
					HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
					VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
					Background = Brush("#F1F5F9")
				};
				System.Windows.Controls.Image content = new System.Windows.Controls.Image
				{
					Source = bitmapImage,
					Stretch = Stretch.None,
					HorizontalAlignment = HorizontalAlignment.Center,
					VerticalAlignment = VerticalAlignment.Center,
					Margin = new Thickness(10.0)
				};
				scrollViewer.Content = content;
				Grid.SetRow(scrollViewer, 0);
				grid.Children.Add(scrollViewer);
				DockPanel dockPanel = new DockPanel
				{
					Margin = new Thickness(0.0, 10.0, 0.0, 0.0),
					LastChildFill = false
				};
				Grid.SetRow(dockPanel, 1);
				dockPanel.Children.Add(new TextBlock
				{
					Text = $"Resolution: {bitmapImage.PixelWidth} × {bitmapImage.PixelHeight} px  |  Size: {(double)pngBytes.Length / 1024.0:F1} KB (PNG)",
					FontSize = 11.5,
					Foreground = Brush("#059669"),
					FontWeight = FontWeights.Medium,
					VerticalAlignment = VerticalAlignment.Center
				});
				Button button = new Button
				{
					Content = "\ud83d\udcbe Save PNG",
					Height = 28.0,
					Padding = new Thickness(14.0, 2.0, 14.0, 2.0),
					FontSize = 11.0,
					FontWeight = FontWeights.SemiBold,
					Background = Brush("#059669"),
					Foreground = System.Windows.Media.Brushes.White,
					BorderThickness = new Thickness(0.0),
					Cursor = Cursors.Hand
				};
				button.Click += delegate
				{
					SaveFileDialog saveFileDialog = new SaveFileDialog
					{
						FileName = _item.Name + ".png",
						Filter = "PNG Image (*.png)|*.png"
					};
					if (saveFileDialog.ShowDialog() == true)
					{
						File.WriteAllBytes(saveFileDialog.FileName, pngBytes);
						MessageBox.Show("Saved image to:\n" + saveFileDialog.FileName, "Image Saved", MessageBoxButton.OK, MessageBoxImage.Asterisk);
					}
				};
				DockPanel.SetDock(button, Dock.Right);
				dockPanel.Children.Add(button);
				grid.Children.Add(dockPanel);
			}
			catch (Exception ex)
			{
				grid.Children.Add(new TextBlock
				{
					Text = "Error rendering image: " + ex.Message,
					Foreground = Brush("#DC2626"),
					FontSize = 12.0,
					HorizontalAlignment = HorizontalAlignment.Center,
					VerticalAlignment = VerticalAlignment.Center
				});
			}
		}
		else
		{
			grid.Children.Add(new TextBlock
			{
				Text = "No image data available for this region.",
				Foreground = Brush("#D97706"),
				FontSize = 12.0,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			});
		}
		tabItem.Content = grid;
		return tabItem;
	}

	private TabItem CreateTextTab(out TextBox textBox, out TextBlock statusText)
	{
		TabItem obj = new TabItem
		{
			Header = CreateTabHeader("\ud83d\udcdd", "Text"),
			FontSize = 12.0
		};
		Grid grid = new Grid
		{
			Margin = new Thickness(14.0)
		};
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = new GridLength(1.0, GridUnitType.Star)
		});
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		textBox = new TextBox
		{
			Background = Brush("#FFFFFF"),
			Foreground = Brush("#0F172A"),
			BorderBrush = Brush("#CBD5E1"),
			FontFamily = new System.Windows.Media.FontFamily("Consolas, monospace"),
			FontSize = 12.5,
			IsReadOnly = true,
			TextWrapping = TextWrapping.Wrap,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Padding = new Thickness(10.0),
			Text = "Running OCR recognition..."
		};
		Grid.SetRow(textBox, 0);
		grid.Children.Add(textBox);
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(0.0, 10.0, 0.0, 0.0),
			LastChildFill = false
		};
		Grid.SetRow(dockPanel, 1);
		statusText = new TextBlock
		{
			Text = "Processing OCR...",
			FontSize = 11.5,
			Foreground = Brush("#475569"),
			VerticalAlignment = VerticalAlignment.Center
		};
		dockPanel.Children.Add(statusText);
		TextBox localTb = textBox;
		Button copyBtn = new Button
		{
			Content = "\ud83d\udccb Copy Text",
			Height = 28.0,
			Padding = new Thickness(14.0, 2.0, 14.0, 2.0),
			FontSize = 11.0,
			FontWeight = FontWeights.SemiBold,
			Background = Brush("#2563EB"),
			Foreground = System.Windows.Media.Brushes.White,
			BorderThickness = new Thickness(0.0),
			Cursor = Cursors.Hand
		};
		copyBtn.Click += delegate
		{
			if (!string.IsNullOrEmpty(localTb.Text))
			{
				ClipboardHelper.SetText(localTb.Text);
				copyBtn.Content = "✓ Copied!";
				copyBtn.Background = Brush("#059669");
				DispatcherTimer timer = new DispatcherTimer
				{
					Interval = TimeSpan.FromSeconds(1.5)
				};
				timer.Tick += delegate
				{
					copyBtn.Content = "\ud83d\udccb Copy Text";
					copyBtn.Background = Brush("#2563EB");
					timer.Stop();
				};
				timer.Start();
			}
		};
		DockPanel.SetDock(copyBtn, Dock.Right);
		dockPanel.Children.Add(copyBtn);
		grid.Children.Add(dockPanel);
		obj.Content = grid;
		return obj;
	}

	private TabItem CreateTableTab(out DataGrid dataGrid, out TextBlock statusText)
	{
		TabItem obj = new TabItem
		{
			Header = CreateTabHeader("\ud83d\udcca", "DataTable"),
			FontSize = 12.0
		};
		Grid grid = new Grid
		{
			Margin = new Thickness(14.0)
		};
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = new GridLength(1.0, GridUnitType.Star)
		});
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		dataGrid = new DataGrid
		{
			Background = Brush("#FFFFFF"),
			RowBackground = Brush("#FFFFFF"),
			AlternatingRowBackground = Brush("#F8FAFC"),
			Foreground = Brush("#0F172A"),
			BorderBrush = Brush("#CBD5E1"),
			GridLinesVisibility = DataGridGridLinesVisibility.All,
			HorizontalGridLinesBrush = Brush("#CBD5E1"),
			VerticalGridLinesBrush = Brush("#CBD5E1"),
			IsReadOnly = true,
			AutoGenerateColumns = false,
			CanUserResizeColumns = true,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			HeadersVisibility = DataGridHeadersVisibility.Column,
			ColumnHeaderStyle = new Style(typeof(DataGridColumnHeader))
			{
				Setters = 
				{
					(SetterBase)new Setter(Control.BackgroundProperty, Brush("#E2E8F0")),
					(SetterBase)new Setter(Control.ForegroundProperty, Brush("#0F172A")),
					(SetterBase)new Setter(Control.FontWeightProperty, FontWeights.Bold),
					(SetterBase)new Setter(Control.FontSizeProperty, 12.0),
					(SetterBase)new Setter(Control.PaddingProperty, new Thickness(10.0, 8.0, 10.0, 8.0)),
					(SetterBase)new Setter(Control.BorderBrushProperty, Brush("#CBD5E1")),
					(SetterBase)new Setter(Control.BorderThicknessProperty, new Thickness(0.0, 0.0, 1.0, 1.0))
				}
			}
		};
		Grid.SetRow(dataGrid, 0);
		grid.Children.Add(dataGrid);
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(0.0, 10.0, 0.0, 0.0),
			LastChildFill = false
		};
		Grid.SetRow(dockPanel, 1);
		statusText = new TextBlock
		{
			Text = "Detecting table structure...",
			FontSize = 11.5,
			Foreground = Brush("#475569"),
			VerticalAlignment = VerticalAlignment.Center
		};
		dockPanel.Children.Add(statusText);
		DataGrid localGrid = dataGrid;
		Button copyBtn = new Button
		{
			Content = "\ud83d\udccb Copy Table",
			Height = 28.0,
			Padding = new Thickness(14.0, 2.0, 14.0, 2.0),
			FontSize = 11.0,
			FontWeight = FontWeights.SemiBold,
			Background = Brush("#7C3AED"),
			Foreground = System.Windows.Media.Brushes.White,
			BorderThickness = new Thickness(0.0),
			Cursor = Cursors.Hand,
			ToolTip = "Copy table to clipboard in Excel-ready format"
		};
		copyBtn.Click += delegate
		{
			if (localGrid.ItemsSource is DataView { Table: not null } dataView)
			{
				ClipboardHelper.SetTable(dataView.Table);
				copyBtn.Content = "✓ Copied!";
				copyBtn.Background = Brush("#059669");
				DispatcherTimer timer = new DispatcherTimer
				{
					Interval = TimeSpan.FromSeconds(1.5)
				};
				timer.Tick += delegate
				{
					copyBtn.Content = "\ud83d\udccb Copy Table";
					copyBtn.Background = Brush("#7C3AED");
					timer.Stop();
				};
				timer.Start();
			}
		};
		DockPanel.SetDock(copyBtn, Dock.Right);
		dockPanel.Children.Add(copyBtn);
		grid.Children.Add(dockPanel);
		obj.Content = grid;
		return obj;
	}

	private static SolidColorBrush Brush(string hex)
	{
		try
		{
			return (SolidColorBrush)new BrushConverter().ConvertFrom(hex);
		}
		catch
		{
			return new SolidColorBrush(Colors.Gray);
		}
	}
}
