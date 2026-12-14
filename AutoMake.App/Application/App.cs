using System;
using System.CodeDom.Compiler;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using InputSimulatorStandard.Native;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Automation;
using AutoMake.Automation.Actions;
using AutoMake.Automation.Detection;
using AutoMake.Automation.Helpers;
using AutoMake.Automation.Native;
using AutoMake.Automation.Network;
using AutoMake.Automation.Web;
using AutoMake.Core.Engine;
using AutoMake.Core.Jobs;
using AutoMake.Core.Logic;
using AutoMake.Core.Notifications;
using AutoMake.Core.Project;
using AutoMake.Triggers;
using AutoMake.App.Infrastructure;
using AutoMake.App.Services;
using AutoMake.App.ViewModels;
using AutoMake.App.Views;

namespace AutoMake.App;

public partial class App : Application
{
	private sealed class StepBridge(IStepExecutor inner, StepType type) : IStepExecutor
	{
		public StepType SupportedType => type;

		public Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct)
		{
			return inner.ExecuteAsync(step, context, ct);
		}
	}

	private IHost? _host;

	public static IServiceProvider? Services => ((App)Application.Current)._host?.Services;

	public App()
	{
		AppDomain.CurrentDomain.AssemblyResolve += delegate(object? _, ResolveEventArgs args)
		{
			if (string.Equals(new AssemblyName(args.Name).Name, "System.Windows.Presentation", StringComparison.OrdinalIgnoreCase))
			{
				string text = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "System.Windows.Presentation.dll");
				if (File.Exists(text))
				{
					try
					{
						return Assembly.LoadFrom(text);
					}
					catch
					{
					}
				}
				return typeof(Application).Assembly;
			}
			return (Assembly?)null;
		};
	}

	protected override async void OnStartup(StartupEventArgs e)
	{
		base.OnStartup(e);
		try
		{
			if (AutoMake.App.Services.UpdateService.StartPendingUpdate()) { Shutdown(); return; }
		}
		catch (Exception ex)
		{
			MessageBox.Show("Cannot start updater: " + ex.Message, "AutoMake update", MessageBoxButton.OK, MessageBoxImage.Warning);
		}
		SplashWindow splashWindow = new SplashWindow();
		splashWindow.Show();
		Timeline.DesiredFrameRateProperty.OverrideMetadata(typeof(Timeline), new FrameworkPropertyMetadata(30));
		RenderOptions.ProcessRenderMode = RenderMode.Default;
		Application.Current.Resources["PendingBrush"] = new SolidColorBrush(Color.FromRgb(158, 158, 158));
		Application.Current.Resources["RunningBrush"] = new SolidColorBrush(Color.FromRgb(33, 150, 243));
		Application.Current.Resources["CompletedBrush"] = new SolidColorBrush(Color.FromRgb(76, 175, 80));
		Application.Current.Resources["FailedBrush"] = new SolidColorBrush(Color.FromRgb(244, 67, 54));
		Application.Current.Resources["PausedBrush"] = new SolidColorBrush(Color.FromRgb(byte.MaxValue, 152, 0));
		await Dispatcher.Yield(DispatcherPriority.Render);
		string _logPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "automake_crash.log");
		bool _errShown = false;
		AppDomain.CurrentDomain.UnhandledException += delegate(object _, UnhandledExceptionEventArgs ex)
		{
			string value = ((ex.ExceptionObject is Exception ex2) ? ex2.ToString() : (ex.ExceptionObject?.ToString() ?? "Unknown"));
			File.AppendAllText(_logPath, $"[{DateTime.Now:HH:mm:ss}] [FATAL] {value}\n{new string('-', 80)}\n");
			try
			{
				string text = Process.GetCurrentProcess().MainModule?.FileName;
				if (!string.IsNullOrEmpty(text))
				{
					Thread.Sleep(1500);
					Process.Start(new ProcessStartInfo(text)
					{
						UseShellExecute = true
					});
				}
			}
			catch
			{
			}
		};
		TaskScheduler.UnobservedTaskException += delegate(object? _, UnobservedTaskExceptionEventArgs ex)
		{
			ex.SetObserved();
			File.AppendAllText(_logPath, $"[{DateTime.Now:HH:mm:ss}] [TASK] {ex.Exception}\n{new string('-', 80)}\n");
		};
		base.DispatcherUnhandledException += delegate(object _, DispatcherUnhandledExceptionEventArgs ex)
		{
			ex.Handled = true;
			if (ex.Exception is FileNotFoundException)
			{
				string? stackTrace = ex.Exception.StackTrace;
				if (stackTrace != null && stackTrace.Contains("TextInterface"))
				{
					File.AppendAllText(_logPath, $"[{DateTime.Now:HH:mm:ss}] [FONT] {ex.Exception.Message}\n");
					return;
				}
			}
			if (ex.Exception is FileNotFoundException ex2)
			{
				string? fileName = ex2.FileName;
				if ((fileName == null || !fileName.Contains("System.Windows.Presentation")) && !ex2.Message.Contains("System.Windows.Presentation"))
				{
					string? stackTrace2 = ex.Exception.StackTrace;
					if (stackTrace2 == null || !stackTrace2.Contains("Ripple"))
					{
						goto IL_0158;
					}
				}
				File.AppendAllText(_logPath, $"[{DateTime.Now:HH:mm:ss}] [RIPPLE] {ex.Exception.Message}\n");
				return;
			}
			goto IL_0158;
			IL_0158:
			if (ex.Exception is COMException { ErrorCode: -2147221040 } ex3)
			{
				File.AppendAllText(_logPath, $"[{DateTime.Now:HH:mm:ss}] [CLIPBOARD_BUSY] {ex3.Message}\n");
			}
			else
			{
				File.AppendAllText(_logPath, $"[{DateTime.Now:HH:mm:ss}] {ex.Exception}\n{new string('-', 80)}\n");
				if (!_errShown)
				{
					_errShown = true;
					MessageBox.Show($"{ex.Exception.GetType().Name}: {ex.Exception.Message}\n\nĐã ghi chi tiết vào:\n{_logPath}", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Hand);
				}
			}
		};
		_host = Host.CreateDefaultBuilder().ConfigureLogging(delegate(ILoggingBuilder logging)
		{
			logging.ClearProviders();
		}).ConfigureServices(delegate(HostBuilderContext context, IServiceCollection services)
		{
			for (int num = services.Count - 1; num >= 0; num--)
			{
				ServiceDescriptor serviceDescriptor = services[num];
				string? fullName = serviceDescriptor.ServiceType.FullName;
				if (fullName == null || !fullName.Contains("EventLog"))
				{
					Type? implementationType = serviceDescriptor.ImplementationType;
					if ((object)implementationType == null || implementationType.FullName?.Contains("EventLog") != true)
					{
						continue;
					}
				}
				services.RemoveAt(num);
			}
			ConfigureServices(services);
		})
			.Build();
		await _host.StartAsync();
		SettingsViewModel requiredService = _host.Services.GetRequiredService<SettingsViewModel>();
		TriggerService requiredService2 = _host.Services.GetRequiredService<TriggerService>();
		WorkerPool workerPool = _host.Services.GetRequiredService<WorkerPool>();
		SchedulerService requiredService3 = _host.Services.GetRequiredService<SchedulerService>();
		JobHistoryService history = _host.Services.GetRequiredService<JobHistoryService>();
		workerPool.OverdueThresholdMinutes = requiredService.ScheduleOverdueThresholdMinutes;
		requiredService3.OverdueThresholdMinutes = requiredService.ScheduleOverdueThresholdMinutes;
		workerPool.JobSkipped += delegate(object? s, (JobContext Job, TimeSpan Overdue) args)
		{
			history.RecordSkippedJob(args.Job, args.Overdue, workerPool.OverdueThresholdMinutes);
		};
		MainViewModel mainVm = _host.Services.GetRequiredService<MainViewModel>();
		requiredService2.TriggerProcessed += delegate(object? _, TriggerResultEventArgs args)
		{
			base.Dispatcher.BeginInvoke((Action)delegate
			{
				mainVm.ShowTriggerStatus(args.Message, args.Success);
			});
		};
		requiredService2.Configure(requiredService.TriggerWatchFolder, requiredService.GetEffectiveJobsFolder(), requiredService.AdditionalTriggerFolders);
		MainWindow mainWindow = (MainWindow)(base.MainWindow = _host.Services.GetRequiredService<MainWindow>());
		base.ShutdownMode = ShutdownMode.OnMainWindowClose;
		mainWindow.ContentRendered += (_, _) =>
		{
			splashWindow.Close();
			mainWindow.Activate();
		};
		mainWindow.Show();
		string? updateResult = AutoMake.App.Services.UpdateService.ReadLastResult();
		if (!string.IsNullOrWhiteSpace(updateResult))
		{
			requiredService.UpdateStatus = updateResult;
			if (updateResult.StartsWith("Update failed", StringComparison.Ordinal))
				MessageBox.Show(updateResult, "AutoMake update", MessageBoxButton.OK, MessageBoxImage.Warning);
		}
		_ = CheckUpdatesOnStartupAsync(implementationInstance: requiredService);
	}

	private static async Task CheckUpdatesOnStartupAsync(SettingsViewModel implementationInstance)
	{
		try { implementationInstance.UpdateStatus = await AutoMake.App.Services.UpdateService.CheckAndPrepareAsync(implementationInstance.GetUpdateSettings()); }
		catch (Exception ex) { implementationInstance.UpdateStatus = "Update check failed: " + ex.Message; }
	}

	private static void ConfigureServices(IServiceCollection services)
	{
		AppSettings implementationInstance = SettingsViewModel.LoadOrDefault();
		services.AddSingleton(implementationInstance);

		// Apply saved theme settings
		ApplySavedTheme(implementationInstance);

		services.AddSingleton<IVariableService, VariableService>();
		services.AddSingleton<ExpressionEvaluator>();
		services.AddSingleton<BreakpointManager>();
		services.AddSingleton<IJobQueue, JobQueue>();
		services.AddSingleton<IProjectManager, ProjectManager>();
		services.AddSingleton<WorkflowTemplateService>();
		services.AddSingleton<INotificationService, EmailNotificationService>();
		services.AddSingleton<UIAutomationDetector>();
		services.AddSingleton<ImageRecognitionDetector>();
		services.AddSingleton<OcrDetector>();
		services.AddSingleton<IDetectionEngine, DetectionEngine>();
		services.AddSingleton<IImageMatcher, ImageMatcherAdapter>();
		services.AddSingleton<IStepExecutor, ClickExecutor>();
		services.AddSingleton<IStepExecutor, ClickContinuesExecutor>();
		services.AddSingleton<IStepExecutor, DoubleClickExecutor>();
		services.AddSingleton<IStepExecutor, RightClickExecutor>();
		services.AddSingleton<IStepExecutor, MouseMoveExecutor>();
		services.AddSingleton<IStepExecutor, MouseScrollExecutor>();
		services.AddSingleton<IStepExecutor, DragDropExecutor>();
		services.AddSingleton<IStepExecutor, TypeTextExecutor>();
		services.AddSingleton<IStepExecutor, KeyPressExecutor>();
		services.AddSingleton<IStepExecutor, HotKeyExecutor>();
		services.AddSingleton<IStepExecutor, DelayActionExecutor>();
		services.AddSingleton<IStepExecutor, OpenAppExecutor>();
		services.AddSingleton<IStepExecutor, FocusWindowExecutor>();
		services.AddSingleton<IStepExecutor, CloseWindowExecutor>();
		services.AddSingleton<IStepExecutor, CloseAppExecutor>();
		services.AddSingleton<IStepExecutor, ShutdownPcExecutor>();
		services.AddSingleton<IStepExecutor, MinimizeWindowExecutor>();
		services.AddSingleton<IStepExecutor, MaximizeWindowExecutor>();
		services.AddSingleton<IStepExecutor, FindElementExecutor>();
		services.AddSingleton<IStepExecutor, GetUiValueExecutor>();
		services.AddSingleton<IStepExecutor, SetUiValueExecutor>();
		services.AddSingleton<IStepExecutor, SelectUiOptionExecutor>();
		services.AddSingleton<IStepExecutor, SetUiCheckedExecutor>();
		services.AddSingleton<IStepExecutor, WaitForUiElementDisappearExecutor>();
		services.AddSingleton<IStepExecutor, InvokeUiElementExecutor>();
		services.AddSingleton<IStepExecutor, FocusUiElementExecutor>();
		services.AddSingleton<IStepExecutor, ExpandCollapseUiElementExecutor>();
		services.AddSingleton<IStepExecutor, ScrollUiElementExecutor>();
		services.AddSingleton<IStepExecutor, SetUiWindowStateExecutor>();
		services.AddSingleton<IStepExecutor, WaitForUiElementExecutor>();
		services.AddSingleton<IStepExecutor, ScrollUiElementIntoViewExecutor>();
		services.AddSingleton<IStepExecutor, SetUiRangeValueExecutor>();
		services.AddSingleton<IStepExecutor, SelectUiItemExecutor>();
		services.AddSingleton<IStepExecutor, CloseUiWindowExecutor>();
		services.AddSingleton<IStepExecutor, TransformUiElementExecutor>();
		services.AddSingleton<IStepExecutor, GetUiPropertiesExecutor>();
		services.AddSingleton<IStepExecutor, OpenEdgeExecutor>();
		services.AddSingleton<IStepExecutor, MinimizeEdgeExecutor>();
		services.AddSingleton<IStepExecutor, ScreenshotActionExecutor>();
		services.AddSingleton<ScreenRecordingService>();
		services.AddSingleton((Func<IServiceProvider, IScreenRecordingService>)((IServiceProvider p) => p.GetRequiredService<ScreenRecordingService>()));
		services.AddSingleton<IStepExecutor, RecordScreenExecutor>();
		services.AddSingleton<IStepExecutor, SetClipboardExecutor>();
		services.AddSingleton<IStepExecutor, GetClipboardExecutor>();
		services.AddSingleton<FileActionExecutor>();
		StepType[] array = new StepType[3]
		{
			StepType.ReadFile,
			StepType.WriteFile,
			StepType.AppendFile
		};
		foreach (StepType stepType in array)
		{
			StepType captured = stepType;
			services.AddSingleton((Func<IServiceProvider, IStepExecutor>)((IServiceProvider p) => new StepBridge(p.GetRequiredService<FileActionExecutor>(), captured)));
		}
		services.AddSingleton<FileManagementExecutor>();
		array = new StepType[9]
		{
			StepType.DeleteFile,
			StepType.CopyFile,
			StepType.MoveFile,
			StepType.CreateFolder,
			StepType.DeleteFolder,
			StepType.ListFiles,
			StepType.FileExists,
			StepType.FolderExists,
			StepType.GetFileInfo
		};
		foreach (StepType stepType2 in array)
		{
			StepType captured2 = stepType2;
			services.AddSingleton((Func<IServiceProvider, IStepExecutor>)((IServiceProvider p) => new StepBridge(p.GetRequiredService<FileManagementExecutor>(), captured2)));
		}
		services.AddSingleton<WebActionExecutor>();
		array = new StepType[30]
		{
			StepType.OpenBrowser,
			StepType.CloseBrowser,
			StepType.NavigateTo,
			StepType.WebClick,
			StepType.WebDoubleClick,
			StepType.WebRightClick,
			StepType.WebType,
			StepType.WebGetText,
			StepType.WebGetAttribute,
			StepType.WebWaitForElement,
			StepType.WebRunScript,
			StepType.WebTakeScreenshot,
			StepType.WebSwitchFrame,
			StepType.WebSwitchTab,
			StepType.WebDismissPopup,
			StepType.WebHover,
			StepType.WebSelectOption,
			StepType.WebSetChecked,
			StepType.WebPressKey,
			StepType.WebUploadFile,
			StepType.WebDownload,
			StepType.WebGetPageInfo,
			StepType.WebWaitForUrl,
			StepType.WebScroll,
			StepType.WebDragDrop,
			StepType.WebExtractTable,
			StepType.WebGetElementCount,
			StepType.StartNetworkCapture,
			StepType.StopNetworkCapture,
			StepType.ReadNetworkCapture
		};
		foreach (StepType stepType3 in array)
		{
			StepType captured3 = stepType3;
			services.AddSingleton((Func<IServiceProvider, IStepExecutor>)((IServiceProvider p) => new StepBridge(p.GetRequiredService<WebActionExecutor>(), captured3)));
		}
		services.AddSingleton<IStepExecutor, SetVariableExecutor>();
		services.AddSingleton<IStepExecutor, GetVariableExecutor>();
		services.AddSingleton<IStepExecutor, LogExecutor>();
		services.AddSingleton<IStepExecutor, CommentExecutor>();
		services.AddSingleton<IStepExecutor, WaitUntilExecutor>();
		services.AddSingleton<IStepExecutor, SendEmailExecutor>();
		services.AddSingleton<StepDispatcher>();
		services.AddSingleton<WorkflowEngine>();
		services.AddSingleton((Func<IServiceProvider, IWorkflowEngine>)((IServiceProvider p) => p.GetRequiredService<WorkflowEngine>()));
		services.AddSingleton((IServiceProvider p) => new Lazy<WorkflowEngine>(() => p.GetRequiredService<WorkflowEngine>()));
		services.AddSingleton<IStepExecutor, IfBlockExecutor>();
		services.AddSingleton<IStepExecutor, SwitchBlockExecutor>();
		services.AddSingleton<IStepExecutor, LoopBlockExecutor>();
		services.AddSingleton<IStepExecutor, ForEachBlockExecutor>();
		services.AddSingleton<IStepExecutor, RetryBlockExecutor>();
		services.AddSingleton<IStepExecutor, MonitorUntilExecutor>();
		services.AddSingleton<IStepExecutor, BreakExecutor>();
		services.AddSingleton<IStepExecutor, MathExecutor>();
		services.AddSingleton<IStepExecutor, TextExecutor>();
		services.AddSingleton((Func<IServiceProvider, IStepExecutor>)((IServiceProvider p) => new TryCatchFinallyExecutor(new Lazy<WorkflowEngine>(() => p.GetRequiredService<WorkflowEngine>()), p.GetRequiredService<IVariableService>(), () => p.GetRequiredService<SettingsViewModel>().GetEffectiveJobsFolder())));
		services.AddSingleton<IStepExecutor, GetTriggerVariableExecutor>();
		services.AddSingleton<IStepExecutor, PasteToWindowExecutor>();
		services.AddSingleton<IStepExecutor, ReadExcelExecutor>();
		services.AddSingleton<IStepExecutor, WriteExcelExecutor>();
		services.AddSingleton<IStepExecutor, AppendExcelRowExecutor>();
		services.AddSingleton<IStepExecutor, ExecuteMacroExecutor>();
		services.AddSingleton<IStepExecutor, ReadCsvExecutor>();
		services.AddSingleton<IStepExecutor, WriteCsvExecutor>();
		services.AddSingleton<IStepExecutor, DatabaseQueryExecutor>();
		services.AddSingleton<IStepExecutor, SerialPortExecutor>();
		services.AddSingleton<IStepExecutor, DateTimeExecutor>();
		services.AddSingleton<TcpConnectionManager>();
		services.AddSingleton<IStepExecutor, TcpCommunicationExecutor>();
		services.AddSingleton<IStepExecutor, PlcPanasonicExecutor>();
		services.AddSingleton<IStepExecutor, ShowPopupExecutor>();
		services.AddSingleton<IStepExecutor, ScrollingTextPopupExecutor>();
		HttpRequestExecutor.ProcessingPopupFactory = (string method, string url, string stepName, int delayAfterMs, int? targetX, int? targetY) => HttpProcessingPopup.TryCreate(method, url, stepName, delayAfterMs, targetX, targetY);
		HttpRequestExecutor.FocusWindowHandler = delegate(string windowTitle)
		{
			if (!string.IsNullOrWhiteSpace(windowTitle))
			{
				nint num2 = Win32Api.FindWindow(null, windowTitle);
				if (num2 == IntPtr.Zero)
				{
					string text = windowTitle.Replace('?', ' ').Trim();
					string[] array2 = text.Split(new char[1] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
					foreach (nint allWindow in Win32Api.GetAllWindows())
					{
						string title = Win32Api.GetWindowTitle(allWindow);
						if (!string.IsNullOrWhiteSpace(title) && (title.Contains(windowTitle, StringComparison.OrdinalIgnoreCase) || (!string.IsNullOrWhiteSpace(text) && title.Contains(text, StringComparison.OrdinalIgnoreCase)) || (array2.Length > 1 && array2.All((string p) => title.Contains(p, StringComparison.OrdinalIgnoreCase)))))
						{
							num2 = allWindow;
							break;
						}
					}
				}
				if (num2 != IntPtr.Zero)
				{
					Win32Api.FocusWindowForce(num2);
				}
			}
		};
		HttpRequestExecutor.ClickTargetHandler = delegate(int x, int y)
		{
			Win32Api.SetCursorPos(x, y);
			Win32Api.SendAbsoluteClick(x, y, 2u, 4u);
		};
		HttpRequestExecutor.StreamTokenHandler = delegate(string token, string mode, string targetWindow, int delayMs, CancellationToken ct)
		{
			if (!string.IsNullOrEmpty(token))
			{
				if (mode.Equals("PasteRichFormat", StringComparison.OrdinalIgnoreCase))
				{
					RichTextClipboardHelper.PasteMarkdownAsRichText(token);
				}
				else if (mode.Equals("TypeText", StringComparison.OrdinalIgnoreCase))
				{
					int num2 = Math.Max(0, delayMs);
					for (int i = 0; i < token.Length; i++)
					{
						ct.ThrowIfCancellationRequested();
						char c = token[i];
						switch (c)
						{
						case '\r':
							if (i + 1 < token.Length && token[i + 1] == '\n')
							{
								i++;
							}
							SetDataExecutor.Sim.Keyboard.KeyPress(VirtualKeyCode.RETURN);
							break;
						case '\n':
							SetDataExecutor.Sim.Keyboard.KeyPress(VirtualKeyCode.RETURN);
							break;
						default:
							SetDataExecutor.Sim.Keyboard.TextEntry(c);
							break;
						}
						if (num2 > 0)
						{
							Thread.Sleep(num2);
						}
					}
				}
				else if (mode.Equals("LivePopup", StringComparison.OrdinalIgnoreCase))
				{
					LiveStreamPopupManager.Append(token);
				}
			}
		};
		services.AddSingleton<IStepExecutor, HttpRequestExecutor>();
		services.AddSingleton<IStepExecutor, ParseApiResponseExecutor>();
		services.AddSingleton<IStepExecutor, ImageClickExecutor>();
		services.AddSingleton<IStepExecutor, WaitForImageExecutor>();
		services.AddSingleton<IStepExecutor, ReadScreenTextExecutor>();
		services.AddSingleton<IStepExecutor, SetDataExecutor>();
		services.AddSingleton<IStepExecutor, ReadBarcodeExecutor>();
		services.AddSingleton<IStepExecutor, RunScriptExecutor>();
		services.AddSingleton<IStepExecutor, RunCommandExecutor>();
		services.AddSingleton((Func<IServiceProvider, IStepExecutor>)((IServiceProvider p) => new CallJobExecutor(new Lazy<IWorkflowEngine>(() => p.GetRequiredService<IWorkflowEngine>()), p.GetRequiredService<IVariableService>(), () => p.GetRequiredService<SettingsViewModel>().GetEffectiveJobsFolder())));
		services.AddSingleton<JobHistoryService>();
		services.AddSingleton<WorkerPool>();
		services.AddHostedService((IServiceProvider p) => p.GetRequiredService<WorkerPool>());
		services.AddSingleton<SchedulerService>();
		services.AddHostedService((IServiceProvider p) => p.GetRequiredService<SchedulerService>());
		services.AddSingleton<TriggerService>();
		services.AddSingleton((Func<IServiceProvider, ITriggerService>)((IServiceProvider p) => p.GetRequiredService<TriggerService>()));
		services.AddHostedService((IServiceProvider p) => p.GetRequiredService<TriggerService>());
		services.AddSingleton<SettingsViewModel>();
		services.AddSingleton<WorkflowEditorViewModel>();
		services.AddSingleton<ExecutionViewModel>();
		services.AddSingleton<JobQueueViewModel>();
		services.AddSingleton<JobsLibraryViewModel>();
		services.AddSingleton<TriggerManagerViewModel>();
		services.AddSingleton<JobHistoryViewModel>();
		services.AddSingleton<MainViewModel>();
		services.AddSingleton<MainWindow>();
	}

	protected override async void OnExit(ExitEventArgs e)
	{
		if (_host != null)
		{
			await _host.StopAsync();
			_host.Dispose();
		}
		base.OnExit(e);
	}

	[STAThread]
	[DebuggerNonUserCode]
	public static void Main()
	{
		App app = new App();
		app.InitializeComponent();
		app.Run();
	}

	private static void ApplySavedTheme(AppSettings settings)
	{
		try
		{
			if (settings != null)
			{
				var primaryColor = string.Equals(settings.PrimaryColor, "Teal", StringComparison.OrdinalIgnoreCase)
					? "Blue"
					: settings.PrimaryColor ?? "Blue";
				var secondaryColor = string.Equals(settings.SecondaryColor, "Cyan", StringComparison.OrdinalIgnoreCase)
					? "LightBlue"
					: settings.SecondaryColor ?? "LightBlue";
				var themeType = settings.ThemeType switch
				{
					"Light" => global::AutoMake.App.Services.ThemeService.ThemeType.Light,
					_ => global::AutoMake.App.Services.ThemeService.ThemeType.Dark
				};
				global::AutoMake.App.Services.ThemeService.Current.ApplyTheme(
					themeType,
					primaryColor,
					secondaryColor);
			}
		}
		catch (Exception ex)
		{
			Debug.WriteLine($"Error applying saved theme: {ex.Message}");
		}
	}
}
