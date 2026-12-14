using System;
using System.CodeDom.Compiler;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using AutoMake.Automation.Helpers;

namespace AutoMake.App.Views;

public partial class TargetCaptureOverlay : Window
{
	[Flags]
	private enum CwpFlags : uint
	{
		SkipInvisible = 1u,
		SkipDisabled = 2u,
		SkipTransparent = 4u
	}

	private struct POINT
	{
		public int x;

		public int y;
	}

	private struct RECT
	{
		public int left;

		public int top;

		public int right;

		public int bottom;
	}

	private bool _done;

	private nint _lastHwnd;

	private long _lastMoveTick;

	private bool _dragging;

	private System.Windows.Point _dragStartWpf;

	private System.Windows.Point _dragStartScreen;

	private Bitmap? _cleanSnapshot;

	private System.Drawing.Rectangle _virtualBounds;

	private nint _selfHwnd;















	public CapturedTarget? Result { get; private set; }

	public bool DragPointMode { get; set; }

	public System.Windows.Point? DragStartPoint { get; private set; }

	public System.Windows.Point? DragEndPoint { get; private set; }

	public string? DragInstructionText { get; set; }

	public string? DragInstructionHint { get; set; }

	public bool ShowSelectionRectWithDragPath { get; set; }

	private bool UsesSelectionRectangle
	{
		get
		{
			if (DragPointMode)
			{
				return ShowSelectionRectWithDragPath;
			}
			return false;
		}
	}

	public bool RegionSelectMode { get; set; }

	public TargetCaptureOverlay()
	{
		InitializeComponent();
		base.MouseMove += OnMouseMove;
		base.MouseLeftButtonDown += OnMouseDown;
		base.MouseLeftButtonUp += OnMouseUp;
		base.KeyDown += delegate(object _, KeyEventArgs e)
		{
			if (e.Key == Key.Escape)
			{
				ReleaseMouseCapture();
				Close();
			}
		};
		base.Closed += delegate
		{
			_cleanSnapshot?.Dispose();
			_cleanSnapshot = null;
		};
		base.Focusable = true;
		base.Loaded += delegate
		{
			Focus();
			Keyboard.Focus(this);
			if (RegionSelectMode)
			{
				TopBar.Visibility = Visibility.Collapsed;
				BottomBar.Visibility = Visibility.Collapsed;
			}
		};
	}

	private void OnMouseMove(object sender, MouseEventArgs e)
	{
		long tickCount = Environment.TickCount64;
		if (tickCount - _lastMoveTick < 50)
		{
			return;
		}
		_lastMoveTick = tickCount;
		System.Windows.Point point = PointToScreen(e.GetPosition(this));
		CoordsText.Text = $"X: {(int)point.X}   Y: {(int)point.Y}";
		if (RegionSelectMode)
		{
			if (_dragging)
			{
				if (DragPointMode && !UsesSelectionRectangle)
				{
					UpdateDragPath(e.GetPosition(this));
				}
				else
				{
					UpdateSelectionRect(e.GetPosition(this));
				}
			}
			return;
		}
		System.Windows.Point position = e.GetPosition(this);
		TopBar.Visibility = ((position.Y < 80.0) ? Visibility.Collapsed : Visibility.Visible);
		BottomBar.Visibility = ((position.Y > base.ActualHeight - 80.0) ? Visibility.Collapsed : Visibility.Visible);
		nint num = WindowFromPoint(new POINT
		{
			x = (int)point.X,
			y = (int)point.Y
		});
		if (num == IntPtr.Zero || num == _selfHwnd)
		{
			return;
		}
		GetWindowRect(num, out var rect);
		if (rect.right > rect.left && rect.bottom > rect.top)
		{
			System.Windows.Point point2 = PointFromScreen(new System.Windows.Point(rect.left, rect.top));
			System.Windows.Point point3 = PointFromScreen(new System.Windows.Point(rect.right, rect.bottom));
			DrawHighlight(point2.X, point2.Y, point3.X - point2.X, point3.Y - point2.Y);
			if (num != _lastHwnd)
			{
				_lastHwnd = num;
				StringBuilder stringBuilder = new StringBuilder(256);
				StringBuilder stringBuilder2 = new StringBuilder(256);
				GetClassName(num, stringBuilder, 256);
				GetWindowText(num, stringBuilder2, 256);
				ElementNameText.Text = ((stringBuilder2.Length > 0) ? stringBuilder2.ToString() : stringBuilder.ToString());
				ElementPropsText.Text = $"Class: {stringBuilder}   HWND: 0x{num:X}";
			}
		}
	}

	private void OnMouseDown(object sender, MouseButtonEventArgs e)
	{
		if (_done)
		{
			return;
		}
		if (RegionSelectMode)
		{
			_dragging = true;
			CaptureMouse();
			_dragStartWpf = e.GetPosition(this);
			_dragStartScreen = PointToScreen(_dragStartWpf);
			if (DragPointMode && !UsesSelectionRectangle)
			{
				SelectionRect.Visibility = Visibility.Collapsed;
				UpdateDragPath(_dragStartWpf);
			}
			else
			{
				SelectionRect.Visibility = Visibility.Visible;
				UpdateSelectionRect(_dragStartWpf);
			}
			e.Handled = true;
			return;
		}
		_done = true;
		e.Handled = true;
		System.Windows.Point point = PointToScreen(e.GetPosition(this));
		int x = (int)point.X;
		int y = (int)point.Y;
		nint num = WindowFromPoint(new POINT
		{
			x = x,
			y = y
		});
		CapturedTarget capturedTarget = new CapturedTarget
		{
			X = x,
			Y = y
		};
		if (num != IntPtr.Zero && num != _selfHwnd)
		{
			StringBuilder stringBuilder = new StringBuilder(256);
			GetClassName(num, stringBuilder, 256);
			capturedTarget.ClassName = stringBuilder.ToString();
			nint num2 = ChildWindowFromPointEx(num, new POINT
			{
				x = x,
				y = y
			}, CwpFlags.SkipInvisible | CwpFlags.SkipDisabled | CwpFlags.SkipTransparent);
			if (num2 != IntPtr.Zero && num2 != num)
			{
				StringBuilder stringBuilder2 = new StringBuilder(256);
				GetClassName(num2, stringBuilder2, 256);
				capturedTarget.ClassName = stringBuilder2.ToString();
			}
		}
		UiaProbe.Fill(x, y, capturedTarget);
		Result = capturedTarget;
		Close();
	}

	private void OnMouseUp(object sender, MouseButtonEventArgs e)
	{
		if (!RegionSelectMode || !_dragging || _done)
		{
			return;
		}
		_done = true;
		_dragging = false;
		ReleaseMouseCapture();
		System.Windows.Point position = e.GetPosition(this);
		System.Windows.Point value = PointToScreen(position);
		DragStartPoint = _dragStartScreen;
		DragEndPoint = value;
		int num = (int)Math.Min(_dragStartScreen.X, value.X);
		int num2 = (int)Math.Min(_dragStartScreen.Y, value.Y);
		int num3 = (int)Math.Abs(value.X - _dragStartScreen.X);
		int num4 = (int)Math.Abs(value.Y - _dragStartScreen.Y);
		if (num3 < 4 && num4 < 4)
		{
			Close();
			return;
		}
		if (num3 < 4)
		{
			num3 = 4;
		}
		if (num4 < 4)
		{
			num4 = 4;
		}
		try
		{
			if (_cleanSnapshot != null)
			{
				int num5 = Math.Clamp(num - _virtualBounds.X, 0, Math.Max(0, _cleanSnapshot.Width - 1));
				int num6 = Math.Clamp(num2 - _virtualBounds.Y, 0, Math.Max(0, _cleanSnapshot.Height - 1));
				int width = Math.Clamp(num3, 1, _cleanSnapshot.Width - num5);
				int height = Math.Clamp(num4, 1, _cleanSnapshot.Height - num6);
				using Bitmap bmp = _cleanSnapshot.Clone(new System.Drawing.Rectangle(num5, num6, width, height), _cleanSnapshot.PixelFormat);
				string imageData = ScreenCapture.ToBase64Png(bmp);
				Result = new CapturedTarget
				{
					X = num,
					Y = num2,
					Width = num3,
					Height = num4,
					ImageData = imageData
				};
			}
			else
			{
				base.Visibility = Visibility.Hidden;
				using Bitmap bmp2 = ScreenCapture.CaptureRegion(num, num2, num3, num4);
				string imageData2 = ScreenCapture.ToBase64Png(bmp2);
				Result = new CapturedTarget
				{
					X = num,
					Y = num2,
					Width = num3,
					Height = num4,
					ImageData = imageData2
				};
			}
		}
		catch
		{
		}
		SelectionRect.Stroke = new SolidColorBrush(System.Windows.Media.Color.FromRgb(16, 185, 129));
		SelectionRect.Fill = new SolidColorBrush(System.Windows.Media.Color.FromArgb(32, 16, 185, 129));
		ShowRegionToast(position.X, position.Y, $"✓ Region Selected ({num3}x{num4})");
	}

	private async void ShowRegionToast(double posX, double posY, string text)
	{
		Border border = new Border
		{
			Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(244, 15, 23, 42)),
			BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(16, 185, 129)),
			BorderThickness = new Thickness(1.5),
			CornerRadius = new CornerRadius(6.0),
			Padding = new Thickness(8.0, 4.0, 10.0, 4.0),
			IsHitTestVisible = false,
			Effect = new DropShadowEffect
			{
				Color = System.Windows.Media.Color.FromRgb(16, 185, 129),
				BlurRadius = 10.0,
				ShadowDepth = 1.0,
				Opacity = 0.5
			}
		};
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VerticalAlignment.Center
		};
		Border element = new Border
		{
			Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(16, 185, 129)),
			CornerRadius = new CornerRadius(7.0),
			Width = 15.0,
			Height = 15.0,
			Margin = new Thickness(0.0, 0.0, 6.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center,
			Child = new TextBlock
			{
				Text = "✓",
				Foreground = System.Windows.Media.Brushes.White,
				FontSize = 9.5,
				FontWeight = FontWeights.Bold,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			}
		};
		stackPanel.Children.Add(element);
		stackPanel.Children.Add(new TextBlock
		{
			Text = text,
			Foreground = System.Windows.Media.Brushes.White,
			FontSize = 11.5,
			FontWeight = FontWeights.SemiBold,
			VerticalAlignment = VerticalAlignment.Center
		});
		border.Child = stackPanel;
		double num = posX + 12.0;
		double num2 = posY + 12.0;
		if (num + 220.0 > base.ActualWidth)
		{
			num = Math.Max(10.0, posX - 230.0);
		}
		if (num2 + 40.0 > base.ActualHeight)
		{
			num2 = Math.Max(10.0, posY - 40.0);
		}
		Canvas.SetLeft(border, num);
		Canvas.SetTop(border, num2);
		HighlightCanvas.Children.Add(border);
		await Task.Delay(650);
		Close();
	}

	private void UpdateDragPath(System.Windows.Point current)
	{
		DragPathLine.X1 = _dragStartWpf.X;
		DragPathLine.Y1 = _dragStartWpf.Y;
		DragPathLine.X2 = current.X;
		DragPathLine.Y2 = current.Y;
		DragPathLine.Visibility = Visibility.Visible;
		Canvas.SetLeft(DragStartMarker, _dragStartWpf.X - 6.0);
		Canvas.SetTop(DragStartMarker, _dragStartWpf.Y - 6.0);
		DragStartMarker.Visibility = Visibility.Visible;
		Canvas.SetLeft(DragEndMarker, current.X - 6.0);
		Canvas.SetTop(DragEndMarker, current.Y - 6.0);
		DragEndMarker.Visibility = Visibility.Visible;
		double x = current.X - _dragStartWpf.X;
		double angle = Math.Atan2(current.Y - _dragStartWpf.Y, x) * 180.0 / Math.PI;
		DragArrow.RenderTransform = new RotateTransform(angle, 8.0, 7.0);
		Canvas.SetLeft(DragArrow, current.X - 8.0);
		Canvas.SetTop(DragArrow, current.Y - 7.0);
		DragArrow.Visibility = Visibility.Visible;
	}

	private void UpdateSelectionRect(System.Windows.Point current)
	{
		double length = Math.Min(_dragStartWpf.X, current.X);
		double length2 = Math.Min(_dragStartWpf.Y, current.Y);
		double val = Math.Abs(current.X - _dragStartWpf.X);
		double val2 = Math.Abs(current.Y - _dragStartWpf.Y);
		Canvas.SetLeft(SelectionRect, length);
		Canvas.SetTop(SelectionRect, length2);
		SelectionRect.Width = Math.Max(1.0, val);
		SelectionRect.Height = Math.Max(1.0, val2);
	}

	protected override void OnSourceInitialized(EventArgs e)
	{
		base.OnSourceInitialized(e);
		_selfHwnd = new WindowInteropHelper(this).Handle;
		DpiScale dpi = VisualTreeHelper.GetDpi(this);
		_virtualBounds = ScreenCapture.GetVirtualScreenBounds();
		base.Left = (double)_virtualBounds.Left / dpi.DpiScaleX;
		base.Top = (double)_virtualBounds.Top / dpi.DpiScaleY;
		base.Width = (double)_virtualBounds.Width / dpi.DpiScaleX;
		base.Height = (double)_virtualBounds.Height / dpi.DpiScaleY;
		try
		{
			_cleanSnapshot = ScreenCapture.CaptureFullScreen();
		}
		catch
		{
			_cleanSnapshot = null;
		}
	}

	private void DrawHighlight(double x, double y, double w, double h)
	{
		if (!(w < 2.0) && !(h < 2.0))
		{
			Canvas.SetLeft(HighlightRect, x);
			Canvas.SetTop(HighlightRect, y);
			HighlightRect.Width = w;
			HighlightRect.Height = h;
			HighlightRect.Visibility = Visibility.Visible;
		}
	}

	[DllImport("user32.dll")]
	private static extern int GetSystemMetrics(int nIndex);

	[DllImport("user32.dll")]
	private static extern nint WindowFromPoint(POINT pt);

	[DllImport("user32.dll")]
	private static extern nint ChildWindowFromPointEx(nint hWnd, POINT pt, CwpFlags flags);

	[DllImport("user32.dll")]
	private static extern bool GetWindowRect(nint hWnd, out RECT rect);

	[DllImport("user32.dll", CharSet = CharSet.Auto)]
	private static extern int GetClassName(nint hWnd, StringBuilder buf, int max);

	[DllImport("user32.dll", CharSet = CharSet.Auto)]
	private static extern int GetWindowText(nint hWnd, StringBuilder buf, int max);

}
