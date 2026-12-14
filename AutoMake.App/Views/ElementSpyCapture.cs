using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using AutoMake.Automation.Detection;
using AutoMake.Automation.Native;

namespace AutoMake.App.Views;

public sealed class ElementSpyCapture : Window
{
	private delegate nint LowLevelHookProc(int nCode, nint wParam, nint lParam);

	private struct POINT
	{
		public int X;

		public int Y;
	}

	private struct MSLLHOOKSTRUCT
	{
		public POINT pt;

		public uint mouseData;

		public uint flags;

		public uint time;

		public nint dwExtraInfo;
	}

	private LowLevelHookProc? _keyProc;

	private LowLevelHookProc? _mouseProc;

	private nint _keyHook;

	private nint _mouseHook;

	private bool _swallowUp;

	private bool _closed;

	private Rectangle? _highlightRect;

	private TextBlock? _highlightLabel;

	private Border? _ctrlHint;

	private Border? _banner;

	private Canvas? _canvas;

	private readonly List<DispatcherTimer> _feedbackTimers = new List<DispatcherTimer>();

	private DispatcherTimer? _pollTimer;

	private int _scrollDelta;

	private int _scrollX;

	private int _scrollY;

	private POINT? _lastPolledPoint;

	private AutomationElement? _lastHoverElement;

	private POINT _lastHoverPoint;

	private string _lastHoverLabelText = "";

	private bool _highlightBusy;

	private bool _isDraggingBanner;

	private Point _dragStartMousePos;

	private Point _dragStartBannerPos;

	private const int GWL_EXSTYLE = -20;

	private const long WS_EX_TRANSPARENT = 32L;

	private const long WS_EX_NOACTIVATE = 134217728L;

	private const long WS_EX_TOOLWINDOW = 128L;

	private const int WH_KEYBOARD_LL = 13;

	private const int WH_MOUSE_LL = 14;

	private static readonly nint WM_KEYDOWN = 256;

	private static readonly nint WM_SYSKEYDOWN = 260;

	private static readonly nint WM_LBUTTONDOWN = 513;

	private static readonly nint WM_LBUTTONUP = 514;

	private static readonly nint WM_MOUSEWHEEL = 522;

	private const int VK_ESCAPE = 27;

	private const int VK_F3 = 114;

	private const int VK_CONTROL = 17;

	public CapturedTarget? Result { get; private set; }

	public bool IsContinuousMode { get; set; }

	public bool CaptureScroll { get; set; }

	public Action<CapturedTarget>? ElementCaptured { get; set; }

	public bool LiveHighlight { get; set; }

	public ElementSpyCapture()
	{
		base.WindowStyle = WindowStyle.None;
		base.AllowsTransparency = true;
		base.Background = Brushes.Transparent;
		base.Topmost = true;
		base.ShowActivated = false;
		base.ShowInTaskbar = false;
		base.ResizeMode = ResizeMode.NoResize;
		base.WindowStartupLocation = WindowStartupLocation.Manual;
		base.Loaded += OnLoaded;
		base.Closed += delegate
		{
			Cleanup();
		};
	}

	private UIElement BuildBannerContent()
	{
		TextBlock textBlock = new TextBlock
		{
			Text = (CaptureScroll ? "Scroll to teach" : "Select an element to teach"),
			Foreground = Brushes.White,
			FontSize = 13.0,
			FontWeight = FontWeights.SemiBold,
			HorizontalAlignment = HorizontalAlignment.Center,
			Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
		};
		WrapPanel wrapPanel = new WrapPanel
		{
			HorizontalAlignment = HorizontalAlignment.Center
		};
		if (CaptureScroll)
		{
			wrapPanel.Children.Add(KeyBadge("Scroll", "Record action", "#2E7D32"));
			wrapPanel.Children.Add(KeyBadge("Esc", "Cancel", "#546E7A"));
		}
		else if (IsContinuousMode)
		{
			textBlock.Text = "⚡ Pick elements continuously";
			wrapPanel.Children.Add(KeyBadge("Click", "Pick", "#0D9488"));
			wrapPanel.Children.Add(KeyBadge("Esc", "Finish", "#2E7D32"));
		}
		else if (LiveHighlight)
		{
			wrapPanel.Children.Add(KeyBadge("Click / F3", "Select", "#2E7D32"));
			wrapPanel.Children.Add(KeyBadge("Esc", "Cancel", "#546E7A"));
		}
		else
		{
			wrapPanel.Children.Add(KeyBadge("Left Click", "Select", "#2E7D32"));
			wrapPanel.Children.Add(KeyBadge("Right Click", "Open menu / flyout", "#B8860B"));
			wrapPanel.Children.Add(KeyBadge("Esc", "Cancel", "#546E7A"));
		}
		StackPanel stackPanel = new StackPanel();
		stackPanel.Children.Add(textBlock);
		stackPanel.Children.Add(wrapPanel);
		if (CaptureScroll)
		{
			Button button = new Button
			{
				Content = "Stop recording",
				Background = new SolidColorBrush(Color.FromRgb(46, 125, 50)),
				Foreground = Brushes.White,
				BorderThickness = new Thickness(0.0),
				Padding = new Thickness(12.0, 5.0, 12.0, 5.0),
				Margin = new Thickness(8.0, 8.0, 8.0, 0.0),
				HorizontalAlignment = HorizontalAlignment.Center
			};
			button.Click += delegate
			{
				FinishScrollCapture(null, EventArgs.Empty);
			};
			stackPanel.Children.Add(button);
		}
		return stackPanel;
	}

	private static UIElement KeyBadge(string key, string meaning, string accentHex)
	{
		Color color = (Color)ColorConverter.ConvertFromString(accentHex);
		Border element = new Border
		{
			Background = new SolidColorBrush(color),
			CornerRadius = new CornerRadius(4.0),
			Padding = new Thickness(7.0, 2.0, 7.0, 2.0),
			VerticalAlignment = VerticalAlignment.Center,
			Child = new TextBlock
			{
				Text = key,
				Foreground = Brushes.White,
				FontSize = 12.0,
				FontWeight = FontWeights.Bold
			}
		};
		TextBlock element2 = new TextBlock
		{
			Text = meaning,
			Foreground = new SolidColorBrush(Color.FromRgb(207, 216, 220)),
			FontSize = 12.0,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(6.0, 0.0, 0.0, 0.0)
		};
		return new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(8.0, 4.0, 8.0, 4.0),
			Children = 
			{
				(UIElement)element,
				(UIElement)element2
			}
		};
	}

	private void OnLoaded(object sender, RoutedEventArgs e)
	{
		Border banner = new Border
		{
			Background = new SolidColorBrush(Color.FromArgb(242, 16, 24, 32)),
			CornerRadius = new CornerRadius(10.0),
			Padding = new Thickness(16.0, 12.0, 16.0, 12.0),
			IsHitTestVisible = CaptureScroll,
			Child = BuildBannerContent()
		};
		_banner = banner;
		if (LiveHighlight && !CaptureScroll)
		{
			base.Left = SystemParameters.VirtualScreenLeft;
			base.Top = SystemParameters.VirtualScreenTop;
			base.Width = SystemParameters.VirtualScreenWidth;
			base.Height = SystemParameters.VirtualScreenHeight;
			_highlightRect = new Rectangle
			{
				Stroke = new SolidColorBrush(Color.FromRgb(33, 150, 243)),
				StrokeThickness = 2.0,
				Fill = new SolidColorBrush(Color.FromArgb(64, 33, 150, 243)),
				Visibility = Visibility.Collapsed,
				IsHitTestVisible = false
			};
			_highlightLabel = new TextBlock
			{
				Foreground = Brushes.White,
				Background = new SolidColorBrush(Color.FromRgb(33, 150, 243)),
				FontSize = 11.0,
				Padding = new Thickness(5.0, 2.0, 5.0, 2.0),
				Visibility = Visibility.Collapsed,
				IsHitTestVisible = false
			};
			_ctrlHint = new Border
			{
				Background = new SolidColorBrush(Color.FromRgb(184, 134, 11)),
				CornerRadius = new CornerRadius(4.0),
				Padding = new Thickness(7.0, 3.0, 7.0, 3.0),
				Visibility = Visibility.Collapsed,
				IsHitTestVisible = false,
				Child = new TextBlock
				{
					Text = "Ctrl+Click to open menu / flyout",
					Foreground = Brushes.White,
					FontSize = 11.0,
					FontWeight = FontWeights.Bold
				}
			};
			banner.Loaded += delegate
			{
				double actualWidth = banner.ActualWidth;
				double length = Math.Max(0.0, (SystemParameters.PrimaryScreenWidth - actualWidth) / 2.0);
				Canvas.SetLeft(banner, length);
				Canvas.SetTop(banner, 24.0);
			};
			Canvas canvas = new Canvas
			{
				IsHitTestVisible = false
			};
			canvas.Children.Add(_highlightRect);
			canvas.Children.Add(_highlightLabel);
			canvas.Children.Add(_ctrlHint);
			canvas.Children.Add(banner);
			_canvas = canvas;
			Grid grid = new Grid
			{
				IsHitTestVisible = false
			};
			grid.Children.Add(canvas);
			base.Content = grid;
			_pollTimer = new DispatcherTimer(DispatcherPriority.Render)
			{
				Interval = TimeSpan.FromMilliseconds(30.0)
			};
			_pollTimer.Tick += delegate
			{
				UpdateHighlight();
			};
		}
		else
		{
			base.Width = 700.0;
			base.Height = 52.0;
			base.Content = banner;
			base.Left = Math.Max(0.0, (SystemParameters.PrimaryScreenWidth - base.Width) / 2.0);
			base.Top = 24.0;
		}
		nint handle = new WindowInteropHelper(this).Handle;
		long num = ((IntPtr)GetWindowLongPtr(handle, -20)).ToInt64();
		SetWindowLongPtr(handle, -20, new IntPtr(num | (CaptureScroll ? 0 : 32) | 0x8000000 | 0x80));
		nint moduleHandle = GetModuleHandle(null);
		_keyProc = KeyHookProc;
		_mouseProc = MouseHookProc;
		_keyHook = SetWindowsHookEx(13, _keyProc, moduleHandle, 0u);
		_mouseHook = SetWindowsHookEx(14, _mouseProc, moduleHandle, 0u);
		_pollTimer?.Start();
	}

	private void UpdateHighlight()
	{
		if (_closed || _highlightRect == null || _highlightLabel == null || !GetCursorPos(out var pt))
		{
			return;
		}
		if (LiveHighlight && _banner != null)
		{
			double left = Canvas.GetLeft(_banner);
			double top = Canvas.GetTop(_banner);
			double num = (double)pt.X - base.Left;
			double num2 = (double)pt.Y - base.Top;
			if (num >= left - 20.0 && num <= left + _banner.ActualWidth + 20.0 && num2 >= top - 20.0 && num2 <= top + _banner.ActualHeight + 20.0)
			{
				_banner.Opacity = 0.15;
			}
			else
			{
				_banner.Opacity = 1.0;
			}
		}
		POINT? lastPolledPoint = _lastPolledPoint;
		if (lastPolledPoint.HasValue)
		{
			POINT valueOrDefault = lastPolledPoint.GetValueOrDefault();
			if (valueOrDefault.X == pt.X && valueOrDefault.Y == pt.Y)
			{
				return;
			}
		}
		_lastPolledPoint = pt;
		if (_highlightBusy)
		{
			return;
		}
		_highlightBusy = true;
		Task.Run(delegate
		{
			AutomationElement el = null;
			Rect rect = Rect.Empty;
			string name = "";
			bool onTaskbar = Win32Api.IsTaskbarPoint(pt.X, pt.Y);
			try
			{
				CapturedTarget capturedTarget = new CapturedTarget();
				UiaProbe.Fill(pt.X, pt.Y, capturedTarget);
				if (capturedTarget.BoundingRect.Width > 0 && capturedTarget.BoundingRect.Height > 0)
				{
					rect = new Rect(capturedTarget.BoundingRect.Left, capturedTarget.BoundingRect.Top, capturedTarget.BoundingRect.Width, capturedTarget.BoundingRect.Height);
					name = capturedTarget.ElementName;
				}
				if (rect.IsEmpty)
				{
					el = UiaTreeSearch.FindDeepest(new Point(pt.X, pt.Y));
					if (el != null)
					{
						rect = el.Current.BoundingRectangle;
						name = el.Current.Name ?? "";
					}
				}
			}
			catch
			{
				el = null;
			}
			base.Dispatcher.BeginInvoke((Action)delegate
			{
				ApplyHighlight(pt, el, rect, name, onTaskbar);
				_highlightBusy = false;
			});
		});
	}

	private void ApplyHighlight(POINT pt, AutomationElement? el, Rect rect, string name, bool onTaskbar)
	{
		if (_closed || _highlightRect == null || _highlightLabel == null)
		{
			return;
		}
		if (_ctrlHint != null)
		{
			_ctrlHint.Visibility = ((!onTaskbar) ? Visibility.Collapsed : Visibility.Visible);
		}
		double num = Math.Max(1.0, SystemParameters.VirtualScreenWidth);
		double num2 = Math.Max(1.0, SystemParameters.VirtualScreenHeight);
		bool flag = (rect.Width >= num && rect.Height >= num2) || (rect.Width >= num * 0.95 && rect.Height >= num2 * 0.95);
		if (rect.IsEmpty || rect.Width <= 0.0 || rect.Height <= 0.0 || flag)
		{
			_lastHoverElement = null;
			if (LiveHighlight && flag)
			{
				double num3 = 24.0;
				Point point = PointFromScreen(new Point((double)pt.X - num3 / 2.0, (double)pt.Y - num3 / 2.0));
				Canvas.SetLeft(_highlightRect, point.X);
				Canvas.SetTop(_highlightRect, point.Y);
				_highlightRect.Width = num3;
				_highlightRect.Height = num3;
				_highlightRect.Visibility = Visibility.Visible;
				_highlightLabel.Text = "(UI element container)";
				_lastHoverLabelText = "(UI element container)";
				Canvas.SetLeft(_highlightLabel, point.X);
				Canvas.SetTop(_highlightLabel, Math.Max(0.0, point.Y - 20.0));
				_highlightLabel.Visibility = Visibility.Visible;
			}
			else
			{
				_highlightRect.Visibility = Visibility.Collapsed;
				_highlightLabel.Visibility = Visibility.Collapsed;
			}
			return;
		}
		_lastHoverElement = el;
		_lastHoverPoint = pt;
		Point point2 = PointFromScreen(new Point(rect.Left, rect.Top));
		Point point3 = PointFromScreen(new Point(rect.Right, rect.Bottom));
		Canvas.SetLeft(_highlightRect, point2.X);
		Canvas.SetTop(_highlightRect, point2.Y);
		_highlightRect.Width = Math.Max(1.0, point3.X - point2.X);
		_highlightRect.Height = Math.Max(1.0, point3.Y - point2.Y);
		_highlightRect.Visibility = Visibility.Visible;
		_highlightLabel.Text = (UiaTreeSearch.HasMeaningfulName(name) ? name : "(no text)");
		_lastHoverLabelText = _highlightLabel.Text;
		Canvas.SetLeft(_highlightLabel, point2.X);
		Canvas.SetTop(_highlightLabel, Math.Max(0.0, point2.Y - 20.0));
		_highlightLabel.Visibility = Visibility.Visible;
		if (_ctrlHint != null && onTaskbar)
		{
			Canvas.SetLeft(_ctrlHint, point2.X);
			Canvas.SetTop(_ctrlHint, Math.Max(0.0, point2.Y - 44.0));
		}
	}

	private nint KeyHookProc(int code, nint wParam, nint lParam)
	{
		if (code >= 0 && (wParam == WM_KEYDOWN || wParam == WM_SYSKEYDOWN))
		{
			int num = Marshal.ReadInt32(lParam);
			if (num == 27)
			{
				Finish(null);
				return 1;
			}
			if (CaptureScroll && num == 114)
			{
				FinishScrollCapture(null, EventArgs.Empty);
				return 1;
			}
		}
		return CallNextHookEx(_keyHook, code, wParam, lParam);
	}

	private nint MouseHookProc(int code, nint wParam, nint lParam)
	{
		if (code >= 0 && !_closed)
		{
			MSLLHOOKSTRUCT mSLLHOOKSTRUCT = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
			POINT pt = mSLLHOOKSTRUCT.pt;
			if (wParam == 512)
			{
				if (_isDraggingBanner && _banner != null)
				{
					double newLeft = _dragStartBannerPos.X + ((double)pt.X - _dragStartMousePos.X);
					double newTop = _dragStartBannerPos.Y + ((double)pt.Y - _dragStartMousePos.Y);
					base.Dispatcher.Invoke(delegate
					{
						Canvas.SetLeft(_banner, newLeft);
						Canvas.SetTop(_banner, newTop);
					});
					return 1;
				}
				return CallNextHookEx(_mouseHook, code, wParam, lParam);
			}
			if (CaptureScroll && wParam == WM_MOUSEWHEEL)
			{
				CaptureScrollAt(pt.X, pt.Y, (short)(mSLLHOOKSTRUCT.mouseData >> 16));
				return CallNextHookEx(_mouseHook, code, wParam, lParam);
			}
			bool flag = (GetAsyncKeyState(17) & 0x8000) != 0;
			if (wParam == WM_LBUTTONDOWN && !flag)
			{
				if (_banner != null && LiveHighlight && base.Dispatcher.Invoke(delegate
				{
					double num = Canvas.GetLeft(_banner);
					double num2 = Canvas.GetTop(_banner);
					if (double.IsNaN(num))
					{
						num = Math.Max(0.0, (SystemParameters.PrimaryScreenWidth - _banner.ActualWidth) / 2.0);
					}
					if (double.IsNaN(num2))
					{
						num2 = 24.0;
					}
					double num3 = (double)pt.X - base.Left;
					double num4 = (double)pt.Y - base.Top;
					return num3 >= num && num3 <= num + _banner.ActualWidth && num4 >= num2 && num4 <= num2 + _banner.ActualHeight;
				}))
				{
					_isDraggingBanner = true;
					_dragStartMousePos = new Point(pt.X, pt.Y);
					base.Dispatcher.Invoke(delegate
					{
						double num = Canvas.GetLeft(_banner);
						double num2 = Canvas.GetTop(_banner);
						if (double.IsNaN(num))
						{
							num = Math.Max(0.0, (SystemParameters.PrimaryScreenWidth - _banner.ActualWidth) / 2.0);
						}
						if (double.IsNaN(num2))
						{
							num2 = 24.0;
						}
						_dragStartBannerPos = new Point(num, num2);
					});
					return 1;
				}
				CaptureAt(pt.X, pt.Y);
				if (IsContinuousMode)
				{
					return CallNextHookEx(_mouseHook, code, wParam, lParam);
				}
				_swallowUp = true;
				return 1;
			}
			if (wParam == WM_LBUTTONUP)
			{
				if (_isDraggingBanner)
				{
					_isDraggingBanner = false;
					return 1;
				}
				if (_swallowUp)
				{
					_swallowUp = false;
					return 1;
				}
			}
		}
		return CallNextHookEx(_mouseHook, code, wParam, lParam);
	}

	private async void CaptureAt(int x, int y)
	{
		if (!_closed)
		{
			CapturedTarget capturedTarget = await base.Dispatcher.InvokeAsync(() => BuildTarget(x, y));
			if (IsContinuousMode)
			{
				ElementCaptured?.Invoke(capturedTarget);
			}
			else
			{
				Finish(capturedTarget);
			}
		}
	}

	private void CaptureScrollAt(int x, int y, int delta)
	{
		if (_closed || delta == 0)
		{
			return;
		}
		base.Dispatcher.Invoke(delegate
		{
			if (!_closed)
			{
				_scrollX = x;
				_scrollY = y;
				_scrollDelta += delta;
			}
		});
	}

	private void FinishScrollCapture(object? sender, EventArgs e)
	{
		if (!_closed && _scrollDelta != 0)
		{
			CapturedTarget capturedTarget = BuildTarget(_scrollX, _scrollY);
			capturedTarget.ScrollDelta = _scrollDelta;
			Finish(capturedTarget);
		}
	}

	private CapturedTarget BuildTarget(int x, int y)
	{
		CapturedTarget capturedTarget = new CapturedTarget
		{
			X = x,
			Y = y,
			HoverName = _lastHoverLabelText
		};
		nint num = WindowFromPoint(new POINT
		{
			X = x,
			Y = y
		});
		if (num != IntPtr.Zero)
		{
			Win32Api.GetWindowThreadProcessId(num, out var lpdwProcessId);
			if (lpdwProcessId == (uint)Environment.ProcessId)
			{
				num = Win32Api.FindExternalWindowAtPoint(x, y);
			}
		}
		if (num != IntPtr.Zero)
		{
			StringBuilder stringBuilder = new StringBuilder(256);
			GetClassName(num, stringBuilder, 256);
			capturedTarget.ClassName = stringBuilder.ToString();
		}
		if (_lastHoverElement != null)
		{
			try
			{
				if (_lastHoverElement.Current.ProcessId == Environment.ProcessId)
				{
					_lastHoverElement = null;
				}
			}
			catch
			{
				_lastHoverElement = null;
			}
		}
		if (_lastHoverElement != null && Math.Abs(_lastHoverPoint.X - x) <= 2 && Math.Abs(_lastHoverPoint.Y - y) <= 2)
		{
			UiaProbe.FillFromElement(_lastHoverElement, capturedTarget);
		}
		else
		{
			UiaProbe.Fill(x, y, capturedTarget);
		}
		if (capturedTarget.BoundingRect.Width > 0 && capturedTarget.BoundingRect.Height > 0)
		{
			capturedTarget.Width = capturedTarget.BoundingRect.Width;
			capturedTarget.Height = capturedTarget.BoundingRect.Height;
		}
		else
		{
			capturedTarget.Width = 120;
			capturedTarget.Height = 32;
		}
		return capturedTarget;
	}

	private void Finish(CapturedTarget? result)
	{
		if (!_closed)
		{
			Result = result;
			Close();
		}
	}

	public void ShowClickFeedback(int screenX, int screenY, string text, bool isSuccess = true)
	{
		if (_closed)
		{
			return;
		}
		if (!base.Dispatcher.CheckAccess())
		{
			base.Dispatcher.BeginInvoke((Action)delegate
			{
				ShowClickFeedback(screenX, screenY, text, isSuccess);
			});
		}
		else
		{
			if (_canvas == null)
			{
				return;
			}
			Point point;
			try
			{
				point = PointFromScreen(new Point(screenX, screenY));
			}
			catch
			{
				return;
			}
			double num = ((_canvas.ActualWidth > 0.0) ? _canvas.ActualWidth : SystemParameters.VirtualScreenWidth);
			double num2 = ((_canvas.ActualHeight > 0.0) ? _canvas.ActualHeight : SystemParameters.VirtualScreenHeight);
			Ellipse ripple = new Ellipse
			{
				Width = 16.0,
				Height = 16.0,
				Stroke = new SolidColorBrush(isSuccess ? Color.FromRgb(16, 185, 129) : Color.FromRgb(245, 158, 11)),
				StrokeThickness = 2.0,
				Fill = new SolidColorBrush(isSuccess ? Color.FromArgb(64, 16, 185, 129) : Color.FromArgb(64, 245, 158, 11)),
				IsHitTestVisible = false,
				RenderTransformOrigin = new Point(0.5, 0.5)
			};
			ScaleTransform scaleTransform = new ScaleTransform(1.0, 1.0);
			ripple.RenderTransform = scaleTransform;
			Canvas.SetLeft(ripple, point.X - 8.0);
			Canvas.SetTop(ripple, point.Y - 8.0);
			_canvas.Children.Add(ripple);
			DoubleAnimation animation = new DoubleAnimation(1.0, 2.5, TimeSpan.FromMilliseconds(280.0))
			{
				EasingFunction = new QuadraticEase
				{
					EasingMode = EasingMode.EaseOut
				}
			};
			DoubleAnimation doubleAnimation = new DoubleAnimation(0.9, 0.0, TimeSpan.FromMilliseconds(280.0));
			doubleAnimation.Completed += delegate
			{
				_canvas?.Children.Remove(ripple);
			};
			scaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
			scaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
			ripple.BeginAnimation(UIElement.OpacityProperty, doubleAnimation);
			Border popup = new Border
			{
				Background = new SolidColorBrush(Color.FromArgb(244, 15, 23, 42)),
				BorderBrush = new SolidColorBrush(isSuccess ? Color.FromRgb(16, 185, 129) : Color.FromRgb(245, 158, 11)),
				BorderThickness = new Thickness(1.5),
				CornerRadius = new CornerRadius(6.0),
				Padding = new Thickness(8.0, 4.0, 10.0, 4.0),
				IsHitTestVisible = false,
				Effect = new DropShadowEffect
				{
					Color = (isSuccess ? Color.FromRgb(16, 185, 129) : Color.FromRgb(245, 158, 11)),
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
				Background = new SolidColorBrush(isSuccess ? Color.FromRgb(16, 185, 129) : Color.FromRgb(245, 158, 11)),
				CornerRadius = new CornerRadius(7.0),
				Width = 15.0,
				Height = 15.0,
				Margin = new Thickness(0.0, 0.0, 6.0, 0.0),
				VerticalAlignment = VerticalAlignment.Center,
				Child = new TextBlock
				{
					Text = (isSuccess ? "✓" : "!"),
					Foreground = Brushes.White,
					FontSize = 9.5,
					FontWeight = FontWeights.Bold,
					HorizontalAlignment = HorizontalAlignment.Center,
					VerticalAlignment = VerticalAlignment.Center
				}
			};
			stackPanel.Children.Add(element);
			TextBlock element2 = new TextBlock
			{
				Text = text,
				Foreground = Brushes.White,
				FontSize = 11.5,
				FontWeight = FontWeights.SemiBold,
				VerticalAlignment = VerticalAlignment.Center,
				TextTrimming = TextTrimming.CharacterEllipsis,
				MaxWidth = 240.0
			};
			stackPanel.Children.Add(element2);
			popup.Child = stackPanel;
			double num3 = point.X + 16.0;
			double num4 = point.Y - 32.0;
			if (num3 + 260.0 > num - 10.0)
			{
				num3 = Math.Max(10.0, point.X - 260.0);
			}
			if (num3 < 10.0)
			{
				num3 = 10.0;
			}
			if (num4 < 10.0)
			{
				num4 = point.Y + 20.0;
			}
			if (num4 + 40.0 > num2 - 10.0)
			{
				num4 = Math.Max(10.0, point.Y - 40.0);
			}
			Canvas.SetLeft(popup, num3);
			Canvas.SetTop(popup, num4);
			_canvas.Children.Add(popup);
			popup.Opacity = 0.0;
			TranslateTransform translate = new TranslateTransform(0.0, 5.0);
			popup.RenderTransform = translate;
			DoubleAnimation animation2 = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(100.0));
			DoubleAnimation animation3 = new DoubleAnimation(5.0, 0.0, TimeSpan.FromMilliseconds(100.0))
			{
				EasingFunction = new QuadraticEase
				{
					EasingMode = EasingMode.EaseOut
				}
			};
			popup.BeginAnimation(UIElement.OpacityProperty, animation2);
			translate.BeginAnimation(TranslateTransform.YProperty, animation3);
			DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Normal, base.Dispatcher)
			{
				Interval = TimeSpan.FromMilliseconds(700.0)
			};
			lock (_feedbackTimers)
			{
				_feedbackTimers.Add(timer);
			}
			timer.Tick += delegate
			{
				timer.Stop();
				lock (_feedbackTimers)
				{
					_feedbackTimers.Remove(timer);
				}
				if (!_closed && _canvas != null)
				{
					DoubleAnimation doubleAnimation2 = new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(180.0));
					DoubleAnimation animation4 = new DoubleAnimation(0.0, -5.0, TimeSpan.FromMilliseconds(180.0));
					doubleAnimation2.Completed += delegate
					{
						_canvas?.Children.Remove(popup);
					};
					popup.BeginAnimation(UIElement.OpacityProperty, doubleAnimation2);
					translate.BeginAnimation(TranslateTransform.YProperty, animation4);
				}
			};
			timer.Start();
		}
	}

	private void Cleanup()
	{
		_closed = true;
		_pollTimer?.Stop();
		lock (_feedbackTimers)
		{
			foreach (DispatcherTimer feedbackTimer in _feedbackTimers)
			{
				feedbackTimer.Stop();
			}
			_feedbackTimers.Clear();
		}
		_canvas = null;
		if (_keyHook != IntPtr.Zero)
		{
			UnhookWindowsHookEx(_keyHook);
			_keyHook = IntPtr.Zero;
		}
		if (_mouseHook != IntPtr.Zero)
		{
			UnhookWindowsHookEx(_mouseHook);
			_mouseHook = IntPtr.Zero;
		}
	}

	[DllImport("user32.dll")]
	private static extern short GetAsyncKeyState(int vKey);

	[DllImport("user32.dll")]
	private static extern nint WindowFromPoint(POINT p);

	[DllImport("user32.dll")]
	private static extern bool GetCursorPos(out POINT p);

	[DllImport("user32.dll", CharSet = CharSet.Auto)]
	private static extern int GetClassName(nint h, StringBuilder buf, int max);

	[DllImport("user32.dll", SetLastError = true)]
	private static extern nint GetWindowLongPtr(nint h, int i);

	[DllImport("user32.dll", SetLastError = true)]
	private static extern nint SetWindowLongPtr(nint h, int i, nint v);

	[DllImport("user32.dll", SetLastError = true)]
	private static extern nint SetWindowsHookEx(int id, LowLevelHookProc proc, nint hMod, uint thread);

	[DllImport("user32.dll", SetLastError = true)]
	private static extern bool UnhookWindowsHookEx(nint h);

	[DllImport("user32.dll")]
	private static extern nint CallNextHookEx(nint h, int code, nint w, nint l);

	[DllImport("kernel32.dll", CharSet = CharSet.Auto)]
	private static extern nint GetModuleHandle(string? name);
}
