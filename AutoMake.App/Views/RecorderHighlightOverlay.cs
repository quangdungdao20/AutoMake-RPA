using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;

namespace AutoMake.App.Views;

public sealed class RecorderHighlightOverlay : Window
{
	private nint _hwnd = IntPtr.Zero;

	private readonly Canvas _canvas;

	private readonly System.Windows.Shapes.Rectangle _borderRect;

	private readonly Border _shortcutHint;

	private readonly TextBlock _shortcutHintText;

	private readonly Line _dragPathLine;

	private readonly Ellipse _dragStartMarker;

	private readonly Ellipse _dragEndMarker;

	private readonly Polygon _dragArrow;

	private const int GWL_EXSTYLE = -20;

	private const int WS_EX_TRANSPARENT = 32;

	private const int WS_EX_TOOLWINDOW = 128;

	private const int WS_EX_NOACTIVATE = 134217728;

	public RecorderHighlightOverlay()
	{
		base.WindowStyle = WindowStyle.None;
		base.AllowsTransparency = true;
		base.Background = System.Windows.Media.Brushes.Transparent;
		base.Topmost = true;
		base.ShowInTaskbar = false;
		base.ShowActivated = false;
		base.Focusable = false;
		base.ResizeMode = ResizeMode.NoResize;
		base.Left = SystemParameters.VirtualScreenLeft;
		base.Top = SystemParameters.VirtualScreenTop;
		base.Width = SystemParameters.VirtualScreenWidth;
		base.Height = SystemParameters.VirtualScreenHeight;
		_canvas = new Canvas
		{
			Background = System.Windows.Media.Brushes.Transparent
		};
		_borderRect = new System.Windows.Shapes.Rectangle
		{
			Stroke = new SolidColorBrush(System.Windows.Media.Color.FromRgb(229, 57, 53)),
			StrokeThickness = 2.0,
			Visibility = Visibility.Collapsed
		};
		_shortcutHintText = new TextBlock
		{
			Foreground = System.Windows.Media.Brushes.White,
			FontSize = 11.0,
			FontWeight = FontWeights.SemiBold
		};
		_shortcutHint = new Border
		{
			Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(21, 101, 192)),
			CornerRadius = new CornerRadius(4.0),
			Padding = new Thickness(7.0, 3.0, 7.0, 3.0),
			Visibility = Visibility.Collapsed,
			IsHitTestVisible = false,
			Child = _shortcutHintText
		};
		_dragPathLine = new Line
		{
			Stroke = new SolidColorBrush(System.Windows.Media.Color.FromRgb(66, 165, 245)),
			StrokeThickness = 3.0,
			StrokeStartLineCap = PenLineCap.Round,
			StrokeEndLineCap = PenLineCap.Round,
			Visibility = Visibility.Collapsed,
			IsHitTestVisible = false
		};
		_dragStartMarker = new Ellipse
		{
			Width = 12.0,
			Height = 12.0,
			Fill = new SolidColorBrush(System.Windows.Media.Color.FromRgb(67, 160, 71)),
			Stroke = System.Windows.Media.Brushes.White,
			StrokeThickness = 1.5,
			Visibility = Visibility.Collapsed,
			IsHitTestVisible = false
		};
		_dragEndMarker = new Ellipse
		{
			Width = 12.0,
			Height = 12.0,
			Fill = new SolidColorBrush(System.Windows.Media.Color.FromRgb(byte.MaxValue, 112, 67)),
			Stroke = System.Windows.Media.Brushes.White,
			StrokeThickness = 1.5,
			Visibility = Visibility.Collapsed,
			IsHitTestVisible = false
		};
		_dragArrow = new Polygon
		{
			Points = new PointCollection
			{
				new System.Windows.Point(0.0, 0.0),
				new System.Windows.Point(16.0, 7.0),
				new System.Windows.Point(0.0, 14.0)
			},
			Fill = new SolidColorBrush(System.Windows.Media.Color.FromRgb(byte.MaxValue, 112, 67)),
			Visibility = Visibility.Collapsed,
			IsHitTestVisible = false
		};
		_canvas.Children.Add(_borderRect);
		_canvas.Children.Add(_shortcutHint);
		_canvas.Children.Add(_dragPathLine);
		_canvas.Children.Add(_dragStartMarker);
		_canvas.Children.Add(_dragEndMarker);
		_canvas.Children.Add(_dragArrow);
		base.Content = _canvas;
		base.Loaded += delegate
		{
			WindowInteropHelper windowInteropHelper = new WindowInteropHelper(this);
			_hwnd = windowInteropHelper.Handle;
			int windowLong = GetWindowLong(_hwnd, -20);
			SetWindowLong(_hwnd, -20, windowLong | 0x20 | 0x80 | 0x8000000);
		};
	}

	public void UpdateHighlight(System.Drawing.Rectangle rect, string? shortcutHint = null)
	{
		if (rect.IsEmpty)
		{
			ClearHighlight();
			return;
		}
		System.Windows.Point point = PointFromScreen(new System.Windows.Point(rect.Left, rect.Top));
		System.Windows.Point point2 = PointFromScreen(new System.Windows.Point(rect.Right, rect.Bottom));
		double x = point.X;
		double y = point.Y;
		double width = point2.X - point.X;
		double height = point2.Y - point.Y;
		Canvas.SetLeft(_borderRect, x);
		Canvas.SetTop(_borderRect, y);
		_borderRect.Width = width;
		_borderRect.Height = height;
		_borderRect.Visibility = Visibility.Visible;
		if (_hwnd == IntPtr.Zero)
		{
			WindowInteropHelper windowInteropHelper = new WindowInteropHelper(this);
			_hwnd = windowInteropHelper.Handle;
		}
		if (_hwnd != IntPtr.Zero)
		{
			SetWindowPos(_hwnd, new IntPtr(-1), 0, 0, 0, 0, 19u);
		}
		if (string.IsNullOrWhiteSpace(shortcutHint))
		{
			_shortcutHint.Visibility = Visibility.Collapsed;
			return;
		}
		_shortcutHintText.Text = shortcutHint;
		Canvas.SetLeft(_shortcutHint, x);
		Canvas.SetTop(_shortcutHint, Math.Max(0.0, y - 28.0));
		_shortcutHint.Visibility = Visibility.Visible;
	}

	public void ShowDragPath(int sourceX, int sourceY, int destinationX, int destinationY)
	{
		ClearHighlight();
		System.Windows.Point point = PointFromScreen(new System.Windows.Point(sourceX, sourceY));
		System.Windows.Point point2 = PointFromScreen(new System.Windows.Point(destinationX, destinationY));
		double x = point.X;
		double y = point.Y;
		double x2 = point2.X;
		double y2 = point2.Y;
		_dragPathLine.X1 = x;
		_dragPathLine.Y1 = y;
		_dragPathLine.X2 = x2;
		_dragPathLine.Y2 = y2;
		_dragPathLine.Visibility = Visibility.Visible;
		Canvas.SetLeft(_dragStartMarker, x - 6.0);
		Canvas.SetTop(_dragStartMarker, y - 6.0);
		_dragStartMarker.Visibility = Visibility.Visible;
		Canvas.SetLeft(_dragEndMarker, x2 - 6.0);
		Canvas.SetTop(_dragEndMarker, y2 - 6.0);
		_dragEndMarker.Visibility = Visibility.Visible;
		double angle = Math.Atan2(y2 - y, x2 - x) * 180.0 / Math.PI;
		_dragArrow.RenderTransform = new RotateTransform(angle, 8.0, 7.0);
		Canvas.SetLeft(_dragArrow, x2 - 8.0);
		Canvas.SetTop(_dragArrow, y2 - 7.0);
		_dragArrow.Visibility = Visibility.Visible;
	}

	public void ClearDragPath()
	{
		_dragPathLine.Visibility = Visibility.Collapsed;
		_dragStartMarker.Visibility = Visibility.Collapsed;
		_dragEndMarker.Visibility = Visibility.Collapsed;
		_dragArrow.Visibility = Visibility.Collapsed;
	}

	public void ClearHighlight()
	{
		_borderRect.Visibility = Visibility.Collapsed;
		_shortcutHint.Visibility = Visibility.Collapsed;
	}

	[DllImport("user32.dll")]
	private static extern int GetWindowLong(nint hwnd, int index);

	[DllImport("user32.dll")]
	private static extern int SetWindowLong(nint hwnd, int index, int newStyle);

	[DllImport("user32.dll", SetLastError = true)]
	private static extern bool SetWindowPos(nint hWnd, nint hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
}
