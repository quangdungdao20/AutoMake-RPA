using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel.__Internals;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Triggers;

namespace AutoMake.App.ViewModels;

public class TriggerManagerViewModel : ObservableObject
{
	public const string ChatOnlyTemplateContent = "{\n  \"workflowName\": \"Trial\",\n  \"priority\": 1,\n  \"variables\": {\n    \"message\": \"Thông báo kiểm tra danh sách linh kiện: Mọi dây chuyền hoạt động bình thường.\",\n    \"username\": \"john.doe\",\n    \"password\": \"Secret123\",\n    \"targetUrl\": \"https://example.com/login\",\n    \"dept\": \"Operations\"\n  }\n}";

	public const string TableOnlyTemplateContent = "{\n  \"workflowName\": \"Trial\",\n  \"priority\": 1,\n  \"title\": \"Báo cáo tổng hợp danh sách\",\n  \"columns\": [\"No\", \"Gen\", \"Name\", \"Dept\", \"Date\"],\n  \"rows\": [\n    {\n      \"No\": \"1\",\n      \"Gen\": \"17808712\",\n      \"Name\": \"Nguyễn Văn A\",\n      \"Dept\": \"Support\",\n      \"Date\": \"2/16/2025 6:36 PM\"\n    },\n    {\n      \"No\": \"2\",\n      \"Gen\": \"17808713\",\n      \"Name\": \"Trần Thị B\",\n      \"Dept\": \"Operations\",\n      \"Date\": \"2/17/2025 9:00 AM\"\n    }\n  ]\n}";

	public const string BothTemplateContent = "{\n  \"workflowName\": \"Trial\",\n  \"priority\": 1,\n  \"title\": \"Báo cáo tổng hợp danh sách\",\n  \"columns\": [\"No\", \"Gen\", \"Name\", \"Dept\", \"Date\"],\n  \"rows\": [\n    {\n      \"No\": \"1\",\n      \"Gen\": \"17808712\",\n      \"Name\": \"Nguyễn Văn A\",\n      \"Dept\": \"Support\",\n      \"Date\": \"2/16/2025 6:36 PM\"\n    },\n    {\n      \"No\": \"2\",\n      \"Gen\": \"17808713\",\n      \"Name\": \"Trần Thị B\",\n      \"Dept\": \"Operations\",\n      \"Date\": \"2/17/2025 9:00 AM\"\n    }\n  ],\n  \"variables\": {\n    \"message\": \"Thông báo kiểm tra danh sách linh kiện ca sáng\",\n    \"username\": \"john.doe\",\n    \"password\": \"Secret123\",\n    \"targetUrl\": \"https://example.com/login\",\n    \"dept\": \"Operations\"\n  }\n}";

	public const string Template1Content = "{\n  \"workflowName\": \"Trial\",\n  \"priority\": 1,\n  \"variables\": {\n    \"message\": \"Thông báo kiểm tra danh sách linh kiện: Mọi dây chuyền hoạt động bình thường.\",\n    \"username\": \"john.doe\",\n    \"password\": \"Secret123\",\n    \"targetUrl\": \"https://example.com/login\",\n    \"dept\": \"Operations\"\n  }\n}";

	public const string Template2Content = "{\n  \"workflowName\": \"Trial\",\n  \"priority\": 1,\n  \"title\": \"Báo cáo tổng hợp danh sách\",\n  \"columns\": [\"No\", \"Gen\", \"Name\", \"Dept\", \"Date\"],\n  \"rows\": [\n    {\n      \"No\": \"1\",\n      \"Gen\": \"17808712\",\n      \"Name\": \"Nguyễn Văn A\",\n      \"Dept\": \"Support\",\n      \"Date\": \"2/16/2025 6:36 PM\"\n    },\n    {\n      \"No\": \"2\",\n      \"Gen\": \"17808713\",\n      \"Name\": \"Trần Thị B\",\n      \"Dept\": \"Operations\",\n      \"Date\": \"2/17/2025 9:00 AM\"\n    }\n  ]\n}";

	public const string UnifiedTemplateContent = "{\n  \"workflowName\": \"Trial\",\n  \"priority\": 1,\n  \"title\": \"Báo cáo tổng hợp danh sách\",\n  \"columns\": [\"No\", \"Gen\", \"Name\", \"Dept\", \"Date\"],\n  \"rows\": [\n    {\n      \"No\": \"1\",\n      \"Gen\": \"17808712\",\n      \"Name\": \"Nguyễn Văn A\",\n      \"Dept\": \"Support\",\n      \"Date\": \"2/16/2025 6:36 PM\"\n    },\n    {\n      \"No\": \"2\",\n      \"Gen\": \"17808713\",\n      \"Name\": \"Trần Thị B\",\n      \"Dept\": \"Operations\",\n      \"Date\": \"2/17/2025 9:00 AM\"\n    }\n  ],\n  \"variables\": {\n    \"message\": \"Thông báo kiểm tra danh sách linh kiện ca sáng\",\n    \"username\": \"john.doe\",\n    \"password\": \"Secret123\",\n    \"targetUrl\": \"https://example.com/login\",\n    \"dept\": \"Operations\"\n  }\n}";

	private readonly ITriggerService _triggerService;

	private readonly SettingsViewModel _settings;
	private string _watchFolder = string.Empty;
	private bool _isWatching;
	private int _triggersReceived;
	private ObservableCollection<TriggerLogEntry> _triggerLog = new ObservableCollection<TriggerLogEntry>();

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? startWatchingCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? stopWatchingCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? createTestTriggerCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? downloadBothTemplateCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? createBothTemplateInWatchFolderCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? copyBothTemplateCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? downloadChatOnlyTemplateCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? createChatOnlyTemplateInWatchFolderCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? copyChatOnlyTemplateCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? downloadTableOnlyTemplateCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? createTableOnlyTemplateInWatchFolderCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? copyTableOnlyTemplateCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? downloadUnifiedTemplateCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? createUnifiedTemplateInWatchFolderCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? copyUnifiedTemplateCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? downloadTemplate1Command;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? downloadTemplate2Command;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? copyTemplate1Command;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? copyTemplate2Command;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? createTemplate1InWatchFolderCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? createTemplate2InWatchFolderCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? clearLogCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? openWatchFolderCommand;

	public string BothTemplateJson => "{\n  \"workflowName\": \"Trial\",\n  \"priority\": 1,\n  \"title\": \"Báo cáo tổng hợp danh sách\",\n  \"columns\": [\"No\", \"Gen\", \"Name\", \"Dept\", \"Date\"],\n  \"rows\": [\n    {\n      \"No\": \"1\",\n      \"Gen\": \"17808712\",\n      \"Name\": \"Nguyễn Văn A\",\n      \"Dept\": \"Support\",\n      \"Date\": \"2/16/2025 6:36 PM\"\n    },\n    {\n      \"No\": \"2\",\n      \"Gen\": \"17808713\",\n      \"Name\": \"Trần Thị B\",\n      \"Dept\": \"Operations\",\n      \"Date\": \"2/17/2025 9:00 AM\"\n    }\n  ],\n  \"variables\": {\n    \"message\": \"Thông báo kiểm tra danh sách linh kiện ca sáng\",\n    \"username\": \"john.doe\",\n    \"password\": \"Secret123\",\n    \"targetUrl\": \"https://example.com/login\",\n    \"dept\": \"Operations\"\n  }\n}";

	public string ChatOnlyTemplateJson => "{\n  \"workflowName\": \"Trial\",\n  \"priority\": 1,\n  \"variables\": {\n    \"message\": \"Thông báo kiểm tra danh sách linh kiện: Mọi dây chuyền hoạt động bình thường.\",\n    \"username\": \"john.doe\",\n    \"password\": \"Secret123\",\n    \"targetUrl\": \"https://example.com/login\",\n    \"dept\": \"Operations\"\n  }\n}";

	public string TableOnlyTemplateJson => "{\n  \"workflowName\": \"Trial\",\n  \"priority\": 1,\n  \"title\": \"Báo cáo tổng hợp danh sách\",\n  \"columns\": [\"No\", \"Gen\", \"Name\", \"Dept\", \"Date\"],\n  \"rows\": [\n    {\n      \"No\": \"1\",\n      \"Gen\": \"17808712\",\n      \"Name\": \"Nguyễn Văn A\",\n      \"Dept\": \"Support\",\n      \"Date\": \"2/16/2025 6:36 PM\"\n    },\n    {\n      \"No\": \"2\",\n      \"Gen\": \"17808713\",\n      \"Name\": \"Trần Thị B\",\n      \"Dept\": \"Operations\",\n      \"Date\": \"2/17/2025 9:00 AM\"\n    }\n  ]\n}";

	public string UnifiedTemplateJson => "{\n  \"workflowName\": \"Trial\",\n  \"priority\": 1,\n  \"title\": \"Báo cáo tổng hợp danh sách\",\n  \"columns\": [\"No\", \"Gen\", \"Name\", \"Dept\", \"Date\"],\n  \"rows\": [\n    {\n      \"No\": \"1\",\n      \"Gen\": \"17808712\",\n      \"Name\": \"Nguyễn Văn A\",\n      \"Dept\": \"Support\",\n      \"Date\": \"2/16/2025 6:36 PM\"\n    },\n    {\n      \"No\": \"2\",\n      \"Gen\": \"17808713\",\n      \"Name\": \"Trần Thị B\",\n      \"Dept\": \"Operations\",\n      \"Date\": \"2/17/2025 9:00 AM\"\n    }\n  ],\n  \"variables\": {\n    \"message\": \"Thông báo kiểm tra danh sách linh kiện ca sáng\",\n    \"username\": \"john.doe\",\n    \"password\": \"Secret123\",\n    \"targetUrl\": \"https://example.com/login\",\n    \"dept\": \"Operations\"\n  }\n}";

	public string Template1Json => "{\n  \"workflowName\": \"Trial\",\n  \"priority\": 1,\n  \"variables\": {\n    \"message\": \"Thông báo kiểm tra danh sách linh kiện: Mọi dây chuyền hoạt động bình thường.\",\n    \"username\": \"john.doe\",\n    \"password\": \"Secret123\",\n    \"targetUrl\": \"https://example.com/login\",\n    \"dept\": \"Operations\"\n  }\n}";

	public string Template2Json => "{\n  \"workflowName\": \"Trial\",\n  \"priority\": 1,\n  \"title\": \"Báo cáo tổng hợp danh sách\",\n  \"columns\": [\"No\", \"Gen\", \"Name\", \"Dept\", \"Date\"],\n  \"rows\": [\n    {\n      \"No\": \"1\",\n      \"Gen\": \"17808712\",\n      \"Name\": \"Nguyễn Văn A\",\n      \"Dept\": \"Support\",\n      \"Date\": \"2/16/2025 6:36 PM\"\n    },\n    {\n      \"No\": \"2\",\n      \"Gen\": \"17808713\",\n      \"Name\": \"Trần Thị B\",\n      \"Dept\": \"Operations\",\n      \"Date\": \"2/17/2025 9:00 AM\"\n    }\n  ]\n}";

	public string WatchingStatus
	{
		get
		{
			if (!IsWatching)
			{
				return "Not watching";
			}
			return "Watching...";
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string WatchFolder
	{
		get
		{
			return _watchFolder;
		}
		[MemberNotNull("_watchFolder")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_watchFolder, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.WatchFolder);
				_watchFolder = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.WatchFolder);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsWatching
	{
		get
		{
			return _isWatching;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isWatching, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsWatching);
				_isWatching = value;
				OnIsWatchingChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsWatching);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public int TriggersReceived
	{
		get
		{
			return _triggersReceived;
		}
		set
		{
			if (!EqualityComparer<int>.Default.Equals(_triggersReceived, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.TriggersReceived);
				_triggersReceived = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.TriggersReceived);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public ObservableCollection<TriggerLogEntry> TriggerLog
	{
		get
		{
			return _triggerLog;
		}
		[MemberNotNull("_triggerLog")]
		set
		{
			if (!EqualityComparer<ObservableCollection<TriggerLogEntry>>.Default.Equals(_triggerLog, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.TriggerLog);
				_triggerLog = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.TriggerLog);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand StartWatchingCommand => startWatchingCommand ?? (startWatchingCommand = new RelayCommand(StartWatching));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand StopWatchingCommand => stopWatchingCommand ?? (stopWatchingCommand = new RelayCommand(StopWatching));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand CreateTestTriggerCommand => createTestTriggerCommand ?? (createTestTriggerCommand = new RelayCommand(CreateTestTrigger));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand DownloadBothTemplateCommand => downloadBothTemplateCommand ?? (downloadBothTemplateCommand = new RelayCommand(DownloadBothTemplate));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand CreateBothTemplateInWatchFolderCommand => createBothTemplateInWatchFolderCommand ?? (createBothTemplateInWatchFolderCommand = new RelayCommand(CreateBothTemplateInWatchFolder));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand CopyBothTemplateCommand => copyBothTemplateCommand ?? (copyBothTemplateCommand = new RelayCommand(CopyBothTemplate));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand DownloadChatOnlyTemplateCommand => downloadChatOnlyTemplateCommand ?? (downloadChatOnlyTemplateCommand = new RelayCommand(DownloadChatOnlyTemplate));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand CreateChatOnlyTemplateInWatchFolderCommand => createChatOnlyTemplateInWatchFolderCommand ?? (createChatOnlyTemplateInWatchFolderCommand = new RelayCommand(CreateChatOnlyTemplateInWatchFolder));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand CopyChatOnlyTemplateCommand => copyChatOnlyTemplateCommand ?? (copyChatOnlyTemplateCommand = new RelayCommand(CopyChatOnlyTemplate));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand DownloadTableOnlyTemplateCommand => downloadTableOnlyTemplateCommand ?? (downloadTableOnlyTemplateCommand = new RelayCommand(DownloadTableOnlyTemplate));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand CreateTableOnlyTemplateInWatchFolderCommand => createTableOnlyTemplateInWatchFolderCommand ?? (createTableOnlyTemplateInWatchFolderCommand = new RelayCommand(CreateTableOnlyTemplateInWatchFolder));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand CopyTableOnlyTemplateCommand => copyTableOnlyTemplateCommand ?? (copyTableOnlyTemplateCommand = new RelayCommand(CopyTableOnlyTemplate));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand DownloadUnifiedTemplateCommand => downloadUnifiedTemplateCommand ?? (downloadUnifiedTemplateCommand = new RelayCommand(DownloadUnifiedTemplate));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand CreateUnifiedTemplateInWatchFolderCommand => createUnifiedTemplateInWatchFolderCommand ?? (createUnifiedTemplateInWatchFolderCommand = new RelayCommand(CreateUnifiedTemplateInWatchFolder));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand CopyUnifiedTemplateCommand => copyUnifiedTemplateCommand ?? (copyUnifiedTemplateCommand = new RelayCommand(CopyUnifiedTemplate));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand DownloadTemplate1Command => downloadTemplate1Command ?? (downloadTemplate1Command = new RelayCommand(DownloadTemplate1));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand DownloadTemplate2Command => downloadTemplate2Command ?? (downloadTemplate2Command = new RelayCommand(DownloadTemplate2));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand CopyTemplate1Command => copyTemplate1Command ?? (copyTemplate1Command = new RelayCommand(CopyTemplate1));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand CopyTemplate2Command => copyTemplate2Command ?? (copyTemplate2Command = new RelayCommand(CopyTemplate2));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand CreateTemplate1InWatchFolderCommand => createTemplate1InWatchFolderCommand ?? (createTemplate1InWatchFolderCommand = new RelayCommand(CreateTemplate1InWatchFolder));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand CreateTemplate2InWatchFolderCommand => createTemplate2InWatchFolderCommand ?? (createTemplate2InWatchFolderCommand = new RelayCommand(CreateTemplate2InWatchFolder));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand ClearLogCommand => clearLogCommand ?? (clearLogCommand = new RelayCommand(ClearLog));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand OpenWatchFolderCommand => openWatchFolderCommand ?? (openWatchFolderCommand = new RelayCommand(OpenWatchFolder));

	public TriggerManagerViewModel(ITriggerService triggerService, SettingsViewModel settings)
	{
		_triggerService = triggerService;
		_settings = settings;
		WatchFolder = settings.TriggerWatchFolder;
		_settings.PropertyChanged += delegate(object? _, PropertyChangedEventArgs e)
		{
			if (e.PropertyName == "TriggerWatchFolder")
			{
				WatchFolder = _settings.TriggerWatchFolder;
			}
		};
		_triggerService.WatcherStateChanged += delegate
		{
			Application.Current?.Dispatcher.BeginInvoke((Func<bool>)(() => IsWatching = _triggerService.IsRunning));
		};
		_triggerService.TriggerReceived += delegate(object? _, string file)
		{
			Application.Current?.Dispatcher.BeginInvoke((Action)delegate
			{
				int triggersReceived = TriggersReceived;
				TriggersReceived = triggersReceived + 1;
				AddLog("Received file: " + Path.GetFileName(file), isError: false);
			});
		};
		_triggerService.TriggerProcessed += delegate(object? _, TriggerResultEventArgs args)
		{
			Application.Current?.Dispatcher.BeginInvoke((Action)delegate
			{
				AddLog(args.Message, !args.Success);
			});
		};
	}
	public void StartWatching()
	{
		string text = ((!string.IsNullOrEmpty(WatchFolder)) ? WatchFolder : _settings.TriggerWatchFolder);
		if (!string.IsNullOrEmpty(text))
		{
			if (_triggerService is TriggerService triggerService)
			{
				triggerService.Configure(text, _settings.GetEffectiveJobsFolder(), _settings.AdditionalTriggerFolders);
				return;
			}
			_triggerService.WatchFolder = text;
			_triggerService.StartAsync();
		}
	}
	public void StopWatching()
	{
		_triggerService.StopAsync();
	}
	public void CreateTestTrigger()
	{
		string text = ((!string.IsNullOrEmpty(WatchFolder)) ? WatchFolder : _settings.TriggerWatchFolder);
		if (!string.IsNullOrEmpty(text) && Directory.Exists(text))
		{
			string path = Path.Combine(text, "TestJob.trigger");
			File.WriteAllText(path, "{\n  \"priority\": 0,\n  \"variables\": {}\n}");
			AddLog("Created test trigger: " + Path.GetFileName(path), isError: false);
		}
	}
	public void DownloadBothTemplate()
	{
		SaveTemplateToFile("Trial_Both_Template.json", "{\n  \"workflowName\": \"Trial\",\n  \"priority\": 1,\n  \"title\": \"Báo cáo tổng hợp danh sách\",\n  \"columns\": [\"No\", \"Gen\", \"Name\", \"Dept\", \"Date\"],\n  \"rows\": [\n    {\n      \"No\": \"1\",\n      \"Gen\": \"17808712\",\n      \"Name\": \"Nguyễn Văn A\",\n      \"Dept\": \"Support\",\n      \"Date\": \"2/16/2025 6:36 PM\"\n    },\n    {\n      \"No\": \"2\",\n      \"Gen\": \"17808713\",\n      \"Name\": \"Trần Thị B\",\n      \"Dept\": \"Operations\",\n      \"Date\": \"2/17/2025 9:00 AM\"\n    }\n  ],\n  \"variables\": {\n    \"message\": \"Thông báo kiểm tra danh sách linh kiện ca sáng\",\n    \"username\": \"john.doe\",\n    \"password\": \"Secret123\",\n    \"targetUrl\": \"https://example.com/login\",\n    \"dept\": \"Operations\"\n  }\n}");
	}
	public void CreateBothTemplateInWatchFolder()
	{
		CreateInWatchFolder("Trial_Both.trigger", "{\n  \"workflowName\": \"Trial\",\n  \"priority\": 1,\n  \"title\": \"Báo cáo tổng hợp danh sách\",\n  \"columns\": [\"No\", \"Gen\", \"Name\", \"Dept\", \"Date\"],\n  \"rows\": [\n    {\n      \"No\": \"1\",\n      \"Gen\": \"17808712\",\n      \"Name\": \"Nguyễn Văn A\",\n      \"Dept\": \"Support\",\n      \"Date\": \"2/16/2025 6:36 PM\"\n    },\n    {\n      \"No\": \"2\",\n      \"Gen\": \"17808713\",\n      \"Name\": \"Trần Thị B\",\n      \"Dept\": \"Operations\",\n      \"Date\": \"2/17/2025 9:00 AM\"\n    }\n  ],\n  \"variables\": {\n    \"message\": \"Thông báo kiểm tra danh sách linh kiện ca sáng\",\n    \"username\": \"john.doe\",\n    \"password\": \"Secret123\",\n    \"targetUrl\": \"https://example.com/login\",\n    \"dept\": \"Operations\"\n  }\n}");
	}
	public void CopyBothTemplate()
	{
		Clipboard.SetText("{\n  \"workflowName\": \"Trial\",\n  \"priority\": 1,\n  \"title\": \"Báo cáo tổng hợp danh sách\",\n  \"columns\": [\"No\", \"Gen\", \"Name\", \"Dept\", \"Date\"],\n  \"rows\": [\n    {\n      \"No\": \"1\",\n      \"Gen\": \"17808712\",\n      \"Name\": \"Nguyễn Văn A\",\n      \"Dept\": \"Support\",\n      \"Date\": \"2/16/2025 6:36 PM\"\n    },\n    {\n      \"No\": \"2\",\n      \"Gen\": \"17808713\",\n      \"Name\": \"Trần Thị B\",\n      \"Dept\": \"Operations\",\n      \"Date\": \"2/17/2025 9:00 AM\"\n    }\n  ],\n  \"variables\": {\n    \"message\": \"Thông báo kiểm tra danh sách linh kiện ca sáng\",\n    \"username\": \"john.doe\",\n    \"password\": \"Secret123\",\n    \"targetUrl\": \"https://example.com/login\",\n    \"dept\": \"Operations\"\n  }\n}");
		AddLog("Copied Both (Chat & Table) template to Clipboard", isError: false);
	}
	public void DownloadChatOnlyTemplate()
	{
		SaveTemplateToFile("Trial_ChatOnly_Template.json", "{\n  \"workflowName\": \"Trial\",\n  \"priority\": 1,\n  \"variables\": {\n    \"message\": \"Thông báo kiểm tra danh sách linh kiện: Mọi dây chuyền hoạt động bình thường.\",\n    \"username\": \"john.doe\",\n    \"password\": \"Secret123\",\n    \"targetUrl\": \"https://example.com/login\",\n    \"dept\": \"Operations\"\n  }\n}");
	}
	public void CreateChatOnlyTemplateInWatchFolder()
	{
		CreateInWatchFolder("Trial_ChatOnly.trigger", "{\n  \"workflowName\": \"Trial\",\n  \"priority\": 1,\n  \"variables\": {\n    \"message\": \"Thông báo kiểm tra danh sách linh kiện: Mọi dây chuyền hoạt động bình thường.\",\n    \"username\": \"john.doe\",\n    \"password\": \"Secret123\",\n    \"targetUrl\": \"https://example.com/login\",\n    \"dept\": \"Operations\"\n  }\n}");
	}
	public void CopyChatOnlyTemplate()
	{
		Clipboard.SetText("{\n  \"workflowName\": \"Trial\",\n  \"priority\": 1,\n  \"variables\": {\n    \"message\": \"Thông báo kiểm tra danh sách linh kiện: Mọi dây chuyền hoạt động bình thường.\",\n    \"username\": \"john.doe\",\n    \"password\": \"Secret123\",\n    \"targetUrl\": \"https://example.com/login\",\n    \"dept\": \"Operations\"\n  }\n}");
		AddLog("Copied Chat Only template to Clipboard", isError: false);
	}
	public void DownloadTableOnlyTemplate()
	{
		SaveTemplateToFile("Trial_TableOnly_Template.json", "{\n  \"workflowName\": \"Trial\",\n  \"priority\": 1,\n  \"title\": \"Báo cáo tổng hợp danh sách\",\n  \"columns\": [\"No\", \"Gen\", \"Name\", \"Dept\", \"Date\"],\n  \"rows\": [\n    {\n      \"No\": \"1\",\n      \"Gen\": \"17808712\",\n      \"Name\": \"Nguyễn Văn A\",\n      \"Dept\": \"Support\",\n      \"Date\": \"2/16/2025 6:36 PM\"\n    },\n    {\n      \"No\": \"2\",\n      \"Gen\": \"17808713\",\n      \"Name\": \"Trần Thị B\",\n      \"Dept\": \"Operations\",\n      \"Date\": \"2/17/2025 9:00 AM\"\n    }\n  ]\n}");
	}
	public void CreateTableOnlyTemplateInWatchFolder()
	{
		CreateInWatchFolder("Trial_TableOnly.trigger", "{\n  \"workflowName\": \"Trial\",\n  \"priority\": 1,\n  \"title\": \"Báo cáo tổng hợp danh sách\",\n  \"columns\": [\"No\", \"Gen\", \"Name\", \"Dept\", \"Date\"],\n  \"rows\": [\n    {\n      \"No\": \"1\",\n      \"Gen\": \"17808712\",\n      \"Name\": \"Nguyễn Văn A\",\n      \"Dept\": \"Support\",\n      \"Date\": \"2/16/2025 6:36 PM\"\n    },\n    {\n      \"No\": \"2\",\n      \"Gen\": \"17808713\",\n      \"Name\": \"Trần Thị B\",\n      \"Dept\": \"Operations\",\n      \"Date\": \"2/17/2025 9:00 AM\"\n    }\n  ]\n}");
	}
	public void CopyTableOnlyTemplate()
	{
		Clipboard.SetText("{\n  \"workflowName\": \"Trial\",\n  \"priority\": 1,\n  \"title\": \"Báo cáo tổng hợp danh sách\",\n  \"columns\": [\"No\", \"Gen\", \"Name\", \"Dept\", \"Date\"],\n  \"rows\": [\n    {\n      \"No\": \"1\",\n      \"Gen\": \"17808712\",\n      \"Name\": \"Nguyễn Văn A\",\n      \"Dept\": \"Support\",\n      \"Date\": \"2/16/2025 6:36 PM\"\n    },\n    {\n      \"No\": \"2\",\n      \"Gen\": \"17808713\",\n      \"Name\": \"Trần Thị B\",\n      \"Dept\": \"Operations\",\n      \"Date\": \"2/17/2025 9:00 AM\"\n    }\n  ]\n}");
		AddLog("Copied Table Only template to Clipboard", isError: false);
	}
	public void DownloadUnifiedTemplate()
	{
		DownloadBothTemplate();
	}
	public void CreateUnifiedTemplateInWatchFolder()
	{
		CreateBothTemplateInWatchFolder();
	}
	public void CopyUnifiedTemplate()
	{
		CopyBothTemplate();
	}
	public void DownloadTemplate1()
	{
		DownloadChatOnlyTemplate();
	}
	public void DownloadTemplate2()
	{
		DownloadTableOnlyTemplate();
	}
	public void CopyTemplate1()
	{
		CopyChatOnlyTemplate();
	}
	public void CopyTemplate2()
	{
		CopyTableOnlyTemplate();
	}
	public void CreateTemplate1InWatchFolder()
	{
		CreateChatOnlyTemplateInWatchFolder();
	}
	public void CreateTemplate2InWatchFolder()
	{
		CreateTableOnlyTemplateInWatchFolder();
	}

	private void SaveTemplateToFile(string defaultFileName, string content)
	{
		SaveFileDialog saveFileDialog = new SaveFileDialog
		{
			Title = "Save trigger template",
			Filter = "Trigger / JSON Files (*.trigger;*.json)|*.trigger;*.json|JSON Files (*.json)|*.json|Trigger Files (*.trigger)|*.trigger|All Files (*.*)|*.*",
			FileName = defaultFileName
		};
		if (saveFileDialog.ShowDialog() == true)
		{
			File.WriteAllText(saveFileDialog.FileName, content);
			AddLog("Downloaded trigger template: " + Path.GetFileName(saveFileDialog.FileName), isError: false);
		}
	}

	private void CreateInWatchFolder(string fileName, string content)
	{
		string text = ((!string.IsNullOrEmpty(WatchFolder)) ? WatchFolder : _settings.TriggerWatchFolder);
		if (!string.IsNullOrEmpty(text))
		{
			Directory.CreateDirectory(text);
			File.WriteAllText(Path.Combine(text, fileName), content);
			AddLog("Created template trigger in watch folder: " + fileName, isError: false);
		}
	}
	public void ClearLog()
	{
		TriggerLog.Clear();
		TriggersReceived = 0;
	}
	public void OpenWatchFolder()
	{
		string text = ((!string.IsNullOrEmpty(WatchFolder)) ? WatchFolder : _settings.TriggerWatchFolder);
		if (!string.IsNullOrEmpty(text))
		{
			Directory.CreateDirectory(text);
			Process.Start(new ProcessStartInfo
			{
				FileName = "explorer.exe",
				Arguments = text,
				UseShellExecute = true
			});
		}
	}

	private void AddLog(string message, bool isError)
	{
		TriggerLog.Insert(0, new TriggerLogEntry($"[{DateTime.Now:HH:mm:ss}] {message}", isError));
		while (TriggerLog.Count > 100)
		{
			TriggerLog.RemoveAt(TriggerLog.Count - 1);
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	private void OnIsWatchingChanged(bool value)
	{
		OnPropertyChanged("WatchingStatus");
	}
}
