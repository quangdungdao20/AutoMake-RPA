using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel.__Internals;
using CommunityToolkit.Mvvm.Input;
using AutoMake.Abstractions.Enums;
using AutoMake.App.Services;

namespace AutoMake.App.ViewModels;

public class AssistantViewModel : ObservableObject
{
	private readonly OfflineAssistantService _assistant;

	private readonly WorkflowEditorViewModel _editor;

	private readonly SettingsViewModel _settingsVm;

	private StepType? _conversationAction;
	private string _inputText = "";
	private AssistantWorkflowProposal? _proposal;
	private bool _isSending;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private AsyncRelayCommand? sendCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? createJobCommand;

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	private RelayCommand? clearChatCommand;

	public ObservableCollection<AssistantChatMessage> Messages { get; } = new ObservableCollection<AssistantChatMessage>();

	public bool HasProposal => (object)Proposal != null;

	public string StatusText
	{
		get
		{
			if (!_settingsVm.ChatbotUseApi || string.IsNullOrWhiteSpace(_settingsVm.ChatbotUrl))
			{
				return "Offline";
			}
			return "Online";
		}
	}

	public Brush StatusColor
	{
		get
		{
			if (!StatusText.Contains("Online"))
			{
				return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#9E9E9E"));
			}
			return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#4CAF50"));
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string InputText
	{
		get
		{
			return _inputText;
		}
		[MemberNotNull("_inputText")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_inputText, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.InputText);
				_inputText = value;
				OnInputTextChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.InputText);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public AssistantWorkflowProposal? Proposal
	{
		get
		{
			return _proposal;
		}
		set
		{
			if (!EqualityComparer<AssistantWorkflowProposal>.Default.Equals(_proposal, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.Proposal);
				_proposal = value;
				OnProposalChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.Proposal);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsSending
	{
		get
		{
			return _isSending;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isSending, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsSending);
				_isSending = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsSending);
				SendCommand.NotifyCanExecuteChanged();
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IAsyncRelayCommand SendCommand => sendCommand ?? (sendCommand = new AsyncRelayCommand(SendAsync, CanSend));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand CreateJobCommand => createJobCommand ?? (createJobCommand = new RelayCommand(CreateJob, CanCreateJob));

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.RelayCommandGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public IRelayCommand ClearChatCommand => clearChatCommand ?? (clearChatCommand = new RelayCommand(ClearChat));

	public event Action? NavigationToEditorRequested;

	public AssistantViewModel(OfflineAssistantService assistant, WorkflowEditorViewModel editor, SettingsViewModel settingsVm)
	{
		_assistant = assistant;
		_editor = editor;
		_settingsVm = settingsVm;
		_settingsVm.PropertyChanged += delegate(object? s, PropertyChangedEventArgs e)
		{
			if (e.PropertyName == "ChatbotUseApi" || e.PropertyName == "ChatbotUrl")
			{
				OnPropertyChanged("StatusText");
				OnPropertyChanged("StatusColor");
			}
		};
		Messages.Add(new AssistantChatMessage
		{
			Text = "Drag & drop the action to chatbot to ask anythings",
			IsUser = false
		});
	}

	private bool CanSend()
	{
		if (!string.IsNullOrWhiteSpace(InputText))
		{
			return !IsSending;
		}
		return false;
	}
	private async Task SendAsync()
	{
		string text = InputText.Trim();
		Messages.Add(new AssistantChatMessage
		{
			Text = text,
			IsUser = true
		});
		InputText = "";
		IsSending = true;
		AssistantChatMessage thinkingMsg = new AssistantChatMessage
		{
			Text = "Thinking...",
			IsUser = false
		};
		Messages.Add(thinkingMsg);
		Stopwatch stopwatch = Stopwatch.StartNew();
		try
		{
			if (_settingsVm.ChatbotUseApi)
			{
				AssistantChatMessage responseMsg = new AssistantChatMessage
				{
					Text = "",
					IsUser = false
				};
				bool firstChunk = true;
				string apiFullResponse = "";
				int currentTypedLength = 0;
				bool typingActive = true;
				Task typingTask = Task.Run(async delegate
				{
					StringBuilder typedSB = new StringBuilder();
					while (typingActive || currentTypedLength < apiFullResponse.Length)
					{
						if (currentTypedLength < apiFullResponse.Length)
						{
							string text6 = apiFullResponse.Substring(currentTypedLength);
							int num = text6.IndexOf(' ');
							int num2 = ((num < 0) ? text6.Length : (num + 1));
							if (num2 > 0)
							{
								string value = text6.Substring(0, num2);
								currentTypedLength += num2;
								typedSB.Append(value);
								string textToSet = typedSB.ToString();
								await Application.Current.Dispatcher.InvokeAsync(delegate
								{
									responseMsg.Text = textToSet;
								}, DispatcherPriority.Background);
								await Task.Delay(50);
							}
						}
						else
						{
							await Task.Delay(50);
						}
					}
				});
				try
				{
					await foreach (string item in _assistant.RespondStreamAsync(text))
					{
						if (firstChunk)
						{
							Messages.Remove(thinkingMsg);
							Messages.Add(responseMsg);
							firstChunk = false;
						}
						apiFullResponse = item;
					}
				}
				finally
				{
					typingActive = false;
				}
				await typingTask;
				stopwatch.Stop();
				double totalSeconds = stopwatch.Elapsed.TotalSeconds;
				if (firstChunk)
				{
					Messages.Remove(thinkingMsg);
					responseMsg.Text = "Không nhận được phản hồi từ API.";
					Messages.Add(responseMsg);
					return;
				}
				string text2 = apiFullResponse;
				AssistantWorkflowProposal assistantWorkflowProposal = null;
				try
				{
					Match match = Regex.Match(text2, "```json\\s*([\\s\\S]*?)\\s*```");
					string text3 = (match.Success ? match.Groups[1].Value : text2);
					if (text3.Trim().StartsWith("{") && text3.Trim().EndsWith("}"))
					{
						assistantWorkflowProposal = JsonSerializer.Deserialize<AssistantWorkflowProposal>(text3, new JsonSerializerOptions
						{
							PropertyNameCaseInsensitive = true
						});
						if (assistantWorkflowProposal != null && match.Success)
						{
							text2 = text2.Replace(match.Value, "").Trim();
						}
					}
				}
				catch
				{
				}
				string text4 = $"\n\n⏱\ufe0f Respond within {totalSeconds:F1} seconds";
				responseMsg.Text = text2 + text4;
				Proposal = assistantWorkflowProposal;
				return;
			}
			OfflineAssistantReply reply = _assistant.RespondOffline(text, _conversationAction);
			stopwatch.Stop();
			double totalSeconds2 = stopwatch.Elapsed.TotalSeconds;
			Messages.Remove(thinkingMsg);
			AssistantChatMessage responseMsg2 = new AssistantChatMessage
			{
				Text = "",
				IsUser = false
			};
			Messages.Add(responseMsg2);
			string text5 = reply.Message + $"\n\n⏱\ufe0f Respond within {totalSeconds2:F1} seconds";
			string[] words = text5.Split(' ');
			await Task.Run(async delegate
			{
				StringBuilder currentText = new StringBuilder();
				for (int i = 0; i < words.Length; i++)
				{
					currentText.Append((i == words.Length - 1) ? words[i] : (words[i] + " "));
					string textToSet = currentText.ToString();
					await Application.Current.Dispatcher.InvokeAsync(delegate
					{
						responseMsg2.Text = textToSet;
					}, DispatcherPriority.Background);
					await Task.Delay(50);
				}
			});
			Proposal = reply.Proposal;
			if (reply.ContextAction.HasValue)
			{
				_conversationAction = reply.ContextAction;
			}
		}
		catch (Exception ex)
		{
			stopwatch.Stop();
			if (Messages.Contains(thinkingMsg))
			{
				Messages.Remove(thinkingMsg);
			}
			Messages.Add(new AssistantChatMessage
			{
				Text = "Lỗi: " + ex.Message,
				IsUser = false
			});
		}
		finally
		{
			IsSending = false;
		}
	}

	private bool CanCreateJob()
	{
		return (object)Proposal != null;
	}
	private void CreateJob()
	{
		if ((object)Proposal != null && (_editor.Nodes.Count <= 0 || MessageBox.Show("Tạo Job mới sẽ thay workflow hiện tại. Bạn có muốn tiếp tục?", "Xác nhận tạo Job", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes))
		{
			string name = Proposal.Name;
			_editor.CreateWorkflowFromAssistant(Proposal);
			Proposal = null;
			Messages.Add(new AssistantChatMessage
			{
				Text = "Đã tạo Job “" + name + "”. Hãy kiểm tra và điền các giá trị mẫu như URL, đường dẫn ứng dụng hoặc selector trước khi chạy.",
				IsUser = false
			});
			this.NavigationToEditorRequested?.Invoke();
		}
	}
	private void ClearChat()
	{
		Messages.Clear();
		Proposal = null;
		_conversationAction = null;
		Messages.Add(new AssistantChatMessage
		{
			Text = "Drag & drop the action to chatbot to ask anythings",
			IsUser = false
		});
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	private void OnInputTextChanged(string value)
	{
		SendCommand.NotifyCanExecuteChanged();
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	private void OnProposalChanged(AssistantWorkflowProposal? value)
	{
		OnPropertyChanged("HasProposal");
		CreateJobCommand.NotifyCanExecuteChanged();
	}
}
