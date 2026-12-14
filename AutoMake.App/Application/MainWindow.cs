using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using Hardcodet.Wpf.TaskbarNotification;
using AutoMake.App.Services;
using AutoMake.App.ViewModels;
using AutoMake.App.Views;

namespace AutoMake.App;

public partial class MainWindow : Window
{
	private struct NativePoint
	{
		public int X;

		public int Y;
	}

	private struct MinMaxInfo
	{
		public NativePoint Reserved;

		public NativePoint MaxSize;

		public NativePoint MaxPosition;

		public NativePoint MinTrackSize;

		public NativePoint MaxTrackSize;
	}

	private struct NativeRect
	{
		public int Left;

		public int Top;

		public int Right;

		public int Bottom;
	}

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
	private struct MonitorInfo
	{
		public int Size;

		public NativeRect MonitorArea;

		public NativeRect WorkArea;

		public uint Flags;
	}

	private readonly Dictionary<string, FrameworkElement> _viewCache = new Dictionary<string, FrameworkElement>();

	private readonly MainViewModel _vm;

	private readonly DebugOverlayWindow _debugOverlay;

	private readonly TaskbarIcon _runNotifyIcon;

	private readonly ContextMenu _runNotifyMenu;

	private readonly MenuItem _trayStatusItem;

	private readonly MenuItem _trayStopItem;

	private readonly MenuItem _trayRunAgainItem;

	private readonly MenuItem _trayShowAppItem;




	public MainWindow(MainViewModel vm)
	{
		MainWindow mainWindow = this;
		InitializeComponent();
		base.DataContext = vm;
		_vm = vm;
		_debugOverlay = new DebugOverlayWindow(vm.Execution);
		_trayStatusItem = new MenuItem
		{
			Header = "AutoMake",
			IsEnabled = false
		};
		_trayStopItem = new MenuItem
		{
			Header = "Stop"
		};
		_trayStopItem.Click += delegate
		{
			mainWindow.Dispatcher.BeginInvoke(new Action(mainWindow.StopWorkflowFromTray));
		};
		_trayRunAgainItem = new MenuItem
		{
			Header = "Run Again"
		};
		_trayRunAgainItem.Click += delegate
		{
			mainWindow.Dispatcher.BeginInvoke(new Action(mainWindow.RunAgainFromTray));
		};
		_trayShowAppItem = new MenuItem
		{
			Header = "Show App"
		};
		_trayShowAppItem.Click += delegate
		{
			mainWindow.Dispatcher.BeginInvoke(new Action(mainWindow.RestoreMainWindowFromTray));
		};
		_runNotifyMenu = new ContextMenu();
		_runNotifyMenu.Items.Add(_trayStatusItem);
		_runNotifyMenu.Items.Add(new Separator());
		_runNotifyMenu.Items.Add(_trayStopItem);
		_runNotifyMenu.Items.Add(_trayRunAgainItem);
		_runNotifyMenu.Items.Add(_trayShowAppItem);
		_runNotifyMenu.Opened += delegate
		{
			mainWindow.UpdateRunTrayMenu();
		};
		_runNotifyIcon = CreateRunNotifyIcon();
		base.SourceInitialized += delegate
		{
			nint handle = new WindowInteropHelper(mainWindow).Handle;
			HwndSource.FromHwnd(handle)?.AddHook(mainWindow.WindowProc);
			RegisterHotKey(handle, 9000, 1u, 83u);
			RegisterHotKey(handle, 9001, 0u, 121u);
			RegisterHotKey(handle, 9002, 1u, 78u);
			RegisterHotKey(handle, 9003, 1u, 66u);
			RegisterHotKey(handle, 9004, 1u, 39u);
			RegisterHotKey(handle, 9005, 1u, 37u);
			RegisterHotKey(handle, 9006, 2u, 39u);
			RegisterHotKey(handle, 9007, 2u, 37u);
		};
		base.Closed += delegate
		{
			mainWindow._debugOverlay.Close();
			mainWindow.DisposeRunNotifyIcon();
			try
			{
				nint handle = new WindowInteropHelper(mainWindow).Handle;
				for (int i = 9000; i <= 9007; i++)
				{
					UnregisterHotKey(handle, i);
				}
			}
			catch
			{
			}
		};
		vm.Execution.InteractiveSessionStarted += delegate
		{
			mainWindow.Dispatcher.Invoke(delegate
			{
				mainWindow.WindowState = WindowState.Minimized;
				mainWindow._debugOverlay.SetRunMode(runMode: false);
				if (!mainWindow._debugOverlay.IsVisible)
				{
					mainWindow._debugOverlay.Show();
				}
				else
				{
					mainWindow._debugOverlay.Visibility = Visibility.Visible;
				}
				mainWindow._debugOverlay.WindowState = WindowState.Normal;
				mainWindow._debugOverlay.Topmost = true;
				mainWindow._debugOverlay.Activate();
			});
		};
		vm.Execution.InteractiveSessionEnded += delegate
		{
			mainWindow.Dispatcher.Invoke(delegate
			{
				mainWindow._debugOverlay.Hide();
				mainWindow.Show();
				mainWindow.WindowState = WindowState.Normal;
				mainWindow.Activate();
				vm.Navigate("Run");
			});
		};
		vm.Execution.NormalRunStarted += delegate
		{
			mainWindow.Dispatcher.Invoke(mainWindow.ShowRunOverlay);
		};
		vm.Execution.NormalRunEnded += delegate
		{
			mainWindow.Dispatcher.Invoke(mainWindow.HideRunOverlay);
		};
		vm.Execution.PropertyChanged += delegate(object? _, PropertyChangedEventArgs args)
		{
			bool flag;
			switch (args.PropertyName)
			{
			case "CurrentStepName":
			case "StatusText":
			case "IsRunning":
				flag = true;
				break;
			default:
				flag = false;
				break;
			}
			if (flag)
			{
				mainWindow.Dispatcher.BeginInvoke((Action)delegate
				{
					if (vm.Execution.IsRunning || mainWindow.WindowState == WindowState.Minimized)
					{
						mainWindow._runNotifyIcon.Visibility = Visibility.Visible;
					}
					mainWindow.UpdateRunTrayMenu();
				});
			}
		};
		vm.Execution.PropertyChanged += delegate(object? _, PropertyChangedEventArgs args)
		{
			string propertyName = args.PropertyName;
			if ((propertyName == "IsRunning" || propertyName == "IsStepDebugMode") ? true : false)
			{
				mainWindow.Dispatcher.BeginInvoke((Action)delegate
				{
					if (vm.Execution.IsRunning && !vm.Execution.IsStepDebugMode)
					{
						mainWindow.ShowRunOverlay();
					}
					else if (!vm.Execution.IsRunning && !vm.Execution.IsStepDebugMode)
					{
						mainWindow.HideRunOverlay();
					}
				});
			}
		};
		vm.Execution.AutomationActivityChanged += delegate(bool isActive)
		{
			mainWindow.Dispatcher.Invoke(delegate
			{
				if (isActive)
				{
					if (!vm.Execution.IsStepDebugMode)
					{
						mainWindow.ShowRunOverlay();
					}
				}
				else if (!mainWindow._debugOverlay.IsVisible || !vm.Execution.IsStepDebugMode)
				{
					mainWindow.HideRunOverlay();
				}
			});
		};
		WorkflowEditorTabsView editorTabsView = new WorkflowEditorTabsView
		{
			DataContext = vm
		};
		ExecutionView executionView = new ExecutionView
		{
			DataContext = vm.Execution
		};
		executionView.SetEditorViewModel(vm.Editor);
		vm.Execution.RunningStepFocusRequested += delegate(string stepId)
		{
			if (mainWindow.Dispatcher.CheckAccess())
			{
				FocusStep();
			}
			else
			{
				mainWindow.Dispatcher.Invoke(FocusStep);
			}
			void FocusStep()
			{
				vm.Navigate("Editor");
				editorTabsView.FocusRunningStep(stepId);
			}
		};
		_viewCache["Editor"] = editorTabsView;
		_viewCache["Run"] = executionView;
		_viewCache["Jobs"] = new JobsLibraryView
		{
			DataContext = vm.JobsLibrary
		};
		_viewCache["Queue"] = new JobQueueView
		{
			DataContext = vm.JobQueue
		};
		_viewCache["Triggers"] = new TriggerManagerView
		{
			DataContext = vm.TriggerManager
		};
		_viewCache["Settings"] = new SettingsView
		{
			DataContext = vm.Settings
		};
		_viewCache["History"] = new JobHistoryView
		{
			DataContext = vm.JobHistory
		};
		ContentHolder.Content = _viewCache["Editor"];
		vm.PropertyChanged += delegate(object? _, PropertyChangedEventArgs args)
		{
			if (args.PropertyName == nameof(MainViewModel.Editor))
			{
				executionView.SetEditorViewModel(vm.Editor);
			}
			if (args.PropertyName == "SelectedNav")
			{
				mainWindow.SwitchView(vm.SelectedNav);
			}
		};
		RoutedCommand command = new RoutedCommand();
		RoutedCommand command2 = new RoutedCommand();
		RoutedCommand command3 = new RoutedCommand();
		RoutedCommand command4 = new RoutedCommand();
		RoutedCommand command5 = new RoutedCommand();
		base.CommandBindings.Add(new CommandBinding(command, delegate
		{
			vm.NewWorkflowCommand.Execute(null);
		}));
		base.CommandBindings.Add(new CommandBinding(command2, delegate
		{
			vm.OpenWorkflowCommand.Execute(null);
		}));
		base.CommandBindings.Add(new CommandBinding(command3, delegate
		{
			vm.SaveWorkflowCommand.Execute(null);
		}));
		base.CommandBindings.Add(new CommandBinding(command4, delegate
		{
			vm.RunWorkflowCommand.Execute(null);
		}));
		base.CommandBindings.Add(new CommandBinding(command5, delegate
		{
			vm.DebugWorkflowCommand.Execute(null);
		}));
		base.InputBindings.Add(new KeyBinding(command, Key.N, ModifierKeys.Control));
		base.InputBindings.Add(new KeyBinding(command2, Key.O, ModifierKeys.Control));
		base.InputBindings.Add(new KeyBinding(command3, Key.S, ModifierKeys.Control));
		base.InputBindings.Add(new KeyBinding(command4, Key.F5, ModifierKeys.None));
		base.InputBindings.Add(new KeyBinding(command5, Key.F7, ModifierKeys.None));
	}

	private void ShowRunOverlay()
	{
		base.WindowState = WindowState.Minimized;
		_debugOverlay.SetRunMode(runMode: true);
		_debugOverlay.Show();
		_debugOverlay.WindowState = WindowState.Normal;
		_debugOverlay.Topmost = true;
		_debugOverlay.Activate();
		_runNotifyIcon.Visibility = Visibility.Visible;
		UpdateRunTrayMenu();
		base.Dispatcher.BeginInvoke((Action)async delegate
		{
			await Task.Delay(150);
			try
			{
				_runNotifyIcon.ShowBalloonTip("AutoMake", "Workflow is running... Alt+S to stop process.", BalloonIcon.Info);
			}
			catch
			{
			}
		});
	}

	private void HideRunOverlay()
	{
		_runNotifyIcon.Visibility = Visibility.Visible;
		UpdateRunTrayMenu();
		_debugOverlay.ShowFinishedAndHide(3000);
		base.Dispatcher.BeginInvoke((Action)delegate
		{
			try
			{
				new ToastWindow(_vm?.Execution?.RunningWorkflowName ?? "workflow").Show();
			}
			catch
			{
			}
		});
	}

	protected override void OnStateChanged(EventArgs e)
	{
		base.OnStateChanged(e);
		if (base.WindowState != WindowState.Minimized && _vm != null && _vm.Execution.IsRunning)
		{
			StopWorkflowFromTray();
		}
	}

	private TaskbarIcon CreateRunNotifyIcon()
	{
		Icon icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath ?? Assembly.GetExecutingAssembly().Location) ?? SystemIcons.Application;
		TaskbarIcon notifyIcon = new TaskbarIcon
		{
			Icon = icon,
			ToolTipText = "AutoMake",
			ContextMenu = _runNotifyMenu,
			Visibility = Visibility.Collapsed
		};
		notifyIcon.TrayLeftMouseDown += delegate
		{
			if (_vm != null && _vm.Execution.IsRunning)
			{
				base.Dispatcher.BeginInvoke(new Action(StopWorkflowFromTray));
			}
			else
			{
				base.Dispatcher.BeginInvoke(new Action(RestoreMainWindowFromTray));
			}
		};
		return notifyIcon;
	}

	private void ShowRunTrayMenu()
	{
		UpdateRunTrayMenu();
		_runNotifyMenu.IsOpen = true;
	}

	private void UpdateRunTrayMenu()
	{
		bool flag = _vm.Execution.IsRunning && !_vm.Execution.IsStepDebugMode;
		string currentStepName = _vm.Execution.CurrentStepName;
		string text = ((!flag) ? "AutoMake is ready" : (string.IsNullOrWhiteSpace(currentStepName) ? "AutoMake is running" : ("Running: " + currentStepName)));
		_trayStatusItem.Header = text;
		_trayStopItem.Visibility = flag ? Visibility.Visible : Visibility.Collapsed;
		_trayStopItem.IsEnabled = flag;
		_trayRunAgainItem.Visibility = !flag ? Visibility.Visible : Visibility.Collapsed;
		_trayRunAgainItem.IsEnabled = !flag && _vm.RunWorkflowCommand.CanExecute(null);
		_trayShowAppItem.IsEnabled = true;
		_runNotifyIcon.ToolTipText = TrimNotifyText(text);
	}

	private void StopWorkflowFromTray()
	{
		if (_vm.StopWorkflowCommand.CanExecute(null))
		{
			_vm.StopWorkflowCommand.Execute(null);
		}
		UpdateRunTrayMenu();
	}

	private void RunAgainFromTray()
	{
		if (_vm.RunWorkflowCommand.CanExecute(null))
		{
			_vm.RunWorkflowCommand.Execute(null);
		}
	}

	private void RestoreMainWindowFromTray()
	{
		Show();
		base.WindowState = WindowState.Normal;
		Activate();
		if (!_vm.Execution.IsRunning)
		{
			_runNotifyIcon.Visibility = Visibility.Collapsed;
		}
	}

	private void DisposeRunNotifyIcon()
	{
		_runNotifyIcon.Visibility = Visibility.Collapsed;
		_runNotifyIcon.Dispose();
	}

	private static string TrimNotifyText(string text)
	{
		if (text.Length > 63)
		{
			return text.Substring(0, 60) + "...";
		}
		return text;
	}

	private void SwitchView(string nav)
	{
		if (_viewCache.TryGetValue(nav, out FrameworkElement value))
		{
			ContentHolder.Content = value;
		}
	}

	private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
	{
		if (IsInsideMenu(e.OriginalSource as DependencyObject))
		{
			return;
		}

		if (e.ClickCount == 2)
		{
			base.WindowState = ((base.WindowState != WindowState.Maximized) ? WindowState.Maximized : WindowState.Normal);
		}
		else
		{
			DragMove();
		}
	}

	private static bool IsInsideMenu(DependencyObject? element)
	{
		while (element != null)
		{
			if (element is Menu or MenuItem)
			{
				return true;
			}

			element = element is Visual visual
				? VisualTreeHelper.GetParent(visual)
				: element is FrameworkContentElement contentElement
					? contentElement.Parent
					: null;
		}

		return false;
	}

	private void MinimizeButton_Click(object sender, RoutedEventArgs e)
	{
		base.WindowState = WindowState.Minimized;
	}

	private void MaximizeButton_Click(object sender, RoutedEventArgs e)
	{
		base.WindowState = ((base.WindowState != WindowState.Maximized) ? WindowState.Maximized : WindowState.Normal);
	}

	private void CloseButton_Click(object sender, RoutedEventArgs e)
	{
		Close();
	}

	private void LangButton_Click(object sender, RoutedEventArgs e)
	{
		LocalizationService.Instance.Toggle();
	}

	private void LanguageMenuItem_Click(object sender, RoutedEventArgs e)
	{
		if (sender is MenuItem { Tag: string language }
			&& Enum.TryParse(language, ignoreCase: true, out AppLanguage selectedLanguage))
		{
			LocalizationService.Instance.Language = selectedLanguage;
		}
	}

	private void AboutMenuItem_Click(object sender, RoutedEventArgs e)
	{
		var aboutWindow = new AboutWindow
		{
			Owner = this
		};
		aboutWindow.ShowDialog();
	}

	private void NavList_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (sender is System.Windows.Controls.ListBox { SelectedItem: ListBoxItem { Tag: string tag } } && base.DataContext is MainViewModel mainViewModel)
		{
			mainViewModel.Navigate(tag);
		}
	}

	private nint WindowProc(nint windowHandle, int message, nint wParam, nint lParam, ref bool handled)
	{
		if (message == 786)
		{
			int num = (int)wParam;
			bool flag;
			switch (num)
			{
			case 9000:
				if (_vm != null && _vm.Execution.IsRunning)
				{
					StopWorkflowFromTray();
					handled = true;
					return IntPtr.Zero;
				}
				break;
			case 9001:
			case 9002:
			case 9004:
			case 9006:
				flag = true;
				goto IL_0074;
			default:
				{
					flag = false;
					goto IL_0074;
				}
				IL_0074:
				if (flag)
				{
					if (_vm != null && _vm.Execution.IsPaused)
					{
						base.Dispatcher.BeginInvoke((Action)async delegate
						{
							await _vm.Execution.StepOverAsync();
						});
						handled = true;
						return IntPtr.Zero;
					}
					break;
				}
				switch (num)
				{
				case 9003:
				case 9005:
				case 9007:
					flag = true;
					break;
				default:
					flag = false;
					break;
				}
				if (flag && _vm != null && _vm.Execution.IsPaused)
				{
					base.Dispatcher.BeginInvoke((Action)async delegate
					{
						await _vm.Execution.RerunPreviousStepAsync();
					});
					handled = true;
					return IntPtr.Zero;
				}
				break;
			}
		}
		if (message != 36)
		{
			return IntPtr.Zero;
		}
		nint num2 = MonitorFromWindow(windowHandle, 2u);
		if (num2 == IntPtr.Zero)
		{
			return IntPtr.Zero;
		}
		MonitorInfo monitorInfo = new MonitorInfo
		{
			Size = Marshal.SizeOf<MonitorInfo>()
		};
		if (!GetMonitorInfo(num2, ref monitorInfo))
		{
			return IntPtr.Zero;
		}
		MinMaxInfo structure = Marshal.PtrToStructure<MinMaxInfo>(lParam);
		structure.MaxPosition.X = monitorInfo.WorkArea.Left - monitorInfo.MonitorArea.Left;
		structure.MaxPosition.Y = monitorInfo.WorkArea.Top - monitorInfo.MonitorArea.Top;
		structure.MaxSize.X = monitorInfo.WorkArea.Right - monitorInfo.WorkArea.Left;
		structure.MaxSize.Y = monitorInfo.WorkArea.Bottom - monitorInfo.WorkArea.Top;
		structure.MaxTrackSize = structure.MaxSize;
		Marshal.StructureToPtr(structure, lParam, fDeleteOld: false);
		handled = true;
		return IntPtr.Zero;
	}

	[DllImport("user32.dll")]
	private static extern bool RegisterHotKey(nint hWnd, int id, uint fsModifiers, uint vk);

	[DllImport("user32.dll")]
	private static extern bool UnregisterHotKey(nint hWnd, int id);

	[DllImport("user32.dll")]
	private static extern nint MonitorFromWindow(nint windowHandle, uint flags);

	[DllImport("user32.dll", CharSet = CharSet.Auto)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool GetMonitorInfo(nint monitorHandle, ref MonitorInfo monitorInfo);

}
