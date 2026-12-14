using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel.__Internals;
using CommunityToolkit.Mvvm.Input;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Abstractions.Utilities;
using AutoMake.Automation.Actions;
using AutoMake.Automation.Serial;
using AutoMake.Triggers;
using AutoMake.App.Services;

namespace AutoMake.App.ViewModels;

public class SettingsViewModel : ObservableObject
{
	private static readonly string SettingsFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AutoMake", "settings.json");

	private readonly AppSettings _settings;

	private readonly ITriggerService? _triggerService;
	private string _triggerWatchFolder;
	private int _maxParallelJobs;
	private string _smtpHost;
	private int _smtpPort;
	private string _smtpUser;
	private string _smtpPassword;
	private bool _smtpUseSsl;
	private string _fromEmail;
	private string _defaultProjectsFolder;
	private string _jobsFolder;
	private string _department;
	private int _scheduleOverdueThresholdMinutes;
	private bool _keepAwakeEnabled;
	private int _keepAwakeIntervalSeconds;
	private bool _virtualComEnabled;
	private bool _isSaved;
	private bool _chatbotUseApi;
	private string _chatbotUrl = "";
	private string _chatbotMethod = "POST";
	private string _chatbotHeaders = "";
	private string _chatbotBody = "";
	private string _chatbotResponseJsonPath = "";
	private string _chatbotCurlInput = "";

	private readonly Com0ComService _com0com = new Com0ComService();
	private string _virtualComStatus = "";
	private bool _virtualComInstalled;
	private bool _virtualComInstallerAvailable;
	private bool _virtualComBusy;
	private string _newComPortA = "COM20";
	private string _newComPortB = "COM21";
	private string _comFeature = "Pair COM";

	// Theme properties
	private string _themeType = "Dark";
	private string _primaryColor = "Blue";
	private string _secondaryColor = "LightBlue";
	private string _updateSource = "GitHub";
	private string _updateFolder = "";
	private string _updateRepository = "quangdungdao20/AutoMake";
	private string _updateStatus = "";
	private bool _updateBusy;
	public string[] UpdateSources { get; } = { "GitHub", "Folder", "Off" };
	public AppSettings GetUpdateSettings() => _settings;
	public string UpdateSource { get => _updateSource; set => SetProperty(ref _updateSource, value); }
	public string UpdateFolder { get => _updateFolder; set => SetProperty(ref _updateFolder, value); }
	public string UpdateRepository { get => _updateRepository; set => SetProperty(ref _updateRepository, value); }
	public string UpdateStatus { get => _updateStatus; set => SetProperty(ref _updateStatus, value); }
	public bool UpdateBusy { get => _updateBusy; set => SetProperty(ref _updateBusy, value); }
	public IAsyncRelayCommand CheckUpdatesCommand => new AsyncRelayCommand(CheckUpdatesAsync);
	private async Task CheckUpdatesAsync()
	{
		if (UpdateBusy) return;
		UpdateBusy = true;
		try { Save(); UpdateStatus = await UpdateService.CheckAndPrepareAsync(_settings); }
		catch (Exception ex) { UpdateStatus = "Update check failed: " + ex.Message; }
		finally { UpdateBusy = false; }
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? saveCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? parseChatbotCurlCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? browseWatchFolderCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? browseProjectsFolderCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? browseJobsFolderCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? addTriggerFolderCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand<string>? removeTriggerFolderCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private AsyncRelayCommand? refreshVirtualComPairsCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private AsyncRelayCommand? installVirtualComDriverCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private AsyncRelayCommand? createVirtualComPairCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private AsyncRelayCommand<VirtualComPair?>? removeVirtualComPairCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? openCom0ComDownloadCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? applyThemeCommand;

	public string[] ChatbotMethods { get; } = new string[5] { "POST", "GET", "PUT", "PATCH", "DELETE" };

	public ObservableCollection<string> AdditionalTriggerFolders { get; } = new ObservableCollection<string>();

	public string[] ComFeatures { get; } = new string[2] { "Pair COM", "Parallel" };

	public string[] AvailableThemes { get; } = new string[2] { "Light", "Dark" };

	public string[] AvailableColors { get; } = Services.ThemeService.GetAvailableColors().ToArray();

	public bool IsPairComFeature => ComFeature == "Pair COM";

	public bool IsParallelFeature => ComFeature == "Parallel";

	public bool CanInstallVirtualCom
	{
		get
		{
			if (VirtualComInstallerAvailable)
			{
				return !VirtualComInstalled;
			}
			return false;
		}
	}

	public ObservableCollection<VirtualComPair> VirtualComPairs { get; } = new ObservableCollection<VirtualComPair>();

	public ObservableCollection<string> SuggestedComPorts { get; } = new ObservableCollection<string>();

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string TriggerWatchFolder
	{
		get
		{
			return _triggerWatchFolder;
		}
		[MemberNotNull("_triggerWatchFolder")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_triggerWatchFolder, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.TriggerWatchFolder);
				_triggerWatchFolder = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.TriggerWatchFolder);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public int MaxParallelJobs
	{
		get
		{
			return _maxParallelJobs;
		}
		set
		{
			if (!EqualityComparer<int>.Default.Equals(_maxParallelJobs, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.MaxParallelJobs);
				_maxParallelJobs = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.MaxParallelJobs);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string SmtpHost
	{
		get
		{
			return _smtpHost;
		}
		[MemberNotNull("_smtpHost")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_smtpHost, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.SmtpHost);
				_smtpHost = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.SmtpHost);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public int SmtpPort
	{
		get
		{
			return _smtpPort;
		}
		set
		{
			if (!EqualityComparer<int>.Default.Equals(_smtpPort, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.SmtpPort);
				_smtpPort = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.SmtpPort);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string SmtpUser
	{
		get
		{
			return _smtpUser;
		}
		[MemberNotNull("_smtpUser")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_smtpUser, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.SmtpUser);
				_smtpUser = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.SmtpUser);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string SmtpPassword
	{
		get
		{
			return _smtpPassword;
		}
		[MemberNotNull("_smtpPassword")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_smtpPassword, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.SmtpPassword);
				_smtpPassword = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.SmtpPassword);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public bool SmtpUseSsl
	{
		get
		{
			return _smtpUseSsl;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_smtpUseSsl, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.SmtpUseSsl);
				_smtpUseSsl = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.SmtpUseSsl);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string FromEmail
	{
		get
		{
			return _fromEmail;
		}
		[MemberNotNull("_fromEmail")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_fromEmail, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.FromEmail);
				_fromEmail = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.FromEmail);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string DefaultProjectsFolder
	{
		get
		{
			return _defaultProjectsFolder;
		}
		[MemberNotNull("_defaultProjectsFolder")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_defaultProjectsFolder, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.DefaultProjectsFolder);
				_defaultProjectsFolder = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.DefaultProjectsFolder);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string JobsFolder
	{
		get
		{
			return _jobsFolder;
		}
		[MemberNotNull("_jobsFolder")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_jobsFolder, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.JobsFolder);
				_jobsFolder = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.JobsFolder);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string Department
	{
		get
		{
			return _department;
		}
		[MemberNotNull("_department")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_department, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.Department);
				_department = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.Department);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public int ScheduleOverdueThresholdMinutes
	{
		get
		{
			return _scheduleOverdueThresholdMinutes;
		}
		set
		{
			if (!EqualityComparer<int>.Default.Equals(_scheduleOverdueThresholdMinutes, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ScheduleOverdueThresholdMinutes);
				_scheduleOverdueThresholdMinutes = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ScheduleOverdueThresholdMinutes);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public bool KeepAwakeEnabled
	{
		get
		{
			return _keepAwakeEnabled;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_keepAwakeEnabled, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.KeepAwakeEnabled);
				_keepAwakeEnabled = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.KeepAwakeEnabled);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public int KeepAwakeIntervalSeconds
	{
		get
		{
			return _keepAwakeIntervalSeconds;
		}
		set
		{
			if (!EqualityComparer<int>.Default.Equals(_keepAwakeIntervalSeconds, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.KeepAwakeIntervalSeconds);
				_keepAwakeIntervalSeconds = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.KeepAwakeIntervalSeconds);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public bool VirtualComEnabled
	{
		get
		{
			return _virtualComEnabled;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_virtualComEnabled, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.VirtualComEnabled);
				_virtualComEnabled = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.VirtualComEnabled);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsSaved
	{
		get
		{
			return _isSaved;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isSaved, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsSaved);
				_isSaved = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsSaved);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string ThemeType
	{
		get
		{
			return _themeType;
		}
		[MemberNotNull("_themeType")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_themeType, value))
			{
				OnPropertyChanging("ThemeType");
				_themeType = value;
				OnPropertyChanged("ThemeType");
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string PrimaryColor
	{
		get
		{
			return _primaryColor;
		}
		[MemberNotNull("_primaryColor")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_primaryColor, value))
			{
				OnPropertyChanging("PrimaryColor");
				_primaryColor = value;
				OnPropertyChanged("PrimaryColor");
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string SecondaryColor
	{
		get
		{
			return _secondaryColor;
		}
		[MemberNotNull("_secondaryColor")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_secondaryColor, value))
			{
				OnPropertyChanging("SecondaryColor");
				_secondaryColor = value;
				OnPropertyChanged("SecondaryColor");
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public bool ChatbotUseApi
	{
		get
		{
			return _chatbotUseApi;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_chatbotUseApi, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ChatbotUseApi);
				_chatbotUseApi = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ChatbotUseApi);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string ChatbotUrl
	{
		get
		{
			return _chatbotUrl;
		}
		[MemberNotNull("_chatbotUrl")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_chatbotUrl, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ChatbotUrl);
				_chatbotUrl = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ChatbotUrl);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string ChatbotMethod
	{
		get
		{
			return _chatbotMethod;
		}
		[MemberNotNull("_chatbotMethod")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_chatbotMethod, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ChatbotMethod);
				_chatbotMethod = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ChatbotMethod);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string ChatbotHeaders
	{
		get
		{
			return _chatbotHeaders;
		}
		[MemberNotNull("_chatbotHeaders")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_chatbotHeaders, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ChatbotHeaders);
				_chatbotHeaders = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ChatbotHeaders);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string ChatbotBody
	{
		get
		{
			return _chatbotBody;
		}
		[MemberNotNull("_chatbotBody")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_chatbotBody, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ChatbotBody);
				_chatbotBody = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ChatbotBody);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string ChatbotResponseJsonPath
	{
		get
		{
			return _chatbotResponseJsonPath;
		}
		[MemberNotNull("_chatbotResponseJsonPath")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_chatbotResponseJsonPath, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ChatbotResponseJsonPath);
				_chatbotResponseJsonPath = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ChatbotResponseJsonPath);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string ChatbotCurlInput
	{
		get
		{
			return _chatbotCurlInput;
		}
		[MemberNotNull("_chatbotCurlInput")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_chatbotCurlInput, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ChatbotCurlInput);
				_chatbotCurlInput = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ChatbotCurlInput);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string VirtualComStatus
	{
		get
		{
			return _virtualComStatus;
		}
		[MemberNotNull("_virtualComStatus")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_virtualComStatus, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.VirtualComStatus);
				_virtualComStatus = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.VirtualComStatus);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public bool VirtualComInstalled
	{
		get
		{
			return _virtualComInstalled;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_virtualComInstalled, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.VirtualComInstalled);
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.CanInstallVirtualCom);
				_virtualComInstalled = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.VirtualComInstalled);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.CanInstallVirtualCom);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public bool VirtualComInstallerAvailable
	{
		get
		{
			return _virtualComInstallerAvailable;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_virtualComInstallerAvailable, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.VirtualComInstallerAvailable);
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.CanInstallVirtualCom);
				_virtualComInstallerAvailable = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.VirtualComInstallerAvailable);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.CanInstallVirtualCom);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public bool VirtualComBusy
	{
		get
		{
			return _virtualComBusy;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_virtualComBusy, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.VirtualComBusy);
				_virtualComBusy = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.VirtualComBusy);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string NewComPortA
	{
		get
		{
			return _newComPortA;
		}
		[MemberNotNull("_newComPortA")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_newComPortA, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.NewComPortA);
				_newComPortA = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.NewComPortA);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string NewComPortB
	{
		get
		{
			return _newComPortB;
		}
		[MemberNotNull("_newComPortB")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_newComPortB, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.NewComPortB);
				_newComPortB = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.NewComPortB);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string ComFeature
	{
		get
		{
			return _comFeature;
		}
		[MemberNotNull("_comFeature")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_comFeature, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ComFeature);
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsPairComFeature);
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsParallelFeature);
				_comFeature = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ComFeature);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsPairComFeature);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsParallelFeature);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand SaveCommand => saveCommand ?? (saveCommand = new RelayCommand(Save));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand ParseChatbotCurlCommand => parseChatbotCurlCommand ?? (parseChatbotCurlCommand = new RelayCommand(ParseChatbotCurl));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand BrowseWatchFolderCommand => browseWatchFolderCommand ?? (browseWatchFolderCommand = new RelayCommand(BrowseWatchFolder));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand BrowseProjectsFolderCommand => browseProjectsFolderCommand ?? (browseProjectsFolderCommand = new RelayCommand(BrowseProjectsFolder));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand BrowseJobsFolderCommand => browseJobsFolderCommand ?? (browseJobsFolderCommand = new RelayCommand(BrowseJobsFolder));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand AddTriggerFolderCommand => addTriggerFolderCommand ?? (addTriggerFolderCommand = new RelayCommand(AddTriggerFolder));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand<string> RemoveTriggerFolderCommand => removeTriggerFolderCommand ?? (removeTriggerFolderCommand = new RelayCommand<string>(RemoveTriggerFolder));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand RefreshVirtualComPairsCommand => refreshVirtualComPairsCommand ?? (refreshVirtualComPairsCommand = new AsyncRelayCommand(RefreshVirtualComPairs));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand InstallVirtualComDriverCommand => installVirtualComDriverCommand ?? (installVirtualComDriverCommand = new AsyncRelayCommand(InstallVirtualComDriver));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand CreateVirtualComPairCommand => createVirtualComPairCommand ?? (createVirtualComPairCommand = new AsyncRelayCommand(CreateVirtualComPair));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand<VirtualComPair?> RemoveVirtualComPairCommand => removeVirtualComPairCommand ?? (removeVirtualComPairCommand = new AsyncRelayCommand<VirtualComPair>(RemoveVirtualComPair));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand OpenCom0ComDownloadCommand => openCom0ComDownloadCommand ?? (openCom0ComDownloadCommand = new RelayCommand(OpenCom0ComDownload));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand ApplyThemeCommand => applyThemeCommand ?? (applyThemeCommand = new RelayCommand(ApplyTheme));

	public SettingsViewModel(AppSettings settings, ITriggerService? triggerService = null)
	{
		_settings = settings;
		_triggerService = triggerService;
		_triggerWatchFolder = settings.TriggerWatchFolder;
		_maxParallelJobs = settings.MaxParallelJobs;
		_smtpHost = settings.Smtp.Host;
		_smtpPort = settings.Smtp.Port;
		_smtpUser = settings.Smtp.Username;
		_smtpPassword = settings.Smtp.Password;
		_smtpUseSsl = settings.Smtp.UseSsl;
		_fromEmail = settings.Smtp.FromAddress;
		_defaultProjectsFolder = settings.DefaultProjectsFolder;
		_jobsFolder = (string.IsNullOrEmpty(settings.JobsFolder) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "AutoMake", "Jobs") : settings.JobsFolder);
		_department = (string.IsNullOrEmpty(settings.Department) ? "Sales" : settings.Department);
		_scheduleOverdueThresholdMinutes = ((settings.ScheduleOverdueThresholdMinutes >= 0) ? settings.ScheduleOverdueThresholdMinutes : 5);
		_keepAwakeEnabled = settings.KeepAwakeEnabled;
		_keepAwakeIntervalSeconds = ((settings.KeepAwakeIntervalSeconds > 0) ? settings.KeepAwakeIntervalSeconds : 60);
		_virtualComEnabled = settings.VirtualComEnabled;
		_chatbotUseApi = settings.ChatbotUseApi;
		_chatbotUrl = settings.ChatbotUrl;
		_chatbotMethod = (string.IsNullOrEmpty(settings.ChatbotMethod) ? "POST" : settings.ChatbotMethod);
		_chatbotHeaders = settings.ChatbotHeaders;
		_chatbotBody = settings.ChatbotBody;
		_chatbotResponseJsonPath = settings.ChatbotResponseJsonPath;
		_updateSource = settings.UpdateSource;
		_updateFolder = settings.UpdateFolder;
		_updateRepository = settings.UpdateRepository;
		foreach (string additionalTriggerFolder in settings.AdditionalTriggerFolders)
		{
			AdditionalTriggerFolders.Add(additionalTriggerFolder);
		}
		// Initialize theme settings
		_themeType = settings.ThemeType;
		_primaryColor = string.Equals(settings.PrimaryColor, "Teal", StringComparison.OrdinalIgnoreCase)
			? "Blue"
			: settings.PrimaryColor ?? "Blue";
		_secondaryColor = string.Equals(settings.SecondaryColor, "Cyan", StringComparison.OrdinalIgnoreCase)
			? "LightBlue"
			: settings.SecondaryColor ?? "LightBlue";
	}
	public void Save()
	{
		_settings.TriggerWatchFolder = TriggerWatchFolder;
		_settings.MaxParallelJobs = MaxParallelJobs;
		_settings.DefaultProjectsFolder = DefaultProjectsFolder;
		_settings.JobsFolder = JobsFolder;
		_settings.Department = Department;
		_settings.ScheduleOverdueThresholdMinutes = ScheduleOverdueThresholdMinutes;
		_settings.KeepAwakeEnabled = KeepAwakeEnabled;
		_settings.KeepAwakeIntervalSeconds = KeepAwakeIntervalSeconds;
		_settings.VirtualComEnabled = VirtualComEnabled;
		_settings.AdditionalTriggerFolders = AdditionalTriggerFolders.ToList();
		_settings.ThemeType = ThemeType;
		_settings.PrimaryColor = PrimaryColor;
		_settings.SecondaryColor = SecondaryColor;
		_settings.UpdateSource = UpdateSource;
		_settings.UpdateFolder = UpdateFolder;
		_settings.UpdateRepository = UpdateRepository;
		_settings.Smtp = new SmtpSettings
		{
			Host = SmtpHost,
			Port = SmtpPort,
			Username = SmtpUser,
			Password = SmtpPassword,
			UseSsl = SmtpUseSsl,
			FromAddress = FromEmail
		};
		string directoryName = Path.GetDirectoryName(SettingsFile);
		if (!string.IsNullOrEmpty(directoryName))
		{
			Directory.CreateDirectory(directoryName);
		}
		File.WriteAllText(SettingsFile, JsonSerializer.Serialize(_settings, new JsonSerializerOptions
		{
			WriteIndented = true
		}));
		IsSaved = true;
		if (_triggerService is TriggerService triggerService)
		{
			triggerService.Configure(_settings.TriggerWatchFolder, GetEffectiveJobsFolder(), _settings.AdditionalTriggerFolders);
		}
		else if (_triggerService != null)
		{
			_triggerService.WatchFolder = _settings.TriggerWatchFolder;
		}
		Task.Delay(2500).ContinueWith(delegate
		{
			System.Windows.Application.Current?.Dispatcher.BeginInvoke((Func<bool>)(() => IsSaved = false));
		});
	}
	public void ParseChatbotCurl()
	{
		string chatbotCurlInput = ChatbotCurlInput;
		if (!string.IsNullOrWhiteSpace(chatbotCurlInput))
		{
			var (text, text2, text3, text4) = CurlParser.Parse(chatbotCurlInput);
			if (!string.IsNullOrEmpty(text))
			{
				ChatbotUrl = text;
			}
			if (!string.IsNullOrEmpty(text2))
			{
				ChatbotMethod = text2;
			}
			if (!string.IsNullOrEmpty(text3))
			{
				ChatbotHeaders = text3;
			}
			if (!string.IsNullOrEmpty(text4))
			{
				ChatbotBody = text4;
			}
			ChatbotCurlInput = "";
		}
	}
	public void BrowseWatchFolder()
	{
		OpenFolderDialog folderDialog = new OpenFolderDialog();
		if (folderDialog.ShowDialog() == true)
		{
			TriggerWatchFolder = folderDialog.FolderName;
		}
	}
	public void BrowseProjectsFolder()
	{
		OpenFolderDialog folderDialog = new OpenFolderDialog();
		if (folderDialog.ShowDialog() == true)
		{
			DefaultProjectsFolder = folderDialog.FolderName;
		}
	}
	public void BrowseJobsFolder()
	{
		OpenFolderDialog folderDialog = new OpenFolderDialog();
		if (folderDialog.ShowDialog() == true)
		{
			JobsFolder = folderDialog.FolderName;
		}
	}
	public void AddTriggerFolder()
	{
		OpenFolderDialog folderDialog = new OpenFolderDialog
		{
			Title = "Chọn thư mục trigger bổ sung"
		};
		if (folderDialog.ShowDialog() == true && !AdditionalTriggerFolders.Contains(folderDialog.FolderName))
		{
			AdditionalTriggerFolders.Add(folderDialog.FolderName);
		}
	}
	public void RemoveTriggerFolder(string folder)
	{
		AdditionalTriggerFolders.Remove(folder);
	}

	public Task RefreshVirtualComAsync()
	{
		VirtualComInstallerAvailable = _com0com.HasEmbeddedInstaller;
		VirtualComInstalled = _com0com.IsDriverInstalled();
		if (!VirtualComInstalled)
		{
			VirtualComStatus = (VirtualComInstallerAvailable ? "com0com driver is not installed. Click 'Install driver' to enable virtual COM ports." : "com0com installer not found in Assets/com0com/. Put com0com-*-signed.zip there and reopen.");
			VirtualComPairs.Clear();
			return Task.CompletedTask;
		}
		VirtualComStatus = "com0com driver is installed. Click Refresh to load current pairs.";
		RebuildSuggestedPorts();
		return Task.CompletedTask;
	}

	private void SetPairs(IReadOnlyList<VirtualComPair> pairs)
	{
		VirtualComPairs.Clear();
		foreach (VirtualComPair pair in pairs)
		{
			VirtualComPairs.Add(pair);
		}
		RebuildSuggestedPorts();
	}
	public async Task RefreshVirtualComPairs()
	{
		VirtualComBusy = true;
		VirtualComStatus = "Loading pairs (admin required)…";
		IReadOnlyList<VirtualComPair> readOnlyList = await _com0com.ListPairsAsync();
		SetPairs(readOnlyList);
		VirtualComBusy = false;
		VirtualComStatus = $"{readOnlyList.Count} pair(s) found.";
	}

	private void RebuildSuggestedPorts()
	{
		HashSet<string> used = new HashSet<string>(SerialPortExecutor.GetAvailablePorts(), StringComparer.OrdinalIgnoreCase);
		foreach (VirtualComPair virtualComPair in VirtualComPairs)
		{
			used.Add(virtualComPair.PortA);
			used.Add(virtualComPair.PortB);
		}
		List<string> list = (from n in Enumerable.Range(10, 51)
			select $"COM{n}" into name
			where !used.Contains(name)
			select name).ToList();
		SuggestedComPorts.Clear();
		foreach (string item in list)
		{
			SuggestedComPorts.Add(item);
		}
		if (list.Count >= 2 && (used.Contains(NewComPortA) || string.IsNullOrWhiteSpace(NewComPortA)))
		{
			NewComPortA = list[0];
			NewComPortB = list[1];
		}
	}
	public async Task InstallVirtualComDriver()
	{
		VirtualComBusy = true;
		VirtualComStatus = "Installing com0com driver (admin permission required)…";
		(bool, string) obj = await _com0com.InstallDriverAsync();
		bool item = obj.Item1;
		string item2 = obj.Item2;
		VirtualComBusy = false;
		VirtualComStatus = (item ? "com0com driver installed." : ("Install failed: " + item2));
		await RefreshVirtualComAsync();
	}
	public async Task CreateVirtualComPair()
	{
		string a = (NewComPortA ?? "").Trim().ToUpperInvariant();
		string b = (NewComPortB ?? "").Trim().ToUpperInvariant();
		if (a.Length == 0 || b.Length == 0 || a == b)
		{
			VirtualComStatus = "Enter two different port names (e.g. COM20, COM21).";
			return;
		}
		VirtualComBusy = true;
		VirtualComStatus = $"Creating pair {a} ↔ {b}…";
		var (flag, text, pairs) = await _com0com.CreatePairAsync(a, b);
		SetPairs(pairs);
		VirtualComBusy = false;
		VirtualComStatus = (flag ? $"Pair {a} ↔ {b} created." : ("Create failed: " + text));
	}
	public async Task RemoveVirtualComPair(VirtualComPair? pair)
	{
		if ((object)pair != null)
		{
			VirtualComBusy = true;
			VirtualComStatus = $"Removing pair {pair.PortA} ↔ {pair.PortB}…";
			var (flag, text, pairs) = await _com0com.RemovePairAsync(pair.Number);
			SetPairs(pairs);
			VirtualComBusy = false;
			VirtualComStatus = (flag ? "Pair removed." : ("Remove failed: " + text));
		}
	}
	public static void OpenCom0ComDownload()
	{
		try
		{
			Process.Start(new ProcessStartInfo("https://sourceforge.net/projects/com0com/files/com0com/")
			{
				UseShellExecute = true
			});
		}
		catch
		{
		}
	}

	public string GetEffectiveJobsFolder()
	{
		if (!string.IsNullOrEmpty(JobsFolder))
		{
			return JobsFolder;
		}
		return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "AutoMake", "Jobs");
	}

	public static AppSettings LoadOrDefault()
	{
		try
		{
			if (File.Exists(SettingsFile))
			{
				return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(SettingsFile)) ?? new AppSettings();
			}
		}
		catch
		{
		}
		return new AppSettings
		{
			TriggerWatchFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "AutoMake", "Triggers"),
			DefaultProjectsFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "AutoMake", "Projects"),
			MaxParallelJobs = 3
		};
	}

	private void ApplyTheme()
	{
		try
		{
			var themeEnum = ThemeType switch
			{
				"Dark" => Services.ThemeService.ThemeType.Dark,
				_ => Services.ThemeService.ThemeType.Light
			};
			Services.ThemeService.Current.ApplyTheme(themeEnum, _primaryColor, _secondaryColor);
		}
		catch (Exception ex)
		{
			Debug.WriteLine($"Error applying theme: {ex.Message}");
		}
	}
}
