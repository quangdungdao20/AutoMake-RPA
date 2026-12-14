using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AutoMake.App.Services;
using AutoMake.App.ViewModels;

namespace AutoMake.App.Views;

public sealed class ImageComparisonWindow : Window
{
	private readonly StepNodeViewModel _node;

	private readonly Action? _onTemplateUpdated;

	private static LocalizationService Loc => LocalizationService.Instance;

	public ImageComparisonWindow(StepNodeViewModel node, Action? onTemplateUpdated = null, Window? owner = null)
	{
		_node = node;
		_onTemplateUpdated = onTemplateUpdated;
		if (owner != null)
		{
			base.Owner = owner;
		}
		base.Title = "\ud83d\udd0d " + Loc.T("So sánh ảnh mẫu & Ảnh thực tế - " + _node.DisplayName, "Compare Template & Runtime - " + _node.DisplayName, "템플릿 및 런타임 비교 - " + _node.DisplayName);
		base.Width = 920.0;
		base.Height = 620.0;
		base.MinWidth = 700.0;
		base.MinHeight = 450.0;
		base.WindowStartupLocation = WindowStartupLocation.CenterScreen;
		base.ResizeMode = ResizeMode.CanResizeWithGrip;
		base.Background = Brush("#0D1117");
		base.Foreground = Brush("#F1F5F9");
		InitializeUI();
	}

	private void InitializeUI()
	{
		Grid grid = new Grid
		{
			Margin = new Thickness(20.0)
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
			Margin = new Thickness(0.0, 0.0, 0.0, 16.0),
			LastChildFill = false
		};
		StackPanel stackPanel = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center
		};
		stackPanel.Children.Add(new TextBlock
		{
			Text = "\ud83d\uddbc\ufe0f " + Loc.T("So Sánh Nhận Diện Hình Ảnh — " + _node.DisplayName, "Image Recognition Comparison — " + _node.DisplayName, "이미지 인식 비교 — " + _node.DisplayName),
			FontSize = 16.0,
			FontWeight = FontWeights.Bold,
			Foreground = Brush("#00E5FF")
		});
		object value;
		string text = ((!_node.Parameters.TryGetValue("lastMatchScore", out value)) ? "" : (value?.ToString() ?? ""));
		object value2;
		string a = ((!_node.Parameters.TryGetValue("lastMatchStatus", out value2)) ? "" : (value2?.ToString() ?? ""));
		object value3;
		string text2 = ((!_node.Parameters.TryGetValue("threshold", out value3)) ? "0.85" : (value3?.ToString() ?? "0.85"));
		bool flag = string.Equals(a, "True", StringComparison.OrdinalIgnoreCase);
		double result;
		double result2;
		double result3;
		TextBlock element = new TextBlock
		{
			Text = Loc.T($"Ngưỡng yêu cầu (Threshold): {text2} ({(double.TryParse(text2, out result) ? (result * 100.0) : 85.0):F0}%)", $"Required Threshold: {text2} ({(double.TryParse(text2, out result2) ? (result2 * 100.0) : 85.0):F0}%)", $"필수 임계값: {text2} ({(double.TryParse(text2, out result3) ? (result3 * 100.0) : 85.0):F0}%)"),
			FontSize = 12.0,
			Foreground = Brush("#94A3B8"),
			Margin = new Thickness(0.0, 4.0, 0.0, 0.0)
		};
		stackPanel.Children.Add(element);
		DockPanel.SetDock(stackPanel, Dock.Left);
		dockPanel.Children.Add(stackPanel);
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VerticalAlignment.Center
		};
		if (!string.IsNullOrEmpty(text))
		{
			Border border = new Border
			{
				Background = Brush("#1E293B"),
				BorderBrush = (flag ? Brush("#10B981") : Brush("#EF4444")),
				BorderThickness = new Thickness(1.5),
				CornerRadius = new CornerRadius(6.0),
				Padding = new Thickness(12.0, 6.0, 12.0, 6.0),
				Margin = new Thickness(0.0, 0.0, 10.0, 0.0)
			};
			TextBlock child = new TextBlock
			{
				Text = Loc.T("Độ khớp: " + text, "Match Score: " + text, "일치율: " + text),
				FontSize = 13.0,
				FontWeight = FontWeights.SemiBold,
				Foreground = (flag ? Brush("#10B981") : Brush("#F87171"))
			};
			border.Child = child;
			stackPanel2.Children.Add(border);
			Border border2 = new Border
			{
				Background = (flag ? Brush("#064E3B") : Brush("#7F1D1D")),
				CornerRadius = new CornerRadius(6.0),
				Padding = new Thickness(12.0, 6.0, 12.0, 6.0)
			};
			TextBlock child2 = new TextBlock
			{
				Text = (flag ? Loc.T("✓ ĐÃ TÌM THẤY (MATCH)", "✓ MATCH FOUND", "✓ 일치 항목 발견") : Loc.T("✗ KHÔNG KHỚP (MISMATCH)", "✗ MISMATCH", "✗ 불일치")),
				FontSize = 12.0,
				FontWeight = FontWeights.Bold,
				Foreground = (flag ? Brush("#34D399") : Brush("#FCA5A5"))
			};
			border2.Child = child2;
			stackPanel2.Children.Add(border2);
		}
		DockPanel.SetDock(stackPanel2, Dock.Right);
		dockPanel.Children.Add(stackPanel2);
		Grid.SetRow(dockPanel, 0);
		grid.Children.Add(dockPanel);
		Grid grid2 = new Grid();
		grid2.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		grid2.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(16.0)
		});
		grid2.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		object value4;
		string templateBase64 = ((!_node.Parameters.TryGetValue("imageData", out value4)) ? "" : (value4?.ToString() ?? ""));
		object value5;
		string capturedBase64 = ((!_node.Parameters.TryGetValue("lastCapturedImage", out value5)) ? "" : (value5?.ToString() ?? ""));
		Border element2 = CreateImageCard("\ud83d\udcf7 " + Loc.T("Ảnh Mẫu (Teaching Template)", "Teaching Template", "티칭 템플릿"), "#3B82F6", templateBase64, Loc.T("Chưa có ảnh mẫu. Hãy bấm Teach để chụp ảnh mẫu.", "No template image. Click Teach to capture template.", "템플릿 이미지가 없습니다. Teach를 눌러 캡처하세요."));
		Grid.SetColumn(element2, 0);
		grid2.Children.Add(element2);
		Border element3 = CreateImageCard("\ud83d\udd0d " + Loc.T("Ảnh Đọc Được Ở Lần Chạy (Runtime Captured)", "Runtime Captured Image", "런타임 캡처 이미지"), flag ? "#10B981" : "#EF4444", capturedBase64, Loc.T("Chưa có ảnh đọc được từ lần chạy.\nHãy chạy thử bước này (Run This Step) để quét ảnh thực tế trên màn hình.", "No runtime image captured yet.\nRun this step to scan the screen.", "아직 런타임 이미지가 없습니다.\n화면을 스캔하려면 이 단계를 실행하세요."));
		Grid.SetColumn(element3, 2);
		grid2.Children.Add(element3);
		Grid.SetRow(grid2, 1);
		grid.Children.Add(grid2);
		DockPanel dockPanel2 = new DockPanel
		{
			Margin = new Thickness(0.0, 16.0, 0.0, 0.0),
			LastChildFill = false
		};
		Button button = new Button
		{
			Content = Loc.T("Đóng", "Close", "닫기"),
			Padding = new Thickness(18.0, 7.0, 18.0, 7.0),
			Background = Brush("#334155"),
			Foreground = Brush("#F8FAFC"),
			BorderThickness = new Thickness(0.0),
			Cursor = Cursors.Hand,
			FontSize = 12.5,
			FontWeight = FontWeights.Medium
		};
		button.Click += delegate
		{
			Close();
		};
		DockPanel.SetDock(button, Dock.Right);
		dockPanel2.Children.Add(button);
		if (!string.IsNullOrEmpty(capturedBase64))
		{
			Button button2 = new Button
			{
				Content = "\ud83d\udd04 " + Loc.T("Lấy ảnh đọc được này làm Ảnh Mẫu mới", "Use Runtime Image as New Template", "이 런타임 이미지를 새 템플릿으로 사용"),
				Padding = new Thickness(16.0, 7.0, 16.0, 7.0),
				Background = Brush("#059669"),
				Foreground = Brushes.White,
				BorderThickness = new Thickness(0.0),
				Cursor = Cursors.Hand,
				FontSize = 12.5,
				FontWeight = FontWeights.Bold,
				Margin = new Thickness(0.0, 0.0, 12.0, 0.0)
			};
			button2.Click += delegate
			{
				if (MessageBox.Show(Loc.T("Bạn có chắc muốn thay thế ảnh mẫu bằng hình ảnh đọc được ở lần chạy này không?", "Are you sure you want to replace the template with this runtime captured image?", "현재 템플릿을 이 런타임 이미지로 교체하시겠습니까?"), Loc.T("Cập nhật ảnh mẫu", "Update Template", "템플릿 업데이트"), MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
				{
					_node.Parameters["imageData"] = capturedBase64;
					_node.Parameters["lastMatchScore"] = "100.0%";
					_node.Parameters["lastMatchStatus"] = "True";
					_node.RaiseSummaryChanged();
					_onTemplateUpdated?.Invoke();
					MessageBox.Show(Loc.T("Đã cập nhật ảnh mẫu thành công!", "Template updated successfully!", "템플릿이 성공적으로 업데이트되었습니다!"), Loc.T("Thông báo", "Notification", "알림"), MessageBoxButton.OK, MessageBoxImage.Asterisk);
					Close();
				}
			};
			DockPanel.SetDock(button2, Dock.Left);
			dockPanel2.Children.Add(button2);
			Button button3 = new Button
			{
				Content = "\ud83d\udcbe " + Loc.T("Lưu 2 ảnh ra Desktop", "Export Both Images to Desktop", "데스크톱에 두 이미지 저장"),
				Padding = new Thickness(14.0, 7.0, 14.0, 7.0),
				Background = Brush("#1E293B"),
				BorderBrush = Brush("#475569"),
				BorderThickness = new Thickness(1.0),
				Foreground = Brush("#CBD5E1"),
				Cursor = Cursors.Hand,
				FontSize = 12.0,
				Margin = new Thickness(0.0, 0.0, 12.0, 0.0)
			};
			button3.Click += delegate
			{
				try
				{
					string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
					string value6 = DateTime.Now.ToString("yyyyMMdd_HHmmss");
					string path = Path.Combine(folderPath, $"AutoMake_Teaching_{_node.DisplayName}_{value6}.png");
					string path2 = Path.Combine(folderPath, $"AutoMake_Runtime_{_node.DisplayName}_{value6}.png");
					if (!string.IsNullOrEmpty(templateBase64))
					{
						File.WriteAllBytes(path, Convert.FromBase64String(templateBase64));
					}
					if (!string.IsNullOrEmpty(capturedBase64))
					{
						File.WriteAllBytes(path2, Convert.FromBase64String(capturedBase64));
					}
					MessageBox.Show(Loc.T("Đã lưu 2 ảnh ra màn hình Desktop:\n• " + Path.GetFileName(path) + "\n• " + Path.GetFileName(path2), "Saved 2 images to Desktop:\n• " + Path.GetFileName(path) + "\n• " + Path.GetFileName(path2), "바탕화면에 2개 이미지가 저장되었습니다:\n• " + Path.GetFileName(path) + "\n• " + Path.GetFileName(path2)), Loc.T("Xuất ảnh thành công", "Export Successful", "내보내기 성공"), MessageBoxButton.OK, MessageBoxImage.Asterisk);
				}
				catch (Exception ex)
				{
					MessageBox.Show(Loc.T("Lỗi khi lưu ảnh: " + ex.Message, "Error saving images: " + ex.Message, "이미지 저장 오류: " + ex.Message), Loc.T("Lỗi", "Error", "오류"), MessageBoxButton.OK, MessageBoxImage.Hand);
				}
			};
			DockPanel.SetDock(button3, Dock.Left);
			dockPanel2.Children.Add(button3);
		}
		Grid.SetRow(dockPanel2, 2);
		grid.Children.Add(dockPanel2);
		base.Content = grid;
	}

	private static Border CreateImageCard(string title, string borderColor, string base64Data, string emptyMessage)
	{
		Border border = new Border
		{
			Background = Brush("#161F2E"),
			BorderBrush = Brush(borderColor),
			BorderThickness = new Thickness(1.5),
			CornerRadius = new CornerRadius(8.0),
			Padding = new Thickness(14.0)
		};
		DockPanel dockPanel = new DockPanel();
		TextBlock element = new TextBlock
		{
			Text = title,
			FontSize = 13.5,
			FontWeight = FontWeights.SemiBold,
			Foreground = Brush(borderColor),
			Margin = new Thickness(0.0, 0.0, 0.0, 10.0)
		};
		DockPanel.SetDock(element, Dock.Top);
		dockPanel.Children.Add(element);
		if (!string.IsNullOrEmpty(base64Data))
		{
			try
			{
				byte[] buffer = Convert.FromBase64String(base64Data);
				BitmapImage bitmapImage = new BitmapImage();
				bitmapImage.BeginInit();
				bitmapImage.StreamSource = new MemoryStream(buffer);
				bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
				bitmapImage.EndInit();
				TextBlock element2 = new TextBlock
				{
					Text = Loc.T($"Kích thước: {bitmapImage.PixelWidth} × {bitmapImage.PixelHeight} px", $"Size: {bitmapImage.PixelWidth} × {bitmapImage.PixelHeight} px", $"크기: {bitmapImage.PixelWidth} × {bitmapImage.PixelHeight} px"),
					FontSize = 11.0,
					Foreground = Brush("#94A3B8"),
					Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
				};
				DockPanel.SetDock(element2, Dock.Top);
				dockPanel.Children.Add(element2);
				Border border2 = new Border
				{
					Background = Brush("#0F172A"),
					BorderBrush = Brush("#334155"),
					BorderThickness = new Thickness(1.0),
					CornerRadius = new CornerRadius(6.0),
					Padding = new Thickness(8.0),
					HorizontalAlignment = HorizontalAlignment.Stretch,
					VerticalAlignment = VerticalAlignment.Stretch
				};
				ScrollViewer scrollViewer = new ScrollViewer
				{
					HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
					VerticalScrollBarVisibility = ScrollBarVisibility.Auto
				};
				Image image = new Image
				{
					Source = bitmapImage,
					Stretch = Stretch.Uniform,
					HorizontalAlignment = HorizontalAlignment.Center,
					VerticalAlignment = VerticalAlignment.Center
				};
				RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
				scrollViewer.Content = image;
				border2.Child = scrollViewer;
				dockPanel.Children.Add(border2);
			}
			catch
			{
				TextBlock element3 = new TextBlock
				{
					Text = Loc.T("Lỗi hiển thị dữ liệu ảnh Base64.", "Error decoding Base64 image data.", "Base64 이미지 데이터 표시 오류."),
					Foreground = Brush("#EF4444"),
					VerticalAlignment = VerticalAlignment.Center,
					HorizontalAlignment = HorizontalAlignment.Center
				};
				dockPanel.Children.Add(element3);
			}
		}
		else
		{
			TextBlock element4 = new TextBlock
			{
				Text = emptyMessage,
				Foreground = Brush("#64748B"),
				FontStyle = FontStyles.Italic,
				TextWrapping = TextWrapping.Wrap,
				TextAlignment = TextAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center,
				HorizontalAlignment = HorizontalAlignment.Center,
				Margin = new Thickness(20.0)
			};
			dockPanel.Children.Add(element4);
		}
		border.Child = dockPanel;
		return border;
	}

	private static SolidColorBrush Brush(string hex)
	{
		return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
	}
}
