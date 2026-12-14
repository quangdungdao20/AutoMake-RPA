using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using AutoMake.Automation.Native;

namespace AutoMake.Automation.Actions;

public static class RuntimeClickIndicator
{
	private const int GWL_EXSTYLE = -20;

	private const int WS_EX_TRANSPARENT = 32;

	private const int WS_EX_TOOLWINDOW = 128;

	private const int WS_EX_NOACTIVATE = 134217728;

	[DllImport("user32.dll")]
	private static extern int GetWindowLong(nint hwnd, int index);

	[DllImport("user32.dll")]
	private static extern int SetWindowLong(nint hwnd, int index, int newStyle);

	public static async Task MoveCursorAndShowAsync(int x, int y, CancellationToken ct = default(CancellationToken))
	{
		Win32Api.SendAbsoluteMove(x, y);
		for (int attempt = 0; attempt < 20; attempt++)
		{
			ct.ThrowIfCancellationRequested();
			if (Win32Api.GetCursorPos(out var lpPoint) && Math.Abs(lpPoint.X - x) <= 4 && Math.Abs(lpPoint.Y - y) <= 4)
			{
				break;
			}
			await Task.Delay(5, ct);
		}
		Show(x, y);
	}

	public static void ShowAtCursor()
	{
		if (Win32Api.GetCursorPos(out var lpPoint))
		{
			Show(lpPoint.X, lpPoint.Y);
		}
	}

	public static void Show(int x, int y)
	{
		Thread thread = new Thread((ThreadStart)delegate
		{
			try
			{
				Window win = new Window
				{
					WindowStyle = WindowStyle.None,
					AllowsTransparency = true,
					Background = Brushes.Transparent,
					Topmost = true,
					ShowActivated = false,
					ShowInTaskbar = false,
					ResizeMode = ResizeMode.NoResize,
					Width = 80.0,
					Height = 80.0,
					Left = x - 40,
					Top = y - 40,
					IsHitTestVisible = false
				};
				win.SourceInitialized += delegate
				{
					nint handle = new WindowInteropHelper(win).Handle;
					int windowLong = GetWindowLong(handle, -20);
					SetWindowLong(handle, -20, windowLong | 0x20 | 0x80 | 0x8000000);
				};
				Grid grid = new Grid
				{
					IsHitTestVisible = false
				};
				Ellipse circle = new Ellipse
				{
					Width = 10.0,
					Height = 10.0,
					Stroke = new SolidColorBrush(Color.FromRgb(byte.MaxValue, 193, 7)),
					StrokeThickness = 3.0,
					Fill = new SolidColorBrush(Color.FromArgb(40, byte.MaxValue, 193, 7)),
					HorizontalAlignment = HorizontalAlignment.Center,
					VerticalAlignment = VerticalAlignment.Center,
					RenderTransform = new ScaleTransform(1.0, 1.0),
					RenderTransformOrigin = new Point(0.5, 0.5)
				};
				grid.Children.Add(circle);
				win.Content = grid;
				win.Loaded += delegate
				{
					DoubleAnimation animation = new DoubleAnimation(1.0, 5.0, TimeSpan.FromMilliseconds(400.0))
					{
						EasingFunction = new CubicEase
						{
							EasingMode = EasingMode.EaseOut
						}
					};
					DoubleAnimation animation2 = new DoubleAnimation(1.0, 5.0, TimeSpan.FromMilliseconds(400.0))
					{
						EasingFunction = new CubicEase
						{
							EasingMode = EasingMode.EaseOut
						}
					};
					DoubleAnimation doubleAnimation = new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(400.0))
					{
						EasingFunction = new ExponentialEase
						{
							EasingMode = EasingMode.EaseIn
						}
					};
					doubleAnimation.Completed += delegate
					{
						win.Close();
					};
					circle.RenderTransform.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
					circle.RenderTransform.BeginAnimation(ScaleTransform.ScaleYProperty, animation2);
					circle.BeginAnimation(UIElement.OpacityProperty, doubleAnimation);
				};
				win.Show();
				Dispatcher.Run();
			}
			catch
			{
			}
		});
		thread.SetApartmentState(ApartmentState.STA);
		thread.IsBackground = true;
		thread.Start();
	}
}
