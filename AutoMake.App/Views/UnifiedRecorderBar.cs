using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using MaterialDesignThemes.Wpf;
using Microsoft.Win32;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Models;
using AutoMake.Automation.Actions;
using AutoMake.Automation.Detection;
using AutoMake.Automation.Native;
using AutoMake.App.Infrastructure;

namespace AutoMake.App.Views;

public sealed class UnifiedRecorderBar : Window
{
	private enum GetDataTeachingMode
	{
		PickElement,
		DrawRegion,
		MultiData,
		WaitForImage
	}

	private struct KBDLLHOOKSTRUCT
	{
		public uint vkCode;

		public uint scanCode;

		public uint flags;

		public uint time;

		public nint dwExtraInfo;
	}

	private struct MSLLHOOKSTRUCT
	{
		public POINT pt;

		public uint mouseData;

		public uint flags;

		public uint time;

		public nint dwExtraInfo;
	}

	private struct POINT
	{
		public int X;

		public int Y;
	}

	private struct RECT
	{
		public int left;

		public int top;

		public int right;

		public int bottom;
	}

	private delegate nint LowLevelHookProc(int nCode, nint wParam, nint lParam);

	private struct GUITHREADINFO
	{
		public int cbSize;

		public int flags;

		public nint hwndActive;

		public nint hwndFocus;

		public nint hwndCapture;

		public nint hwndMenuOwner;

		public nint hwndMoveSize;

		public nint hwndCaret;

		public RECT rcCaret;
	}

	private delegate bool EnumWindowsProc(nint hWnd, nint lParam);

	private readonly TextBlock _statusText;

	private readonly StringBuilder _textBuffer = new StringBuilder();

	private bool _closed;

	private bool _clearFirst;

	private nint _lastExternalWindow = IntPtr.Zero;

	private RecordedStepData? _scrollStep;

	private int _scrollDelta;

	private DateTime _lastActionTime = DateTime.Now;

	private DateTime? _firstKeyTime;

	private DateTime? _lastKeyTime;

	private bool _isBarActive;

	private bool _isTypingSessionActive;

	private RecordedStepData? _activeTypingStep;

	private AutomationElement? _activeTextElement;

	private nint _activeTextHwnd = IntPtr.Zero;

	private CapturedTarget? _activeTextTarget;

	private CapturedTarget? _lastClickedTarget;

	private nint _lastClickedHwnd = IntPtr.Zero;

	private string? _initialControlText;

	private LowLevelHookProc? _keyProc;

	private LowLevelHookProc? _mouseProc;

	private nint _keyHook = IntPtr.Zero;

	private nint _mouseHook = IntPtr.Zero;

	private readonly DispatcherTimer _hoverTimer;

	private readonly DispatcherTimer _typingFlushTimer;

	private POINT _lastHoverPoint;

	private string _lastHoverIdentity = "";

	private string _lastHoverElementName = "";

	private CapturedTarget? _lastNamedHoverTarget;

	private DateTime _lastNamedHoverCapturedAt = DateTime.MinValue;

	private RecorderHighlightOverlay? _highlighter;

	private readonly DispatcherTimer _highlightTimer;

	private int _lastHighlightX;

	private int _lastHighlightY;

	private bool _getDataClickPending;

	private bool _isAddingGetData;

	private POINT _getDataClickPoint;

	private System.Windows.Controls.Button? _saveBtn;

	private System.Windows.Controls.Button? _cancelBtn;

	private System.Windows.Controls.Button? _dockBtn;

	private Border? _dragGrip;

	private const int VK_SHIFT = 16;

	private const int VK_CONTROL = 17;

	private const int VK_BACK = 8;

	private const int VK_DELETE = 46;

	private const int VK_SPACE = 32;

	private const int VK_RETURN = 13;

	private const int VK_TAB = 9;

	private const int VK_ESCAPE = 27;

	private const int VK_CAPITAL = 20;

	private const int VK_MENU = 18;

	private const int VK_LWIN = 91;

	private const int VK_RWIN = 92;

	private const int VK_A = 65;

	private const int VK_C = 67;

	private const uint KEYEVENTF_KEYUP = 2u;

	private const int WH_KEYBOARD_LL = 13;

	private const int WH_MOUSE_LL = 14;

	private const int WM_KEYDOWN = 256;

	private const int WM_SYSKEYDOWN = 260;

	private const int WM_LBUTTONDOWN = 513;

	private const int WM_RBUTTONDOWN = 516;

	private const int WM_MOUSEMOVE = 512;

	private const int WM_MOUSEWHEEL = 522;

	private const int WM_LBUTTONUP = 514;

	private const int WM_RBUTTONUP = 517;

	private const uint GA_ROOT = 2u;

	private long _lastClickTick;

	private POINT _lastClickPt;

	private RecordedStepData? _lastClickStep;

	private bool _leftButtonDown;

	private bool _rightButtonDown;

	private POINT _rightClickPoint;

	private bool _isDragGesture;

	private bool _toolbarDragActive;

	private Border? _toolbarBorder;

	private POINT _dragStartPoint;

	private long _dragStartedAt;

	private readonly List<(int X, int Y, int Time)> _dragPath = new List<(int, int, int)>();

	private DateTime _lastScrollTime;

	private POINT _lastScrollPoint;

	private long _lastDragVisualTick;

	private const uint WM_GETTEXT = 13u;

	private const uint WM_GETTEXTLENGTH = 14u;

	private const uint SMTO_ABORTIFHUNG = 2u;

	private const int GWL_EXSTYLE = -20;

	private const int WS_EX_TRANSPARENT = 32;

	private const int WS_EX_TOOLWINDOW = 128;

	private const int WS_EX_NOACTIVATE = 134217728;

	public List<RecordedStepData> RecordedSteps { get; } = new List<RecordedStepData>();

	public bool IsCancelled { get; private set; }

	public bool ScrollOnlyMode { get; set; }

	public string CurrentStepPrefix { get; set; } = "GetData1";

	public UnifiedRecorderBar()
	{
		base.WindowStyle = WindowStyle.None;
		base.AllowsTransparency = true;
		base.Background = System.Windows.Media.Brushes.Transparent;
		base.Topmost = true;
		base.ShowInTaskbar = false;
		base.ShowActivated = false;
		base.Focusable = false;
		base.ResizeMode = ResizeMode.NoResize;
		base.WindowStartupLocation = WindowStartupLocation.Manual;
		base.Width = 475.0;
		base.Height = 46.0;
		base.Left = SystemParameters.WorkArea.Left + (SystemParameters.WorkArea.Width - base.Width) / 2.0;
		base.Top = SystemParameters.WorkArea.Top + 2.0;
		Border border = (_toolbarBorder = new Border
		{
			Background = Brush("#85101626"),
			BorderBrush = Brush("#527196"),
			BorderThickness = new Thickness(1.5),
			CornerRadius = new CornerRadius(8.0),
			Padding = new Thickness(8.0, 0.0, 8.0, 0.0),
			Cursor = System.Windows.Input.Cursors.SizeAll
		});
		border.PreviewMouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
		{
			if (!_isBarActive || e.LeftButton != MouseButtonState.Pressed || IsChildOfButton(e.OriginalSource as DependencyObject))
			{
				return;
			}
			_toolbarDragActive = true;
			_hoverTimer?.Stop();
			_toolbarBorder?.Dispatcher.Invoke(delegate
			{
				_toolbarBorder.BorderBrush = Brush("#64B5F6");
				_toolbarBorder.BorderThickness = new Thickness(2.0);
			});
			try
			{
				DragMove();
			}
			catch
			{
			}
			finally
			{
				_toolbarDragActive = false;
				_toolbarBorder?.Dispatcher.Invoke(delegate
				{
					_toolbarBorder.BorderBrush = Brush("#00E5FF");
					_toolbarBorder.BorderThickness = new Thickness(3.0);
				});
				_leftButtonDown = false;
				_isDragGesture = false;
				ClearDragFeedback();
				_hoverTimer?.Stop();
				RestoreExternalWindowFocus();
			}
		};
		Border border2 = new Border
		{
			Width = 18.0,
			Height = 28.0,
			Background = System.Windows.Media.Brushes.Transparent,
			Cursor = System.Windows.Input.Cursors.SizeAll,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(0.0, 0.0, 6.0, 0.0),
			ToolTip = "Kéo để di chuyển thanh ghi sang vị trí khác (Drag to move bar)"
		};
		PackIcon child = new PackIcon
		{
			Kind = PackIconKind.DragVertical,
			Width = 16.0,
			Height = 16.0,
			Foreground = Brush("#90CAF9"),
			VerticalAlignment = VerticalAlignment.Center,
			HorizontalAlignment = System.Windows.HorizontalAlignment.Center
		};
		border2.Child = child;
		TextBlock blinkDot = new TextBlock
		{
			Text = "●",
			Foreground = System.Windows.Media.Brushes.Red,
			FontSize = 14.0,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(0.0, 0.0, 6.0, 0.0)
		};
		DispatcherTimer dispatcherTimer = new DispatcherTimer();
		dispatcherTimer.Interval = TimeSpan.FromMilliseconds(500.0);
		dispatcherTimer.Tick += delegate
		{
			blinkDot.Opacity = ((blinkDot.Opacity == 1.0) ? 0.3 : 1.0);
		};
		dispatcherTimer.Start();
		TextBlock element = new TextBlock
		{
			Text = "Alt+S to stop: ",
			Foreground = Brush("#2196F3"),
			FontWeight = FontWeights.Bold,
			FontSize = 11.0,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(0.0, 0.0, 4.0, 0.0)
		};
		_statusText = new TextBlock
		{
			Text = "Recording...",
			Foreground = System.Windows.Media.Brushes.White,
			FontSize = 11.0,
			Width = 125.0,
			TextTrimming = TextTrimming.CharacterEllipsis,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(0.0, 0.0, 8.0, 0.0)
		};
		bool isDockedBottom = false;
		System.Windows.Controls.Button dockBtn = new System.Windows.Controls.Button
		{
			Content = "⬇",
			Width = 26.0,
			Height = 24.0,
			Background = Brush("#1E293B"),
			Foreground = Brush("#90CAF9"),
			BorderBrush = Brush("#334155"),
			BorderThickness = new Thickness(1.0),
			Cursor = System.Windows.Input.Cursors.Hand,
			FontSize = 11.0,
			FontWeight = FontWeights.Bold,
			Margin = new Thickness(0.0, 0.0, 4.0, 0.0),
			ToolTip = "Chuyển xuống dưới cùng để tránh che vùng cần thao tác (Flip bar to Bottom)"
		};
		dockBtn.Click += delegate
		{
			isDockedBottom = !isDockedBottom;
			if (isDockedBottom)
			{
				base.Top = SystemParameters.WorkArea.Bottom - base.Height - 8.0;
				dockBtn.Content = "⬆";
				dockBtn.ToolTip = "Chuyển lên trên cùng (Flip bar to Top)";
			}
			else
			{
				base.Top = SystemParameters.WorkArea.Top + 2.0;
				dockBtn.Content = "⬇";
				dockBtn.ToolTip = "Chuyển xuống dưới cùng để tránh che vùng cần thao tác (Flip bar to Bottom)";
			}
		};
		System.Windows.Controls.Button saveBtn = new System.Windows.Controls.Button
		{
			Content = "Stop",
			Width = 56.0,
			Height = 24.0,
			Background = Brush("#2E7D32"),
			Foreground = System.Windows.Media.Brushes.White,
			BorderBrush = System.Windows.Media.Brushes.Transparent,
			Cursor = System.Windows.Input.Cursors.Hand,
			Margin = new Thickness(0.0, 0.0, 4.0, 0.0),
			FontSize = 11.0,
			FontWeight = FontWeights.Bold
		};
		saveBtn.Click += delegate
		{
			FinishRecording(save: true);
		};
		System.Windows.Controls.Button cancelBtn = new System.Windows.Controls.Button
		{
			Content = "Cancel",
			Width = 60.0,
			Height = 24.0,
			Background = Brush("#C62828"),
			Foreground = System.Windows.Media.Brushes.White,
			BorderBrush = System.Windows.Media.Brushes.Transparent,
			Cursor = System.Windows.Input.Cursors.Hand,
			FontSize = 11.0,
			FontWeight = FontWeights.Bold
		};
		cancelBtn.Click += delegate
		{
			FinishRecording(save: false);
		};
		StackPanel stackPanel = new StackPanel
		{
			Orientation = System.Windows.Controls.Orientation.Horizontal
		};
		stackPanel.Children.Add(border2);
		stackPanel.Children.Add(blinkDot);
		stackPanel.Children.Add(element);
		stackPanel.Children.Add(_statusText);
		stackPanel.Children.Add(dockBtn);
		stackPanel.Children.Add(saveBtn);
		stackPanel.Children.Add(cancelBtn);
		_dragGrip = border2;
		_dockBtn = dockBtn;
		_saveBtn = saveBtn;
		_cancelBtn = cancelBtn;
		border.Child = stackPanel;
		base.Content = border;
		_hoverTimer = new DispatcherTimer
		{
			Interval = TimeSpan.FromMilliseconds(600.0)
		};
		_hoverTimer.Tick += OnHoverTimerTick;
		_typingFlushTimer = new DispatcherTimer
		{
			Interval = TimeSpan.FromMilliseconds(5000.0)
		};
		_typingFlushTimer.Tick += delegate
		{
			_typingFlushTimer.Stop();
			FlushTextBuffer(isCommitted: false);
		};
		_highlightTimer = new DispatcherTimer
		{
			Interval = TimeSpan.FromMilliseconds(30.0)
		};
		_highlightTimer.Tick += OnHighlightTimerTick;
		base.Opacity = 1.0;
		base.MouseEnter += delegate
		{
			base.Opacity = 1.0;
		};
		base.MouseLeave += delegate
		{
			base.Opacity = 1.0;
		};
		saveBtn.MouseEnter += delegate
		{
			saveBtn.Background = Brush("#43A047");
		};
		saveBtn.MouseLeave += delegate
		{
			saveBtn.Background = Brush("#2E7D32");
		};
		cancelBtn.MouseEnter += delegate
		{
			cancelBtn.Background = Brush("#E53935");
		};
		cancelBtn.MouseLeave += delegate
		{
			cancelBtn.Background = Brush("#C62828");
		};
		base.Loaded += OnLoaded;
		base.Closed += delegate
		{
			Cleanup();
		};
	}

	private void OnLoaded(object sender, RoutedEventArgs e)
	{
		_highlighter = new RecorderHighlightOverlay();
		_highlighter.Show();
		_highlightTimer.Start();
		nint moduleHandle = GetModuleHandle(null);
		_keyProc = KeyHookProc;
		_mouseProc = MouseHookProc;
		_keyHook = SetWindowsHookEx(13, _keyProc, moduleHandle, 0u);
		_mouseHook = SetWindowsHookEx(14, _mouseProc, moduleHandle, 0u);
		SetBarActive(active: false);
	}

	private void OnHighlightTimerTick(object? sender, EventArgs e)
	{
		try
		{
			if (_closed || _isDragGesture)
			{
				return;
			}
			RecorderHighlightOverlay highlighter = _highlighter;
			if (highlighter == null || !GetCursorPos(out var lpPoint))
			{
				return;
			}
			UpdateProximityGhost(lpPoint);
			if (IsPointOnActionControls(lpPoint.X, lpPoint.Y))
			{
				highlighter.ClearHighlight();
				return;
			}
			int num = Math.Abs(lpPoint.X - _lastHighlightX);
			int num2 = Math.Abs(lpPoint.Y - _lastHighlightY);
			if (num < 2 && num2 < 2)
			{
				return;
			}
			_lastHighlightX = lpPoint.X;
			_lastHighlightY = lpPoint.Y;
			if (_closed)
			{
				return;
			}
			CapturedTarget capturedTarget = new CapturedTarget();
			UiaProbe.Fill(lpPoint.X, lpPoint.Y, capturedTarget);
			CacheNamedHoverTarget(capturedTarget);
			if (!_closed)
			{
				if (capturedTarget.BoundingRect.Width > 0 && capturedTarget.BoundingRect.Height > 0 && (capturedTarget.HasUiaIdentity || (capturedTarget.BoundingRect.Width <= 1200 && capturedTarget.BoundingRect.Height <= 700)))
				{
					highlighter.UpdateHighlight(capturedTarget.BoundingRect, "Ctrl + Right click to add data");
				}
				else
				{
					highlighter.ClearHighlight();
				}
			}
		}
		catch
		{
		}
	}

	private nint KeyHookProc(int code, nint wParam, nint lParam)
	{
		if (_isAddingGetData)
		{
			return CallNextHookEx(_keyHook, code, wParam, lParam);
		}
		if (code >= 0 && (wParam == 256 || wParam == 260))
		{
			_hoverTimer.Stop();
			KBDLLHOOKSTRUCT kBDLLHOOKSTRUCT = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
			int vkCode = (int)kBDLLHOOKSTRUCT.vkCode;
			int scanCode = (int)kBDLLHOOKSTRUCT.scanCode;
			if (vkCode == 27)
			{
				FinishRecording(save: false);
				return 1;
			}
			bool flag = (GetAsyncKeyState(17) & 0x8000) != 0;
			bool flag2 = (GetAsyncKeyState(16) & 0x8000) != 0;
			bool flag3 = (GetAsyncKeyState(18) & 0x8000) != 0;
			bool flag4 = (GetAsyncKeyState(91) & 0x8000) != 0 || (GetAsyncKeyState(92) & 0x8000) != 0;
			if (flag3 && vkCode == 83)
			{
				FinishRecording(save: true);
				return 1;
			}
			if (flag && !flag3 && !flag2 && !flag4 && vkCode == 65)
			{
				EnsureTypingSessionStarted();
				_clearFirst = true;
				_textBuffer.Clear();
				UpdateStatus("Selected all text");
				return CallNextHookEx(_keyHook, code, wParam, lParam);
			}
			if (flag && !flag3 && !flag2 && !flag4 && vkCode == 86)
			{
				EnsureTypingSessionStarted();
				string unicodeClipboardText = Win32Api.GetUnicodeClipboardText();
				if (!string.IsNullOrEmpty(unicodeClipboardText))
				{
					AppendTypedInput(unicodeClipboardText);
					UpdateStatus("Pasted text");
				}
				return CallNextHookEx(_keyHook, code, wParam, lParam);
			}
			bool flag5 = flag2 && !flag && !flag3 && !flag4 && vkCode == 9;
			bool flag6 = flag || flag3 || flag4 || flag5;
			bool flag7 = (((uint)(vkCode - 16) <= 2u || (uint)(vkCode - 91) <= 1u || (uint)(vkCode - 160) <= 5u) ? true : false);
			bool flag8 = flag7;
			if (flag6 && !flag8)
			{
				string hotKeyKeyName = GetHotKeyKeyName(vkCode);
				if (!string.IsNullOrWhiteSpace(hotKeyKeyName))
				{
					FlushTextBuffer();
					DateTime now = DateTime.Now;
					RecordDelayBeforeAction(now);
					List<string> list = new List<string>();
					if (flag)
					{
						list.Add("Ctrl");
					}
					if (flag3)
					{
						list.Add("Alt");
					}
					if (flag2)
					{
						list.Add("Shift");
					}
					if (flag4)
					{
						list.Add("Win");
					}
					string text = string.Join("+", list);
					RecordedSteps.Add(new RecordedStepData
					{
						Type = StepType.HotKey,
						Parameters = new Dictionary<string, object>
						{
							["modifiers"] = text,
							["key"] = hotKeyKeyName,
							["_delayAfterMs"] = "300"
						}
					});
					_lastActionTime = DateTime.Now;
					UpdateStatus("Hotkey recorded: " + text + "+" + hotKeyKeyName);
					return CallNextHookEx(_keyHook, code, wParam, lParam);
				}
			}
			switch (vkCode)
			{
			case 9:
			case 13:
			{
				bool flag9 = _isTypingSessionActive || _textBuffer.Length > 0 || _activeTypingStep != null;
				if (!flag9 && vkCode == 13)
				{
					string text3 = TryReadCurrentControlText(_activeTextElement);
					if (IsHttpUrl(text3))
					{
						flag9 = true;
						_textBuffer.Clear();
						_textBuffer.Append(text3);
					}
				}
				if (flag9)
				{
					FlushTextBuffer(isCommitted: true, vkCode == 13, vkCode == 9);
				}
				else
				{
					DateTime now3 = DateTime.Now;
					RecordDelayBeforeAction(now3);
					RecordedSteps.Add(new RecordedStepData
					{
						Type = StepType.KeyPress,
						Parameters = new Dictionary<string, object>
						{
							["key"] = ((vkCode == 13) ? "Enter" : "Tab"),
							["_delayAfterMs"] = "300"
						}
					});
					_lastActionTime = DateTime.Now;
					UpdateStatus("Key recorded: " + ((vkCode == 13) ? "Enter" : "Tab"));
				}
				if (vkCode == 9 && flag9)
				{
					DateTime now4 = DateTime.Now;
					RecordDelayBeforeAction(now4);
					RecordedSteps.Add(new RecordedStepData
					{
						Type = StepType.KeyPress,
						Parameters = new Dictionary<string, object>
						{
							["key"] = "Tab",
							["_delayAfterMs"] = "300"
						}
					});
					_lastActionTime = DateTime.Now;
					UpdateStatus("Key recorded: Tab");
				}
				return CallNextHookEx(_keyHook, code, wParam, lParam);
			}
			case 8:
				EnsureTypingSessionStarted();
				RemoveLastTypedTextElement();
				UpdateStatus("Typing: \"" + new string('•', Math.Clamp(_textBuffer.Length, 1, 8)) + "\"");
				return CallNextHookEx(_keyHook, code, wParam, lParam);
			case 46:
			{
				if (_isTypingSessionActive)
				{
					_lastKeyTime = DateTime.Now;
					_typingFlushTimer?.Stop();
					_typingFlushTimer?.Start();
					if (_clearFirst)
					{
						_textBuffer.Clear();
					}
					else if (_textBuffer.Length > 0)
					{
						RemoveLastTypedTextElement();
					}
					UpdateStatus("Typing: \"" + new string('•', Math.Clamp(_textBuffer.Length, 1, 8)) + "\"");
					return CallNextHookEx(_keyHook, code, wParam, lParam);
				}
				DateTime now5 = DateTime.Now;
				RecordDelayBeforeAction(now5);
				RecordedSteps.Add(new RecordedStepData
				{
					Type = StepType.KeyPress,
					Parameters = new Dictionary<string, object>
					{
						["key"] = "Delete",
						["_delayAfterMs"] = "300"
					}
				});
				_lastActionTime = DateTime.Now;
				UpdateStatus("Key recorded: Delete");
				return CallNextHookEx(_keyHook, code, wParam, lParam);
			}
			case 37:
			case 38:
			case 39:
			case 40:
			{
				if (_isTypingSessionActive)
				{
					_lastKeyTime = DateTime.Now;
					_typingFlushTimer?.Stop();
					_typingFlushTimer?.Start();
					return CallNextHookEx(_keyHook, code, wParam, lParam);
				}
				string text2 = vkCode switch
				{
					37 => "Left", 
					38 => "Up", 
					39 => "Right", 
					_ => "Down", 
				};
				DateTime now2 = DateTime.Now;
				RecordDelayBeforeAction(now2);
				RecordedSteps.Add(new RecordedStepData
				{
					Type = StepType.KeyPress,
					Parameters = new Dictionary<string, object>
					{
						["key"] = text2,
						["_delayAfterMs"] = "300"
					}
				});
				_lastActionTime = DateTime.Now;
				UpdateStatus("Key recorded: " + text2);
				return CallNextHookEx(_keyHook, code, wParam, lParam);
			}
			}
			if (vkCode == 32)
			{
				EnsureTypingSessionStarted();
				AppendTypedInput(" ");
				UpdateStatus("Typing: \"" + new string('•', Math.Clamp(_textBuffer.Length, 1, 8)) + "\"");
				return CallNextHookEx(_keyHook, code, wParam, lParam);
			}
			if (vkCode == 231 || (vkCode == 0 && scanCode != 0))
			{
				EnsureTypingSessionStarted();
				char c = (char)scanCode;
				flag7 = !char.IsControl(c);
				if (flag7)
				{
					bool flag10;
					switch (c)
					{
					case '\0':
					case '\u200b':
					case '\ufeff':
					case '￼':
					case '\ufffd':
						flag10 = true;
						break;
					default:
						flag10 = false;
						break;
					}
					flag7 = !flag10;
				}
				if (flag7)
				{
					AppendTypedInput(c.ToString());
					UpdateStatus("Typing: \"" + new string('•', Math.Clamp(_textBuffer.Length, 1, 8)) + "\"");
				}
				return CallNextHookEx(_keyHook, code, wParam, lParam);
			}
			if (!flag && !flag3 && !flag4)
			{
				string charsFromKeys = GetCharsFromKeys(vkCode, scanCode, flag2);
				if (!string.IsNullOrEmpty(charsFromKeys))
				{
					EnsureTypingSessionStarted();
					string text4 = charsFromKeys;
					for (int i = 0; i < text4.Length; i++)
					{
						char c2 = text4[i];
						if (!char.IsControl(c2))
						{
							AppendTypedInput(c2.ToString());
						}
					}
					UpdateStatus("Typing: \"" + new string('•', Math.Clamp(_textBuffer.Length, 1, 8)) + "\"");
				}
			}
		}
		return CallNextHookEx(_keyHook, code, wParam, lParam);
	}

	private nint MouseHookProc(int code, nint wParam, nint lParam)
	{
		if (code < 0 || _closed)
		{
			return CallNextHookEx(_mouseHook, code, wParam, lParam);
		}
		MSLLHOOKSTRUCT mSLLHOOKSTRUCT = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
		POINT pt = mSLLHOOKSTRUCT.pt;
		bool flag = IsPointOnActionControls(pt.X, pt.Y);
		if (_toolbarDragActive || flag)
		{
			_hoverTimer.Stop();
			if (_toolbarDragActive && wParam == 514)
			{
				_leftButtonDown = false;
				_isDragGesture = false;
				ClearDragFeedback();
			}
			if (wParam == 517)
			{
				_rightButtonDown = false;
			}
			return CallNextHookEx(_mouseHook, code, wParam, lParam);
		}
		if (_getDataClickPending)
		{
			if (wParam == 517)
			{
				_getDataClickPending = false;
				_isAddingGetData = true;
				base.Dispatcher.BeginInvoke((Action)delegate
				{
					BeginGetDataTeaching(_getDataClickPoint.X, _getDataClickPoint.Y);
				});
				return 1;
			}
			return CallNextHookEx(_mouseHook, code, wParam, lParam);
		}
		if (_isAddingGetData)
		{
			return CallNextHookEx(_mouseHook, code, wParam, lParam);
		}
		if (ScrollOnlyMode)
		{
			if (wParam == 522)
			{
				RecordMouseWheel(pt.X, pt.Y, (short)(mSLLHOOKSTRUCT.mouseData >> 16));
			}
			return CallNextHookEx(_mouseHook, code, wParam, lParam);
		}
		switch (wParam)
		{
		case 522:
			RecordMouseWheel(pt.X, pt.Y, (short)(mSLLHOOKSTRUCT.mouseData >> 16));
			return CallNextHookEx(_mouseHook, code, wParam, lParam);
		case 512:
			if (_leftButtonDown && (Math.Abs(pt.X - _dragStartPoint.X) > 5 || Math.Abs(pt.Y - _dragStartPoint.Y) > 5))
			{
				_isDragGesture = true;
				if (_lastClickStep != null && RecordedSteps.Remove(_lastClickStep))
				{
					_lastClickStep = null;
				}
			}
			if (_isBarActive && IsPointInWindow(pt.X, pt.Y))
			{
				_hoverTimer.Stop();
			}
			else if (!_leftButtonDown && (Math.Abs(pt.X - _lastHoverPoint.X) > 4 || Math.Abs(pt.Y - _lastHoverPoint.Y) > 4))
			{
				_hoverTimer.Stop();
				_hoverTimer.Start();
				_lastHoverPoint = pt;
			}
			if (_isDragGesture)
			{
				RecordDragPoint(pt);
				UpdateDragFeedback(pt);
			}
			break;
		case 513:
		{
			_hoverTimer.Stop();
			if (IsPointOnActionControls(pt.X, pt.Y))
			{
				return CallNextHookEx(_mouseHook, code, wParam, lParam);
			}
			FocusExternalWindowAtPoint(pt.X, pt.Y);
			_leftButtonDown = true;
			_isDragGesture = false;
			_dragStartPoint = pt;
			_dragStartedAt = Environment.TickCount64;
			_dragPath.Clear();
			_dragPath.Add((pt.X, pt.Y, 0));
			ClearDragFeedback();
			long tickCount = Environment.TickCount64;
			if (tickCount - _lastClickTick > GetDoubleClickTime() || Math.Abs(pt.X - _lastClickPt.X) > GetSystemMetrics(36) / 2 || Math.Abs(pt.Y - _lastClickPt.Y) > GetSystemMetrics(37) / 2)
			{
				_lastClickTick = tickCount;
				_lastClickPt = pt;
				RecordClickAt(pt.X, pt.Y);
			}
			else if (_lastClickStep != null && RecordedSteps.Contains(_lastClickStep))
			{
				_lastClickStep.Type = StepType.DoubleClick;
				UpdateStatus("Upgrading to Double Click...");
				_lastClickTick = 0L;
			}
			break;
		}
		case 516:
			_hoverTimer.Stop();
			if ((GetAsyncKeyState(17) & 0x8000) != 0)
			{
				_getDataClickPoint = pt;
				_getDataClickPending = true;
				return 1;
			}
			FlushTextBuffer();
			FocusExternalWindowAtPoint(pt.X, pt.Y);
			_rightButtonDown = true;
			_rightClickPoint = pt;
			break;
		case 514:
			if (_leftButtonDown && _isDragGesture)
			{
				RecordDragPoint(pt, force: true);
				RecordDragDrop(_dragStartPoint, pt);
			}
			_leftButtonDown = false;
			_isDragGesture = false;
			ClearDragFeedback();
			break;
		case 517:
			if (_rightButtonDown)
			{
				_rightButtonDown = false;
				RecordClickAt(_rightClickPoint.X, _rightClickPoint.Y, StepType.RightClick);
			}
			break;
		}
		return CallNextHookEx(_mouseHook, code, wParam, lParam);
	}

	private async void BeginGetDataTeaching(int x, int y)
	{
		if (_closed)
		{
			return;
		}
		_lastClickStep = null;
		_lastClickTick = 0L;
		_leftButtonDown = false;
		_rightButtonDown = false;
		_isDragGesture = false;
		_textBuffer.Clear();
		_firstKeyTime = null;
		SuspendRecordingHooks();
		_isAddingGetData = true;
		_hoverTimer.Stop();
		_highlightTimer.Stop();
		_highlighter?.ClearHighlight();
		_highlighter?.Hide();
		Hide();
		try
		{
			GetDataTeachingMode? getDataTeachingMode = ShowGetDataTeachingChoice();
			if (!getDataTeachingMode.HasValue)
			{
				UpdateStatus("GetData teaching cancelled");
				return;
			}
			List<MultiDataItem> list = new List<MultiDataItem>();
			if (getDataTeachingMode == GetDataTeachingMode.PickElement)
			{
				ElementSpyCapture obj = new ElementSpyCapture
				{
					LiveHighlight = true
				};
				obj.ShowDialog();
				CapturedTarget result = obj.Result;
				if (result != null)
				{
					Rectangle boundingRect = result.BoundingRect;
					int num = ((boundingRect.Width >= 2) ? boundingRect.Width : ((result.Width >= 2) ? result.Width : 120));
					int num2 = ((boundingRect.Height >= 2) ? boundingRect.Height : ((result.Height >= 2) ? result.Height : 32));
					int num3 = ((boundingRect.Width >= 2) ? boundingRect.X : result.X);
					int num4 = ((boundingRect.Height >= 2) ? boundingRect.Y : result.Y);
					string path = ((!string.IsNullOrEmpty(result.AutomationId)) ? $"UIA: AutomationId=\"{result.AutomationId}\" | Class=\"{result.ClassName}\"" : ((!string.IsNullOrEmpty(result.ElementName)) ? $"UIA: Name=\"{result.ElementName}\" | Class=\"{result.ClassName}\"" : $"Coord: X={num3}, Y={num4}, W={num}, H={num2}"));
					string name = ((!string.IsNullOrWhiteSpace(result.ElementName)) ? result.ElementName : "Item_1");
					string cardId = MultiDataItem.GenerateCardId(list, isTable: false, isImage: false, isText: true);
					string text = MultiDataItem.FormatVariable(CurrentStepPrefix, cardId);
					list.Add(new MultiDataItem
					{
						Name = name,
						SourceType = "Element",
						CardId = cardId,
						Path = path,
						X = num3,
						Y = num4,
						Width = num,
						Height = num2,
						AutomationId = (result.AutomationId ?? ""),
						ControlType = (result.ControlType ?? ""),
						ClassName = (result.ClassName ?? ""),
						OutputVariable = text,
						ImageData = (CaptureAndZoomOutRegionToBase64((double)num3 + (double)num / 2.0, (double)num4 + (double)num2 / 2.0) ?? ""),
						PathText = GetDefaultOutputPath(text + ".txt"),
						PathFile = GetDefaultOutputPath(text + ".txt"),
						ConvertText = true
					});
				}
				await ShowMultiDataCollectorWindowAsync(list);
			}
			else if (getDataTeachingMode == GetDataTeachingMode.DrawRegion)
			{
				var (capturedTarget, point, point2) = CaptureGetDataRegionDetailed();
				if (capturedTarget != null && (capturedTarget.Width >= 2 || capturedTarget.BoundingRect.Width >= 2))
				{
					int num5 = ((capturedTarget.Width >= 2) ? capturedTarget.Width : capturedTarget.BoundingRect.Width);
					int num6 = ((capturedTarget.Height >= 2) ? capturedTarget.Height : capturedTarget.BoundingRect.Height);
					int num7 = ((capturedTarget.Width >= 2) ? capturedTarget.X : capturedTarget.BoundingRect.X);
					int num8 = ((capturedTarget.Height >= 2) ? capturedTarget.Y : capturedTarget.BoundingRect.Y);
					string path2 = $"Region: X={num7}, Y={num8}, W={num5}, H={num6}";
					string name2 = "Region_1";
					System.Windows.Point start = point ?? new System.Windows.Point(num7, num8);
					System.Windows.Point end = point2 ?? new System.Windows.Point(num7 + num5, num8 + num6);
					string text2 = MultiDataItem.GenerateCardId(list, isTable: false, isImage: false, isText: true);
					string text3 = MultiDataItem.FormatVariable(CurrentStepPrefix, text2);
					MultiDataItem item = new MultiDataItem
					{
						Name = name2,
						SourceType = "Region",
						CardId = text2,
						Path = path2,
						X = num7,
						Y = num8,
						Width = num5,
						Height = num6,
						OutputVariable = text3,
						ImageData = (capturedTarget.ImageData ?? ""),
						ConvertText = true,
						ConvertImage = false,
						ConvertDataTable = false,
						ConvertFormat = "Text",
						PathImage = GetDefaultOutputPath(CurrentStepPrefix + "_" + ((!string.IsNullOrWhiteSpace(text2) && text2.StartsWith("Image")) ? text2 : "Image1") + ".png"),
						PathText = GetDefaultOutputPath(CurrentStepPrefix + "_" + ((!string.IsNullOrWhiteSpace(text2) && (text2.StartsWith("Text") || text2.StartsWith("Data"))) ? text2 : "Text1") + ".txt"),
						PathTable = GetDefaultOutputPath(CurrentStepPrefix + "_" + ((!string.IsNullOrWhiteSpace(text2) && text2.StartsWith("Table")) ? text2 : "Table1") + ".xlsx"),
						PathFile = GetDefaultOutputPath(text3 + ".txt"),
						CaptureMethod = "OCR",
						ClipboardStartX = (int)start.X,
						ClipboardStartY = (int)start.Y,
						ClipboardEndX = (int)end.X,
						ClipboardEndY = (int)end.Y,
						ValuePreview = ""
					};
					list.Add(item);
					StartBackgroundRegionExtraction(item, num7, num8, num5, num6, start, end, null);
				}
				await ShowMultiDataCollectorWindowAsync(list);
			}
			else if (getDataTeachingMode == GetDataTeachingMode.MultiData)
			{
				await ShowMultiDataCollectorWindowAsync(list);
			}
			else
			{
				if (getDataTeachingMode != GetDataTeachingMode.WaitForImage)
				{
					return;
				}
				TargetCaptureOverlay targetCaptureOverlay = new TargetCaptureOverlay();
				targetCaptureOverlay.RegionSelectMode = true;
				targetCaptureOverlay.DragInstructionText = "Drag to select the template image for Wait For Image";
				targetCaptureOverlay.ShowDialog();
				CapturedTarget result2 = targetCaptureOverlay.Result;
				if (result2 != null)
				{
					string imageData = result2.ImageData;
					if (imageData != null && imageData.Length > 0)
					{
						int value = ((result2.Width >= 2) ? result2.Width : 64);
						int value2 = ((result2.Height >= 2) ? result2.Height : 64);
						int x2 = result2.X;
						int y2 = result2.Y;
						Dictionary<string, object> parameters = new Dictionary<string, object>
						{
							["imageData"] = result2.ImageData,
							["imageX"] = x2.ToString(),
							["imageY"] = y2.ToString(),
							["imageW"] = value.ToString(),
							["imageH"] = value2.ToString(),
							["timeout"] = "10000",
							["outputVariable"] = "imageFound",
							["imageNotFoundAction"] = "Fail",
							["jumpToStep"] = "",
							["pollingMs"] = "500",
							["elementName"] = $"Image_{value}x{value2}",
							["_delayAfterMs"] = "300"
						};
						RecordedSteps.Add(new RecordedStepData
						{
							Type = StepType.WaitForImage,
							Parameters = parameters
						});
						_lastActionTime = DateTime.Now;
						UpdateStatus($"Wait For Image recorded ({value}x{value2})");
						return;
					}
				}
				UpdateStatus("Wait For Image capture cancelled");
			}
		}
		catch (Exception ex)
		{
			System.Windows.MessageBox.Show("Could not add GetData: " + ex.Message, "GetData", MessageBoxButton.OK, MessageBoxImage.Exclamation);
		}
		finally
		{
			_lastClickStep = null;
			_lastClickTick = 0L;
			_leftButtonDown = false;
			_rightButtonDown = false;
			_isDragGesture = false;
			_textBuffer.Clear();
			_lastActionTime = DateTime.Now;
			if (!_closed)
			{
				Show();
				_highlighter?.Show();
				ResumeRecordingHooks();
				_highlightTimer.Start();
			}
			_isAddingGetData = false;
		}
	}

	private void SuspendRecordingHooks()
	{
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

	private void ResumeRecordingHooks()
	{
		if (!_closed)
		{
			nint moduleHandle = GetModuleHandle(null);
			if (_keyProc == null)
			{
				_keyProc = KeyHookProc;
			}
			if (_mouseProc == null)
			{
				_mouseProc = MouseHookProc;
			}
			if (_keyHook == IntPtr.Zero)
			{
				_keyHook = SetWindowsHookEx(13, _keyProc, moduleHandle, 0u);
			}
			if (_mouseHook == IntPtr.Zero)
			{
				_mouseHook = SetWindowsHookEx(14, _mouseProc, moduleHandle, 0u);
			}
		}
	}

	private CapturedTarget CaptureTargetAt(int x, int y)
	{
		CapturedTarget capturedTarget = new CapturedTarget
		{
			X = x,
			Y = y
		};
		nint num = WindowFromPoint(new POINT
		{
			X = x,
			Y = y
		});
		if (num != IntPtr.Zero)
		{
			StringBuilder stringBuilder = new StringBuilder(256);
			GetClassName(num, stringBuilder, stringBuilder.Capacity);
			capturedTarget.ClassName = stringBuilder.ToString();
		}
		UiaProbe.Fill(x, y, capturedTarget);
		if (string.IsNullOrWhiteSpace(capturedTarget.ElementName) && TryGetCachedElementNameAt(x, y, out string elementName))
		{
			capturedTarget.ElementName = elementName;
		}
		return capturedTarget;
	}

	private static (CapturedTarget? Target, System.Windows.Point? Start, System.Windows.Point? End) CaptureGetDataRegionDetailed()
	{
		TargetCaptureOverlay targetCaptureOverlay = new TargetCaptureOverlay
		{
			RegionSelectMode = true,
			DragPointMode = true,
			ShowSelectionRectWithDragPath = true,
			DragInstructionText = "Drag from the first header cell to the last data cell",
			DragInstructionHint = "Captures Clipboard Table & OCR  |  ESC to cancel"
		};
		targetCaptureOverlay.ShowDialog();
		CapturedTarget result = targetCaptureOverlay.Result;
		return (Target: (result != null && result.Width > 0 && result.Height > 0) ? result : null, Start: targetCaptureOverlay.DragStartPoint, End: targetCaptureOverlay.DragEndPoint);
	}

	private void StartBackgroundRegionExtraction(MultiDataItem item, int regX, int regY, int w, int h, System.Windows.Point start, System.Windows.Point end, Action? onComplete)
	{
		Task.Run(delegate
		{
			try
			{
				string text = "";
				string captureMethod = "OCR";
				try
				{
					UiaGridTableReadResult uiaGridTableReadResult = UiaGridTableReader.Read(regX, regY, w, h);
					if (uiaGridTableReadResult.IsSuccess && uiaGridTableReadResult.Rows.Count > 0)
					{
						List<string> columns = uiaGridTableReadResult.Columns.ToList();
						List<List<string>> rows = uiaGridTableReadResult.Rows.Select((IReadOnlyList<string> r) => r.Select((string v) => v).ToList()).ToList();
						text = ReadScreenTextExecutor.BuildTableLayout(columns, rows).ToTsv();
						captureMethod = "UIAutomation";
					}
				}
				catch
				{
				}
				if (string.IsNullOrWhiteSpace(text))
				{
					try
					{
						ClipboardTableResult clipboardTableResult = ClipboardTableReader.Capture((int)(start.X + end.X) / 2, (int)(start.Y + end.Y) / 2, regX, regY, w, h, (int)start.X, (int)start.Y, (int)end.X, (int)end.Y, selectionIncludesHeader: true, clickTarget: false, selectAll: true);
						if (clipboardTableResult.IsSuccess && clipboardTableResult.Layout != null && clipboardTableResult.Layout.Rows.Count > 0)
						{
							IReadOnlyList<string> readOnlyList = UiaGridHeaderReader.ReadHeaders(regX, regY, w, h, clipboardTableResult.Layout.ColumnCount);
							text = ((readOnlyList.Count >= 2) ? clipboardTableResult.Layout.WithHeader(readOnlyList) : clipboardTableResult.Layout).ToTsv();
							captureMethod = "Clipboard Table";
						}
					}
					catch
					{
					}
				}
				if (!string.IsNullOrWhiteSpace(text))
				{
					item.ValuePreview = text;
					item.ConvertDataTable = true;
					item.ConvertFormat = "DataTable";
					item.CaptureMethod = captureMethod;
					item.PathFile = GetDefaultOutputPath(item.OutputVariable + ".xlsx");
				}
				else if (!string.IsNullOrEmpty(item.ImageData))
				{
					try
					{
						using MemoryStream stream = new MemoryStream(Convert.FromBase64String(item.ImageData));
						using Bitmap original = new Bitmap(stream);
						using Bitmap raw = new Bitmap(original);
						var (text2, ocrTableLayout, _) = ReadScreenTextExecutor.RecognizeContent(raw);
						if (!string.IsNullOrWhiteSpace(text2))
						{
							item.ValuePreview = ((ocrTableLayout != null && ocrTableLayout.Rows.Count > 0) ? ocrTableLayout.ToTsv() : text2);
							if (ocrTableLayout != null && ocrTableLayout.Rows.Count > 0)
							{
								item.ConvertDataTable = true;
								item.ConvertFormat = "DataTable";
								item.PathFile = GetDefaultOutputPath(item.OutputVariable + ".xlsx");
							}
						}
					}
					catch
					{
					}
				}
				base.Dispatcher.BeginInvoke((Action)delegate
				{
					try
					{
						onComplete?.Invoke();
					}
					catch
					{
					}
				});
			}
			catch
			{
			}
		});
	}

	private GetDataTeachingMode? ShowGetDataTeachingChoice()
	{
		GetDataTeachingMode? choice = null;
		Window dialog = new Window
		{
			Title = "Add Action (GetData / Wait For Image)",
			Width = 740.0,
			SizeToContent = SizeToContent.Height,
			MinHeight = 210.0,
			WindowStartupLocation = WindowStartupLocation.CenterScreen,
			ResizeMode = ResizeMode.NoResize,
			Topmost = true,
			ShowInTaskbar = false,
			Background = Brush("#0F172A"),
			Foreground = System.Windows.Media.Brushes.White
		};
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
			Height = GridLength.Auto
		});
		grid.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 16.0)
		};
		stackPanel.Children.Add(new TextBlock
		{
			Text = "⚡ Quick Actions (GetData & Wait For Image)",
			FontSize = 16.0,
			FontWeight = FontWeights.Bold,
			Foreground = Brush("#00E5FF")
		});
		stackPanel.Children.Add(new TextBlock
		{
			Text = "Select action to record:",
			FontSize = 11.5,
			Foreground = Brush("#94A3B8"),
			Margin = new Thickness(0.0, 2.0, 0.0, 0.0)
		});
		grid.Children.Add(stackPanel);
		Grid grid2 = new Grid
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 16.0)
		};
		Grid.SetRow(grid2, 1);
		grid2.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		grid2.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(8.0)
		});
		grid2.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		grid2.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(8.0)
		});
		grid2.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		grid2.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(8.0)
		});
		grid2.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(1.0, GridUnitType.Star)
		});
		System.Windows.Controls.Button element = CreateModeButton("\ud83c\udfaf Pick Element", "#38BDF8", delegate
		{
			choice = GetDataTeachingMode.PickElement;
			dialog.DialogResult = true;
		});
		Grid.SetColumn(element, 0);
		grid2.Children.Add(element);
		System.Windows.Controls.Button element2 = CreateModeButton("\ud83d\udcd0 Draw Region", "#C084FC", delegate
		{
			choice = GetDataTeachingMode.DrawRegion;
			dialog.DialogResult = true;
		});
		Grid.SetColumn(element2, 2);
		grid2.Children.Add(element2);
		System.Windows.Controls.Button element3 = CreateModeButton("\ud83d\udce6 MultiData", "#60A5FA", delegate
		{
			choice = GetDataTeachingMode.MultiData;
			dialog.DialogResult = true;
		});
		Grid.SetColumn(element3, 4);
		grid2.Children.Add(element3);
		System.Windows.Controls.Button element4 = CreateModeButton("\ud83d\uddbc\ufe0f Wait For Image", "#F59E0B", delegate
		{
			choice = GetDataTeachingMode.WaitForImage;
			dialog.DialogResult = true;
		});
		Grid.SetColumn(element4, 6);
		grid2.Children.Add(element4);
		grid.Children.Add(grid2);
		DockPanel dockPanel = new DockPanel
		{
			LastChildFill = false,
			Margin = new Thickness(0.0, 0.0, 0.0, 2.0)
		};
		Grid.SetRow(dockPanel, 2);
		System.Windows.Controls.Button button = new System.Windows.Controls.Button
		{
			Content = "Cancel",
			Width = 85.0,
			Height = 30.0,
			FontSize = 12.0,
			Background = Brush("#334155"),
			Foreground = Brush("#E2E8F0"),
			BorderThickness = new Thickness(0.0),
			Cursor = System.Windows.Input.Cursors.Hand,
			IsCancel = true
		};
		button.Click += delegate
		{
			dialog.DialogResult = false;
		};
		DockPanel.SetDock(button, Dock.Right);
		dockPanel.Children.Add(button);
		grid.Children.Add(dockPanel);
		dialog.Content = grid;
		if (dialog.ShowDialog() != true)
		{
			return null;
		}
		return choice;
		static System.Windows.Controls.Button CreateModeButton(string label, string accentHex, Action onClick)
		{
			TextBlock content = new TextBlock
			{
				Text = label,
				FontSize = 12.0,
				FontWeight = FontWeights.Bold,
				Foreground = Brush(accentHex),
				HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center,
				TextTrimming = TextTrimming.None
			};
			System.Windows.Controls.Button btn = new System.Windows.Controls.Button
			{
				Content = content,
				Height = 44.0,
				Padding = new Thickness(2.0, 0.0, 2.0, 0.0),
				Background = Brush("#1E293B"),
				BorderBrush = Brush("#334155"),
				BorderThickness = new Thickness(1.5),
				Cursor = System.Windows.Input.Cursors.Hand,
				HorizontalContentAlignment = System.Windows.HorizontalAlignment.Center,
				VerticalContentAlignment = VerticalAlignment.Center
			};
			btn.MouseEnter += delegate
			{
				btn.Background = Brush("#283548");
				btn.BorderBrush = Brush(accentHex);
			};
			btn.MouseLeave += delegate
			{
				btn.Background = Brush("#1E293B");
				btn.BorderBrush = Brush("#334155");
			};
			btn.Click += delegate
			{
				onClick();
			};
			return btn;
		}
	}

	private async Task RunMultiDataCollectionSessionAsync()
	{
		List<MultiDataItem> multiItems = new List<MultiDataItem>();
		await ShowMultiDataCollectorWindowAsync(multiItems);
	}

	private async Task ShowMultiDataCollectorWindowAsync(List<MultiDataItem> multiItems)
	{
		TaskCompletionSource<bool> tcs = new TaskCompletionSource<bool>();
		Window win = new Window
		{
			Title = "\ud83d\udce6 MultiData Collector (Action: GetData)",
			Width = 720.0,
			Height = 560.0,
			WindowStartupLocation = WindowStartupLocation.CenterScreen,
			ResizeMode = ResizeMode.CanResizeWithGrip,
			Topmost = true,
			ShowInTaskbar = false,
			Background = Brush("#0F172A"),
			Foreground = System.Windows.Media.Brushes.White
		};
		win.Closed += delegate
		{
			tcs.TrySetResult(result: true);
		};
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
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 14.0)
		};
		stackPanel.Children.Add(new TextBlock
		{
			Text = "\ud83d\udce6 MultiData Collector",
			FontSize = 17.0,
			FontWeight = FontWeights.Bold,
			Foreground = Brush("#00E5FF")
		});
		TextBlock statusSub = new TextBlock
		{
			Text = $"Continuously pick elements or draw regions. All {multiItems.Count} item(s) will be saved into 1 single GetData action.",
			FontSize = 12.0,
			Foreground = Brush("#94A3B8"),
			Margin = new Thickness(0.0, 3.0, 0.0, 0.0)
		};
		stackPanel.Children.Add(statusSub);
		grid.Children.Add(stackPanel);
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 12.0),
			LastChildFill = false
		};
		Grid.SetRow(dockPanel, 1);
		System.Windows.Controls.Button button = new System.Windows.Controls.Button
		{
			Content = "\ud83c\udfaf + Pick Element",
			Height = 32.0,
			Padding = new Thickness(14.0, 4.0, 14.0, 4.0),
			Background = Brush("#2563EB"),
			Foreground = System.Windows.Media.Brushes.White,
			FontWeight = FontWeights.Bold,
			FontSize = 12.0,
			Cursor = System.Windows.Input.Cursors.Hand,
			Margin = new Thickness(0.0, 0.0, 8.0, 0.0)
		};
		System.Windows.Controls.Button button2 = new System.Windows.Controls.Button
		{
			Content = "⚡ Pick Continuously",
			Height = 32.0,
			Padding = new Thickness(14.0, 4.0, 14.0, 4.0),
			Background = Brush("#2563EB"),
			Foreground = System.Windows.Media.Brushes.White,
			BorderThickness = new Thickness(0.0),
			FontWeight = FontWeights.Bold,
			FontSize = 12.0,
			Cursor = System.Windows.Input.Cursors.Hand,
			Margin = new Thickness(0.0, 0.0, 8.0, 0.0),
			ToolTip = "Click multiple elements continuously on screen. Press Esc to finish."
		};
		System.Windows.Controls.Button button3 = new System.Windows.Controls.Button
		{
			Content = "\ud83d\udcd0 + Draw Region",
			Height = 32.0,
			Padding = new Thickness(14.0, 4.0, 14.0, 4.0),
			Background = Brush("#2563EB"),
			Foreground = System.Windows.Media.Brushes.White,
			FontWeight = FontWeights.Bold,
			FontSize = 12.0,
			Cursor = System.Windows.Input.Cursors.Hand,
			Margin = new Thickness(0.0, 0.0, 8.0, 0.0)
		};
		System.Windows.Controls.Button button4 = new System.Windows.Controls.Button
		{
			Content = "\ud83d\uddd1 Remove",
			Height = 32.0,
			Padding = new Thickness(12.0, 4.0, 12.0, 4.0),
			Background = Brush("#1E293B"),
			Foreground = Brush("#F1F5F9"),
			BorderBrush = Brush("#475569"),
			BorderThickness = new Thickness(1.0),
			FontSize = 12.0,
			Cursor = System.Windows.Input.Cursors.Hand
		};
		DockPanel.SetDock(button, Dock.Left);
		DockPanel.SetDock(button2, Dock.Left);
		DockPanel.SetDock(button3, Dock.Left);
		DockPanel.SetDock(button4, Dock.Left);
		dockPanel.Children.Add(button);
		dockPanel.Children.Add(button2);
		dockPanel.Children.Add(button3);
		dockPanel.Children.Add(button4);
		grid.Children.Add(dockPanel);
		ScrollViewer scrollViewer = new ScrollViewer
		{
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto
		};
		Grid.SetRow(scrollViewer, 2);
		StackPanel itemsStack = new StackPanel();
		scrollViewer.Content = itemsStack;
		grid.Children.Add(scrollViewer);
		MultiDataItem selectedItem = null;
		RefreshList();
		DateTime lastAddedTime = DateTime.MinValue;
		button.Click += async delegate
		{
			win.Hide();
			await Task.Delay(200);
			try
			{
				ElementSpyCapture obj = new ElementSpyCapture
				{
					LiveHighlight = true
				};
				obj.ShowDialog();
				CapturedTarget result = obj.Result;
				if (result != null)
				{
					AddElementTarget(result);
					RefreshList();
				}
			}
			finally
			{
				win.Show();
				win.Activate();
				win.Focus();
			}
		};
		button2.Click += async delegate
		{
			win.Hide();
			await Task.Delay(200);
			try
			{
				ElementSpyCapture spy = new ElementSpyCapture
				{
					LiveHighlight = true,
					IsContinuousMode = true
				};
				spy.ElementCaptured = delegate(CapturedTarget target)
				{
					if (target != null)
					{
						base.Dispatcher.Invoke(delegate
						{
							var (flag, flag2, value, text) = AddElementTarget(target);
							if (flag)
							{
								string text2 = (string.IsNullOrWhiteSpace(text) ? $"Item #{value}" : text);
								if (text2.Length > 24)
								{
									text2 = text2.Substring(0, 21) + "...";
								}
								spy.ShowClickFeedback(target.X, target.Y, $"✓ Picked #{value}: {text2}");
							}
							else if (flag2)
							{
								spy.ShowClickFeedback(target.X, target.Y, "⚠ Already in list", isSuccess: false);
							}
						});
					}
				};
				spy.ShowDialog();
			}
			finally
			{
				win.Show();
				win.Activate();
				win.Focus();
				RefreshList();
			}
		};
		button3.Click += async delegate
		{
			win.Hide();
			await Task.Delay(200);
			try
			{
				TargetCaptureOverlay targetCaptureOverlay = new TargetCaptureOverlay
				{
					RegionSelectMode = true,
					DragPointMode = true,
					ShowSelectionRectWithDragPath = true,
					DragInstructionText = "Drag from the first header cell to the last data cell",
					DragInstructionHint = "Captures Clipboard Table & OCR  |  ESC to cancel"
				};
				targetCaptureOverlay.ShowDialog();
				CapturedTarget result = targetCaptureOverlay.Result;
				if (result != null && (result.Width >= 2 || result.BoundingRect.Width >= 2))
				{
					int num = ((result.Width >= 2) ? result.Width : result.BoundingRect.Width);
					int num2 = ((result.Height >= 2) ? result.Height : result.BoundingRect.Height);
					int num3 = ((result.Width >= 2) ? result.X : result.BoundingRect.X);
					int num4 = ((result.Height >= 2) ? result.Y : result.BoundingRect.Y);
					System.Windows.Point start = targetCaptureOverlay.DragStartPoint ?? new System.Windows.Point(num3, num4);
					System.Windows.Point end = targetCaptureOverlay.DragEndPoint ?? new System.Windows.Point(num3 + num, num4 + num2);
					int value = multiItems.Count + 1;
					string path = $"Region: X={num3}, Y={num4}, W={num}, H={num2}";
					string text = MultiDataItem.GenerateCardId(multiItems, isTable: false, isImage: false, isText: true);
					string text2 = MultiDataItem.FormatVariable(CurrentStepPrefix, text);
					MultiDataItem multiDataItem = new MultiDataItem
					{
						Name = $"Region_{value}",
						SourceType = "Region",
						CardId = text,
						Path = path,
						X = num3,
						Y = num4,
						Width = num,
						Height = num2,
						OutputVariable = text2,
						ImageData = (result.ImageData ?? ""),
						ConvertText = true,
						ConvertImage = false,
						ConvertDataTable = false,
						ConvertFormat = "Text",
						PathImage = GetDefaultOutputPath(CurrentStepPrefix + "_" + ((!string.IsNullOrWhiteSpace(text) && text.StartsWith("Image")) ? text : "Image1") + ".png"),
						PathText = GetDefaultOutputPath(CurrentStepPrefix + "_" + ((!string.IsNullOrWhiteSpace(text) && (text.StartsWith("Text") || text.StartsWith("Data"))) ? text : "Text1") + ".txt"),
						PathTable = GetDefaultOutputPath(CurrentStepPrefix + "_" + ((!string.IsNullOrWhiteSpace(text) && text.StartsWith("Table")) ? text : "Table1") + ".xlsx"),
						PathFile = GetDefaultOutputPath(text2 + ".txt"),
						CaptureMethod = "OCR",
						ClipboardStartX = (int)start.X,
						ClipboardStartY = (int)start.Y,
						ClipboardEndX = (int)end.X,
						ClipboardEndY = (int)end.Y,
						ValuePreview = ""
					};
					multiItems.Add(multiDataItem);
					selectedItem = multiDataItem;
					win.Show();
					win.Activate();
					win.Focus();
					RefreshList();
					StartBackgroundRegionExtraction(multiDataItem, num3, num4, num, num2, start, end, delegate
					{
						RefreshList();
					});
				}
			}
			finally
			{
				if (!win.IsVisible)
				{
					win.Show();
					win.Activate();
					win.Focus();
				}
			}
		};
		button4.Click += delegate
		{
			if (selectedItem != null && multiItems.Remove(selectedItem))
			{
				selectedItem = multiItems.LastOrDefault();
				RefreshList();
			}
		};
		DockPanel dockPanel2 = new DockPanel
		{
			Margin = new Thickness(0.0, 12.0, 0.0, 0.0),
			LastChildFill = false
		};
		Grid.SetRow(dockPanel2, 3);
		System.Windows.Controls.Button button5 = new System.Windows.Controls.Button
		{
			Content = "✓ Save to 1 GetData Step",
			Height = 30.0,
			Padding = new Thickness(16.0, 4.0, 16.0, 4.0),
			Background = Brush("#059669"),
			Foreground = System.Windows.Media.Brushes.White,
			FontWeight = FontWeights.Bold,
			FontSize = 11.5,
			Cursor = System.Windows.Input.Cursors.Hand
		};
		button5.Click += delegate
		{
			if (multiItems.Count == 0)
			{
				System.Windows.MessageBox.Show("Please pick at least one element or region.", "MultiData", MessageBoxButton.OK, MessageBoxImage.Exclamation);
			}
			else
			{
				string value = JsonSerializer.Serialize(multiItems, new JsonSerializerOptions
				{
					WriteIndented = true
				});
				MultiDataItem multiDataItem = multiItems[0];
				string text = multiItems.FirstOrDefault((MultiDataItem m) => !string.IsNullOrEmpty(m.ImageData))?.ImageData;
				if (string.IsNullOrEmpty(text))
				{
					text = CaptureAndZoomOutRegionToBase64((double)multiDataItem.X + (double)multiDataItem.Width / 2.0, (double)multiDataItem.Y + (double)multiDataItem.Height / 2.0);
				}
				bool flag = multiItems.Any((MultiDataItem m) => m.ConvertDataTable);
				bool flag2 = multiItems.Any((MultiDataItem m) => m.ConvertImage && !m.ConvertText && !m.ConvertDataTable);
				string value2 = (flag ? "Table" : (flag2 ? "Image" : "Text"));
				string currentStepPrefix = CurrentStepPrefix;
				Dictionary<string, object> parameters = new Dictionary<string, object>
				{
					["captureMode"] = "MultiData",
					["multiDataItems"] = value,
					["multiItemCount"] = multiItems.Count.ToString(),
					["outputVariable"] = currentStepPrefix + "_Result",
					["stepName"] = currentStepPrefix,
					["stepPrefix"] = currentStepPrefix,
					["resultType"] = value2,
					["tableOutput"] = (flag ? "true" : "false"),
					["ocrEngine"] = "Auto",
					["lang"] = "Auto",
					["exportToFile"] = "false",
					["x"] = multiDataItem.X.ToString(),
					["y"] = multiDataItem.Y.ToString(),
					["width"] = multiDataItem.Width.ToString(),
					["height"] = multiDataItem.Height.ToString(),
					["screenshotData"] = text ?? "",
					["_delayAfterMs"] = "300"
				};
				RecordedSteps.Add(new RecordedStepData
				{
					Type = StepType.ReadScreenText,
					Parameters = parameters
				});
				_lastActionTime = DateTime.Now;
				UpdateStatus($"MultiData recorded ({multiItems.Count} items in 1 GetData step)");
				int value3 = 1;
				Match match = Regex.Match(CurrentStepPrefix, "GetData(\\d+)", RegexOptions.IgnoreCase);
				if (match.Success && int.TryParse(match.Groups[1].Value, out var result))
				{
					value3 = result + 1;
				}
				CurrentStepPrefix = $"GetData{value3}";
				win.Close();
			}
		};
		System.Windows.Controls.Button button6 = new System.Windows.Controls.Button
		{
			Content = "Cancel",
			Width = 75.0,
			Height = 28.0,
			Background = Brush("#334155"),
			Foreground = System.Windows.Media.Brushes.White,
			Cursor = System.Windows.Input.Cursors.Hand
		};
		button6.Click += delegate
		{
			win.Close();
		};
		DockPanel.SetDock(button5, Dock.Left);
		DockPanel.SetDock(button6, Dock.Right);
		dockPanel2.Children.Add(button5);
		dockPanel2.Children.Add(button6);
		grid.Children.Add(dockPanel2);
		win.Content = grid;
		win.Show();
		await tcs.Task;
		(bool Added, bool IsDuplicate, int Index, string Name) AddElementTarget(CapturedTarget target)
		{
			if (DateTime.Now - lastAddedTime < TimeSpan.FromMilliseconds(400.0))
			{
				return (Added: false, IsDuplicate: false, Index: 0, Name: "");
			}
			Rectangle boundingRect = target.BoundingRect;
			int num = ((boundingRect.Width >= 2) ? boundingRect.Width : ((target.Width >= 2) ? target.Width : 120));
			int num2 = ((boundingRect.Height >= 2) ? boundingRect.Height : ((target.Height >= 2) ? target.Height : 32));
			int x = ((boundingRect.Width >= 2) ? boundingRect.X : target.X);
			int y = ((boundingRect.Height >= 2) ? boundingRect.Y : target.Y);
			int num3 = multiItems.Count + 1;
			string pathStr = ((!string.IsNullOrEmpty(target.AutomationId)) ? $"UIA: AutomationId=\"{target.AutomationId}\" | Class=\"{target.ClassName}\"" : ((!string.IsNullOrEmpty(target.ElementName)) ? $"UIA: Name=\"{target.ElementName}\" | Class=\"{target.ClassName}\"" : $"Coord: X={x}, Y={y}, W={num}, H={num2}"));
			if (multiItems.Any((MultiDataItem m) => m.Path == pathStr && Math.Abs(m.X - x) < 3 && Math.Abs(m.Y - y) < 3))
			{
				return (Added: false, IsDuplicate: true, Index: 0, Name: "");
			}
			lastAddedTime = DateTime.Now;
			string text = CaptureAndZoomOutRegionToBase64((double)x + (double)num / 2.0, (double)y + (double)num2 / 2.0);
			string text2 = ((!string.IsNullOrWhiteSpace(target.ElementName)) ? target.ElementName : $"Item_{num3}");
			string cardId = MultiDataItem.GenerateCardId(multiItems, isTable: false, isImage: false, isText: true);
			string text3 = MultiDataItem.FormatVariable(CurrentStepPrefix, cardId);
			multiItems.Add(new MultiDataItem
			{
				Name = text2,
				SourceType = "Element",
				CardId = cardId,
				Path = pathStr,
				X = x,
				Y = y,
				Width = num,
				Height = num2,
				AutomationId = (target.AutomationId ?? ""),
				ControlType = (target.ControlType ?? ""),
				ClassName = (target.ClassName ?? ""),
				OutputVariable = text3,
				ImageData = (text ?? ""),
				PathText = GetDefaultOutputPath(text3 + ".txt"),
				PathFile = GetDefaultOutputPath(text3 + ".txt"),
				ConvertText = true
			});
			List<MultiDataItem> list = multiItems;
			selectedItem = list[list.Count - 1];
			return (Added: true, IsDuplicate: false, Index: num3, Name: text2);
		}
		UIElement BuildItemCard(MultiDataItem item, int idx)
		{
			bool flag = item == selectedItem;
			bool isElem = item.SourceType == "Element";
			Border card = new Border
			{
				Background = Brush(flag ? "#1E293B" : "#141D2E"),
				BorderBrush = Brush(flag ? "#38BDF8" : (isElem ? "#3B82F6" : "#8B5CF6")),
				BorderThickness = new Thickness(flag ? 2.0 : 1.5),
				CornerRadius = new CornerRadius(6.0),
				Padding = new Thickness(12.0, 10.0, 12.0, 10.0),
				Margin = new Thickness(0.0, 0.0, 0.0, 9.0),
				Cursor = System.Windows.Input.Cursors.Hand,
				Tag = item
			};
			string defaultBorderColor = (isElem ? "#3B82F6" : "#8B5CF6");
			card.MouseEnter += delegate
			{
				if (item != selectedItem)
				{
					card.BorderBrush = Brush(isElem ? "#60A5FA" : "#C084FC");
					card.Background = Brush("#1C273A");
				}
			};
			card.MouseLeave += delegate
			{
				if (item != selectedItem)
				{
					card.BorderBrush = Brush(defaultBorderColor);
					card.Background = Brush("#141D2E");
				}
			};
			card.MouseLeftButtonDown += delegate
			{
				selectedItem = item;
				RefreshList();
			};
			StackPanel stackPanel2 = new StackPanel();
			item.EnsureCardIdentity(CurrentStepPrefix, multiItems, idx + 1);
			Grid grid2 = new Grid
			{
				ColumnDefinitions = 
				{
					new ColumnDefinition
					{
						Width = GridLength.Auto
					},
					new ColumnDefinition
					{
						Width = new GridLength(1.0, GridUnitType.Star)
					},
					new ColumnDefinition
					{
						Width = GridLength.Auto
					},
					new ColumnDefinition
					{
						Width = GridLength.Auto
					}
				}
			};
			Border border = new Border
			{
				MinWidth = 88.0,
				Height = 26.0,
				CornerRadius = new CornerRadius(4.0),
				Background = Brush(isElem ? "#1D4ED8" : "#6D28D9"),
				BorderBrush = Brush(isElem ? "#60A5FA" : "#C084FC"),
				BorderThickness = new Thickness(1.5),
				Padding = new Thickness(8.0, 0.0, 8.0, 0.0),
				VerticalAlignment = VerticalAlignment.Top,
				Margin = new Thickness(0.0, 0.0, 8.0, 0.0)
			};
			border.Child = new TextBlock
			{
				Text = $"#{idx + 1} {item.SourceType}",
				Foreground = System.Windows.Media.Brushes.White,
				FontSize = 11.0,
				FontWeight = FontWeights.Bold,
				HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			};
			Grid.SetColumn(border, 0);
			grid2.Children.Add(border);
			StackPanel stackPanel3 = new StackPanel
			{
				VerticalAlignment = VerticalAlignment.Center
			};
			System.Windows.Controls.TextBox nameBox = new System.Windows.Controls.TextBox
			{
				Text = item.Name,
				Foreground = Brush("#F1F5F9"),
				FontWeight = FontWeights.Bold,
				FontSize = 13.5,
				Background = System.Windows.Media.Brushes.Transparent,
				BorderThickness = new Thickness(0.0),
				Padding = new Thickness(0.0),
				VerticalAlignment = VerticalAlignment.Center
			};
			nameBox.TextChanged += delegate
			{
				item.Name = nameBox.Text;
			};
			stackPanel3.Children.Add(nameBox);
			Grid.SetColumn(stackPanel3, 1);
			grid2.Children.Add(stackPanel3);
			StackPanel stackPanel4 = new StackPanel
			{
				Margin = new Thickness(10.0, 0.0, 0.0, 0.0),
				VerticalAlignment = VerticalAlignment.Center
			};
			TextBlock element = new TextBlock
			{
				Text = "Variable:",
				FontSize = 10.5,
				Foreground = Brush("#94A3B8"),
				Margin = new Thickness(0.0, 0.0, 0.0, 2.0)
			};
			System.Windows.Controls.TextBox varInput = new System.Windows.Controls.TextBox
			{
				Text = item.OutputVariable,
				Width = 140.0,
				Height = 25.0,
				FontSize = 11.5,
				Background = Brush("#0F172A"),
				Foreground = Brush("#F1F5F9"),
				BorderBrush = Brush("#475569"),
				BorderThickness = new Thickness(1.2),
				Padding = new Thickness(5.0, 2.0, 5.0, 2.0)
			};
			varInput.TextChanged += delegate
			{
				item.OutputVariable = varInput.Text;
			};
			stackPanel4.Children.Add(element);
			stackPanel4.Children.Add(varInput);
			Grid.SetColumn(stackPanel4, 2);
			grid2.Children.Add(stackPanel4);
			StackPanel stackPanel5 = new StackPanel
			{
				Orientation = System.Windows.Controls.Orientation.Horizontal,
				Margin = new Thickness(8.0, 0.0, 0.0, 0.0),
				VerticalAlignment = VerticalAlignment.Center
			};
			if (idx > 0)
			{
				System.Windows.Controls.Button button7 = new System.Windows.Controls.Button
				{
					Content = new PackIcon
					{
						Kind = PackIconKind.ArrowUp,
						Width = 13.0,
						Height = 13.0,
						Foreground = Brush("#CBD5E1"),
						VerticalAlignment = VerticalAlignment.Center,
						HorizontalAlignment = System.Windows.HorizontalAlignment.Center
					},
					Width = 24.0,
					Height = 24.0,
					Padding = new Thickness(0.0),
					Background = Brush("#334155"),
					BorderThickness = new Thickness(0.0),
					Cursor = System.Windows.Input.Cursors.Hand,
					Margin = new Thickness(0.0, 0.0, 3.0, 0.0),
					ToolTip = "Move Card Up"
				};
				button7.Click += delegate
				{
					multiItems.RemoveAt(idx);
					multiItems.Insert(idx - 1, item);
					RefreshList();
				};
				stackPanel5.Children.Add(button7);
			}
			if (idx < multiItems.Count - 1)
			{
				System.Windows.Controls.Button button8 = new System.Windows.Controls.Button
				{
					Content = new PackIcon
					{
						Kind = PackIconKind.ArrowDown,
						Width = 13.0,
						Height = 13.0,
						Foreground = Brush("#CBD5E1"),
						VerticalAlignment = VerticalAlignment.Center,
						HorizontalAlignment = System.Windows.HorizontalAlignment.Center
					},
					Width = 24.0,
					Height = 24.0,
					Padding = new Thickness(0.0),
					Background = Brush("#334155"),
					BorderThickness = new Thickness(0.0),
					Cursor = System.Windows.Input.Cursors.Hand,
					Margin = new Thickness(0.0, 0.0, 3.0, 0.0),
					ToolTip = "Move Card Down"
				};
				button8.Click += delegate
				{
					multiItems.RemoveAt(idx);
					multiItems.Insert(idx + 1, item);
					RefreshList();
				};
				stackPanel5.Children.Add(button8);
			}
			System.Windows.Controls.Button button9 = new System.Windows.Controls.Button
			{
				Content = new PackIcon
				{
					Kind = PackIconKind.DeleteOutline,
					Width = 14.0,
					Height = 14.0,
					Foreground = Brush("#FCA5A5"),
					VerticalAlignment = VerticalAlignment.Center,
					HorizontalAlignment = System.Windows.HorizontalAlignment.Center
				},
				Width = 24.0,
				Height = 24.0,
				Padding = new Thickness(0.0),
				Background = Brush("#7F1D1D"),
				BorderThickness = new Thickness(0.0),
				Cursor = System.Windows.Input.Cursors.Hand,
				Margin = new Thickness(3.0, 0.0, 0.0, 0.0),
				ToolTip = "Delete Card"
			};
			button9.Click += delegate
			{
				multiItems.RemoveAt(idx);
				RefreshList();
			};
			stackPanel5.Children.Add(button9);
			Grid.SetColumn(stackPanel5, 4);
			grid2.Children.Add(stackPanel5);
			stackPanel2.Children.Add(grid2);
			if (isElem)
			{
				if (string.IsNullOrWhiteSpace(item.PathText))
				{
					item.PathText = ((!string.IsNullOrWhiteSpace(item.PathFile)) ? item.PathFile : GetDefaultOutputPath(item.GetTextVariableName(CurrentStepPrefix) + ".txt"));
				}
				DockPanel element2 = CreatePathDock("TextPath:", item.PathText, delegate(string p)
				{
					item.PathText = p;
					item.PathFile = p;
				}, "Text Files (*.txt)|*.txt|All Files (*.*)|*.*");
				stackPanel2.Children.Add(element2);
				WrapPanel wrapPanel = new WrapPanel
				{
					Margin = new Thickness(0.0, 2.0, 0.0, 4.0),
					VerticalAlignment = VerticalAlignment.Center
				};
				wrapPanel.Children.Add(new TextBlock
				{
					Text = "Variables:",
					Foreground = Brush("#64748B"),
					FontSize = 9.5,
					FontWeight = FontWeights.SemiBold,
					VerticalAlignment = VerticalAlignment.Center,
					Margin = new Thickness(0.0, 0.0, 6.0, 0.0)
				});
				wrapPanel.Children.Add(CreateVarBadge("{{" + item.GetTextVariableName(CurrentStepPrefix) + "}}", "#065F46", "#34D399"));
				stackPanel2.Children.Add(wrapPanel);
			}
			if (!string.IsNullOrWhiteSpace(item.ValuePreview))
			{
				Border border2 = new Border
				{
					Background = Brush("#0F172A"),
					BorderBrush = Brush("#475569"),
					BorderThickness = new Thickness(1.2),
					CornerRadius = new CornerRadius(4.0),
					Padding = new Thickness(8.0, 5.0, 8.0, 5.0),
					Margin = new Thickness(0.0, 5.0, 0.0, 0.0)
				};
				StackPanel stackPanel6 = new StackPanel
				{
					Orientation = System.Windows.Controls.Orientation.Horizontal
				};
				stackPanel6.Children.Add(new TextBlock
				{
					Text = "Text: ",
					FontSize = 10.5,
					FontWeight = FontWeights.Bold,
					Foreground = Brush("#94A3B8")
				});
				string text = item.ValuePreview.Replace('\r', ' ').Replace('\n', ' ').Trim();
				if (text.Length > 75)
				{
					text = text.Substring(0, 72) + "...";
				}
				stackPanel6.Children.Add(new TextBlock
				{
					Text = "\"" + text + "\"",
					FontSize = 10.5,
					Foreground = Brush("#F1F5F9"),
					TextTrimming = TextTrimming.CharacterEllipsis,
					MaxWidth = 420.0
				});
				border2.Child = stackPanel6;
				stackPanel2.Children.Add(border2);
			}
			System.Windows.Controls.CheckBox chkImage;
			System.Windows.Controls.CheckBox chkText;
			System.Windows.Controls.CheckBox chkTable;
			DockPanel imgPathDock;
			DockPanel txtPathDock;
			DockPanel tblPathDock;
			WrapPanel badgeWrap;
			if (item.SourceType == "Region")
			{
				if (string.IsNullOrWhiteSpace(item.PathImage))
				{
					item.PathImage = GetDefaultOutputPath(item.GetImageVariableName(CurrentStepPrefix) + ".png");
				}
				if (string.IsNullOrWhiteSpace(item.PathText))
				{
					item.PathText = GetDefaultOutputPath(item.GetTextVariableName(CurrentStepPrefix) + ".txt");
				}
				if (string.IsNullOrWhiteSpace(item.PathTable))
				{
					item.PathTable = GetDefaultOutputPath(item.GetTableVariableName(CurrentStepPrefix) + ".xlsx");
				}
				Border border3 = new Border
				{
					Background = Brush("#0F172A"),
					BorderBrush = Brush("#475569"),
					BorderThickness = new Thickness(1.2),
					CornerRadius = new CornerRadius(4.0),
					Padding = new Thickness(8.0, 6.0, 8.0, 6.0),
					Margin = new Thickness(0.0, 6.0, 0.0, 0.0)
				};
				DockPanel dockPanel3 = new DockPanel
				{
					LastChildFill = false
				};
				TextBlock element3 = new TextBlock
				{
					Text = "Convert Format:",
					Foreground = Brush("#94A3B8"),
					FontWeight = FontWeights.SemiBold,
					FontSize = 11.5,
					VerticalAlignment = VerticalAlignment.Center,
					Margin = new Thickness(0.0, 0.0, 12.0, 0.0)
				};
				DockPanel.SetDock(element3, Dock.Left);
				dockPanel3.Children.Add(element3);
				StackPanel stackPanel7 = new StackPanel
				{
					Orientation = System.Windows.Controls.Orientation.Horizontal,
					VerticalAlignment = VerticalAlignment.Center
				};
				chkImage = new System.Windows.Controls.CheckBox
				{
					Content = "Image",
					IsChecked = item.ConvertImage,
					Foreground = Brush("#F1F5F9"),
					FontSize = 12.0,
					FontWeight = FontWeights.Medium,
					Margin = new Thickness(0.0, 0.0, 16.0, 0.0),
					Cursor = System.Windows.Input.Cursors.Hand,
					ToolTip = "Export Region as PNG image (.png) -> generates {{Image_Data}}"
				};
				chkText = new System.Windows.Controls.CheckBox
				{
					Content = "Text",
					IsChecked = item.ConvertText,
					Foreground = Brush("#F1F5F9"),
					FontSize = 12.0,
					FontWeight = FontWeights.Medium,
					Margin = new Thickness(0.0, 0.0, 16.0, 0.0),
					Cursor = System.Windows.Input.Cursors.Hand,
					ToolTip = "Extract text from Region via OCR -> generates {{Text_Data}}"
				};
				chkTable = new System.Windows.Controls.CheckBox
				{
					Content = "DataTable",
					IsChecked = item.ConvertDataTable,
					Foreground = Brush("#F1F5F9"),
					FontSize = 12.0,
					FontWeight = FontWeights.Medium,
					Margin = new Thickness(0.0, 0.0, 12.0, 0.0),
					Cursor = System.Windows.Input.Cursors.Hand,
					ToolTip = "Extract structured table data (DataTable / Grid) from Region -> generates {{DataTable_Data}}"
				};
				StackPanel stackPanel8 = new StackPanel
				{
					Margin = new Thickness(0.0, 6.0, 0.0, 0.0)
				};
				imgPathDock = CreatePathDock("ImagePath:", item.PathImage, delegate(string p)
				{
					item.PathImage = p;
				}, "PNG Image (*.png)|*.png|JPEG (*.jpg)|*.jpg|All Files (*.*)|*.*");
				txtPathDock = CreatePathDock("TextPath:", item.PathText, delegate(string p)
				{
					item.PathText = p;
				}, "Text Files (*.txt)|*.txt|All Files (*.*)|*.*");
				tblPathDock = CreatePathDock("TablePath:", item.PathTable, delegate(string p)
				{
					item.PathTable = p;
				}, "Excel Files (*.xlsx)|*.xlsx|TSV Files (*.tsv)|*.tsv|CSV Files (*.csv)|*.csv|All Files (*.*)|*.*");
				stackPanel8.Children.Add(imgPathDock);
				stackPanel8.Children.Add(txtPathDock);
				stackPanel8.Children.Add(tblPathDock);
				badgeWrap = new WrapPanel
				{
					Margin = new Thickness(0.0, 5.0, 0.0, 0.0),
					VerticalAlignment = VerticalAlignment.Center
				};
				chkImage.Click += delegate
				{
					SyncCheckboxes();
				};
				chkText.Click += delegate
				{
					SyncCheckboxes();
				};
				chkTable.Click += delegate
				{
					SyncCheckboxes();
				};
				stackPanel7.Children.Add(chkImage);
				stackPanel7.Children.Add(chkText);
				stackPanel7.Children.Add(chkTable);
				DockPanel.SetDock(stackPanel7, Dock.Left);
				dockPanel3.Children.Add(stackPanel7);
				System.Windows.Controls.Button button10 = new System.Windows.Controls.Button
				{
					Content = "\ud83d\udc41 View",
					Height = 25.0,
					Padding = new Thickness(10.0, 2.0, 10.0, 2.0),
					FontSize = 11.0,
					FontWeight = FontWeights.Bold,
					Background = Brush("#334155"),
					Foreground = Brush("#F1F5F9"),
					BorderBrush = Brush("#475569"),
					BorderThickness = new Thickness(1.0),
					Cursor = System.Windows.Input.Cursors.Hand,
					ToolTip = "Preview extracted data based on selected formats (Image, Text, DataTable)"
				};
				button10.Click += delegate
				{
					new RegionPreviewWindow(item, win).ShowDialog();
				};
				DockPanel.SetDock(button10, Dock.Right);
				dockPanel3.Children.Add(button10);
				StackPanel stackPanel9 = new StackPanel
				{
					Children = 
					{
						(UIElement)dockPanel3,
						(UIElement)stackPanel8
					}
				};
				UpdatePathsAndBadges();
				stackPanel9.Children.Add(badgeWrap);
				border3.Child = stackPanel9;
				stackPanel2.Children.Add(border3);
			}
			card.Child = stackPanel2;
			return card;
			void SyncCheckboxes()
			{
				item.ConvertImage = chkImage.IsChecked == true;
				item.ConvertText = chkText.IsChecked == true;
				item.ConvertDataTable = chkTable.IsChecked == true;
				if (!item.ConvertImage && !item.ConvertText && !item.ConvertDataTable)
				{
					chkText.IsChecked = true;
					item.ConvertText = true;
				}
				string text2 = MultiDataItem.GenerateCardId(multiItems.Where((MultiDataItem i) => i != item).ToList(), item.ConvertDataTable, item.ConvertImage, item.ConvertText);
				item.CardId = text2;
				string outputVariable = MultiDataItem.FormatVariable(CurrentStepPrefix, text2);
				item.OutputVariable = outputVariable;
				item.Name = item.SourceType + "_" + text2;
				item.PathTable = GetDefaultOutputPath(item.GetTableVariableName(CurrentStepPrefix) + ".xlsx");
				item.PathImage = GetDefaultOutputPath(item.GetImageVariableName(CurrentStepPrefix) + ".png");
				item.PathText = GetDefaultOutputPath(item.GetTextVariableName(CurrentStepPrefix) + ".txt");
				if (item.ConvertDataTable && !item.ConvertText && !item.ConvertImage)
				{
					item.PathFile = item.PathTable;
				}
				else if (item.ConvertImage && !item.ConvertText && !item.ConvertDataTable)
				{
					item.PathFile = item.PathImage;
				}
				else
				{
					item.PathFile = item.PathText;
				}
				item.UpdateFormatString();
				UpdatePathsAndBadges();
			}
			void UpdatePathsAndBadges()
			{
				imgPathDock.Visibility = ((chkImage.IsChecked != true) ? Visibility.Collapsed : Visibility.Visible);
				txtPathDock.Visibility = ((chkText.IsChecked != true) ? Visibility.Collapsed : Visibility.Visible);
				tblPathDock.Visibility = ((chkTable.IsChecked != true) ? Visibility.Collapsed : Visibility.Visible);
				badgeWrap.Children.Clear();
				badgeWrap.Children.Add(new TextBlock
				{
					Text = "Variables:",
					Foreground = Brush("#64748B"),
					FontSize = 9.5,
					FontWeight = FontWeights.SemiBold,
					VerticalAlignment = VerticalAlignment.Center,
					Margin = new Thickness(0.0, 0.0, 6.0, 0.0)
				});
				if (chkImage.IsChecked == true)
				{
					badgeWrap.Children.Add(CreateVarBadge("{{" + item.GetImageVariableName(CurrentStepPrefix) + "}}", "#075985", "#38BDF8"));
				}
				if (chkText.IsChecked == true)
				{
					badgeWrap.Children.Add(CreateVarBadge("{{" + item.GetTextVariableName(CurrentStepPrefix) + "}}", "#065F46", "#34D399"));
				}
				if (chkTable.IsChecked == true)
				{
					badgeWrap.Children.Add(CreateVarBadge("{{" + item.GetTableVariableName(CurrentStepPrefix) + "}}", "#5B21B6", "#A78BFA"));
				}
			}
		}
		static System.Windows.Controls.Button CreateBatchBtn(string label, Action action)
		{
			System.Windows.Controls.Button button7 = new System.Windows.Controls.Button();
			button7.Content = label;
			button7.Height = 24.0;
			button7.Padding = new Thickness(10.0, 2.0, 10.0, 2.0);
			button7.FontSize = 11.0;
			button7.FontWeight = FontWeights.SemiBold;
			button7.Background = Brush("#334155");
			button7.Foreground = Brush("#F1F5F9");
			button7.BorderBrush = Brush("#475569");
			button7.BorderThickness = new Thickness(1.0);
			button7.Cursor = System.Windows.Input.Cursors.Hand;
			button7.Margin = new Thickness(4.0, 0.0, 0.0, 0.0);
			button7.Click += delegate
			{
				action();
			};
			return button7;
		}
		static DockPanel CreatePathDock(string label, string pathVal, Action<string> onPathChanged, string filter)
		{
			DockPanel obj = new DockPanel
			{
				Margin = new Thickness(0.0, 0.0, 0.0, 5.0),
				LastChildFill = true
			};
			TextBlock element = new TextBlock
			{
				Text = label,
				Foreground = Brush("#94A3B8"),
				FontWeight = FontWeights.SemiBold,
				FontSize = 10.5,
				Width = 72.0,
				VerticalAlignment = VerticalAlignment.Center,
				Margin = new Thickness(0.0, 0.0, 6.0, 0.0)
			};
			DockPanel.SetDock(element, Dock.Left);
			obj.Children.Add(element);
			System.Windows.Controls.Button button7 = new System.Windows.Controls.Button
			{
				Content = new PackIcon
				{
					Kind = PackIconKind.FolderOpenOutline,
					Width = 14.0,
					Height = 14.0,
					Foreground = Brush("#60A5FA"),
					VerticalAlignment = VerticalAlignment.Center,
					HorizontalAlignment = System.Windows.HorizontalAlignment.Center
				},
				Width = 26.0,
				Height = 24.0,
				Padding = new Thickness(0.0),
				Background = Brush("#334155"),
				BorderBrush = Brush("#475569"),
				BorderThickness = new Thickness(1.0),
				Cursor = System.Windows.Input.Cursors.Hand,
				Margin = new Thickness(6.0, 0.0, 0.0, 0.0),
				ToolTip = "Browse " + label
			};
			DockPanel.SetDock(button7, Dock.Right);
			obj.Children.Add(button7);
			System.Windows.Controls.TextBox tb = new System.Windows.Controls.TextBox
			{
				Text = pathVal,
				Height = 24.0,
				FontSize = 11.0,
				Background = Brush("#0F172A"),
				Foreground = Brush("#F1F5F9"),
				BorderBrush = Brush("#475569"),
				BorderThickness = new Thickness(1.0),
				Padding = new Thickness(5.0, 1.0, 5.0, 1.0)
			};
			tb.TextChanged += delegate
			{
				onPathChanged(tb.Text);
			};
			button7.Click += delegate
			{
				Microsoft.Win32.SaveFileDialog saveFileDialog = new Microsoft.Win32.SaveFileDialog
				{
					Title = "Select " + label,
					FileName = Path.GetFileName(tb.Text),
					Filter = filter
				};
				if (saveFileDialog.ShowDialog() == true)
				{
					tb.Text = saveFileDialog.FileName;
					onPathChanged(saveFileDialog.FileName);
				}
			};
			obj.Children.Add(tb);
			return obj;
		}
		static Border CreateVarBadge(string varName, string bgHex, string fgHex)
		{
			PackIcon copyIcon = new PackIcon
			{
				Kind = PackIconKind.ContentCopy,
				Width = 11.0,
				Height = 11.0,
				Foreground = Brush(fgHex),
				VerticalAlignment = VerticalAlignment.Center,
				Margin = new Thickness(5.0, 0.0, 0.0, 0.0)
			};
			DateTime lastCopy = DateTime.MinValue;
			StackPanel stackPanel2 = new StackPanel
			{
				Orientation = System.Windows.Controls.Orientation.Horizontal,
				VerticalAlignment = VerticalAlignment.Center
			};
			stackPanel2.Children.Add(new TextBlock
			{
				Text = varName,
				Foreground = Brush(fgHex),
				FontSize = 9.5,
				FontWeight = FontWeights.Bold,
				FontFamily = new System.Windows.Media.FontFamily("Consolas, monospace"),
				VerticalAlignment = VerticalAlignment.Center
			});
			stackPanel2.Children.Add(copyIcon);
			Border border = new Border();
			border.Background = Brush(bgHex);
			border.BorderBrush = Brush(fgHex);
			border.BorderThickness = new Thickness(1.0);
			border.CornerRadius = new CornerRadius(3.0);
			border.Padding = new Thickness(6.0, 2.0, 6.0, 2.0);
			border.Margin = new Thickness(0.0, 0.0, 6.0, 2.0);
			border.Cursor = System.Windows.Input.Cursors.Hand;
			border.ToolTip = "Click to copy " + varName;
			border.Child = stackPanel2;
			border.MouseLeftButtonDown += delegate(object _, MouseButtonEventArgs e)
			{
				e.Handled = true;
				DoCopy();
			};
			return border;
			void DoCopy()
			{
				if (!((DateTime.Now - lastCopy).TotalMilliseconds < 600.0))
				{
					lastCopy = DateTime.Now;
					ClipboardHelper.SetTextAsync(varName);
					copyIcon.Kind = PackIconKind.Check;
					DispatcherTimer timer = new DispatcherTimer
					{
						Interval = TimeSpan.FromSeconds(1.5)
					};
					timer.Tick += delegate
					{
						copyIcon.Kind = PackIconKind.ContentCopy;
						timer.Stop();
					};
					timer.Start();
				}
			}
		}
		void RefreshList()
		{
			itemsStack.Children.Clear();
			statusSub.Text = $"Continuously pick elements or draw regions. All {multiItems.Count} item(s) will be saved into 1 single GetData action.";
			if (multiItems.Count == 0)
			{
				Border border = new Border
				{
					Background = Brush("#131C31"),
					BorderBrush = Brush("#1E293B"),
					BorderThickness = new Thickness(1.0),
					CornerRadius = new CornerRadius(6.0),
					Padding = new Thickness(24.0),
					Margin = new Thickness(0.0, 20.0, 0.0, 0.0)
				};
				TextBlock child = new TextBlock
				{
					Text = "No elements or regions captured yet.\nClick \"\ud83c\udfaf + Pick Element\" or \"\ud83d\udcd0 + Draw Region\" above to get started.",
					Foreground = Brush("#64748B"),
					FontSize = 13.0,
					TextAlignment = TextAlignment.Center,
					LineHeight = 22.0
				};
				border.Child = child;
				itemsStack.Children.Add(border);
			}
			else
			{
				List<MultiDataItem> list = multiItems.Where((MultiDataItem m) => m.SourceType == "Element").ToList();
				List<MultiDataItem> regionItems = multiItems.Where((MultiDataItem m) => m.SourceType == "Region").ToList();
				if (list.Count > 0)
				{
					Border border2 = new Border
					{
						Background = Brush("#172554"),
						BorderBrush = Brush("#3B82F6"),
						BorderThickness = new Thickness(1.5),
						CornerRadius = new CornerRadius(5.0),
						Padding = new Thickness(10.0, 7.0, 10.0, 7.0),
						Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
					};
					border2.Child = new TextBlock
					{
						Text = $"\ud83c\udfaf Elements List ({list.Count})",
						FontSize = 13.0,
						FontWeight = FontWeights.Bold,
						Foreground = Brush("#60A5FA")
					};
					itemsStack.Children.Add(border2);
					foreach (MultiDataItem item in list)
					{
						int idx = multiItems.IndexOf(item);
						itemsStack.Children.Add(BuildItemCard(item, idx));
					}
				}
				if (regionItems.Count > 0)
				{
					Border border3 = new Border
					{
						Background = Brush("#2E1065"),
						BorderBrush = Brush("#8B5CF6"),
						BorderThickness = new Thickness(1.5),
						CornerRadius = new CornerRadius(5.0),
						Padding = new Thickness(10.0, 7.0, 10.0, 7.0),
						Margin = new Thickness(0.0, (list.Count > 0) ? 12 : 0, 0.0, 8.0)
					};
					DockPanel dockPanel3 = new DockPanel
					{
						LastChildFill = false
					};
					TextBlock element = new TextBlock
					{
						Text = $"\ud83d\udcd0 Regions List ({regionItems.Count})",
						FontSize = 13.0,
						FontWeight = FontWeights.Bold,
						Foreground = Brush("#C084FC"),
						VerticalAlignment = VerticalAlignment.Center
					};
					DockPanel.SetDock(element, Dock.Left);
					dockPanel3.Children.Add(element);
					StackPanel stackPanel2 = new StackPanel
					{
						Orientation = System.Windows.Controls.Orientation.Horizontal,
						VerticalAlignment = VerticalAlignment.Center
					};
					stackPanel2.Children.Add(new TextBlock
					{
						Text = "Apply to all:",
						FontSize = 11.0,
						Foreground = Brush("#94A3B8"),
						VerticalAlignment = VerticalAlignment.Center,
						Margin = new Thickness(0.0, 0.0, 6.0, 0.0)
					});
					stackPanel2.Children.Add(CreateBatchBtn("Text", delegate
					{
						foreach (MultiDataItem item2 in regionItems)
						{
							item2.ConvertText = true;
							item2.ConvertImage = false;
							item2.ConvertDataTable = false;
							item2.UpdateFormatString();
						}
						RefreshList();
					}));
					stackPanel2.Children.Add(CreateBatchBtn("Image", delegate
					{
						foreach (MultiDataItem item3 in regionItems)
						{
							item3.ConvertImage = true;
							item3.ConvertText = false;
							item3.ConvertDataTable = false;
							item3.UpdateFormatString();
						}
						RefreshList();
					}));
					stackPanel2.Children.Add(CreateBatchBtn("DataTable", delegate
					{
						foreach (MultiDataItem item4 in regionItems)
						{
							item4.ConvertDataTable = true;
							item4.ConvertText = false;
							item4.ConvertImage = false;
							item4.UpdateFormatString();
						}
						RefreshList();
					}));
					DockPanel.SetDock(stackPanel2, Dock.Right);
					dockPanel3.Children.Add(stackPanel2);
					border3.Child = dockPanel3;
					itemsStack.Children.Add(border3);
					foreach (MultiDataItem item5 in regionItems)
					{
						int idx2 = multiItems.IndexOf(item5);
						itemsStack.Children.Add(BuildItemCard(item5, idx2));
					}
				}
			}
		}
	}

	private void UpdateDragFeedback(POINT current)
	{
		long tickCount = Environment.TickCount64;
		if (tickCount - _lastDragVisualTick < 16)
		{
			return;
		}
		_lastDragVisualTick = tickCount;
		POINT source = _dragStartPoint;
		base.Dispatcher.BeginInvoke((Action)delegate
		{
			if (!_closed && _isDragGesture)
			{
				_highlighter?.ShowDragPath(source.X, source.Y, current.X, current.Y);
			}
		}, DispatcherPriority.Render);
	}

	private void ClearDragFeedback()
	{
		base.Dispatcher.BeginInvoke((Action)delegate
		{
			_highlighter?.ClearDragPath();
		}, DispatcherPriority.Render);
	}

	private void RecordDragPoint(POINT point, bool force = false)
	{
		int num = (int)(Environment.TickCount64 - _dragStartedAt);
		if (_dragPath.Count == 0)
		{
			_dragPath.Add((point.X, point.Y, Math.Max(0, num)));
			return;
		}
		List<(int X, int Y, int Time)> dragPath = _dragPath;
		(int, int, int) tuple = dragPath[dragPath.Count - 1];
		if (force || num - tuple.Item3 >= 8 || Math.Abs(point.X - tuple.Item1) >= 2 || Math.Abs(point.Y - tuple.Item2) >= 2)
		{
			if (_dragPath.Count < 600)
			{
				_dragPath.Add((point.X, point.Y, num));
			}
			else if (force)
			{
				List<(int X, int Y, int Time)> dragPath2 = _dragPath;
				dragPath2[dragPath2.Count - 1] = (point.X, point.Y, num);
			}
		}
	}

	private void RecordDragDrop(POINT source, POINT destination)
	{
		_lastClickTick = 0L;
		_scrollStep = null;
		_lastClickStep = null;
		int num = Math.Clamp((int)(Environment.TickCount64 - _dragStartedAt), 100, 10000);
		double cx = (double)(source.X + destination.X) / 2.0;
		double cy = (double)(source.Y + destination.Y) / 2.0;
		string value = CaptureAndZoomOutRegionToBase64(cx, cy);
		Dictionary<string, object> dictionary = new Dictionary<string, object>
		{
			["sourceX"] = source.X.ToString(),
			["sourceY"] = source.Y.ToString(),
			["destinationX"] = destination.X.ToString(),
			["destinationY"] = destination.Y.ToString(),
			["durationMs"] = num.ToString(),
			["dragPath"] = string.Join(";", _dragPath.Select(((int X, int Y, int Time) p) => $"{p.Time},{p.X},{p.Y}")),
			["_delayAfterMs"] = "300"
		};
		if (!string.IsNullOrEmpty(value))
		{
			dictionary["screenshotData"] = value;
		}
		RecordedSteps.Add(new RecordedStepData
		{
			Type = StepType.DragDrop,
			Parameters = dictionary
		});
		_lastActionTime = DateTime.Now;
		UpdateStatus("Drag & Drop recorded");
	}

	private void RecordMouseWheel(int x, int y, int delta)
	{
		if (_closed || delta == 0)
		{
			return;
		}
		base.Dispatcher.Invoke(delegate
		{
			DateTime now = DateTime.Now;
			if (_scrollStep == null || !RecordedSteps.Contains(_scrollStep))
			{
				RecordDelayBeforeAction(now);
				_scrollDelta = 0;
				string value = CaptureAndZoomOutRegionToBase64(x, y);
				Dictionary<string, object> dictionary = new Dictionary<string, object>
				{
					["_delayAfterMs"] = "300",
					["wheelTimeline"] = ""
				};
				if (!string.IsNullOrEmpty(value))
				{
					dictionary["screenshotData"] = value;
				}
				_scrollStep = new RecordedStepData
				{
					Type = StepType.MouseScroll,
					Parameters = dictionary
				};
				RecordedSteps.Add(_scrollStep);
				_lastScrollTime = now;
			}
			_scrollDelta += delta;
			int value2 = Math.Max(0, (int)(now - _lastScrollTime).TotalMilliseconds);
			string text = $"{value2},{x},{y},{delta}";
			string text2 = _scrollStep.Parameters.GetValueOrDefault("wheelTimeline")?.ToString();
			_scrollStep.Parameters["wheelTimeline"] = (string.IsNullOrEmpty(text2) ? text : (text2 + ";" + text));
			_scrollStep.Parameters["durationMs"] = value2.ToString();
			_lastScrollPoint = new POINT
			{
				X = x,
				Y = y
			};
			_lastActionTime = now;
			CapturedTarget capturedTarget = new CapturedTarget
			{
				X = x,
				Y = y
			};
			UiaProbe.Fill(x, y, capturedTarget);
			string text3 = ((!string.IsNullOrWhiteSpace(capturedTarget.ElementName)) ? capturedTarget.ElementName : $"x={x}, y={y}");
			_scrollStep.Parameters["x"] = x.ToString();
			_scrollStep.Parameters["y"] = y.ToString();
			_scrollStep.Parameters["direction"] = ((_scrollDelta > 0) ? "Up" : "Down");
			_scrollStep.Parameters["delta"] = Math.Abs(_scrollDelta).ToString();
			_scrollStep.Parameters["elementName"] = text3;
			UpdateStatus("Scroll recorded: " + text3);
		});
	}

	private async void OnHoverTimerTick(object? sender, EventArgs e)
	{
		_hoverTimer.Stop();
		if (_closed)
		{
			return;
		}
		if (_textBuffer.Length > 0)
		{
			_typingFlushTimer?.Stop();
			FlushTextBuffer();
		}
		int x = _lastHoverPoint.X;
		int y = _lastHoverPoint.Y;
		CapturedTarget capturedTarget = await base.Dispatcher.InvokeAsync(delegate
		{
			CapturedTarget capturedTarget2 = new CapturedTarget
			{
				X = x,
				Y = y
			};
			nint num2 = WindowFromPoint(new POINT
			{
				X = x,
				Y = y
			});
			if (num2 != IntPtr.Zero)
			{
				StringBuilder stringBuilder = new StringBuilder(256);
				GetClassName(num2, stringBuilder, 256);
				capturedTarget2.ClassName = stringBuilder.ToString();
			}
			UiaProbe.Fill(x, y, capturedTarget2);
			return capturedTarget2;
		});
		CacheNamedHoverTarget(capturedTarget);
		if (!string.IsNullOrWhiteSpace(capturedTarget.ElementName))
		{
			_lastHoverElementName = capturedTarget.ElementName;
		}
		if ((_isBarActive && IsPointInWindow(x, y)) || (x <= 0 && y <= 0))
		{
			return;
		}
		string text = ((!string.IsNullOrWhiteSpace(capturedTarget.ElementName)) ? capturedTarget.ElementName : ((!string.IsNullOrWhiteSpace(capturedTarget.ClassName)) ? capturedTarget.ClassName : $"({x}, {y})"));
		string text2 = ((!string.IsNullOrEmpty(capturedTarget.AutomationId) || !string.IsNullOrEmpty(capturedTarget.ElementName)) ? $"{capturedTarget.AutomationId}_{capturedTarget.ElementName}_{capturedTarget.ClassName}" : $"coord_{x / 16}_{y / 16}");
		if (text2 == _lastHoverIdentity)
		{
			RecordedStepData recordedStepData = RecordedSteps.LastOrDefault();
			if (recordedStepData != null && recordedStepData.Type == StepType.MouseMove)
			{
				int num = (int)(Math.Round((double)Math.Clamp(Math.Max((int)(DateTime.Now - _lastActionTime).TotalMilliseconds, 800), 800, 15000) / 50.0) * 50.0);
				recordedStepData.Parameters["_delayAfterMs"] = num.ToString();
			}
			return;
		}
		_lastHoverIdentity = text2;
		DateTime now = DateTime.Now;
		RecordDelayBeforeAction(now);
		string value = CaptureAndZoomOutRegionToBase64(capturedTarget.X, capturedTarget.Y);
		Dictionary<string, object> dictionary = new Dictionary<string, object>
		{
			["x"] = capturedTarget.X.ToString(),
			["y"] = capturedTarget.Y.ToString(),
			["_delayAfterMs"] = "800",
			["selectorType"] = "Coordinate",
			["automationId"] = capturedTarget.AutomationId,
			["controlType"] = capturedTarget.ControlType,
			["elementName"] = text,
			["className"] = capturedTarget.ClassName
		};
		if (!string.IsNullOrEmpty(value))
		{
			dictionary["screenshotData"] = value;
		}
		RecordedSteps.Add(new RecordedStepData
		{
			Type = StepType.MouseMove,
			Parameters = dictionary
		});
		_lastActionTime = DateTime.Now;
		UpdateStatus("Hover recorded: " + text);
	}

	private void RecordClickAt(int x, int y, StepType clickType = StepType.Click)
	{
		if (_closed)
		{
			return;
		}
		FlushTextBuffer();
		_activeTypingStep = null;
		_scrollStep = null;
		DateTime now = DateTime.Now;
		RecordDelayBeforeAction(now);
		RecordedStepData recordedStepData = RecordedSteps.LastOrDefault();
		if (recordedStepData != null && recordedStepData.Type == StepType.MouseMove)
		{
			object value;
			int result;
			int num = ((recordedStepData.Parameters.TryGetValue("x", out value) && int.TryParse(value?.ToString(), out result)) ? result : (-999));
			object value2;
			int result2;
			int num2 = ((recordedStepData.Parameters.TryGetValue("y", out value2) && int.TryParse(value2?.ToString(), out result2)) ? result2 : (-999));
			if (Math.Abs(x - num) <= 8 && Math.Abs(y - num2) <= 8)
			{
				RecordedSteps.Remove(recordedStepData);
				recordedStepData = RecordedSteps.LastOrDefault();
			}
		}
		bool flag;
		switch (recordedStepData?.Type)
		{
		case StepType.MouseMove:
		case StepType.TypeText:
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		bool flag2 = flag;
		RecordedStepData step = new RecordedStepData
		{
			Type = clickType,
			Parameters = new Dictionary<string, object>
			{
				["selectorType"] = "Coordinate",
				["x"] = x.ToString(),
				["y"] = y.ToString(),
				["_delayAfterMs"] = "300",
				["waitBeforeMs"] = (flag2 ? "150" : "0")
			}
		};
		RecordedSteps.Add(step);
		_lastClickStep = ((clickType == StepType.Click) ? step : null);
		if (clickType == StepType.RightClick)
		{
			_lastClickTick = 0L;
		}
		_lastActionTime = DateTime.Now;
		CapturedTarget hoverSnapshot = null;
		if (TryGetCachedHoverTargetAt(x, y, out CapturedTarget cachedTarget))
		{
			hoverSnapshot = new CapturedTarget
			{
				X = cachedTarget.X,
				Y = cachedTarget.Y,
				AutomationId = cachedTarget.AutomationId,
				ElementName = cachedTarget.ElementName,
				ControlType = cachedTarget.ControlType,
				ClassName = cachedTarget.ClassName,
				HasUiaIdentity = cachedTarget.HasUiaIdentity,
				BoundingRect = cachedTarget.BoundingRect
			};
		}
		Task.Run(delegate
		{
			CapturedTarget target = new CapturedTarget
			{
				X = x,
				Y = y
			};
			nint num3 = WindowFromPoint(new POINT
			{
				X = x,
				Y = y
			});
			if (num3 != IntPtr.Zero)
			{
				GetWindowThreadProcessId(num3, out var processId);
				if (processId == (uint)Environment.ProcessId)
				{
					num3 = Win32Api.FindExternalWindowAtPoint(x, y);
				}
			}
			if (num3 != IntPtr.Zero)
			{
				StringBuilder stringBuilder = new StringBuilder(256);
				GetClassName(num3, stringBuilder, 256);
				target.ClassName = stringBuilder.ToString();
			}
			UiaProbe.Fill(x, y, target);
			string elementName;
			if (hoverSnapshot != null && hoverSnapshot.HasUiaIdentity)
			{
				bool flag3 = string.IsNullOrWhiteSpace(target.ElementName);
				if (!flag3)
				{
					bool flag4;
					switch (target.ControlType)
					{
					case "pane":
					case "window":
					case "document":
					case "group":
						flag4 = true;
						break;
					default:
						flag4 = false;
						break;
					}
					flag3 = flag4;
				}
				if (flag3 || (IsOverlayOrItemType(hoverSnapshot.ControlType) && !IsOverlayOrItemType(target.ControlType)))
				{
					target.AutomationId = hoverSnapshot.AutomationId;
					target.ElementName = hoverSnapshot.ElementName;
					target.ControlType = hoverSnapshot.ControlType;
					target.ClassName = hoverSnapshot.ClassName;
					target.HasUiaIdentity = hoverSnapshot.HasUiaIdentity;
					target.BoundingRect = hoverSnapshot.BoundingRect;
				}
			}
			else if (string.IsNullOrWhiteSpace(target.ElementName) && TryGetCachedElementNameAt(x, y, out elementName))
			{
				target.ElementName = elementName;
			}
			string base64 = CaptureAndZoomOutRegionToBase64(target.X, target.Y);
			if (!string.IsNullOrEmpty(base64))
			{
				target.ImageData = base64;
			}
			_lastClickedTarget = target;
			_lastClickedHwnd = num3;
			_activeTextTarget = target;
			_activeTextHwnd = num3;
			base.Dispatcher.BeginInvoke((Action)delegate
			{
				step.Parameters["automationId"] = target.AutomationId;
				step.Parameters["controlType"] = target.ControlType;
				step.Parameters["className"] = target.ClassName;
				string recordedTargetLabel = GetRecordedTargetLabel(target);
				step.Parameters["elementName"] = recordedTargetLabel;
				_lastHoverIdentity = $"{target.AutomationId}_{target.ElementName}_{target.ClassName}";
				if (!string.IsNullOrEmpty(base64))
				{
					step.Parameters["screenshotData"] = base64;
				}
				StepType type = step.Type;
				UpdateStatus(type switch
				{
					StepType.DoubleClick => "Double Click", 
					StepType.RightClick => "Right Click", 
					_ => "Click", 
				} + " recorded: " + recordedTargetLabel);
			});
		});
	}

	private static string GetRecordedTargetLabel(CapturedTarget target)
	{
		string text = VietnameseTelexDecoder.CleanUnicodeText(target.ElementName).Trim();
		if (IsMeaningfulRecordedLabel(text))
		{
			return text;
		}
		string text2 = ShortenAutomationId(target.AutomationId);
		if (!string.IsNullOrWhiteSpace(text2))
		{
			return text2;
		}
		string text3 = VietnameseTelexDecoder.CleanUnicodeText(target.ClassName).Trim();
		if (IsMeaningfulRecordedLabel(text3))
		{
			return text3;
		}
		if (!string.IsNullOrWhiteSpace(target.ControlType))
		{
			return "Nexacro " + target.ControlType.Trim();
		}
		return "Unnamed UI element";
	}

	private static bool IsMeaningfulRecordedLabel(string? value)
	{
		if (string.IsNullOrWhiteSpace(value))
		{
			return false;
		}
		string text = VietnameseTelexDecoder.CleanUnicodeText(value).Trim();
		if (string.IsNullOrWhiteSpace(text))
		{
			return false;
		}
		if (!text.Equals("DirectUIHWND", StringComparison.OrdinalIgnoreCase) && !text.Equals("nexacontentsbox", StringComparison.OrdinalIgnoreCase) && !text.StartsWith("x=", StringComparison.OrdinalIgnoreCase))
		{
			return UiaTreeSearch.HasMeaningfulName(text);
		}
		return false;
	}

	private static string? ShortenAutomationId(string? automationId)
	{
		if (string.IsNullOrWhiteSpace(automationId))
		{
			return null;
		}
		string[] array = automationId.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		if (array.Length == 0)
		{
			return null;
		}
		int value = Math.Min(2, array.Length);
		return string.Join('.', array[^value..]);
	}

	private static bool IsOverlayOrItemType(string? controlType)
	{
		if (string.IsNullOrWhiteSpace(controlType))
		{
			return false;
		}
		switch (controlType.Trim().ToLowerInvariant())
		{
		case "combobox":
		case "listitem":
		case "menuitem":
		case "list":
		case "menu":
		case "button":
		case "hyperlink":
			return true;
		default:
			return false;
		}
	}

	private void CacheNamedHoverTarget(CapturedTarget target)
	{
		if (!string.IsNullOrWhiteSpace(target.ElementName) || !string.IsNullOrWhiteSpace(target.AutomationId) || IsOverlayOrItemType(target.ControlType))
		{
			_lastNamedHoverTarget = new CapturedTarget
			{
				X = target.X,
				Y = target.Y,
				AutomationId = target.AutomationId,
				ElementName = target.ElementName,
				ControlType = target.ControlType,
				ClassName = target.ClassName,
				HasUiaIdentity = target.HasUiaIdentity,
				BoundingRect = target.BoundingRect
			};
			_lastNamedHoverCapturedAt = DateTime.UtcNow;
		}
	}

	private bool TryGetCachedHoverTargetAt(int x, int y, out CapturedTarget cachedTarget)
	{
		cachedTarget = null;
		CapturedTarget lastNamedHoverTarget = _lastNamedHoverTarget;
		if (lastNamedHoverTarget == null || (!lastNamedHoverTarget.HasUiaIdentity && string.IsNullOrWhiteSpace(lastNamedHoverTarget.ElementName)) || DateTime.UtcNow - _lastNamedHoverCapturedAt > TimeSpan.FromSeconds(5.0))
		{
			return false;
		}
		Rectangle boundingRect = lastNamedHoverTarget.BoundingRect;
		bool num;
		if (boundingRect.Width <= 0 || boundingRect.Height <= 0)
		{
			if (Math.Abs(lastNamedHoverTarget.X - x) > 16)
			{
				goto IL_0099;
			}
			num = Math.Abs(lastNamedHoverTarget.Y - y) <= 16;
		}
		else
		{
			num = boundingRect.Contains(x, y);
		}
		if (num)
		{
			cachedTarget = lastNamedHoverTarget;
			return true;
		}
		goto IL_0099;
		IL_0099:
		return false;
	}

	private bool TryGetCachedElementNameAt(int x, int y, out string elementName)
	{
		elementName = "";
		if (TryGetCachedHoverTargetAt(x, y, out CapturedTarget cachedTarget))
		{
			elementName = cachedTarget.ElementName;
			return true;
		}
		return false;
	}

	private void EnsureTypingSessionStarted()
	{
		if (_isTypingSessionActive)
		{
			return;
		}
		_isTypingSessionActive = true;
		DateTime valueOrDefault = _firstKeyTime.GetValueOrDefault();
		if (!_firstKeyTime.HasValue)
		{
			valueOrDefault = DateTime.Now;
			_firstKeyTime = valueOrDefault;
		}
		_lastKeyTime = DateTime.Now;
		try
		{
			AutomationElement focusedElement = AutomationElement.FocusedElement;
			if (focusedElement != null)
			{
				_activeTextElement = focusedElement;
				_initialControlText = GetControlValueOnlyFromUia(focusedElement);
				if (_activeTextTarget == null)
				{
					_activeTextTarget = CreateTargetFromElement(focusedElement);
				}
			}
		}
		catch
		{
		}
		if (_activeTextElement == null && _lastClickedHwnd != IntPtr.Zero)
		{
			_activeTextHwnd = _lastClickedHwnd;
			_initialControlText = GetControlTextFromHwnd(_lastClickedHwnd);
		}
		if (_activeTextTarget == null)
		{
			_activeTextTarget = _lastClickedTarget ?? _lastNamedHoverTarget;
		}
	}

	private void AppendTypedInput(string value)
	{
		if (string.IsNullOrEmpty(value))
		{
			return;
		}
		value = VietnameseTelexDecoder.CleanUnicodeText(value);
		if (!string.IsNullOrEmpty(value))
		{
			DateTime valueOrDefault = _firstKeyTime.GetValueOrDefault();
			if (!_firstKeyTime.HasValue)
			{
				valueOrDefault = DateTime.Now;
				_firstKeyTime = valueOrDefault;
			}
			_lastKeyTime = DateTime.Now;
			_textBuffer.Append(value);
			_typingFlushTimer?.Stop();
			_typingFlushTimer?.Start();
		}
	}

	private void RemoveLastTypedTextElement()
	{
		if (_textBuffer.Length != 0)
		{
			_lastKeyTime = DateTime.Now;
			_typingFlushTimer?.Stop();
			_typingFlushTimer?.Start();
			TextElementEnumerator textElementEnumerator = StringInfo.GetTextElementEnumerator(_textBuffer.ToString());
			int num = 0;
			while (textElementEnumerator.MoveNext())
			{
				num = textElementEnumerator.ElementIndex;
			}
			_textBuffer.Remove(num, _textBuffer.Length - num);
		}
	}

	private static bool IsHttpUrl(string? text)
	{
		if (string.IsNullOrWhiteSpace(text))
		{
			return false;
		}
		string text2 = text.Trim();
		if (!text2.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !text2.StartsWith("https://", StringComparison.OrdinalIgnoreCase) && !text2.StartsWith("www.", StringComparison.OrdinalIgnoreCase) && (!text2.Contains(".com", StringComparison.OrdinalIgnoreCase) || text2.Contains(' ')) && (!text2.Contains(".net", StringComparison.OrdinalIgnoreCase) || text2.Contains(' ')) && (!text2.Contains(".vn", StringComparison.OrdinalIgnoreCase) || text2.Contains(' ')))
		{
			if (text2.Contains(".org", StringComparison.OrdinalIgnoreCase))
			{
				return !text2.Contains(' ');
			}
			return false;
		}
		return true;
	}

	private static bool IsBrowserOrAddressBar(nint hwnd, CapturedTarget? target)
	{
		try
		{
			if (hwnd != IntPtr.Zero)
			{
				Win32Api.GetWindowThreadProcessId(hwnd, out var lpdwProcessId);
				if (lpdwProcessId != 0)
				{
					bool flag;
					switch (Process.GetProcessById((int)lpdwProcessId).ProcessName.ToLowerInvariant())
					{
					case "msedge":
					case "chrome":
					case "brave":
					case "firefox":
					case "opera":
						flag = true;
						break;
					default:
						flag = false;
						break;
					}
					if (flag)
					{
						return true;
					}
				}
			}
			if (target != null)
			{
				string text = (target.ClassName ?? "").ToLowerInvariant();
				string text2 = (target.ElementName ?? "").ToLowerInvariant();
				if (text.Contains("chrome") || text.Contains("edge") || text.Contains("omnibox") || text.Contains("d3d"))
				{
					return true;
				}
				if (text2.Contains("address") || text2.Contains("search") || text2.Contains("url") || text2.Contains("địa chỉ"))
				{
					return true;
				}
			}
		}
		catch
		{
		}
		return false;
	}

	private void FlushTextBuffer(bool isCommitted = true, bool pressEnter = false, bool isTab = false)
	{
		_typingFlushTimer?.Stop();
		if (!_isTypingSessionActive && _textBuffer.Length == 0 && !_clearFirst && _activeTypingStep == null)
		{
			return;
		}
		if (isCommitted)
		{
			_isTypingSessionActive = false;
		}
		string text = _textBuffer.ToString();
		if (isCommitted)
		{
			_textBuffer.Clear();
		}
		string decodedTyped = "";
		if (!string.IsNullOrEmpty(text))
		{
			decodedTyped = VietnameseTelexDecoder.CollapseProgressiveEvolution(text);
			if (!VietnameseTelexDecoder.ContainsVietnameseAccents(decodedTyped))
			{
				string text2 = VietnameseTelexDecoder.Decode(decodedTyped);
				if (VietnameseTelexDecoder.ContainsVietnameseAccents(text2))
				{
					decodedTyped = VietnameseTelexDecoder.CollapseProgressiveEvolution(text2);
				}
			}
			decodedTyped = VietnameseTelexDecoder.CleanUnicodeText(decodedTyped);
		}
		string text3 = "";
		string text4 = TryReadCurrentControlText(_activeTextElement);
		if (!string.IsNullOrEmpty(text4) && !IsMaskedPasswordText(text4))
		{
			string text5 = VietnameseTelexDecoder.CleanUnicodeText(text4);
			RecordedStepData recordedStepData = RecordedSteps.LastOrDefault();
			if (recordedStepData != null && recordedStepData.Type == StepType.TypeText && recordedStepData.Parameters.TryGetValue("text", out object value) && value is string text6 && !string.IsNullOrEmpty(text6))
			{
				string text7 = VietnameseTelexDecoder.CleanUnicodeText(text6).Trim();
				if (!string.IsNullOrEmpty(text7) && (text5.Contains('\r') || text5.Contains('\n')))
				{
					int num = text5.IndexOf(text7, StringComparison.OrdinalIgnoreCase);
					if (num >= 0)
					{
						string text8 = text5.Substring(num + text7.Length).TrimStart('\r', '\n', ' ', '\t');
						if (!string.IsNullOrEmpty(text8))
						{
							text5 = text8;
						}
					}
				}
			}
			if (!string.IsNullOrEmpty(decodedTyped) && (text5.Contains('\r') || text5.Contains('\n')))
			{
				string[] array = text5.Split(new string[3] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
				string text9 = array.LastOrDefault((string l) => l.Trim().EndsWith(decodedTyped.Trim(), StringComparison.OrdinalIgnoreCase) || decodedTyped.Trim().EndsWith(l.Trim(), StringComparison.OrdinalIgnoreCase));
				if (!string.IsNullOrEmpty(text9))
				{
					text5 = text9.Trim();
				}
				else if (array.Length != 0)
				{
					text5 = array[^1].Trim();
				}
			}
			text3 = ((string.IsNullOrEmpty(decodedTyped) || decodedTyped.Length <= text5.Length) ? text5 : decodedTyped);
		}
		else if (!string.IsNullOrEmpty(decodedTyped))
		{
			text3 = decodedTyped;
		}
		if (string.IsNullOrWhiteSpace(text3))
		{
			if (isCommitted)
			{
				if (_activeTypingStep != null && RecordedSteps.Contains(_activeTypingStep))
				{
					RecordedSteps.Remove(_activeTypingStep);
				}
				_activeTypingStep = null;
				_clearFirst = false;
				_firstKeyTime = null;
				_lastKeyTime = null;
				_activeTextElement = null;
				_activeTextHwnd = IntPtr.Zero;
				_activeTextTarget = null;
				_initialControlText = null;
			}
			return;
		}
		DateTime now = DateTime.Now;
		DateTime actionStartTime = _firstKeyTime ?? now;
		DateTime lastActionTime = _lastKeyTime ?? now;
		if (isCommitted)
		{
			_firstKeyTime = null;
			_lastKeyTime = null;
		}
		bool num2 = IsHttpUrl(text3);
		CapturedTarget capturedTarget = _activeTextTarget ?? _lastClickedTarget ?? _lastNamedHoverTarget;
		bool flag = IsBrowserOrAddressBar((_activeTextHwnd != IntPtr.Zero) ? _activeTextHwnd : WindowFromPoint(new POINT
		{
			X = (capturedTarget?.X ?? 0),
			Y = (capturedTarget?.Y ?? 0)
		}), capturedTarget);
		if (num2 && (flag || pressEnter))
		{
			if (_activeTypingStep != null && RecordedSteps.Contains(_activeTypingStep))
			{
				RecordedSteps.Remove(_activeTypingStep);
			}
			while (RecordedSteps.Count > 0)
			{
				List<RecordedStepData> recordedSteps = RecordedSteps;
				StepType type = recordedSteps[recordedSteps.Count - 1].Type;
				if (((uint)type > 1u && type != StepType.MouseMove && type != StepType.ClickContinues) || 1 == 0)
				{
					break;
				}
				RecordedSteps.RemoveAt(RecordedSteps.Count - 1);
			}
			string text10 = text3.Trim();
			if (text10.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
			{
				text10 = "https://" + text10;
			}
			else if (!text10.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !text10.StartsWith("https://", StringComparison.OrdinalIgnoreCase) && !text10.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
			{
				text10 = "http://" + text10;
			}
			RecordedSteps.Add(new RecordedStepData
			{
				Type = StepType.OpenEdge,
				Parameters = new Dictionary<string, object>
				{
					["url"] = text10,
					["killExisting"] = "false",
					["profileDirectory"] = "Default",
					["_delayAfterMs"] = "5000"
				}
			});
			RecordedSteps.Add(new RecordedStepData
			{
				Type = StepType.MaximizeWindow,
				Parameters = new Dictionary<string, object>
				{
					["windowTitle"] = "Edge",
					["_delayAfterMs"] = "300"
				}
			});
			_lastActionTime = lastActionTime;
			UpdateStatus("Recorded: Open Edge (" + text10 + ") + Maximize Window");
			if (isCommitted)
			{
				_activeTypingStep = null;
				_clearFirst = false;
				_activeTextElement = null;
				_activeTextHwnd = IntPtr.Zero;
				_activeTextTarget = null;
				_initialControlText = null;
			}
			return;
		}
		if (_activeTypingStep != null && RecordedSteps.Contains(_activeTypingStep))
		{
			_activeTypingStep.Parameters["text"] = text3;
			if (pressEnter)
			{
				_activeTypingStep.Parameters["pressEnter"] = "True";
			}
			_lastActionTime = lastActionTime;
			string text11 = new string('•', Math.Clamp(text3.Length, 1, 8));
			UpdateStatus(isCommitted ? ("Type recorded: \"" + text11 + "\"") : ("Typing: \"" + text11 + "\""));
			if (isCommitted)
			{
				_activeTypingStep = null;
				_clearFirst = false;
				_activeTextElement = null;
				_activeTextHwnd = IntPtr.Zero;
				_activeTextTarget = null;
				_initialControlText = null;
			}
			return;
		}
		if (!isCommitted)
		{
			string text12 = new string('•', Math.Clamp(text3.Length, 1, 8));
			UpdateStatus("Typing: \"" + text12 + "\"");
			return;
		}
		RecordDelayBeforeAction(actionStartTime);
		RecordedStepData recordedStepData2 = RecordedSteps.LastOrDefault();
		object value2;
		bool flag2 = recordedStepData2 != null && recordedStepData2.Type == StepType.TypeText && recordedStepData2.Parameters.TryGetValue("pressEnter", out value2) && value2?.ToString() == "True";
		bool flag3 = _clearFirst && !flag2;
		Dictionary<string, object> dictionary = new Dictionary<string, object>
		{
			["text"] = text3,
			["typingDelay"] = "0",
			["inputMethod"] = "Paste",
			["clearFirst"] = (flag3 ? "True" : "False"),
			["pressEnter"] = (pressEnter ? "True" : "False"),
			["_delayAfterMs"] = "300"
		};
		CapturedTarget capturedTarget2 = _activeTextTarget ?? _lastClickedTarget ?? _lastNamedHoverTarget;
		if (capturedTarget2 != null)
		{
			dictionary["elementName"] = GetRecordedTargetLabel(capturedTarget2);
			dictionary["automationId"] = capturedTarget2.AutomationId;
			dictionary["controlType"] = capturedTarget2.ControlType;
			dictionary["className"] = capturedTarget2.ClassName;
			dictionary["x"] = capturedTarget2.X.ToString();
			dictionary["y"] = capturedTarget2.Y.ToString();
			dictionary["selectorType"] = "Coordinate";
			if (!string.IsNullOrEmpty(capturedTarget2.ImageData))
			{
				dictionary["screenshotData"] = capturedTarget2.ImageData;
			}
			else if (capturedTarget2.X > 0 && capturedTarget2.Y > 0)
			{
				string text13 = CaptureAndZoomOutRegionToBase64(capturedTarget2.X, capturedTarget2.Y);
				if (!string.IsNullOrEmpty(text13))
				{
					dictionary["screenshotData"] = text13;
					capturedTarget2.ImageData = text13;
				}
			}
		}
		else if (!string.IsNullOrWhiteSpace(_lastHoverElementName))
		{
			dictionary["elementName"] = _lastHoverElementName;
		}
		_clearFirst = false;
		_activeTextElement = null;
		_activeTextHwnd = IntPtr.Zero;
		_activeTextTarget = null;
		_initialControlText = null;
		RecordedStepData item = new RecordedStepData
		{
			Type = StepType.TypeText,
			Parameters = dictionary
		};
		RecordedSteps.Add(item);
		_lastActionTime = lastActionTime;
		_activeTypingStep = null;
		string text14 = new string('•', Math.Clamp(text3.Length, 1, 8));
		UpdateStatus("Type recorded: \"" + text14 + "\"");
	}

	private void RecordDelayBeforeAction(DateTime actionStartTime)
	{
		RecordedStepData recordedStepData = RecordedSteps.LastOrDefault();
		if (recordedStepData != null)
		{
			int num = (int)(actionStartTime - _lastActionTime).TotalMilliseconds;
			if (num >= 100)
			{
				StepType type = recordedStepData.Type;
				bool flag = ((type == StepType.MouseMove || type == StepType.TypeText) ? true : false);
				int val = (flag ? 800 : 100);
				int num2 = (int)(Math.Round((double)Math.Clamp(Math.Max(num, val), 100, 15000) / 50.0) * 50.0);
				recordedStepData.Parameters["_delayAfterMs"] = num2.ToString();
			}
		}
	}

	private void UpdateStatus(string status)
	{
		_statusText.Text = status;
	}

	private void FinishRecording(bool save)
	{
		if (_closed)
		{
			return;
		}
		_closed = true;
		SuspendRecordingHooks();
		try
		{
			_highlightTimer?.Stop();
			_hoverTimer?.Stop();
			if (_highlightTimer != null)
			{
				_highlightTimer.Tick -= OnHighlightTimerTick;
			}
			if (_hoverTimer != null)
			{
				_hoverTimer.Tick -= OnHoverTimerTick;
			}
			if (_highlighter != null)
			{
				_highlighter.ClearHighlight();
				_highlighter.ClearDragPath();
				_highlighter.Hide();
			}
		}
		catch
		{
		}
		if (save)
		{
			FlushTextBuffer();
			RecordedSteps.RemoveAll((RecordedStepData s) => s.Type == StepType.TypeText && (!s.Parameters.TryGetValue("text", out object value) || string.IsNullOrWhiteSpace(value?.ToString())));
			System.Windows.MessageBox.Show(this, $"Successfully recorded {RecordedSteps.Count} steps!", "Recording Complete", MessageBoxButton.OK, MessageBoxImage.Asterisk);
		}
		else
		{
			IsCancelled = true;
			RecordedSteps.Clear();
		}
		Close();
	}

	private void FocusExternalWindowAtPoint(int x, int y)
	{
		nint num = WindowFromPoint(new POINT
		{
			X = x,
			Y = y
		});
		uint processId = 0u;
		if (num != IntPtr.Zero)
		{
			GetWindowThreadProcessId(num, out processId);
		}
		if (num == IntPtr.Zero || processId == (uint)Environment.ProcessId)
		{
			num = Win32Api.FindExternalWindowAtPoint(x, y);
		}
		if (num != IntPtr.Zero)
		{
			nint num2 = GetAncestor(num, 2u);
			if (num2 == IntPtr.Zero)
			{
				num2 = num;
			}
			if (GetWindowThreadProcessId(num2, out processId) != 0 && processId != (uint)Environment.ProcessId)
			{
				_lastExternalWindow = num2;
			}
		}
	}

	private bool IsPointOnActionControls(int screenX, int screenY)
	{
		if (_closed)
		{
			return false;
		}
		try
		{
			System.Windows.Point point = PointFromScreen(new System.Windows.Point(screenX, screenY));
			if (_saveBtn != null && _saveBtn.IsVisible && new Rect(_saveBtn.TranslatePoint(new System.Windows.Point(0.0, 0.0), this), _saveBtn.RenderSize).Contains(point))
			{
				return true;
			}
			if (_cancelBtn != null && _cancelBtn.IsVisible && new Rect(_cancelBtn.TranslatePoint(new System.Windows.Point(0.0, 0.0), this), _cancelBtn.RenderSize).Contains(point))
			{
				return true;
			}
			if (_dockBtn != null && _dockBtn.IsVisible && new Rect(_dockBtn.TranslatePoint(new System.Windows.Point(0.0, 0.0), this), _dockBtn.RenderSize).Contains(point))
			{
				return true;
			}
			if (_dragGrip != null && _dragGrip.IsVisible && new Rect(_dragGrip.TranslatePoint(new System.Windows.Point(0.0, 0.0), this), _dragGrip.RenderSize).Contains(point))
			{
				return true;
			}
		}
		catch
		{
		}
		return false;
	}

	private void UpdateProximityGhost(POINT pt)
	{
		if (_closed || _toolbarBorder == null)
		{
			return;
		}
		nint handle = new WindowInteropHelper(this).Handle;
		if (handle != IntPtr.Zero && GetWindowRect(handle, out var rect))
		{
			int num = rect.left - 25;
			int num2 = rect.right + 25;
			int num3 = rect.top - 20;
			int num4 = rect.bottom + 25;
			bool flag = pt.X >= num && pt.X <= num2 && pt.Y >= num3 && pt.Y <= num4;
			double num5 = (IsPointOnActionControls(pt.X, pt.Y) ? 0.95 : ((!flag) ? 0.85 : 0.18));
			if (Math.Abs(base.Opacity - num5) > 0.05)
			{
				base.Opacity = num5;
			}
		}
	}

	public void RestoreExternalWindowFocus()
	{
		if (_lastExternalWindow != IntPtr.Zero && IsWindow(_lastExternalWindow))
		{
			SetForegroundWindow(_lastExternalWindow);
		}
	}

	private static bool IsChildOfButton(DependencyObject? obj)
	{
		while (obj != null)
		{
			if (obj is System.Windows.Controls.Button)
			{
				return true;
			}
			obj = VisualTreeHelper.GetParent(obj);
		}
		return false;
	}

	private bool IsPointInWindow(int x, int y)
	{
		nint handle = new WindowInteropHelper(this).Handle;
		if (handle == IntPtr.Zero)
		{
			return false;
		}
		if (GetWindowRect(handle, out var rect))
		{
			if (x >= rect.left && x <= rect.right && y >= rect.top)
			{
				return y <= rect.bottom;
			}
			return false;
		}
		return false;
	}

	private bool IsPointOnBorder(int x, int y, int borderTolerance = 7)
	{
		nint handle = new WindowInteropHelper(this).Handle;
		if (handle == IntPtr.Zero)
		{
			return false;
		}
		if (GetWindowRect(handle, out var rect))
		{
			if (x < rect.left || x > rect.right || y < rect.top || y > rect.bottom)
			{
				return false;
			}
			bool num = x <= rect.left + borderTolerance;
			bool flag = x >= rect.right - borderTolerance;
			bool flag2 = y <= rect.top + borderTolerance;
			bool flag3 = y >= rect.bottom - borderTolerance;
			bool flag4 = x <= rect.left + 30;
			return num || flag || flag2 || flag3 || flag4;
		}
		return false;
	}

	private void SetBarActive(bool active)
	{
		if (_closed)
		{
			return;
		}
		_isBarActive = active;
		if (_toolbarBorder != null)
		{
			if (active)
			{
				base.Opacity = 1.0;
				_toolbarBorder.Background = Brush("#F2101626");
				_toolbarBorder.BorderBrush = Brush("#00E5FF");
				_toolbarBorder.BorderThickness = new Thickness(3.0);
				SetPassThrough(enable: false);
			}
			else
			{
				base.Opacity = 0.55;
				_toolbarBorder.Background = Brush("#50101626");
				_toolbarBorder.BorderBrush = Brush("#38BDF8");
				_toolbarBorder.BorderThickness = new Thickness(2.5);
				SetPassThrough(enable: true);
			}
		}
	}

	private void SetPassThrough(bool enable)
	{
		nint handle = new WindowInteropHelper(this).Handle;
		if (handle != IntPtr.Zero)
		{
			int windowLong = GetWindowLong(handle, -20);
			if (enable)
			{
				SetWindowLong(handle, -20, windowLong | 0x20 | 0x80 | 0x8000000);
			}
			else
			{
				SetWindowLong(handle, -20, (windowLong & -33) | 0x80 | 0x8000000);
			}
		}
	}

	private void Cleanup()
	{
		_closed = true;
		try
		{
			_typingFlushTimer?.Stop();
			_hoverTimer?.Stop();
			_highlightTimer?.Stop();
			if (_highlightTimer != null)
			{
				_highlightTimer.Tick -= OnHighlightTimerTick;
			}
			if (_hoverTimer != null)
			{
				_hoverTimer.Tick -= OnHoverTimerTick;
			}
		}
		catch
		{
		}
		SuspendRecordingHooks();
		if (_highlighter != null)
		{
			try
			{
				_highlighter.Close();
			}
			catch
			{
			}
			_highlighter = null;
		}
		RestoreExternalWindowFocus();
	}

	private static bool IsLikelyTypedKey(int vk)
	{
		bool flag = (vk >= 48 && vk <= 57) || (vk >= 65 && vk <= 90);
		if (!flag)
		{
			bool flag2 = (((uint)(vk - 186) <= 6u || (uint)(vk - 219) <= 3u || vk == 226) ? true : false);
			flag = flag2;
		}
		return flag;
	}

	private static string? GetHotKeyKeyName(int vk)
	{
		if (vk >= 65 && vk <= 90)
		{
			return ((char)vk).ToString();
		}
		if (vk >= 112 && vk <= 123)
		{
			return $"F{vk - 111}";
		}
		return vk switch
		{
			8 => "Back", 
			9 => "Tab", 
			13 => "Return", 
			27 => "Escape", 
			32 => "Space", 
			33 => "Prior", 
			34 => "Next", 
			35 => "End", 
			36 => "Home", 
			37 => "Left", 
			38 => "Up", 
			39 => "Right", 
			40 => "Down", 
			45 => "Insert", 
			46 => "Delete", 
			_ => KeyInterop.KeyFromVirtualKey(vk).ToString(), 
		};
	}

	private static string GetCharsFromKeys(int vkCode, int scanCode, bool shiftPressed)
	{
		StringBuilder stringBuilder = new StringBuilder(64);
		byte[] array = new byte[256];
		if (shiftPressed)
		{
			array[16] = 128;
		}
		if ((GetKeyState(17) & 0x8000) != 0)
		{
			array[17] = 128;
		}
		if ((GetKeyState(20) & 1) != 0)
		{
			array[20] = 1;
		}
		if ((GetKeyState(18) & 0x8000) != 0)
		{
			array[18] = 128;
		}
		uint processId;
		uint windowThreadProcessId = GetWindowThreadProcessId(GetForegroundWindow(), out processId);
		nint dwhkl = ((windowThreadProcessId != 0) ? GetKeyboardLayout(windowThreadProcessId) : IntPtr.Zero);
		if (ToUnicodeEx((uint)vkCode, (uint)scanCode, array, stringBuilder, stringBuilder.Capacity, 0u, dwhkl) > 0)
		{
			return stringBuilder.ToString();
		}
		if (ToUnicode((uint)vkCode, (uint)scanCode, array, stringBuilder, stringBuilder.Capacity, 0u) <= 0)
		{
			return string.Empty;
		}
		return stringBuilder.ToString();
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

	[DllImport("user32.dll", SetLastError = true)]
	private static extern nint SetWindowsHookEx(int id, LowLevelHookProc proc, nint hMod, uint thread);

	[DllImport("user32.dll", SetLastError = true)]
	private static extern bool UnhookWindowsHookEx(nint h);

	[DllImport("user32.dll")]
	private static extern nint CallNextHookEx(nint h, int code, nint w, nint l);

	[DllImport("user32.dll")]
	private static extern short GetAsyncKeyState(int vKey);

	[DllImport("user32.dll")]
	private static extern bool GetCursorPos(out POINT lpPoint);

	[DllImport("user32.dll")]
	private static extern nint WindowFromPoint(POINT Point);

	[DllImport("user32.dll", CharSet = CharSet.Auto)]
	private static extern int GetClassName(nint hWnd, StringBuilder lpClassName, int nMaxCount);

	[DllImport("kernel32.dll", CharSet = CharSet.Auto)]
	private static extern nint GetModuleHandle(string? lpModuleName);

	[DllImport("user32.dll")]
	private static extern nint GetAncestor(nint hWnd, uint gaFlags);

	[DllImport("user32.dll")]
	private static extern bool SetForegroundWindow(nint hWnd);

	[DllImport("user32.dll")]
	private static extern bool IsWindow(nint hWnd);

	[DllImport("user32.dll")]
	private static extern bool GetWindowRect(nint hWnd, out RECT rect);

	[DllImport("user32.dll")]
	private static extern bool GetGUIThreadInfo(uint idThread, ref GUITHREADINFO lpgui);

	[DllImport("user32.dll")]
	private static extern nint GetForegroundWindow();

	[DllImport("user32.dll")]
	private static extern nint GetKeyboardLayout(uint idThread);

	[DllImport("user32.dll")]
	private static extern int ToUnicodeEx(uint wVirtKey, uint wScanCode, byte[] lpKeyState, [Out][MarshalAs(UnmanagedType.LPWStr)] StringBuilder pwszBuff, int cchBuff, uint wFlags, nint dwhkl);

	[DllImport("user32.dll", CharSet = CharSet.Auto)]
	private static extern nint SendMessageTimeout(nint hWnd, uint Msg, nint wParam, [Out] StringBuilder? lParam, uint fuFlags, uint uTimeout, out nint lpdwResult);

	private static string? GetControlValueOnlyFromUia(AutomationElement? el)
	{
		if (el == null)
		{
			return null;
		}
		try
		{
			if (el.Current.IsPassword)
			{
				return null;
			}
			if (el.TryGetCurrentPattern(ValuePattern.Pattern, out var patternObject) && patternObject is ValuePattern { Current: { IsReadOnly: false }, Current: { Value: var value } } && !string.IsNullOrEmpty(value) && !IsGenericControlLabel(value.Trim(), el) && !IsMaskedPasswordText(value.Trim()))
			{
				return value;
			}
			if (el.TryGetCurrentPattern(TextPattern.Pattern, out var patternObject2) && patternObject2 is TextPattern textPattern)
			{
				string text = textPattern.DocumentRange?.GetText(-1);
				if (!string.IsNullOrEmpty(text))
				{
					string text2 = text.TrimEnd('\r', '\n');
					if (!IsGenericControlLabel(text2, el) && !IsMaskedPasswordText(text2))
					{
						return text2;
					}
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private static bool IsMaskedPasswordText(string? text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return false;
		}
		string text2 = text.Trim();
		if (text2.Length == 0)
		{
			return false;
		}
		bool result = true;
		string text3 = text2;
		for (int i = 0; i < text3.Length; i++)
		{
			bool flag;
			switch (text3[i])
			{
			case '*':
			case '•':
			case '∙':
			case '▪':
			case '▫':
			case '○':
			case '●':
				flag = true;
				break;
			default:
				flag = false;
				break;
			}
			if (!flag)
			{
				result = false;
				break;
			}
		}
		return result;
	}

	private static bool IsGenericControlLabel(string text, AutomationElement? el)
	{
		if (string.IsNullOrWhiteSpace(text))
		{
			return true;
		}
		string text2 = text.Trim();
		if (text2.Equals("Edit Cell", StringComparison.OrdinalIgnoreCase) || text2.Equals("Cell", StringComparison.OrdinalIgnoreCase) || text2.Equals("Edit", StringComparison.OrdinalIgnoreCase) || text2.Equals("TextBox", StringComparison.OrdinalIgnoreCase) || text2.Equals("Text Editor", StringComparison.OrdinalIgnoreCase) || text2.Equals("Chrome Legacy Window", StringComparison.OrdinalIgnoreCase) || text2.Equals("Chrome_RenderWidgetHostHWND", StringComparison.OrdinalIgnoreCase) || text2.Equals("Intermediate D3D Window", StringComparison.OrdinalIgnoreCase) || text2.Equals("DirectUIHWND", StringComparison.OrdinalIgnoreCase) || text2.StartsWith("Chrome Legacy Window", StringComparison.OrdinalIgnoreCase) || text2.StartsWith("Chrome_RenderWidgetHostHWND", StringComparison.OrdinalIgnoreCase) || text2.EndsWith("- Google Chrome", StringComparison.OrdinalIgnoreCase) || text2.EndsWith("- Microsoft Edge", StringComparison.OrdinalIgnoreCase) || text2.EndsWith("- Excel", StringComparison.OrdinalIgnoreCase))
		{
			return true;
		}
		if (el != null)
		{
			try
			{
				string name = el.Current.Name;
				if (!string.IsNullOrWhiteSpace(name) && text2.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
				string helpText = el.Current.HelpText;
				if (!string.IsNullOrWhiteSpace(helpText) && text2.Equals(helpText.Trim(), StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
				string className = el.Current.ClassName;
				if (!string.IsNullOrWhiteSpace(className) && text2.Equals(className.Trim(), StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}
			catch
			{
			}
		}
		return false;
	}

	[DllImport("user32.dll")]
	private static extern bool EnumChildWindows(nint hWndParent, EnumWindowsProc lpEnumFunc, nint lParam);

	private static string? GetControlTextFromHwnd(nint hwnd)
	{
		if (hwnd == IntPtr.Zero)
		{
			return null;
		}
		try
		{
			StringBuilder stringBuilder = new StringBuilder(2048);
			if (SendMessageTimeout(hwnd, 13u, new IntPtr(stringBuilder.Capacity), stringBuilder, 2u, 300u, out var _) != IntPtr.Zero)
			{
				string text = stringBuilder.ToString();
				if (!string.IsNullOrEmpty(text))
				{
					return text;
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private static string? GetFocusedHwndText()
	{
		try
		{
			nint foregroundWindow = GetForegroundWindow();
			if (foregroundWindow == IntPtr.Zero)
			{
				return null;
			}
			uint processId;
			uint windowThreadProcessId = GetWindowThreadProcessId(foregroundWindow, out processId);
			if (windowThreadProcessId != 0)
			{
				GUITHREADINFO lpgui = default(GUITHREADINFO);
				lpgui.cbSize = Marshal.SizeOf(lpgui);
				if (GetGUIThreadInfo(windowThreadProcessId, ref lpgui) && lpgui.hwndFocus != IntPtr.Zero && lpgui.hwndFocus != foregroundWindow)
				{
					StringBuilder stringBuilder = new StringBuilder(128);
					GetClassName(lpgui.hwndFocus, stringBuilder, 128);
					string text = stringBuilder.ToString();
					if (text.Contains("Edit", StringComparison.OrdinalIgnoreCase) || text.StartsWith("EXCEL<", StringComparison.OrdinalIgnoreCase))
					{
						string controlTextFromHwnd = GetControlTextFromHwnd(lpgui.hwndFocus);
						if (!string.IsNullOrEmpty(controlTextFromHwnd) && !IsGenericControlLabel(controlTextFromHwnd, null))
						{
							return controlTextFromHwnd;
						}
					}
				}
			}
		}
		catch
		{
		}
		return null;
	}

	[DllImport("ole32.dll", PreserveSig = false)]
	private static extern void CLSIDFromProgID([MarshalAs(UnmanagedType.LPWStr)] string lpszProgID, out Guid pclsid);

	[DllImport("oleaut32.dll", PreserveSig = false)]
	private static extern void GetActiveObject(ref Guid rclsid, nint pvReserved, [MarshalAs(UnmanagedType.IUnknown)] out object ppunk);

	private static object? GetActiveObjectHelper(string progId)
	{
		try
		{
			CLSIDFromProgID(progId, out var pclsid);
			GetActiveObject(ref pclsid, IntPtr.Zero, out object ppunk);
			return ppunk;
		}
		catch
		{
			return null;
		}
	}

	private static string? TryReadExcelCellText()
	{
		try
		{
			nint foregroundWindow = GetForegroundWindow();
			if (foregroundWindow == IntPtr.Zero)
			{
				return null;
			}
			StringBuilder stringBuilder = new StringBuilder(128);
			GetClassName(foregroundWindow, stringBuilder, 128);
			if (!stringBuilder.ToString().Equals("XLMAIN", StringComparison.OrdinalIgnoreCase))
			{
				return null;
			}
			uint processId;
			uint windowThreadProcessId = GetWindowThreadProcessId(foregroundWindow, out processId);
			if (windowThreadProcessId != 0)
			{
				GUITHREADINFO lpgui = default(GUITHREADINFO);
				lpgui.cbSize = Marshal.SizeOf(lpgui);
				if (GetGUIThreadInfo(windowThreadProcessId, ref lpgui) && lpgui.hwndFocus != IntPtr.Zero && lpgui.hwndFocus != foregroundWindow)
				{
					string controlTextFromHwnd = GetControlTextFromHwnd(lpgui.hwndFocus);
					if (!string.IsNullOrEmpty(controlTextFromHwnd) && !IsGenericControlLabel(controlTextFromHwnd, null))
					{
						return controlTextFromHwnd;
					}
				}
			}
			nint excelEditHwnd = IntPtr.Zero;
			EnumChildWindows(foregroundWindow, delegate(nint child, nint _)
			{
				StringBuilder stringBuilder2 = new StringBuilder(64);
				GetClassName(child, stringBuilder2, 64);
				if (stringBuilder2.ToString().StartsWith("EXCEL<", StringComparison.OrdinalIgnoreCase))
				{
					string controlTextFromHwnd3 = GetControlTextFromHwnd(child);
					if (!string.IsNullOrEmpty(controlTextFromHwnd3) && !IsGenericControlLabel(controlTextFromHwnd3, null))
					{
						excelEditHwnd = child;
						return false;
					}
				}
				return true;
			}, IntPtr.Zero);
			if (excelEditHwnd != IntPtr.Zero)
			{
				string controlTextFromHwnd2 = GetControlTextFromHwnd(excelEditHwnd);
				if (!string.IsNullOrEmpty(controlTextFromHwnd2) && !IsGenericControlLabel(controlTextFromHwnd2, null))
				{
					return controlTextFromHwnd2;
				}
			}
			dynamic activeObjectHelper = GetActiveObjectHelper("Excel.Application");
			if (activeObjectHelper != null)
			{
				try
				{
					string text = activeObjectHelper.ActiveCell?.Text?.ToString();
					if (!string.IsNullOrEmpty(text) && !IsGenericControlLabel(text, null))
					{
						return text;
					}
					string text2 = activeObjectHelper.ActiveCell?.Value2?.ToString();
					if (!string.IsNullOrEmpty(text2) && !IsGenericControlLabel(text2, null))
					{
						return text2;
					}
				}
				catch
				{
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private string? TryReadCurrentControlText(AutomationElement? activeElement)
	{
		string text = TryReadExcelCellText();
		if (!string.IsNullOrEmpty(text) && !IsMaskedPasswordText(text))
		{
			return VietnameseTelexDecoder.CleanUnicodeText(text);
		}
		try
		{
			AutomationElement automationElement = activeElement ?? AutomationElement.FocusedElement;
			if (automationElement == null && _lastClickPt.X != 0 && _lastClickPt.Y != 0)
			{
				automationElement = AutomationElement.FromPoint(new System.Windows.Point(_lastClickPt.X, _lastClickPt.Y));
			}
			if (automationElement != null)
			{
				if (automationElement.Current.IsPassword)
				{
					return null;
				}
				string controlValueOnlyFromUia = GetControlValueOnlyFromUia(automationElement);
				if (!string.IsNullOrEmpty(controlValueOnlyFromUia) && !IsMaskedPasswordText(controlValueOnlyFromUia))
				{
					return VietnameseTelexDecoder.CleanUnicodeText(controlValueOnlyFromUia);
				}
				if (automationElement.Current.ControlType == ControlType.Custom || automationElement.Current.ControlType == ControlType.DataItem)
				{
					AutomationElement automationElement2 = automationElement.FindFirst(TreeScope.Children, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit));
					if (automationElement2 != null && !automationElement2.Current.IsPassword)
					{
						string controlValueOnlyFromUia2 = GetControlValueOnlyFromUia(automationElement2);
						if (!string.IsNullOrEmpty(controlValueOnlyFromUia2) && !IsMaskedPasswordText(controlValueOnlyFromUia2))
						{
							return VietnameseTelexDecoder.CleanUnicodeText(controlValueOnlyFromUia2);
						}
					}
				}
			}
		}
		catch
		{
		}
		string focusedHwndText = GetFocusedHwndText();
		if (!string.IsNullOrEmpty(focusedHwndText) && !IsMaskedPasswordText(focusedHwndText))
		{
			return VietnameseTelexDecoder.CleanUnicodeText(focusedHwndText);
		}
		if (_lastClickedHwnd != IntPtr.Zero)
		{
			StringBuilder stringBuilder = new StringBuilder(128);
			GetClassName(_lastClickedHwnd, stringBuilder, 128);
			string text2 = stringBuilder.ToString();
			if (text2.Contains("Edit", StringComparison.OrdinalIgnoreCase) || text2.StartsWith("EXCEL<", StringComparison.OrdinalIgnoreCase))
			{
				string controlTextFromHwnd = GetControlTextFromHwnd(_lastClickedHwnd);
				if (!string.IsNullOrEmpty(controlTextFromHwnd) && !IsGenericControlLabel(controlTextFromHwnd, null) && !IsMaskedPasswordText(controlTextFromHwnd))
				{
					return VietnameseTelexDecoder.CleanUnicodeText(controlTextFromHwnd);
				}
			}
		}
		return null;
	}

	private static CapturedTarget CreateTargetFromElement(AutomationElement el)
	{
		CapturedTarget capturedTarget = new CapturedTarget();
		try
		{
			Rect boundingRectangle = el.Current.BoundingRectangle;
			if (!boundingRectangle.IsEmpty && boundingRectangle.Width > 0.0 && boundingRectangle.Height > 0.0)
			{
				capturedTarget.X = (int)(boundingRectangle.Left + boundingRectangle.Width / 2.0);
				capturedTarget.Y = (int)(boundingRectangle.Top + boundingRectangle.Height / 2.0);
				capturedTarget.Width = (int)boundingRectangle.Width;
				capturedTarget.Height = (int)boundingRectangle.Height;
				capturedTarget.BoundingRect = new Rectangle((int)boundingRectangle.Left, (int)boundingRectangle.Top, (int)boundingRectangle.Width, (int)boundingRectangle.Height);
			}
			capturedTarget.AutomationId = el.Current.AutomationId ?? "";
			capturedTarget.ElementName = el.Current.Name ?? "";
			capturedTarget.ClassName = el.Current.ClassName ?? "";
			capturedTarget.ControlType = UiaProbe.CtrlTypeKey(el.Current.ControlType);
			capturedTarget.HasUiaIdentity = !string.IsNullOrEmpty(capturedTarget.AutomationId) || UiaTreeSearch.HasMeaningfulName(capturedTarget.ElementName);
		}
		catch
		{
		}
		return capturedTarget;
	}

	[DllImport("user32.dll")]
	private static extern int ToUnicode(uint wVirtKey, uint wScanCode, byte[] lpKeyState, [Out][MarshalAs(UnmanagedType.LPWStr)] StringBuilder pwszBuff, int cchBuff, uint wFlags);

	[DllImport("user32.dll")]
	private static extern bool GetKeyboardState(byte[] lpKeyState);

	[DllImport("user32.dll")]
	private static extern short GetKeyState(int vKey);

	[DllImport("user32.dll")]
	private static extern uint GetWindowThreadProcessId(nint hWnd, out uint processId);

	[DllImport("user32.dll")]
	private static extern uint GetDoubleClickTime();

	[DllImport("user32.dll")]
	private static extern int GetSystemMetrics(int nIndex);

	[DllImport("user32.dll")]
	private static extern nint MonitorFromPoint(System.Drawing.Point pt, uint flags);

	[DllImport("shcore.dll")]
	private static extern int GetDpiForMonitor(nint hmonitor, uint dpiType, out uint dpiX, out uint dpiY);

	[DllImport("user32.dll")]
	private static extern int GetWindowLong(nint hwnd, int index);

	[DllImport("user32.dll")]
	private static extern int SetWindowLong(nint hwnd, int index, int newStyle);

	private static string GetDefaultOutputPath(string fileName)
	{
		try
		{
			string text = Path.Combine(Path.GetDirectoryName(Environment.ProcessPath ?? "") ?? AppContext.BaseDirectory, "Outputs");
			if (!Directory.Exists(text))
			{
				Directory.CreateDirectory(text);
			}
			return Path.Combine(text, fileName);
		}
		catch
		{
			return Path.Combine("Outputs", fileName);
		}
	}

	private static string CaptureAndZoomOutRegionToBase64(double cx, double cy, double screenW = 360.0, double screenH = 180.0, int targetW = 240, int targetH = 120)
	{
		try
		{
			double num = 1.0;
			try
			{
				nint num2 = MonitorFromPoint(new System.Drawing.Point((int)cx, (int)cy), 2u);
				if (num2 != IntPtr.Zero && GetDpiForMonitor(num2, 0u, out var dpiX, out var _) == 0)
				{
					num = (double)dpiX / 96.0;
				}
			}
			catch
			{
			}
			double num3 = cx / num;
			double num4 = cy / num;
			int sourceX = (int)num3 - (int)screenW / 2;
			int sourceY = (int)num4 - (int)screenH / 2;
			int num5 = (int)screenW;
			int num6 = (int)screenH;
			if (num5 <= 0 || num6 <= 0)
			{
				return string.Empty;
			}
			int num7 = (int)((double)num5 * num);
			int num8 = (int)((double)num6 * num);
			using Bitmap bitmap = new Bitmap(num7, num8, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
			using (Graphics graphics = Graphics.FromImage(bitmap))
			{
				graphics.CopyFromScreen(sourceX, sourceY, 0, 0, new System.Drawing.Size(num5, num6), CopyPixelOperation.SourceCopy);
				using System.Drawing.Pen pen = new System.Drawing.Pen(System.Drawing.Color.Red, 2f * (float)num);
				int num9 = num7 / 2;
				int num10 = num8 / 2;
				int num11 = (int)(12.0 * num);
				graphics.DrawLine(pen, num9 - num11, num10, num9 + num11, num10);
				graphics.DrawLine(pen, num9, num10 - num11, num9, num10 + num11);
			}
			using MemoryStream memoryStream = new MemoryStream();
			ImageCodecInfo imageCodecInfo = ImageCodecInfo.GetImageEncoders().FirstOrDefault((ImageCodecInfo c) => c.FormatID == ImageFormat.Jpeg.Guid);
			if (imageCodecInfo != null)
			{
				using EncoderParameters encoderParameters = new EncoderParameters(1);
				encoderParameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 92L);
				bitmap.Save(memoryStream, imageCodecInfo, encoderParameters);
			}
			else
			{
				bitmap.Save(memoryStream, ImageFormat.Png);
			}
			return Convert.ToBase64String(memoryStream.ToArray());
		}
		catch
		{
			return string.Empty;
		}
	}
}
