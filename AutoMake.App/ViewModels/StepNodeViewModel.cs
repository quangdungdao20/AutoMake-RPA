using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel.__Internals;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Models;
using AutoMake.Automation.Detection;
using AutoMake.Core.Engine;

namespace AutoMake.App.ViewModels;

public class StepNodeViewModel : ObservableObject
{
	private string _id = Guid.NewGuid().ToString();
	private string _name = "New Step";
	private StepType _stepType;
	private bool _isEnabled = true;
	private bool _isSelected;
	private bool _isCurrent;
	private bool _hasBreakpoint;
	private bool _isExecuting;
	private bool _isRenaming;
	private bool _hasError;
	private string? _errorMessage;
	private Point _location;
	private Point _inputAnchor;
	private Point _outputAnchor;
	private Dictionary<string, object?> _parameters = new Dictionary<string, object>();
	private List<StepNodeViewModel> _thenSteps = new List<StepNodeViewModel>();
	private List<StepNodeViewModel> _elseSteps = new List<StepNodeViewModel>();
	private List<StepNodeViewModel> _loopSteps = new List<StepNodeViewModel>();

	public string CardToolTip
	{
		get
		{
			if (StepType == StepType.ReadScreenText)
			{
				StringBuilder stringBuilder = new StringBuilder();
				StringBuilder stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder3 = stringBuilder2;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(13, 1, stringBuilder2);
				handler.AppendLiteral("\ud83d\udcca ");
				handler.AppendFormatted(DisplayName);
				handler.AppendLiteral(" (GetData)");
				stringBuilder3.AppendLine(ref handler);
				stringBuilder.AppendLine(new string('─', 35));
				string text = MultiDataItem.CleanPrefix(Name);
				List<string> list = new List<string>
				{
					text + "_Text1",
					text + "_Table1",
					text + "_Data1",
					text + "_Image1"
				};
				if (string.Equals(text, "GetData", StringComparison.OrdinalIgnoreCase))
				{
					list.Add("GetData_Text");
					list.Add("GetData_Table");
				}
				bool flag = false;
				foreach (string item in list)
				{
					object value;
					string text2 = ((!Parameters.TryGetValue("_lastValue_" + item, out value) || string.IsNullOrWhiteSpace(value?.ToString())) ? VariableService.GetLastRunVariable(item)?.ToString() : value?.ToString());
					if (!string.IsNullOrWhiteSpace(text2))
					{
						flag = true;
						string text3 = text2.Trim();
						string[] array = text3.Split(new char[2] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
						string value2 = ((array.Length > 1) ? $"Bảng {array.Length} dòng: {array[0]}" : ((text3.Length > 60) ? (text3.Substring(0, 60) + "...") : text3));
						stringBuilder2 = stringBuilder;
						StringBuilder stringBuilder4 = stringBuilder2;
						handler = new StringBuilder.AppendInterpolatedStringHandler(8, 2, stringBuilder2);
						handler.AppendLiteral("• {{");
						handler.AppendFormatted(item);
						handler.AppendLiteral("}}: ");
						handler.AppendFormatted(value2);
						stringBuilder4.AppendLine(ref handler);
					}
				}
				if (!flag)
				{
					stringBuilder.AppendLine("Chưa có giá trị lưu gần nhất.");
					stringBuilder.AppendLine("(Chạy workflow để tự động cập nhật giá trị biến)");
				}
				else
				{
					stringBuilder.AppendLine(new string('─', 35));
					stringBuilder.AppendLine("\ud83d\udca1 Mở Properties panel để xem toàn bộ nội dung");
				}
				return stringBuilder.ToString().TrimEnd();
			}
			return DisplayName;
		}
	}

	public string? Summary
	{
		get
		{
			string text;
			switch (StepType)
			{
			case StepType.Click:
			case StepType.DoubleClick:
			case StepType.RightClick:
			case StepType.MouseMove:
			case StepType.ClickContinues:
				text = "x=" + v("x") + ", y=" + v("y");
				break;
			case StepType.DragDrop:
				text = $"({v("sourceX")},{v("sourceY")}) -> ({v("destinationX")},{v("destinationY")})";
				break;
			case StepType.TypeText:
				text = trunc(FormatTypeTextSummary(v("text")), 40);
				break;
			case StepType.KeyPress:
				text = v("key") ?? "";
				break;
			case StepType.HotKey:
				text = FormatHotKeyLabel(v("modifiers"), v("key"));
				break;
			case StepType.Delay:
				text = v("milliseconds") + " ms";
				break;
			case StepType.OpenApp:
				text = ((!string.IsNullOrWhiteSpace(v("outputPidVariable"))) ? (trunc(v("path"), 30) + " (-> " + v("outputPidVariable") + ")") : trunc(v("path"), 40));
				break;
			case StepType.CloseApp:
				text = ((!string.IsNullOrWhiteSpace(v("WindowTitle"))) ? ("Window: " + v("WindowTitle")) : ((!string.IsNullOrWhiteSpace(v("ProcessId"))) ? ("PID: " + v("ProcessId")) : ((!string.IsNullOrWhiteSpace(v("pid"))) ? ("PID: " + v("pid")) : trunc(v("ProcessName"), 30))));
				break;
			case StepType.FocusWindow:
			case StepType.CloseWindow:
			case StepType.MinimizeWindow:
			case StepType.MaximizeWindow:
				text = trunc(v("windowTitle"), 40);
				break;
			case StepType.SetVariable:
				text = v("variableName") + " = " + trunc(v("value"), 28);
				break;
			case StepType.GetVariable:
				text = v("variableName") + " -> " + v("outputVariable");
				break;
			case StepType.GetUiValue:
				text = trunc(v("elementName"), 24) + " -> " + v("outputVariable");
				break;
			case StepType.SetUiValue:
				text = trunc(v("elementName"), 20) + " = " + trunc(v("value"), 18);
				break;
			case StepType.SelectUiOption:
				text = trunc(v("elementName"), 20) + " -> " + trunc(v("option"), 18);
				break;
			case StepType.SetUiChecked:
				text = trunc(v("elementName"), 24) + " = " + v("state");
				break;
			case StepType.WaitForUiElementDisappear:
				text = trunc(v("elementName"), 36);
				break;
			case StepType.Log:
				text = trunc(v("message"), 40);
				break;
			case StepType.Comment:
				text = trunc(v("text"), 45);
				break;
			case StepType.If:
				text = trunc(v("condition"), 40);
				break;
			case StepType.Switch:
				text = trunc(v("expression"), 40);
				break;
			case StepType.Case:
				text = "Case " + trunc(v("caseValue"), 30);
				break;
			case StepType.Default:
				text = "Default";
				break;
			case StepType.EndSwitch:
				text = "";
				break;
			case StepType.Loop:
				text = ((v("loopType") == "Count") ? ("x " + v("count")) : trunc(v("condition"), 35));
				break;
			case StepType.MonitorUntil:
				text = trunc(v("condition"), 40);
				break;
			case StepType.TryCatchFinally:
				text = v("tryJob") + " -> " + v("catchJob");
				break;
			case StepType.WaitUntil:
			{
				string text6 = (string.IsNullOrWhiteSpace(v("condition")) ? "Wait image" : trunc(v("condition"), 30));
				string text5 = v("imageFoundAction");
				bool flag2 = ((text5 == "Jump" || text5 == "Jump Step") ? true : false);
				string text3 = (flag2 ? (" [Found→#" + v("jumpToStepOnFound") + "]") : ((v("imageFoundAction") == "End") ? " [Found→End]" : ""));
				string text4 = v("imageNotFoundAction");
				bool flag = ((text4 == "Jump" || text4 == "Jump Step") ? true : false);
				text = text6 + text3 + (flag ? (" [Timeout→#" + v("jumpToStep") + "]") : ((v("imageNotFoundAction") == "End") ? " [Timeout→End]" : ""));
				break;
			}
			case StepType.NavigateTo:
				text = trunc(v("url"), 45);
				break;
			case StepType.WebClick:
			case StepType.WebDoubleClick:
			case StepType.WebRightClick:
			case StepType.WebWaitForElement:
				text = trunc(v("selector"), 40);
				break;
			case StepType.WebType:
				text = trunc(v("selector"), 22) + " <- " + trunc(v("text"), 18);
				break;
			case StepType.WebGetText:
				text = trunc(v("selector"), 26) + " -> " + v("variableName");
				break;
			case StepType.WebGetAttribute:
				text = trunc(v("selector"), 20) + "." + v("attribute");
				break;
			case StepType.WebRunScript:
				text = trunc(v("script"), 40);
				break;
			case StepType.WebSwitchFrame:
				text = trunc(v("selector"), 40);
				break;
			case StepType.WebSwitchTab:
				text = "Tab #" + v("index");
				break;
			case StepType.WebDismissPopup:
				text = "Auto dialog/tab/overlay";
				break;
			case StepType.WebTakeScreenshot:
				text = trunc(v("path"), 40);
				break;
			case StepType.ReadFile:
				text = trunc(v("path"), 40);
				break;
			case StepType.WriteFile:
			case StepType.AppendFile:
				text = trunc(v("path"), 40);
				break;
			case StepType.WriteExcel:
				text = trunc(v("filePath"), 40);
				break;
			case StepType.AppendExcelRow:
				text = trunc(v("filePath"), 40);
				break;
			case StepType.ExecuteMacro:
				text = ((!string.IsNullOrWhiteSpace(v("filePath"))) ? (trunc(Path.GetFileName(v("filePath")), 20) + "!" + v("macroName")) : (string.IsNullOrWhiteSpace(v("macroName")) ? "Execute Excel Macro" : ("Macro: " + v("macroName"))));
				break;
			case StepType.SetData:
				text = v("outputMode") + ": " + v("variableName");
				break;
			case StepType.ReadCsv:
			case StepType.WriteCsv:
				text = trunc(v("filePath"), 40);
				break;
			case StepType.DatabaseQuery:
				text = "[" + v("provider") + "] " + trunc(v("sqlCommand")?.Split('\n').FirstOrDefault(), 34);
				break;
			case StepType.SerialPort:
				text = ((v("mode") == "Listen") ? (v("portName") + " wait data -> " + (string.IsNullOrEmpty(v("outputVariable")) ? "serialData" : v("outputVariable"))) : ((v("source") == "TableRows") ? (v("portName") + " <- " + (string.IsNullOrEmpty(v("sendColumn")) ? "all rows" : v("sendColumn"))) : $"{v("portName")} @ {v("baudRate")} -> {v("outputVariable")}"));
				break;
			case StepType.TcpCommunication:
				text = ((v("operation") == "Connect") ? ("Connect " + v("host") + ":" + v("port")) : ("[" + v("operation") + "] " + v("connectionName")));
				break;
			case StepType.PlcPanasonic:
			{
				string? text2 = v("operation");
				text = ((text2 != null && text2.StartsWith("Write")) ? $"[{v("operation")}] {v("device")} <- {trunc(v("value"), 18)}" : $"[{v("operation")}] {v("device")} -> {v("outputVariable")}");
				break;
			}
			case StepType.Math:
				text = trunc(v("expression"), 30) + " -> " + v("outputVariable");
				break;
			case StepType.Text:
				text = "[" + v("operation") + "] -> " + v("outputVariable");
				break;
			case StepType.DateTime:
			{
				string text4;
				switch (v("operation"))
				{
				case "WaitUntil":
					text4 = "wait until " + v("targetTime");
					break;
				case "Diff":
					text4 = "duration -> " + v("outputVariable");
					break;
				case "StopwatchStart":
				case "StopwatchStop":
					text4 = "[" + v("operation") + "] " + v("timerName");
					break;
				default:
					text4 = "[" + v("operation") + "] -> " + v("outputVariable");
					break;
				}
				text = text4;
				break;
			}
			case StepType.DeleteFile:
				text = trunc(v("path"), 40);
				break;
			case StepType.CopyFile:
			case StepType.MoveFile:
				text = trunc(v("source"), 30);
				break;
			case StepType.CreateFolder:
			case StepType.DeleteFolder:
				text = trunc(v("path"), 40);
				break;
			case StepType.ListFiles:
				text = trunc(v("path"), 30);
				break;
			case StepType.FileExists:
			case StepType.FolderExists:
				text = trunc(v("path"), 35);
				break;
			case StepType.SetClipboard:
				text = trunc(v("text"), 40);
				break;
			case StepType.GetClipboard:
				text = "-> " + v("variableName");
				break;
			case StepType.Screenshot:
				text = trunc(v("savePath"), 40);
				break;
			case StepType.RecordScreen:
				text = $"[{v("captureMode")}, {v("stopMode")}] {trunc(v("saveFolder"), 24)}";
				break;
			case StepType.RunCommand:
				text = "[" + v("shell") + "] " + trunc(v("command"), 32);
				break;
			case StepType.RunScript:
				text = trunc(v("script")?.Split('\n').FirstOrDefault(), 40);
				break;
			case StepType.CallJob:
				text = v("jobName") ?? "";
				break;
			case StepType.HttpRequest:
				text = trunc(v("url"), 40);
				break;
			case StepType.ParseApiResponse:
				text = "[" + v("parseMode") + "] -> " + v("outputVariable");
				break;
			case StepType.SendEmail:
				text = "To: " + trunc(v("to")?.Replace("\r\n", " ").Replace("\n", " "), 28);
				break;
			case StepType.ShowPopup:
				text = trunc(v("message"), 40);
				break;
			case StepType.ScrollingPopup:
				text = "[" + v("direction") + "] " + trunc(v("message"), 28);
				break;
			case StepType.PasteToWindow:
				text = trunc(v("text"), 40);
				break;
			case StepType.GetTriggerVariable:
				text = ((!string.IsNullOrEmpty(v("windowTitle"))) ? ("Paste -> " + trunc(v("windowTitle"), 25)) : ((v("autoPaste") == "false") ? ("-> " + v("outputVariable")) : "Paste -> Active Window"));
				break;
			case StepType.ReadScreenText:
				text = ((v("captureMode") == "MultiData") ? ("[MultiData] " + (v("multiItemCount") ?? "0") + " items -> " + v("outputVariable")) : $"[{(string.IsNullOrWhiteSpace(v("captureMethod")) ? "OCR" : v("captureMethod"))}] {v("resultType")} -> {v("outputVariable")}");
				break;
			case StepType.ReadBarcode:
				text = "-> " + v("outputVariable");
				break;
			case StepType.OpenEdge:
				text = (string.IsNullOrWhiteSpace(v("url")) ? "New Tab" : trunc(v("url"), 40));
				break;
			case StepType.MinimizeEdge:
				text = "Minimize all Edge windows";
				break;
			case StepType.OpenBrowser:
				text = "[" + v("browserType") + "] " + trunc(v("url"), 28);
				break;
			case StepType.StartNetworkCapture:
				text = trunc(v("path"), 32);
				break;
			case StepType.StopNetworkCapture:
				text = "Save captured requests";
				break;
			case StepType.ReadNetworkCapture:
				text = trunc(v("path"), 32);
				break;
			case StepType.MouseScroll:
				text = "x=" + v("x") + ", y=" + v("y");
				break;
			case StepType.WaitForImage:
			{
				string text3 = v("timeout") ?? "5000";
				string text4 = v("imageFoundAction");
				bool flag = ((text4 == "Jump" || text4 == "Jump Step") ? true : false);
				string text5 = (flag ? (" [Found→#" + v("jumpToStepOnFound") + "]") : ((v("imageFoundAction") == "End") ? " [Found→End]" : ""));
				string text6 = v("imageNotFoundAction");
				bool flag2 = ((text6 == "Jump" || text6 == "Jump Step") ? true : false);
				text = "Wait up to " + text3 + "ms" + text5 + (flag2 ? (" [NotFound→#" + v("jumpToStep") + "]") : ((v("imageNotFoundAction") == "End") ? " [NotFound→End]" : ""));
				break;
			}
			case StepType.ShutdownPC:
				text = (v("action") ?? "Shutdown") + " (in " + (v("delaySeconds") ?? "30") + "s)";
				break;
			default:
				text = null;
				break;
			}
			string text7 = text;
			if (!string.IsNullOrWhiteSpace(text7))
			{
				return text7;
			}
			return null;
			static string trunc(string? s, int n)
			{
				if (s != null)
				{
					if (s.Length <= n)
					{
						return s;
					}
					return s.Substring(0, n) + "...";
				}
				return "";
			}
			string? v(string k)
			{
				if (!Parameters.TryGetValue(k, out object value))
				{
					return null;
				}
				return value?.ToString();
			}
		}
	}

	public string DisplayName
	{
		get
		{
			string text = "";
			if (!string.IsNullOrWhiteSpace(v("elementName")))
			{
				text = v("elementName");
			}
			else if (!string.IsNullOrWhiteSpace(v("selector")))
			{
				text = v("selector");
			}
			else if (!string.IsNullOrWhiteSpace(v("windowTitle")))
			{
				text = v("windowTitle");
			}
			else if (!string.IsNullOrWhiteSpace(v("variableName")))
			{
				text = v("variableName");
			}
			else if (StepType == StepType.HotKey)
			{
				text = FormatHotKeyLabel(v("modifiers"), v("key"));
			}
			else if (!string.IsNullOrWhiteSpace(v("key")))
			{
				text = v("key");
			}
			else if (!string.IsNullOrWhiteSpace(v("jobName")))
			{
				text = v("jobName");
			}
			else if (!string.IsNullOrWhiteSpace(v("path")))
			{
				try
				{
					text = Path.GetFileName(v("path"));
				}
				catch
				{
					text = v("path");
				}
			}
			else if (!string.IsNullOrWhiteSpace(v("filePath")))
			{
				try
				{
					text = Path.GetFileName(v("filePath"));
				}
				catch
				{
					text = v("filePath");
				}
			}
			else if (!string.IsNullOrWhiteSpace(v("macroName")))
			{
				text = v("macroName");
			}
			else if (!string.IsNullOrWhiteSpace(v("ProcessName")))
			{
				text = ((!string.IsNullOrWhiteSpace(v("ProcessId"))) ? (v("ProcessName") + " (PID: " + v("ProcessId") + ")") : v("ProcessName"));
			}
			else if (!string.IsNullOrWhiteSpace(v("ProcessId")))
			{
				text = "PID: " + v("ProcessId");
			}
			else if (!string.IsNullOrWhiteSpace(v("url")))
			{
				text = v("url");
			}
			else if (!string.IsNullOrWhiteSpace(v("text")) && StepType == StepType.Comment)
			{
				text = v("text");
			}
			if (!string.IsNullOrWhiteSpace(text))
			{
				string text2 = VietnameseTelexDecoder.CleanUnicodeText(text).Trim();
				if (string.IsNullOrWhiteSpace(text2) || !UiaTreeSearch.HasMeaningfulName(text2))
				{
					return Name;
				}
				if (Name.EndsWith("(" + text2 + ")", StringComparison.OrdinalIgnoreCase))
				{
					return Name;
				}
				text = text2;
				if (text.Length > 24)
				{
					text = text.Substring(0, 22) + "...";
				}
				return Name + " (" + text + ")";
			}
			return Name;
			string? v(string k)
			{
				if (!Parameters.TryGetValue(k, out object value))
				{
					return null;
				}
				return value?.ToString();
			}
		}
	}

	public string CategoryName
	{
		get
		{
			switch (StepType)
			{
			case StepType.Click:
			case StepType.DoubleClick:
			case StepType.RightClick:
			case StepType.MouseMove:
			case StepType.TypeText:
			case StepType.KeyPress:
			case StepType.HotKey:
			case StepType.OpenApp:
			case StepType.FocusWindow:
			case StepType.CloseWindow:
			case StepType.MinimizeWindow:
			case StepType.MaximizeWindow:
			case StepType.Delay:
			case StepType.DragDrop:
			case StepType.GetUiValue:
			case StepType.SetUiValue:
			case StepType.SelectUiOption:
			case StepType.SetUiChecked:
			case StepType.WaitForUiElementDisappear:
			case StepType.ClickContinues:
			case StepType.CloseApp:
				return "Actions";
			case StepType.WaitUntil:
			case StepType.If:
			case StepType.Loop:
			case StepType.SetVariable:
			case StepType.GetVariable:
			case StepType.TryCatchFinally:
			case StepType.MonitorUntil:
			case StepType.Switch:
			case StepType.Case:
			case StepType.Default:
			case StepType.EndSwitch:
				return "Logic";
			case StepType.OpenBrowser:
			case StepType.CloseBrowser:
			case StepType.StartNetworkCapture:
			case StepType.StopNetworkCapture:
			case StepType.ReadNetworkCapture:
			case StepType.NavigateTo:
			case StepType.WebClick:
			case StepType.WebDoubleClick:
			case StepType.WebRightClick:
			case StepType.WebType:
			case StepType.WebGetText:
			case StepType.WebGetAttribute:
			case StepType.WebWaitForElement:
			case StepType.WebRunScript:
			case StepType.WebTakeScreenshot:
			case StepType.WebSwitchFrame:
			case StepType.WebSwitchTab:
			case StepType.WebDismissPopup:
				return "Web";
			case StepType.SetClipboard:
			case StepType.GetClipboard:
			case StepType.ReadFile:
			case StepType.WriteFile:
			case StepType.AppendFile:
			case StepType.ReadExcel:
			case StepType.DeleteFile:
			case StepType.CopyFile:
			case StepType.MoveFile:
			case StepType.CreateFolder:
			case StepType.DeleteFolder:
			case StepType.ListFiles:
			case StepType.FileExists:
			case StepType.FolderExists:
			case StepType.GetFileInfo:
			case StepType.WriteExcel:
			case StepType.AppendExcelRow:
			case StepType.ReadCsv:
			case StepType.WriteCsv:
			case StepType.DatabaseQuery:
			case StepType.SerialPort:
			case StepType.TcpCommunication:
			case StepType.SetData:
			case StepType.ExecuteMacro:
				return "Data";
			case StepType.GetTriggerVariable:
			case StepType.PasteToWindow:
				return "Trigger";
			case StepType.RunScript:
			case StepType.CallJob:
			case StepType.RunCommand:
				return "Script";
			case StepType.ShowPopup:
			case StepType.ScrollingPopup:
			case StepType.RecordScreen:
			case StepType.ParseApiResponse:
				return "Utility";
			default:
				return "Utility";
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string Id
	{
		get
		{
			return _id;
		}
		[MemberNotNull("_id")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_id, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.Id);
				_id = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.Id);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string Name
	{
		get
		{
			return _name;
		}
		[MemberNotNull("_name")]
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_name, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.Name);
				_name = value;
				OnNameChanged(value);
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.Name);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public StepType StepType
	{
		get
		{
			return _stepType;
		}
		set
		{
			if (!EqualityComparer<StepType>.Default.Equals(_stepType, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.StepType);
				_stepType = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.StepType);
				OnPropertyChanged(nameof(CanConnect));
			}
		}
	}

	public bool CanConnect => StepType is not (StepType.If or StepType.Else or StepType.EndIf
		or StepType.Loop or StepType.EndLoop
		or StepType.Switch or StepType.Case or StepType.Default or StepType.EndSwitch);

	public Point InputAnchor
	{
		get => _inputAnchor;
		set
		{
			if (_inputAnchor != value)
			{
				_inputAnchor = value;
				OnPropertyChanged(nameof(InputAnchor));
			}
		}
	}

	public Point OutputAnchor
	{
		get => _outputAnchor;
		set
		{
			if (_outputAnchor != value)
			{
				_outputAnchor = value;
				OnPropertyChanged(nameof(OutputAnchor));
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsEnabled
	{
		get
		{
			return _isEnabled;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isEnabled, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsEnabled);
				_isEnabled = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsEnabled);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsSelected
	{
		get
		{
			return _isSelected;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isSelected, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsSelected);
				_isSelected = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsSelected);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsCurrent
	{
		get
		{
			return _isCurrent;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isCurrent, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsCurrent);
				_isCurrent = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsCurrent);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public bool HasBreakpoint
	{
		get
		{
			return _hasBreakpoint;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_hasBreakpoint, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.HasBreakpoint);
				_hasBreakpoint = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.HasBreakpoint);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsExecuting
	{
		get
		{
			return _isExecuting;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isExecuting, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsExecuting);
				_isExecuting = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsExecuting);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public bool IsRenaming
	{
		get
		{
			return _isRenaming;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_isRenaming, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.IsRenaming);
				_isRenaming = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.IsRenaming);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public bool HasError
	{
		get
		{
			return _hasError;
		}
		set
		{
			if (!EqualityComparer<bool>.Default.Equals(_hasError, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.HasError);
				_hasError = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.HasError);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public string? ErrorMessage
	{
		get
		{
			return _errorMessage;
		}
		set
		{
			if (!EqualityComparer<string>.Default.Equals(_errorMessage, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ErrorMessage);
				_errorMessage = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ErrorMessage);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public Point Location
	{
		get
		{
			return _location;
		}
		set
		{
			if (!EqualityComparer<Point>.Default.Equals(_location, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.Location);
				_location = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.Location);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public Dictionary<string, object?> Parameters
	{
		get
		{
			return _parameters;
		}
		[MemberNotNull("_parameters")]
		set
		{
			if (!EqualityComparer<Dictionary<string, object>>.Default.Equals(_parameters, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.Parameters);
				_parameters = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.Parameters);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public List<StepNodeViewModel> ThenSteps
	{
		get
		{
			return _thenSteps;
		}
		[MemberNotNull("_thenSteps")]
		set
		{
			if (!EqualityComparer<List<StepNodeViewModel>>.Default.Equals(_thenSteps, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ThenSteps);
				_thenSteps = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ThenSteps);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public List<StepNodeViewModel> ElseSteps
	{
		get
		{
			return _elseSteps;
		}
		[MemberNotNull("_elseSteps")]
		set
		{
			if (!EqualityComparer<List<StepNodeViewModel>>.Default.Equals(_elseSteps, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.ElseSteps);
				_elseSteps = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.ElseSteps);
			}
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	[ExcludeFromCodeCoverage]
	public List<StepNodeViewModel> LoopSteps
	{
		get
		{
			return _loopSteps;
		}
		[MemberNotNull("_loopSteps")]
		set
		{
			if (!EqualityComparer<List<StepNodeViewModel>>.Default.Equals(_loopSteps, value))
			{
				OnPropertyChanging(__KnownINotifyPropertyChangingArgs.LoopSteps);
				_loopSteps = value;
				OnPropertyChanged(__KnownINotifyPropertyChangedArgs.LoopSteps);
			}
		}
	}

	public static string FormatHotKeyLabel(string? modifiers, string? key)
	{
		List<string> list = new List<string>();
		if (!string.IsNullOrWhiteSpace(modifiers))
		{
			list.AddRange(from part in modifiers.Split(new char[3] { '+', ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
				select part.Trim() into part
				where part.Length > 0
				select part);
		}
		if (!string.IsNullOrWhiteSpace(key))
		{
			list.Add(key.Trim());
		}
		return string.Join(" + ", list);
	}

	private static string FormatTypeTextSummary(string? text)
	{
		string text2 = (text ?? "").Replace("{BACKSPACE}", "⌫", StringComparison.OrdinalIgnoreCase).Replace("{DELETE}", "⌦", StringComparison.OrdinalIgnoreCase);
		if (text2.Length <= 0 || !string.IsNullOrWhiteSpace(text2))
		{
			return text2;
		}
		return $"␠ × {text2.Length}";
	}

	public void RaiseSummaryChanged()
	{
		OnPropertyChanged("Summary");
		OnPropertyChanged("DisplayName");
	}

	public StepNodeViewModel DeepClone(bool appendCopySuffix = true)
	{
		return new StepNodeViewModel
		{
			Id = Guid.NewGuid().ToString(),
			Name = (appendCopySuffix ? (Name + " (copy)") : Name),
			StepType = StepType,
			IsEnabled = IsEnabled,
			HasBreakpoint = false,
			Parameters = new Dictionary<string, object>(Parameters),
			Location = Location,
			ThenSteps = ThenSteps.Select((StepNodeViewModel s) => s.DeepClone(appendCopySuffix)).ToList(),
			ElseSteps = ElseSteps.Select((StepNodeViewModel s) => s.DeepClone(appendCopySuffix)).ToList(),
			LoopSteps = LoopSteps.Select((StepNodeViewModel s) => s.DeepClone(appendCopySuffix)).ToList()
		};
	}

	public WorkflowStep ToWorkflowStep()
	{
		WorkflowStep workflowStep = new WorkflowStep
		{
			Id = Id,
			Name = Name,
			Type = StepType,
			Enabled = IsEnabled,
			Breakpoint = HasBreakpoint,
			Parameters = Parameters,
			CanvasX = Location.X,
			CanvasY = Location.Y,
			ThenSteps = ThenSteps.Select((StepNodeViewModel s) => s.ToWorkflowStep()).ToList(),
			ElseSteps = ElseSteps.Select((StepNodeViewModel s) => s.ToWorkflowStep()).ToList(),
			LoopSteps = LoopSteps.Select((StepNodeViewModel s) => s.ToWorkflowStep()).ToList()
		};
		object value2;
		int result2;
		if (Parameters.TryGetValue("timeout", out object value) && int.TryParse(value?.ToString(), out var result) && result > 0)
		{
			workflowStep.TimeoutMs = result;
		}
		else if (Parameters.TryGetValue("_timeout", out value2) && int.TryParse(value2?.ToString(), out result2) && result2 > 0)
		{
			workflowStep.TimeoutMs = result2;
		}
		if (Parameters.TryGetValue("_retryCount", out object value3) && int.TryParse(value3?.ToString(), out var result3) && result3 >= 0)
		{
			workflowStep.RetryCount = result3;
		}
		if (Parameters.TryGetValue("_continueOnError", out object value4))
		{
			WorkflowStep workflowStep2 = workflowStep;
			string text = value4?.ToString();
			bool continueOnError = ((text == "true" || text == "True") ? true : false);
			workflowStep2.ContinueOnError = continueOnError;
		}
		return workflowStep;
	}

	public static StepNodeViewModel FromWorkflowStep(WorkflowStep step)
	{
		StepNodeViewModel stepNodeViewModel = new StepNodeViewModel
		{
			Id = step.Id,
			Name = step.Name,
			StepType = step.Type,
			IsEnabled = step.Enabled,
			HasBreakpoint = step.Breakpoint,
			Parameters = step.Parameters,
			Location = new Point(step.CanvasX, step.CanvasY)
		};
		if (!stepNodeViewModel.Parameters.ContainsKey("_timeout") && step.TimeoutMs > 0 && step.TimeoutMs != 30000)
		{
			stepNodeViewModel.Parameters["_timeout"] = step.TimeoutMs.ToString();
		}
		if (!stepNodeViewModel.Parameters.ContainsKey("_retryCount") && step.RetryCount > 0)
		{
			stepNodeViewModel.Parameters["_retryCount"] = step.RetryCount.ToString();
		}
		if (!stepNodeViewModel.Parameters.ContainsKey("_continueOnError") && step.ContinueOnError)
		{
			stepNodeViewModel.Parameters["_continueOnError"] = "true";
		}
		return stepNodeViewModel;
	}

	public static Dictionary<string, object?> GetDefaultParameters(StepType type)
	{
		Dictionary<string, object> rawDefaultParameters = GetRawDefaultParameters(type);
		if (ShouldDefaultDelay(type) && !rawDefaultParameters.ContainsKey("_delayAfterMs"))
		{
			rawDefaultParameters["_delayAfterMs"] = "100";
		}
		return rawDefaultParameters;
	}

	private static bool ShouldDefaultDelay(StepType type)
	{
		bool flag;
		switch (type)
		{
		case StepType.Delay:
		case StepType.If:
		case StepType.Loop:
		case StepType.Comment:
		case StepType.TryCatchFinally:
		case StepType.Break:
		case StepType.EndLoop:
		case StepType.Else:
		case StepType.EndIf:
		case StepType.MonitorUntil:
		case StepType.Switch:
		case StepType.Case:
		case StepType.Default:
		case StepType.EndSwitch:
		case StepType.ForEach:
		case StepType.EndForEach:
		case StepType.RetryBlock:
		case StepType.EndRetry:
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		return !flag;
	}

	private static Dictionary<string, object?> GetRawDefaultParameters(StepType type)
	{
		switch (type)
		{
		case StepType.Click:
		case StepType.DoubleClick:
		case StepType.RightClick:
		case StepType.MouseMove:
		case StepType.ClickContinues:
			return new Dictionary<string, object>
			{
				["selectorType"] = "Coordinate",
				["x"] = "0",
				["y"] = "0",
				["automationId"] = "",
				["controlType"] = "",
				["elementName"] = "",
				["className"] = ""
			};
		case StepType.DragDrop:
			return new Dictionary<string, object>
			{
				["sourceX"] = "0",
				["sourceY"] = "0",
				["destinationX"] = "0",
				["destinationY"] = "0",
				["durationMs"] = "500"
			};
		case StepType.TypeText:
			return new Dictionary<string, object>
			{
				["selectorType"] = "Coordinate",
				["x"] = "0",
				["y"] = "0",
				["text"] = "",
				["clearFirst"] = "true",
				["typingDelay"] = "20",
				["pressEnter"] = "false",
				["inputMethod"] = "Auto",
				["automationId"] = "",
				["controlType"] = "",
				["elementName"] = "",
				["className"] = ""
			};
		case StepType.KeyPress:
			return new Dictionary<string, object> { ["key"] = "Return" };
		case StepType.HotKey:
			return new Dictionary<string, object>
			{
				["modifiers"] = "Ctrl",
				["key"] = "C"
			};
		case StepType.Delay:
			return new Dictionary<string, object> { ["milliseconds"] = "1000" };
		case StepType.OpenApp:
			return new Dictionary<string, object>
			{
				["path"] = "",
				["arguments"] = "",
				["outputPidVariable"] = "appPid",
				["waitAfterMs"] = "100"
			};
		case StepType.CloseApp:
			return new Dictionary<string, object>
			{
				["ProcessName"] = "",
				["ProcessId"] = "",
				["ForceKill"] = "false",
				["KillProcessTree"] = "false",
				["Timeout"] = "5000"
			};
		case StepType.FocusWindow:
		case StepType.CloseWindow:
		case StepType.MinimizeWindow:
		case StepType.MaximizeWindow:
			return new Dictionary<string, object> { ["windowTitle"] = "" };
		case StepType.Screenshot:
			return new Dictionary<string, object>
			{
				["savePath"] = "",
				["captureMode"] = "FullScreen",
				["x"] = "0",
				["y"] = "0",
				["width"] = "0",
				["height"] = "0"
			};
		case StepType.RecordScreen:
			return new Dictionary<string, object>
			{
				["saveFolder"] = "",
				["captureMode"] = "FullScreen",
				["x"] = "0",
				["y"] = "0",
				["width"] = "0",
				["height"] = "0",
				["stopMode"] = "Duration",
				["durationSeconds"] = "30",
				["stepCount"] = "5",
				["framesPerSecond"] = "12"
			};
		case StepType.ParseApiResponse:
			return new Dictionary<string, object>
			{
				["input"] = "{{responseBody}}",
				["parseMode"] = "AutoExtract",
				["jsonPaths"] = "",
				["fieldNames"] = "text, answer, result, content, output",
				["regexPattern"] = "",
				["regexGroup"] = "1",
				["pythonCode"] = "# input_text = response gÃ¡Â»â€\u02dcc\n# data = JSON Ã„â€\u02dcÃƒÂ£ parse thÃƒÂ\u00a0nh dict/list\n# GÃƒÂ¡n kÃ¡ÂºÂ¿t quÃ¡ÂºÂ£ cuÃ¡Â»â€\u02dci vÃƒÂ\u00a0o biÃ¡ÂºÂ¿n result\nresult = data[\"outputs\"][0][\"outputs\"][0][\"results\"][\"message\"][\"text\"]",
				["pythonExecutable"] = "python",
				["pythonTimeoutSeconds"] = "30",
				["outputVariable"] = "apiResult"
			};
		case StepType.SetVariable:
			return new Dictionary<string, object>
			{
				["variableName"] = "myVar",
				["value"] = ""
			};
		case StepType.GetVariable:
			return new Dictionary<string, object>
			{
				["variableName"] = "",
				["outputVariable"] = ""
			};
		case StepType.GetUiValue:
		case StepType.GetUiProperties:
		case StepType.SetUiValue:
		case StepType.SelectUiOption:
		case StepType.SetUiChecked:
		case StepType.WaitForUiElementDisappear:
			return new Dictionary<string, object>
			{
				["selectorType"] = "UIAutomation",
				["automationId"] = "",
				["controlType"] = "",
				["elementName"] = "",
				["className"] = "",
				["outputVariable"] = "uiValue",
				["value"] = "",
				["option"] = "",
				["state"] = "Checked",
				["pollingInterval"] = "300"
			};
		case StepType.Log:
			return new Dictionary<string, object>
			{
				["message"] = "",
				["level"] = "Info",
				["logFolder"] = "",
				["logFileName"] = "",
				["logFormat"] = "txt",
				["tableMode"] = "false",
				["appendMode"] = "true"
			};
		case StepType.Comment:
			return new Dictionary<string, object> { ["text"] = "" };
		case StepType.If:
			return new Dictionary<string, object> { ["condition"] = "{{var}} == 'value'" };
		case StepType.Switch:
			return new Dictionary<string, object> { ["expression"] = "{{var}}" };
		case StepType.Case:
			return new Dictionary<string, object> { ["caseValue"] = "value1" };
		case StepType.Default:
		case StepType.EndSwitch:
			return new Dictionary<string, object>();
		case StepType.Loop:
			return new Dictionary<string, object>
			{
				["loopType"] = "Count",
				["count"] = "3",
				["iterationVariable"] = "i",
				["condition"] = ""
			};
		case StepType.MonitorUntil:
			return new Dictionary<string, object>
			{
				["condition"] = "{{status}} == 'OK'",
				["pollingInterval"] = "500",
				["maxIterations"] = "10000",
				["iterationVariable"] = "i"
			};
		case StepType.Break:
			return new Dictionary<string, object>();
		case StepType.ForEach:
			return new Dictionary<string, object>
			{
				["collection"] = "",
				["delimiter"] = "NewLine",
				["itemVariable"] = "item",
				["indexVariable"] = "index",
				["countVariable"] = "itemCount"
			};
		case StepType.RetryBlock:
			return new Dictionary<string, object>
			{
				["maxAttempts"] = "3",
				["delayMs"] = "1000",
				["attemptVariable"] = "retryAttempt",
				["successVariable"] = "retrySucceeded",
				["errorVariable"] = "retryError"
			};
		case StepType.EndLoop:
		case StepType.EndForEach:
		case StepType.EndRetry:
		case StepType.Else:
		case StepType.EndIf:
			return new Dictionary<string, object>();
		case StepType.Math:
			return new Dictionary<string, object>
			{
				["expression"] = "",
				["decimals"] = "",
				["outputVariable"] = "mathResult"
			};
		case StepType.Text:
			return new Dictionary<string, object>
			{
				["operation"] = "Substring",
				["input"] = "",
				["outputVariable"] = "textResult",
				["startIndex"] = "1",
				["length"] = "",
				["search"] = "",
				["replaceWith"] = "",
				["ignoreCase"] = "false",
				["delimiter"] = ",",
				["index"] = "1",
				["trimMode"] = "Both",
				["trimChars"] = "",
				["caseMode"] = "UPPER",
				["padSide"] = "Left",
				["totalLength"] = "",
				["padChar"] = "0",
				["pattern"] = "",
				["regexGroup"] = ""
			};
		case StepType.DateTime:
			return new Dictionary<string, object>
			{
				["operation"] = "Get",
				["value"] = "",
				["format"] = "yyyy-MM-dd HH:mm:ss",
				["outputVariable"] = "dateTime",
				["years"] = "0",
				["months"] = "0",
				["days"] = "0",
				["hours"] = "0",
				["minutes"] = "0",
				["seconds"] = "0",
				["fromValue"] = "",
				["toValue"] = "",
				["unit"] = "Seconds",
				["targetTime"] = "",
				["waitTomorrow"] = "true",
				["timerName"] = "timer"
			};
		case StepType.TryCatchFinally:
			return new Dictionary<string, object>
			{
				["tryJob"] = "",
				["catchJob"] = "",
				["finallyJob"] = "",
				["errorVariable"] = "lastError",
				["failedStepVariable"] = "failedStep",
				["successVariable"] = "trySucceeded"
			};
		case StepType.WaitUntil:
			return new Dictionary<string, object>
			{
				["condition"] = "",
				["imageFoundAction"] = "Continue",
				["jumpToStepOnFound"] = "",
				["imageNotFoundAction"] = "Fail",
				["jumpToStep"] = ""
			};
		case StepType.OpenBrowser:
			return new Dictionary<string, object>
			{
				["browserType"] = "Chrome",
				["url"] = "",
				["headless"] = "false"
			};
		case StepType.NavigateTo:
			return new Dictionary<string, object> { ["url"] = "" };
		case StepType.WebClick:
		case StepType.WebDoubleClick:
		case StepType.WebRightClick:
		case StepType.WebWaitForElement:
			return new Dictionary<string, object>
			{
				["selectorType"] = "CssSelector",
				["selector"] = ""
			};
		case StepType.WebType:
			return new Dictionary<string, object>
			{
				["selectorType"] = "CssSelector",
				["selector"] = "",
				["text"] = "",
				["clearFirst"] = "true",
				["pressEnterAfter"] = "false"
			};
		case StepType.WebGetText:
			return new Dictionary<string, object>
			{
				["selectorType"] = "CssSelector",
				["selector"] = "",
				["variableName"] = "webText"
			};
		case StepType.WebGetAttribute:
			return new Dictionary<string, object>
			{
				["selectorType"] = "CssSelector",
				["selector"] = "",
				["attribute"] = "href",
				["variableName"] = "attrValue"
			};
		case StepType.WebRunScript:
			return new Dictionary<string, object>
			{
				["script"] = "return document.title;",
				["variableName"] = ""
			};
		case StepType.WebSwitchFrame:
			return new Dictionary<string, object> { ["selector"] = "" };
		case StepType.WebSwitchTab:
			return new Dictionary<string, object> { ["index"] = "0" };
		case StepType.WebDismissPopup:
			return new Dictionary<string, object>
			{
				["handleDialogs"] = "true",
				["closeNewTabs"] = "true",
				["closeOverlay"] = "true",
				["extraCloseTexts"] = ""
			};
		case StepType.WebTakeScreenshot:
			return new Dictionary<string, object> { ["path"] = "" };
		case StepType.WebHover:
		case StepType.WebSelectOption:
		case StepType.WebSetChecked:
		case StepType.WebPressKey:
		case StepType.WebUploadFile:
		case StepType.WebDownload:
			return new Dictionary<string, object>
			{
				["selectorType"] = "CssSelector",
				["selector"] = "",
				["option"] = "",
				["checked"] = "true",
				["key"] = "Enter",
				["path"] = "",
				["folder"] = "",
				["variableName"] = "downloadPath"
			};
		case StepType.WebGetPageInfo:
			return new Dictionary<string, object>
			{
				["urlVariable"] = "pageUrl",
				["titleVariable"] = "pageTitle"
			};
		case StepType.WebWaitForUrl:
			return new Dictionary<string, object> { ["url"] = "**" };
		case StepType.WebScroll:
			return new Dictionary<string, object>
			{
				["selectorType"] = "CssSelector",
				["selector"] = "",
				["deltaX"] = "0",
				["deltaY"] = "600"
			};
		case StepType.WebDragDrop:
			return new Dictionary<string, object>
			{
				["selectorType"] = "CssSelector",
				["selector"] = "",
				["targetSelector"] = ""
			};
		case StepType.WebExtractTable:
			return new Dictionary<string, object>
			{
				["selectorType"] = "CssSelector",
				["selector"] = "table",
				["rowSelector"] = "tr",
				["cellSelector"] = "th,td",
				["variableName"] = "webTable"
			};
		case StepType.WebGetElementCount:
			return new Dictionary<string, object>
			{
				["selectorType"] = "CssSelector",
				["selector"] = "",
				["variableName"] = "elementCount"
			};
		case StepType.StartNetworkCapture:
			return new Dictionary<string, object>
			{
				["path"] = "",
				["maxBodyBytes"] = "1000000",
				["maxEntries"] = "10000"
			};
		case StepType.StopNetworkCapture:
			return new Dictionary<string, object> { ["variableName"] = "networkCapturePath" };
		case StepType.ReadNetworkCapture:
			return new Dictionary<string, object>
			{
				["path"] = "{{networkCapturePath}}",
				["variableName"] = "networkCaptureJson"
			};
		case StepType.SetClipboard:
			return new Dictionary<string, object> { ["text"] = "" };
		case StepType.GetClipboard:
			return new Dictionary<string, object> { ["variableName"] = "clipboardText" };
		case StepType.ReadFile:
			return new Dictionary<string, object>
			{
				["path"] = "",
				["variableName"] = "fileContent",
				["encoding"] = "UTF-8"
			};
		case StepType.WriteFile:
		case StepType.AppendFile:
			return new Dictionary<string, object>
			{
				["path"] = "",
				["content"] = "",
				["encoding"] = "UTF-8"
			};
		case StepType.WriteExcel:
			return new Dictionary<string, object>
			{
				["filePath"] = "",
				["sheetName"] = "Sheet1",
				["writeMode"] = "Table",
				["includeHeader"] = "true",
				["overwrite"] = "true",
				["cell"] = "A1",
				["value"] = ""
			};
		case StepType.AppendExcelRow:
			return new Dictionary<string, object>
			{
				["filePath"] = "",
				["sheetName"] = "Sheet1",
				["values"] = "",
				["delimiter"] = "|"
			};
		case StepType.ExecuteMacro:
			return new Dictionary<string, object>
			{
				["filePath"] = "",
				["macroName"] = "",
				["arguments"] = "",
				["outputVariable"] = "macroResult"
			};
		case StepType.ReadCsv:
			return new Dictionary<string, object>
			{
				["filePath"] = "",
				["delimiter"] = ",",
				["hasHeader"] = "true"
			};
		case StepType.WriteCsv:
			return new Dictionary<string, object>
			{
				["filePath"] = "",
				["delimiter"] = ",",
				["includeHeader"] = "true",
				["overwrite"] = "true"
			};
		case StepType.DatabaseQuery:
			return new Dictionary<string, object>
			{
				["provider"] = "SQL Server",
				["connectionString"] = "",
				["userName"] = "",
				["databaseName"] = "",
				["tableName"] = "",
				["sqlCommand"] = "",
				["resultMode"] = "Table",
				["selectedColumns"] = "",
				["columnName"] = "",
				["columnValueMode"] = "FirstValue",
				["outputVariable"] = "dbResult",
				["tableTitle"] = "Database Query"
			};
		case StepType.SerialPort:
			return new Dictionary<string, object>
			{
				["portName"] = "COM3",
				["baudRate"] = "9600",
				["parity"] = "None",
				["dataBits"] = "8",
				["stopBits"] = "One",
				["mode"] = "Send",
				["terminator"] = "None",
				["listenTimeoutMs"] = "0",
				["source"] = "Text",
				["sendData"] = "",
				["filePath"] = "",
				["sheetName"] = "",
				["hasHeader"] = "true",
				["rowRange"] = "",
				["csvDelimiter"] = ",",
				["sendColumn"] = "",
				["rowDelimiter"] = ",",
				["delayBetweenMs"] = "200",
				["showProgressPopup"] = "true",
				["lineEnding"] = "None",
				["readResponse"] = "true",
				["readTimeoutMs"] = "1000",
				["outputVariable"] = "serialResponse"
			};
		case StepType.TcpCommunication:
			return new Dictionary<string, object>
			{
				["operation"] = "Connect",
				["connectionName"] = "tcp1",
				["protocol"] = "Raw",
				["host"] = "127.0.0.1",
				["port"] = "502",
				["timeoutMs"] = "5000",
				["data"] = "",
				["dataFormat"] = "Text",
				["lineEnding"] = "None",
				["terminator"] = "",
				["readTimeoutMs"] = "2000",
				["readIdleMs"] = "100",
				["responseFormat"] = "Text",
				["outputVariable"] = "tcpResponse"
			};
		case StepType.PlcPanasonic:
			return new Dictionary<string, object>
			{
				["transport"] = "TCP",
				["operation"] = "ReadWord",
				["host"] = "192.168.1.5",
				["port"] = "9094",
				["portName"] = "COM3",
				["baudRate"] = "9600",
				["parity"] = "Odd",
				["dataBits"] = "8",
				["stopBits"] = "One",
				["device"] = "DT100",
				["wordFormat"] = "Unsigned16",
				["count"] = "1",
				["value"] = "",
				["command"] = "",
				["station"] = "1",
				["timeoutMs"] = "3000",
				["outputVariable"] = "plcValue"
			};
		case StepType.DeleteFile:
			return new Dictionary<string, object>
			{
				["path"] = "",
				["ignoreNotFound"] = "true"
			};
		case StepType.CopyFile:
			return new Dictionary<string, object>
			{
				["source"] = "",
				["destination"] = "",
				["overwrite"] = "true"
			};
		case StepType.MoveFile:
			return new Dictionary<string, object>
			{
				["source"] = "",
				["destination"] = "",
				["overwrite"] = "true"
			};
		case StepType.CreateFolder:
			return new Dictionary<string, object> { ["path"] = "" };
		case StepType.DeleteFolder:
			return new Dictionary<string, object>
			{
				["path"] = "",
				["recursive"] = "false",
				["ignoreNotFound"] = "true"
			};
		case StepType.ListFiles:
			return new Dictionary<string, object>
			{
				["path"] = "",
				["pattern"] = "*",
				["recursive"] = "false",
				["outputVariable"] = "fileList",
				["countVariable"] = "fileCount"
			};
		case StepType.FileExists:
			return new Dictionary<string, object>
			{
				["path"] = "",
				["outputVariable"] = "fileExists"
			};
		case StepType.FolderExists:
			return new Dictionary<string, object>
			{
				["path"] = "",
				["outputVariable"] = "folderExists"
			};
		case StepType.GetFileInfo:
			return new Dictionary<string, object>
			{
				["path"] = "",
				["prefix"] = "file"
			};
		case StepType.SendEmail:
			return new Dictionary<string, object>
			{
				["to"] = "",
				["subject"] = "",
				["body"] = "",
				["attachments"] = "",
				["smtpHost"] = "smtp.example.com",
				["smtpPort"] = "25",
				["smtpUseSsl"] = "false",
				["smtpUsername"] = "",
				["fromEmail"] = "",
				["fromName"] = ""
			};
		case StepType.ShowPopup:
			return new Dictionary<string, object>
			{
				["title"] = "Thông báo",
				["message"] = "",
				["contentType"] = "Auto",
				["durationSeconds"] = "0",
				["theme"] = "cyber",
				["showCloseButton"] = "true",
				["scrollMode"] = "Static",
				["scrollSpeed"] = "60",
				["scrollLoop"] = "true",
				["choices"] = "",
				["resultVariable"] = "popupResult"
			};
		case StepType.ScrollingPopup:
			return new Dictionary<string, object>
			{
				["title"] = "Scrolling Text",
				["message"] = "",
				["direction"] = "HorizontalLed",
				["storyLines"] = "[]",
				["storyIntervalSeconds"] = "2.5",
				["speed"] = "60",
				["fontSize"] = "28",
				["loop"] = "true",
				["durationSeconds"] = "0",
				["showCloseButton"] = "true"
			};
		case StepType.GetTriggerVariable:
			return new Dictionary<string, object>
			{
				["triggerKey"] = "",
				["outputVariable"] = "triggerOutput",
				["defaultValue"] = "",
				["autoPaste"] = "true",
				["pressEnter"] = "false",
				["contentMode"] = "Both",
				["windowTitle"] = "",
				["delayMs"] = "200",
				["tableFormat"] = "Auto",
				["htmlStyle"] = "Responsive",
				["htmlFontSize"] = "",
				["htmlPadding"] = "",
				["htmlWordWrap"] = "",
				["htmlMinColPx"] = "",
				["htmlTableWidth"] = "",
				["htmlLineHeight"] = "",
				["previewHtml"] = "false",
				["fontName"] = "Calibri",
				["fontSize"] = "12",
				["text"] = ""
			};
		case StepType.PasteToWindow:
			return new Dictionary<string, object>
			{
				["text"] = "{{triggerContent}}",
				["windowTitle"] = "",
				["delayMs"] = "200",
				["pressEnter"] = "false",
				["tableFormat"] = "Auto",
				["htmlStyle"] = "Responsive",
				["htmlFontSize"] = "",
				["htmlPadding"] = "",
				["htmlWordWrap"] = "",
				["htmlMinColPx"] = "",
				["htmlTableWidth"] = "",
				["htmlLineHeight"] = "",
				["previewHtml"] = "false"
			};
		case StepType.SetData:
			return new Dictionary<string, object>
			{
				["variableName"] = "{{GetData_Table1}}",
				["dataType"] = "Auto",
				["outputMode"] = "Paste",
				["windowTitle"] = "",
				["delayMs"] = "200",
				["pressEnter"] = "false",
				["imageResizeMode"] = "Original",
				["imageScalePercent"] = "100",
				["imageWidth"] = "",
				["imageHeight"] = "",
				["imageKeepAspectRatio"] = "true"
			};
		case StepType.ReadScreenText:
			return new Dictionary<string, object>
			{
				["captureMode"] = "MultiData",
				["multiItemCount"] = "0",
				["multiDataItems"] = "[]",
				["resultType"] = "Text",
				["captureMethod"] = "OCR",
				["ocrEngine"] = "Auto",
				["lang"] = "Auto",
				["outputVariable"] = "GetData1_Text1",
				["tableOutput"] = "false",
				["exportToFile"] = "true",
				["fileFormat"] = "xlsx",
				["filePath"] = "Outputs/GetData1_Text1.txt",
				["fileNameMode"] = "Auto",
				["fileName"] = "",
				["fileVariable"] = "GetData1_File1",
				["x"] = "0",
				["y"] = "0",
				["width"] = "0",
				["height"] = "0",
				["clipboardSelectAll"] = "true",
				["clipboardClickTarget"] = "true",
				["clipboardStartX"] = "",
				["clipboardStartY"] = "",
				["clipboardEndX"] = "",
				["clipboardEndY"] = "",
				["clipboardSelectionIncludesHeader"] = "false"
			};
		case StepType.ReadBarcode:
			return new Dictionary<string, object>
			{
				["outputVariable"] = "barcodeText",
				["formatVariable"] = "barcodeFormat",
				["exportToFile"] = "false",
				["fileFormat"] = "xlsx",
				["filePath"] = "",
				["fileVariable"] = "barcodeFile",
				["x"] = "0",
				["y"] = "0",
				["width"] = "0",
				["height"] = "0"
			};
		case StepType.ImageClick:
			return new Dictionary<string, object>
			{
				["imageData"] = "",
				["timeout"] = "10000"
			};
		case StepType.WaitForImage:
			return new Dictionary<string, object>
			{
				["imageData"] = "",
				["timeout"] = "10000",
				["outputVariable"] = "imageFound",
				["imageFoundAction"] = "Continue",
				["jumpToStepOnFound"] = "",
				["imageNotFoundAction"] = "Fail",
				["jumpToStep"] = ""
			};
		case StepType.RunCommand:
			return new Dictionary<string, object>
			{
				["shell"] = "cmd",
				["command"] = "",
				["workingDirectory"] = "",
				["outputVariable"] = "cmdOutput",
				["errorVariable"] = "",
				["exitCodeVariable"] = "exitCode",
				["failOnError"] = "true"
			};
		case StepType.RunScript:
			return new Dictionary<string, object>
			{
				["script"] = "// Write C# script here\n// Use Get(\"varName\") to read a variable\n// Use Set(\"varName\", value) to write a variable\nreturn \"Hello from script\";",
				["outputVariable"] = "scriptResult"
			};
		case StepType.CallJob:
			return new Dictionary<string, object> { ["jobName"] = "" };
		case StepType.OpenEdge:
			return new Dictionary<string, object>
			{
				["url"] = "",
				["killExisting"] = "true"
			};
		case StepType.MinimizeEdge:
			return new Dictionary<string, object>();
		case StepType.ShutdownPC:
			return new Dictionary<string, object>
			{
				["action"] = "Shutdown",
				["delaySeconds"] = "30",
				["force"] = "true",
				["message"] = "AutoMake: Workflow completed. PC will shutdown in 30 seconds."
			};
		default:
			return new Dictionary<string, object>();
		}
	}

	[GeneratedCode("CommunityToolkit.Mvvm.SourceGenerators.ObservablePropertyGenerator", "8.3.0.0")]
	private void OnNameChanged(string value)
	{
		OnPropertyChanged("DisplayName");
	}
}
