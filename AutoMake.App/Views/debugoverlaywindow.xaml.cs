using System;
using System.CodeDom.Compiler;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using AutoMake.Abstractions.Models;
using AutoMake.App.Services;
using AutoMake.App.ViewModels;

namespace AutoMake.App.Views;

public partial class DebugOverlayWindow : Window
{
	private struct POINT
	{
		public int X;

		public int Y;
	}

	private readonly ExecutionViewModel _viewModel;

	private readonly DispatcherTimer _proximityTimer;

	private bool _runMode;

	private bool _isClickThrough;

	private const int WM_NCHITTEST = 132;

	private const int WM_MOUSEACTIVATE = 33;

	private const int HTTRANSPARENT = -1;

	private const int MA_NOACTIVATE = 3;

	private const int GWL_EXSTYLE = -20;

	private const int WS_EX_TRANSPARENT = 32;

	private const int WS_EX_NOACTIVATE = 134217728;












	[DllImport("user32.dll")]
	private static extern int GetWindowLong(nint hwnd, int index);

	[DllImport("user32.dll")]
	private static extern int SetWindowLong(nint hwnd, int index, int newStyle);

	[DllImport("user32.dll")]
	private static extern bool GetCursorPos(out POINT lpPoint);

	public DebugOverlayWindow(ExecutionViewModel viewModel)
	{
		InitializeComponent();
		_viewModel = viewModel;
		base.DataContext = viewModel;
		_proximityTimer = new DispatcherTimer
		{
			Interval = TimeSpan.FromMilliseconds(80.0)
		};
		_proximityTimer.Tick += ProximityTimer_Tick;
		_proximityTimer.Start();
		_viewModel.PropertyChanged += delegate(object? s, PropertyChangedEventArgs e)
		{
			string propertyName = e.PropertyName;
			if ((propertyName == "IsPaused" || propertyName == "IsRunning") ? true : false)
			{
				base.Dispatcher.BeginInvoke(new Action(UpdateClickThroughState));
			}
		};
		base.SourceInitialized += delegate
		{
			nint handle = new WindowInteropHelper(this).Handle;
			if (handle != IntPtr.Zero)
			{
				HwndSource.FromHwnd(handle)?.AddHook(WindowProc);
				UpdateWindowExStyle();
			}
		};
		base.Loaded += delegate
		{
			PositionOverlay();
		};
		base.ContentRendered += delegate
		{
			PositionOverlay();
		};
		base.SizeChanged += delegate
		{
			if (base.IsVisible)
			{
				PositionOverlay();
			}
		};
		base.Closed += delegate
		{
			_proximityTimer?.Stop();
		};
	}

	private void UpdateClickThroughState()
	{
		if (_runMode)
		{
			_isClickThrough = true;
			UpdateWindowExStyle();
			return;
		}
		bool flag = _viewModel.IsRunning && !_viewModel.IsPaused;
		if (_isClickThrough != flag)
		{
			_isClickThrough = flag;
			if (OuterBorder != null)
			{
				OuterBorder.IsHitTestVisible = !_isClickThrough;
			}
			UpdateWindowExStyle();
		}
	}

	public void SetRunMode(bool runMode)
	{
		_runMode = runMode;
		_isClickThrough = runMode;
		base.IsHitTestVisible = !runMode;
		if (OuterBorder != null)
		{
			OuterBorder.IsHitTestVisible = !runMode;
			OuterBorder.Cursor = Cursors.Arrow;
		}
		base.Width = (runMode ? 380 : 560);
		ModeLabel.Text = (runMode ? "RUNNING" : "DEBUG MODE");
		BackgroundProgressBar.Visibility = ((!runMode) ? Visibility.Collapsed : Visibility.Visible);
		RunIconPanel.Visibility = ((!runMode) ? Visibility.Collapsed : Visibility.Visible);
		DebugPanel.Visibility = (runMode ? Visibility.Collapsed : Visibility.Visible);
		base.Dispatcher.BeginInvoke(new Action(PositionOverlay), DispatcherPriority.Loaded);
		UpdateWindowExStyle();
		Visibility visibility = (runMode ? Visibility.Collapsed : Visibility.Visible);
		ExpandStepsButton.Visibility = visibility;
		StepOverButton.Visibility = visibility;
		PreviousButton.Visibility = visibility;
		RunAllButton.Visibility = visibility;
		PauseButton.Visibility = visibility;
		SelectedStepPanel.Visibility = (runMode ? Visibility.Collapsed : Visibility.Visible);
		CurrentStepLabel.Visibility = ((!runMode) ? Visibility.Collapsed : Visibility.Visible);
		StatusLabel.Opacity = (runMode ? 0.82 : 1.0);
		ElapsedLabel.Opacity = (runMode ? 0.72 : 1.0);
		if (runMode)
		{
			StepsPanel.Visibility = Visibility.Collapsed;
			if (OuterBorder != null)
			{
				OuterBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(82, 113, 150));
			}
		}
		else if (OuterBorder != null)
		{
			OuterBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(82, 113, 150));
		}
	}

	private void UpdateWindowExStyle()
	{
		nint handle = new WindowInteropHelper(this).Handle;
		if (handle != IntPtr.Zero)
		{
			int windowLong = GetWindowLong(handle, -20);
			if (_runMode || _isClickThrough)
			{
				SetWindowLong(handle, -20, windowLong | 0x20 | 0x8000000);
			}
			else
			{
				SetWindowLong(handle, -20, (windowLong & -33) | 0x8000000);
			}
		}
	}

	private void ProximityTimer_Tick(object? sender, EventArgs e)
	{
		POINT lpPoint;
		if (!_runMode || !base.IsVisible)
		{
			if (base.Opacity < 1.0)
			{
				base.Opacity = 1.0;
			}
		}
		else if (GetCursorPos(out lpPoint))
		{
			double left = base.Left;
			double top = base.Top;
			double num = left + ((base.ActualWidth > 0.0) ? base.ActualWidth : base.Width);
			double num2 = top + ((base.ActualHeight > 0.0) ? base.ActualHeight : base.Height);
			double num3 = (((double)lpPoint.X >= left - 15.0 && (double)lpPoint.X <= num + 15.0 && (double)lpPoint.Y >= top - 15.0 && (double)lpPoint.Y <= num2 + 15.0) ? 0.2 : 1.0);
			if (Math.Abs(base.Opacity - num3) > 0.05)
			{
				base.Opacity = num3;
			}
		}
	}

	public async void ShowFinishedAndHide(int delayMs)
	{
		try
		{
			if (RunIconPanel != null)
			{
				RunIconPanel.Visibility = Visibility.Collapsed;
			}
			if (FinishedPanel != null && FinishedWorkflowLabel != null)
			{
				FinishedWorkflowLabel.Text = LocalizationService.Instance.T("Đã hoàn thành", "Finished workflow", "완료됨");
				FinishedPanel.Visibility = Visibility.Visible;
			}
			await Task.Delay(delayMs);
			Hide();
		}
		catch
		{
		}
		finally
		{
			if (FinishedPanel != null)
			{
				FinishedPanel.Visibility = Visibility.Collapsed;
			}
		}
	}

	private void OuterBorder_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
	{
		if (!_runMode && e.LeftButton == MouseButtonState.Pressed)
		{
			DragMove();
		}
	}

	private void PositionOverlay()
	{
		if (base.IsLoaded)
		{
			double num = ((base.ActualWidth > 0.0) ? base.ActualWidth : base.Width);
			base.Left = SystemParameters.WorkArea.Left + (SystemParameters.WorkArea.Width - num) / 2.0;
			base.Top = SystemParameters.WorkArea.Top + 2.0;
		}
	}

	private nint WindowProc(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
	{
		if (_runMode || _isClickThrough)
		{
			switch (message)
			{
			case 132:
				handled = true;
				return -1;
			case 33:
				handled = true;
				return 3;
			}
		}
		else if (message == 33)
		{
			handled = true;
			return 3;
		}
		return IntPtr.Zero;
	}

	private bool IsStopButtonPoint(int screenX, int screenY)
	{
		Button stopButton = StopButton;
		if (stopButton.Visibility != Visibility.Visible || stopButton.ActualWidth <= 0.0 || stopButton.ActualHeight <= 0.0)
		{
			return false;
		}
		Point point = stopButton.PointToScreen(new Point(0.0, 0.0));
		if ((double)screenX >= point.X && (double)screenX <= point.X + stopButton.ActualWidth && (double)screenY >= point.Y)
		{
			return (double)screenY <= point.Y + stopButton.ActualHeight;
		}
		return false;
	}

	private void Title_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
	{
		if (e.LeftButton == MouseButtonState.Pressed)
		{
			DragMove();
		}
	}

	private void ExpandStepsButton_Click(object sender, RoutedEventArgs e)
	{
		bool flag = StepsPanel.Visibility != Visibility.Visible;
		StepsPanel.Visibility = ((!flag) ? Visibility.Collapsed : Visibility.Visible);
		ExpandStepsLabel.Text = (flag ? "COLLAPSE STEP LIST" : "SHOW ALL STEP DETAILS");
		ExpandStepsArrow.Text = (flag ? "▲" : "▼");
	}

	private async void PreviousButton_Click(object sender, RoutedEventArgs e)
	{
		DebugStepItemViewModel selectedDebugStep = _viewModel.SelectedDebugStep;
		if (selectedDebugStep == null)
		{
			return;
		}
		int count = _viewModel.DebugSteps.IndexOf(selectedDebugStep);
		DebugStepItemViewModel debugStepItemViewModel = _viewModel.DebugSteps.Take(count).LastOrDefault((DebugStepItemViewModel item) => item.Status != "Disabled");
		if (debugStepItemViewModel == null)
		{
			MessageBox.Show("There is no previous action to run again.", "Previous Step", MessageBoxButton.OK, MessageBoxImage.Asterisk);
		}
		else if (MessageBox.Show($"Run action #{debugStepItemViewModel.Number} again: {debugStepItemViewModel.Name}?\n\n" + "The action will execute again and may repeat clicks, send emails, or modify files.", "Confirm Previous Step", MessageBoxButton.YesNo, MessageBoxImage.Exclamation) == MessageBoxResult.Yes)
		{
			StepResult stepResult = await _viewModel.RerunPreviousStepAsync();
			if (stepResult != null && !stepResult.Success)
			{
				MessageBox.Show(stepResult.ErrorMessage, "Previous Step Failed", MessageBoxButton.OK, MessageBoxImage.Hand);
			}
		}
	}

}
