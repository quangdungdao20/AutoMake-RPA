using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Models;
using AutoMake.App.ViewModels;
using AutoMake.App.Views;

namespace AutoMake.App.Services;

public sealed class OfflineAssistantService
{
	private readonly AppSettings _settings;

	internal static HttpClient _httpClient = new HttpClient(new HttpClientHandler
	{
		ServerCertificateCustomValidationCallback = (HttpRequestMessage message, X509Certificate2? cert, X509Chain? chain, SslPolicyErrors errors) => true
	})
	{
		Timeout = TimeSpan.FromSeconds(60.0)
	};

	private static readonly Dictionary<string, StepType> Aliases = new Dictionary<string, StepType>(StringComparer.OrdinalIgnoreCase)
	{
		["click chuot"] = StepType.Click,
		["click element"] = StepType.Click,
		["continues click"] = StepType.ClickContinues,
		["nhap van ban"] = StepType.TypeText,
		["go van ban"] = StepType.TypeText,
		["phim tat"] = StepType.HotKey,
		["mo ung dung"] = StepType.OpenApp,
		["mo app"] = StepType.OpenApp,
		["phong to cua so"] = StepType.MaximizeWindow,
		["thu nho cua so"] = StepType.MinimizeWindow,
		["chup man hinh"] = StepType.Screenshot,
		["quay man hinh"] = StepType.RecordScreen,
		["doc chu tren man hinh"] = StepType.ReadScreenText,
		["doc qr"] = StepType.ReadBarcode,
		["doc barcode"] = StepType.ReadBarcode,
		["mo trinh duyet"] = StepType.OpenBrowser,
		["truy cap web"] = StepType.OpenBrowser,
		["nhap tren web"] = StepType.WebType,
		["click web"] = StepType.WebClick,
		["goi api"] = StepType.HttpRequest,
		["http request"] = StepType.HttpRequest,
		["sql"] = StepType.DatabaseQuery,
		["oracle"] = StepType.DatabaseQuery,
		["database"] = StepType.DatabaseQuery,
		["com port"] = StepType.SerialPort,
		["cong com"] = StepType.SerialPort,
		["serial"] = StepType.SerialPort,
		["tcp"] = StepType.TcpCommunication,
		["tcp/ip"] = StepType.TcpCommunication,
		["socket"] = StepType.TcpCommunication,
		["modbus"] = StepType.TcpCommunication,
		["loc api"] = StepType.ParseApiResponse,
		["gui mail"] = StepType.SendEmail,
		["gui email"] = StepType.SendEmail,
		["doc excel"] = StepType.ReadExcel,
		["read excel"] = StepType.ReadExcel,
		["ghi excel"] = StepType.WriteExcel,
		["write excel"] = StepType.WriteExcel,
		["xuat excel"] = StepType.WriteExcel,
		["macro"] = StepType.ExecuteMacro,
		["excel macro"] = StepType.ExecuteMacro,
		["chay macro"] = StepType.ExecuteMacro,
		["execute macro"] = StepType.ExecuteMacro,
		["doc file"] = StepType.ReadFile,
		["ghi file"] = StepType.WriteFile,
		["dat bien"] = StepType.SetVariable,
		["hien popup"] = StepType.ShowPopup,
		["popup chay chu"] = StepType.ScrollingPopup,
		["delay"] = StepType.Delay,
		["cho doi"] = StepType.Delay
	};

	public OfflineAssistantService(AppSettings settings)
	{
		_settings = settings;
	}

	public async IAsyncEnumerable<string> RespondStreamAsync(string question)
	{
		if (string.IsNullOrWhiteSpace(question))
		{
			yield break;
		}
		if (!_settings.ChatbotUseApi)
		{
			OfflineAssistantReply offlineAssistantReply = RespondOffline(question);
			yield return offlineAssistantReply.Message;
			yield break;
		}
		if (string.IsNullOrWhiteSpace(_settings.ChatbotUrl))
		{
			yield return RespondOffline(question).Message;
			yield break;
		}
		string uriString = _settings.ChatbotUrl;
		string method = ((!string.IsNullOrWhiteSpace(_settings.ChatbotMethod)) ? _settings.ChatbotMethod : "POST");
		using HttpRequestMessage request = new HttpRequestMessage(new HttpMethod(method), new Uri(uriString));
		if (!string.IsNullOrWhiteSpace(_settings.ChatbotHeaders))
		{
			try
			{
				Dictionary<string, string> dictionary = JsonSerializer.Deserialize<Dictionary<string, string>>(_settings.ChatbotHeaders);
				if (dictionary != null)
				{
					foreach (KeyValuePair<string, string> item in dictionary)
					{
						request.Headers.TryAddWithoutValidation(item.Key, item.Value);
					}
				}
			}
			catch
			{
			}
		}
		request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
		string text = JsonSerializer.Serialize(question ?? "");
		if (!string.IsNullOrEmpty(text) && text.Length >= 2 && text.StartsWith("\"") && text.EndsWith("\""))
		{
			text = text.Substring(1, text.Length - 2);
		}
		string content = ((!string.IsNullOrWhiteSpace(_settings.ChatbotBody)) ? _settings.ChatbotBody.Replace("{{question}}", text) : "{\n  \"input_type\": \"chat\",\n  \"output_type\": \"chat\",\n  \"input_value\": \"{{question}}\"\n}".Replace("{{question}}", text));
		request.Content = new StringContent(content, Encoding.UTF8, "application/json");
		using HttpResponseMessage response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
		if (!response.IsSuccessStatusCode)
		{
			string value = await response.Content.ReadAsStringAsync();
			throw new Exception($"HTTP {response.StatusCode}: {value}");
		}
		using Stream stream = await response.Content.ReadAsStreamAsync();
		using StreamReader reader = new StreamReader(stream);
		string text2;
		while ((text2 = await reader.ReadLineAsync()) != null)
		{
			if (string.IsNullOrWhiteSpace(text2))
			{
				continue;
			}
			string text3 = text2.Trim();
			if (text3.StartsWith("data:"))
			{
				string text4 = ParseSseJsonChunk(text3);
				if (!string.IsNullOrEmpty(text4))
				{
					yield return text4;
				}
			}
			else if (text3.StartsWith("{") && text3.EndsWith("}"))
			{
				string text5 = ParseSseJsonChunk(text3);
				if (!string.IsNullOrEmpty(text5))
				{
					yield return text5;
				}
			}
		}
	}

	private static string? ParseSseJsonChunk(string rawEvent)
	{
		string[] array = rawEvent.Split(new char[2] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
		string text = "";
		string[] array2 = array;
		foreach (string text2 in array2)
		{
			if (text2.StartsWith("data:"))
			{
				text = text2.Substring(5).Trim();
				break;
			}
		}
		if (string.IsNullOrEmpty(text))
		{
			text = string.Join(" ", array).Trim();
		}
		if (!text.StartsWith("{"))
		{
			return null;
		}
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(text);
			JsonElement rootElement = jsonDocument.RootElement;
			if (rootElement.TryGetProperty("event", out var value) && value.GetString() == "add_message")
			{
				if (rootElement.TryGetProperty("data", out var value2) && value2.TryGetProperty("text", out var value3))
				{
					return value3.GetString();
				}
			}
			else
			{
				if (rootElement.TryGetProperty("data", out var value4) && value4.TryGetProperty("text", out var value5))
				{
					return value5.GetString();
				}
				if (TryFindPreferredText(rootElement, out string value6))
				{
					return value6;
				}
			}
		}
		catch (JsonException)
		{
		}
		return null;
	}

	public async Task<OfflineAssistantReply> RespondAsync(string question, StepType? contextAction = null)
	{
		if (string.IsNullOrWhiteSpace(question))
		{
			return new OfflineAssistantReply("Hãy nhập câu hỏi hoặc mô tả việc bạn muốn tự động hóa.");
		}
		if (!_settings.ChatbotUseApi || string.IsNullOrWhiteSpace(_settings.ChatbotUrl))
		{
			return RespondOffline(question, contextAction);
		}
		try
		{
			string uriString = _settings.ChatbotUrl;
			string method = ((!string.IsNullOrWhiteSpace(_settings.ChatbotMethod)) ? _settings.ChatbotMethod : "POST");
			using HttpRequestMessage request = new HttpRequestMessage(new HttpMethod(method), new Uri(uriString));
			if (!string.IsNullOrWhiteSpace(_settings.ChatbotHeaders))
			{
				try
				{
					Dictionary<string, string> dictionary = JsonSerializer.Deserialize<Dictionary<string, string>>(_settings.ChatbotHeaders);
					if (dictionary != null)
					{
						foreach (KeyValuePair<string, string> item in dictionary)
						{
							request.Headers.TryAddWithoutValidation(item.Key, item.Value);
						}
					}
				}
				catch
				{
				}
			}
			string mediaType = "application/json";
			string text = JsonSerializer.Serialize(question ?? "");
			if (!string.IsNullOrEmpty(text) && text.Length >= 2 && text.StartsWith("\"") && text.EndsWith("\""))
			{
				text = text.Substring(1, text.Length - 2);
			}
			string content = ((!string.IsNullOrWhiteSpace(_settings.ChatbotBody)) ? _settings.ChatbotBody.Replace("{{question}}", text) : "{\n  \"input_type\": \"chat\",\n  \"output_type\": \"chat\",\n  \"input_value\": \"{{question}}\"\n}".Replace("{{question}}", text));
			request.Content = new StringContent(content, Encoding.UTF8, mediaType);
			using HttpResponseMessage response = await _httpClient.SendAsync(request);
			string text2 = await response.Content.ReadAsStringAsync();
			if (!response.IsSuccessStatusCode)
			{
				return new OfflineAssistantReply($"Lỗi API (HTTP {response.StatusCode}): {response.ReasonPhrase}\nPhản hồi từ server: {text2}");
			}
			string text3 = ExtractApiResult(text2);
			AssistantWorkflowProposal assistantWorkflowProposal = null;
			try
			{
				Match match = Regex.Match(text3, "```json\\s*([\\s\\S]*?)\\s*```");
				string text4 = (match.Success ? match.Groups[1].Value : text3);
				if (text4.Trim().StartsWith("{") && text4.Trim().EndsWith("}"))
				{
					assistantWorkflowProposal = JsonSerializer.Deserialize<AssistantWorkflowProposal>(text4, new JsonSerializerOptions
					{
						PropertyNameCaseInsensitive = true
					});
					if (assistantWorkflowProposal != null && match.Success)
					{
						text3 = text3.Replace(match.Value, "").Trim();
					}
				}
			}
			catch
			{
			}
			return new OfflineAssistantReply(text3, assistantWorkflowProposal);
		}
		catch (Exception ex)
		{
			string text5 = ex.Message;
			if (ex.InnerException != null)
			{
				text5 = text5 + "\n[InnerException]: " + ex.InnerException.Message;
			}
			text5 = text5 + "\n[StackTrace]:\n" + ex.StackTrace;
			return new OfflineAssistantReply("Không thể kết nối đến Chatbot API: " + text5);
		}
	}

	public OfflineAssistantReply RespondOffline(string question, StepType? contextAction = null)
	{
		string text = Normalize(question);
		if (string.IsNullOrWhiteSpace(text))
		{
			return new OfflineAssistantReply("Hãy nhập câu hỏi hoặc mô tả việc bạn muốn tự động hóa.");
		}
		if (IsExcelCopyRequest(text))
		{
			return BuildExcelCopyProposal();
		}
		IReadOnlyList<StepType> readOnlyList = FindActions(text);
		StepType? stepType = ((readOnlyList.Count > 0) ? new StepType?(readOnlyList[0]) : ((StepType?)null));
		if (stepType.HasValue && IsActionHelpQuestion(text))
		{
			return BuildActionHelp(stepType.Value);
		}
		if (readOnlyList.Count > 1 && IsWorkflowRequest(text))
		{
			return BuildMultiActionProposal(readOnlyList);
		}
		if (ContainsAll(text, "dang nhap") && (text.Contains("web") || text.Contains("trang")))
		{
			return BuildWebsiteLoginProposal();
		}
		if (text.Contains("truy cap") && (text.Contains("web") || text.Contains("trang")))
		{
			return BuildWebsiteOpenProposal();
		}
		if (text.Contains("mo app") || text.Contains("mo ung dung"))
		{
			return BuildOpenAppProposal(text.Contains("phong to") || text.Contains("maximize"));
		}
		if (text.Contains("goi api") || text.Contains("http") || text.Contains("curl"))
		{
			return BuildApiProposal();
		}
		if (text.Contains("ocr") || text.Contains("doc chu tren man hinh"))
		{
			return BuildSingleActionProposal(StepType.ReadScreenText, "GetData");
		}
		if (text.Contains("barcode") || text.Contains("qr code") || text.Contains("ma qr"))
		{
			return BuildSingleActionProposal(StepType.ReadBarcode, "Đọc Barcode hoặc QR Code");
		}
		if (text.Contains("quay video") || text.Contains("quay man hinh"))
		{
			return BuildSingleActionProposal(StepType.RecordScreen, "Quay video màn hình");
		}
		if (text.Contains("gui mail") || text.Contains("gui email"))
		{
			return BuildSingleActionProposal(StepType.SendEmail, "Gửi email tự động");
		}
		if (stepType.HasValue)
		{
			return BuildActionHelp(stepType.Value);
		}
		if (contextAction.HasValue && IsFollowUpQuestion(text))
		{
			return BuildActionHelp(contextAction.Value);
		}
		return new OfflineAssistantReply("Tôi chạy hoàn toàn offline. Bạn có thể hỏi như:\n• Cách dùng action HTTP Request?\n• Muốn đăng nhập website nên dùng action nào?\n• Tạo Job mở ứng dụng và phóng to cửa sổ.\n• Thông số của Record Screen là gì?\n\nNếu tôi đề xuất workflow, hãy kiểm tra danh sách bên phải rồi bấm OK để tạo Job.");
	}

	private static OfflineAssistantReply BuildActionHelp(StepType stepType)
	{
		string assistantDisplayName = WorkflowEditorView.GetAssistantDisplayName(stepType);
		(string, string) assistantHelp = WorkflowEditorView.GetAssistantHelp(stepType);
		List<string> list = (from item in StepNodeViewModel.GetDefaultParameters(stepType)
			where !item.Key.StartsWith('_')
			select "• " + item.Key + " = " + FormatValue(item.Value)).ToList();
		string value = ((list.Count == 0) ? "Không có tham số bắt buộc." : string.Join("\n", list));
		AssistantWorkflowProposal proposal = new AssistantWorkflowProposal("Job " + assistantDisplayName, "Tạo Job với action " + assistantDisplayName + ".", new AssistantStepSuggestion[] { Step(stepType, "Action " + assistantDisplayName + " theo yêu cầu") });
		return new OfflineAssistantReply($"{assistantDisplayName}\n\n{assistantHelp.Item1}\n\nThông số mặc định:\n{value}\n\nVí dụ:\n{assistantHelp.Item2}\n\n" + "Nếu muốn tạo Job với action này, bấm OK – Tạo Job.", proposal, stepType);
	}

	private static OfflineAssistantReply BuildWebsiteLoginProposal()
	{
		List<AssistantStepSuggestion> list = new List<AssistantStepSuggestion>();
		list.Add(Step(StepType.OpenBrowser, "Mở trình duyệt và URL đăng nhập", ("url", "https://example.com/login"), ("browserType", "Chrome")));
		list.Add(Step(StepType.WebWaitForElement, "Đợi trang tải xong", ("selectorType", "CssSelector"), ("selector", "#username")));
		list.Add(Step(StepType.WebType, "Nhập username vào ô đăng nhập", ("selectorType", "CssSelector"), ("selector", "#username"), ("text", "{{username}}")));
		list.Add(Step(StepType.WebType, "Nhập password vào ô mật khẩu", ("selectorType", "CssSelector"), ("selector", "#password"), ("text", "{{password}}")));
		list.Add(Step(StepType.WebClick, "Bấm nút Login", ("selectorType", "CssSelector"), ("selector", "button[type='submit']")));
		List<AssistantStepSuggestion> steps = list;
		return Proposal("Đăng nhập website", "Dùng Open Browser → chờ phần tử → nhập tài khoản/mật khẩu → bấm đăng nhập. Sau khi tạo Job, thay URL và CSS selector theo website thực tế.", steps);
	}

	private static OfflineAssistantReply BuildWebsiteOpenProposal()
	{
		return Proposal("Truy cập website", "Dùng Open Browser để mở trình duyệt và truy cập URL. Có thể thêm Navigate To nếu cần chuyển sang trang khác.", new AssistantStepSuggestion[] { Step(StepType.OpenBrowser, "Mở trình duyệt tại URL cần truy cập", ("url", "https://example.com"), ("browserType", "Chrome")) });
	}

	private static OfflineAssistantReply BuildOpenAppProposal(bool maximize)
	{
		List<AssistantStepSuggestion> list = new List<AssistantStepSuggestion>();
		list.Add(Step(StepType.OpenApp, "Mở file exe của ứng dụng", ("path", "C:\\Path\\Application.exe")));
		List<AssistantStepSuggestion> list2 = list;
		if (maximize)
		{
			list2.Add(Step(StepType.MaximizeWindow, "Phóng to cửa sổ sau khi mở", ("windowTitle", "Tên cửa sổ")));
		}
		return Proposal(maximize ? "Mở và phóng to ứng dụng" : "Mở ứng dụng", "Dùng Open App và chọn đường dẫn file exe. Nếu cần thao tác tiếp, thêm Focus Window hoặc Maximize Window.", list2);
	}

	private static OfflineAssistantReply BuildApiProposal()
	{
		return Proposal("Gọi và lọc kết quả API", "HTTP Request gửi request và lưu responseBody. Parse API Response lọc kết quả cuối vào apiResult.", new AssistantStepSuggestion[2]
		{
			Step(StepType.HttpRequest, "Dán CURL hoặc cấu hình URL/API Key"),
			Step(StepType.ParseApiResponse, "Tạo nội dung dễ dùng từ responseBody", ("input", "{{responseBody}}"), ("parseMode", "AutoExtract"), ("outputVariable", "apiResult"))
		});
	}

	private static OfflineAssistantReply BuildExcelCopyProposal()
	{
		return Proposal("Đọc và ghi sang file Excel khác", "Read Excel nạp dữ liệu bảng vào bộ nhớ Job. Write Excel lấy chính bảng đó và tạo file .xlsx đầu ra.", new AssistantStepSuggestion[2]
		{
			Step(StepType.ReadExcel, "Nạp bảng nguồn vào bộ nhớ", ("filePath", "C:\\Data\\source.xlsx"), ("sheetName", ""), ("hasHeader", "true")),
			Step(StepType.WriteExcel, "Tạo file Excel mới từ bảng vừa đọc", ("filePath", "C:\\Data\\output.xlsx"), ("sheetName", "Sheet1"), ("includeHeader", "true"), ("overwrite", "true"))
		});
	}

	private static OfflineAssistantReply BuildMultiActionProposal(IReadOnlyList<StepType> actions)
	{
		List<AssistantStepSuggestion> steps = actions.Select((StepType action) => Step(action, "Thực hiện " + WorkflowEditorView.GetAssistantDisplayName(action) + " theo thứ tự yêu cầu")).ToList();
		return Proposal("Job theo mô tả", "Tôi đã nhận diện các action và giữ nguyên thứ tự xuất hiện trong yêu cầu của bạn.", steps);
	}

	private static OfflineAssistantReply BuildSingleActionProposal(StepType stepType, string workflowName)
	{
		return Proposal(workflowName, "Action phù hợp là " + WorkflowEditorView.GetAssistantDisplayName(stepType) + ". Sau khi tạo Job, chọn vùng hoặc điền tham số cần thiết.", new AssistantStepSuggestion[] { Step(stepType, "Action phù hợp với yêu cầu") });
	}

	private static OfflineAssistantReply Proposal(string name, string description, IReadOnlyList<AssistantStepSuggestion> steps)
	{
		return new OfflineAssistantReply(description + "\n\nNếu đồng ý, kiểm tra danh sách action bên phải rồi bấm OK – Tạo Job.", new AssistantWorkflowProposal(name, description, steps));
	}

	private static AssistantStepSuggestion Step(StepType type, string reason, params (string Key, object? Value)[] parameters)
	{
		Dictionary<string, object> defaultParameters = StepNodeViewModel.GetDefaultParameters(type);
		for (int i = 0; i < parameters.Length; i++)
		{
			(string Key, object? Value) tuple = parameters[i];
			string item = tuple.Key;
			object item2 = tuple.Value;
			defaultParameters[item] = item2;
		}
		return new AssistantStepSuggestion(type, WorkflowEditorView.GetAssistantDisplayName(type), reason, defaultParameters);
	}

	private static IReadOnlyList<StepType> FindActions(string normalizedQuestion)
	{
		List<(int, int, StepType)> list = new List<(int, int, StepType)>();
		foreach (KeyValuePair<string, StepType> alias in Aliases)
		{
			int num = normalizedQuestion.IndexOf(alias.Key, StringComparison.Ordinal);
			if (num >= 0)
			{
				list.Add((num, alias.Key.Length, alias.Value));
			}
		}
		StepType[] values = Enum.GetValues<StepType>();
		for (int i = 0; i < values.Length; i++)
		{
			StepType stepType = values[i];
			string text = Normalize(SplitPascalCase(stepType.ToString()));
			string text2 = Normalize(WorkflowEditorView.GetAssistantDisplayName(stepType));
			foreach (string item in new string[2] { text, text2 }.Distinct())
			{
				int num2 = normalizedQuestion.IndexOf(item, StringComparison.Ordinal);
				if (num2 >= 0)
				{
					list.Add((num2, item.Length, stepType));
				}
			}
		}
		return (from item in list
			orderby item.Item1, item.Item2 descending
			select item.Item3).Distinct().ToList();
	}

	private static string SplitPascalCase(string value)
	{
		return Regex.Replace(value, "([a-z0-9])([A-Z])", "$1 $2");
	}

	private static bool ContainsAll(string text, params string[] terms)
	{
		return terms.All(text.Contains);
	}

	private static bool IsActionHelpQuestion(string text)
	{
		if (!text.Contains("cach dung") && !text.Contains("thong so") && !text.Contains("huong dan"))
		{
			return text.Contains("dung nhu nao");
		}
		return true;
	}

	private static bool IsExcelCopyRequest(string text)
	{
		if (text.Contains("excel"))
		{
			if (!text.Contains("sao chep") && !text.Contains("copy") && !text.Contains("chuyen sang") && !text.Contains("ghi sang") && !text.Contains("paste ra"))
			{
				if (text.Contains("doc"))
				{
					if (!text.Contains("ghi"))
					{
						return text.Contains("xuat");
					}
					return true;
				}
				return false;
			}
			return true;
		}
		return false;
	}

	private static bool IsWorkflowRequest(string text)
	{
		if (!text.Contains("tao job") && !text.Contains("sau do") && !text.Contains("roi"))
		{
			return text.Contains("tiep theo");
		}
		return true;
	}

	private static bool IsFollowUpQuestion(string text)
	{
		if (!IsActionHelpQuestion(text) && !text.Contains("action nay") && !text.Contains("cai nay") && !text.Contains("ket qua luu o dau"))
		{
			return text.Contains("dung tiep");
		}
		return true;
	}

	private static string FormatValue(object? value)
	{
		if (!string.IsNullOrWhiteSpace(value?.ToString()))
		{
			return value.ToString();
		}
		return "(để trống)";
	}

	private static string Normalize(string value)
	{
		string text = value.Normalize(NormalizationForm.FormD);
		StringBuilder stringBuilder = new StringBuilder(text.Length);
		string text2 = text;
		foreach (char c in text2)
		{
			if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
			{
				StringBuilder stringBuilder2 = stringBuilder;
				bool flag = ((c == 'Đ' || c == 'đ') ? true : false);
				stringBuilder2.Append(flag ? 'd' : char.ToLowerInvariant(c));
			}
		}
		return Regex.Replace(stringBuilder.ToString(), "\\s+", " ").Trim();
	}

	private static Dictionary<string, string> ParseHeaders(string headersJson)
	{
		Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		if (string.IsNullOrWhiteSpace(headersJson))
		{
			return dictionary;
		}
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(headersJson);
			if (jsonDocument.RootElement.ValueKind == JsonValueKind.Object)
			{
				foreach (JsonProperty item in jsonDocument.RootElement.EnumerateObject())
				{
					if (!string.IsNullOrWhiteSpace(item.Name))
					{
						dictionary[item.Name] = ((item.Value.ValueKind == JsonValueKind.String) ? (item.Value.GetString() ?? "") : item.Value.ToString());
					}
				}
				return dictionary;
			}
		}
		catch
		{
		}
		string text = headersJson.Trim();
		if (text.StartsWith("{") && text.EndsWith("}"))
		{
			text = text.Substring(1, text.Length - 2).Trim();
		}
		if (!text.Contains(":"))
		{
			dictionary["Content-Type"] = "application/json";
			dictionary["x-api-key"] = text;
			dictionary["Authorization"] = "Bearer " + text;
		}
		else
		{
			string[] array = text.Split('\n');
			foreach (string text2 in array)
			{
				int num = text2.IndexOf(':');
				if (num > 0)
				{
					string text3 = text2.Substring(0, num).Trim();
					string value = text2.Substring(num + 1).Trim();
					if (!string.IsNullOrEmpty(text3))
					{
						dictionary[text3] = value;
					}
				}
			}
		}
		return dictionary;
	}

	internal static string ExtractApiResult(string responseBody)
	{
		if (string.IsNullOrWhiteSpace(responseBody))
		{
			return responseBody;
		}
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(responseBody);
			if (TryFindMessageText(jsonDocument.RootElement, out string value))
			{
				return value;
			}
			if (TryFindPreferredText(jsonDocument.RootElement, out string value2))
			{
				return value2;
			}
			if (TryFindLongestText(jsonDocument.RootElement, null, out string value3))
			{
				return value3;
			}
		}
		catch (JsonException)
		{
		}
		return responseBody;
	}

	private static bool TryFindMessageText(JsonElement element, out string value)
	{
		value = "";
		if (element.ValueKind == JsonValueKind.Object)
		{
			if (TryGetProperty(element, "message", out var value2))
			{
				if (value2.ValueKind == JsonValueKind.String)
				{
					value = value2.GetString() ?? "";
					return true;
				}
				if (value2.ValueKind == JsonValueKind.Object && TryGetProperty(value2, "text", out var value3) && value3.ValueKind == JsonValueKind.String)
				{
					value = value3.GetString() ?? "";
					return true;
				}
			}
			foreach (JsonProperty item in element.EnumerateObject())
			{
				if (TryFindMessageText(item.Value, out value))
				{
					return true;
				}
			}
		}
		else if (element.ValueKind == JsonValueKind.Array)
		{
			foreach (JsonElement item2 in element.EnumerateArray())
			{
				if (TryFindMessageText(item2, out value))
				{
					return true;
				}
			}
		}
		return false;
	}

	private static bool TryFindPreferredText(JsonElement element, out string value)
	{
		value = "";
		if (element.ValueKind == JsonValueKind.Object)
		{
			string[] array = new string[5] { "text", "answer", "result", "content", "output" };
			foreach (string name in array)
			{
				if (TryGetProperty(element, name, out var value2) && value2.ValueKind == JsonValueKind.String)
				{
					value = value2.GetString() ?? "";
					return true;
				}
			}
			foreach (JsonProperty item in element.EnumerateObject())
			{
				if (TryFindPreferredText(item.Value, out value))
				{
					return true;
				}
			}
		}
		else if (element.ValueKind == JsonValueKind.Array)
		{
			foreach (JsonElement item2 in element.EnumerateArray())
			{
				if (TryFindPreferredText(item2, out value))
				{
					return true;
				}
			}
		}
		return false;
	}

	private static bool TryFindLongestText(JsonElement element, string? propertyName, out string value)
	{
		value = "";
		if (element.ValueKind == JsonValueKind.String)
		{
			string text = element.GetString()?.Trim() ?? "";
			if (!IsMetadataProperty(propertyName) && text.Length > 0)
			{
				value = text;
				return true;
			}
			return false;
		}
		if (element.ValueKind == JsonValueKind.Object)
		{
			foreach (JsonProperty item in element.EnumerateObject())
			{
				if (TryFindLongestText(item.Value, item.Name, out string value2) && value2.Length > value.Length)
				{
					value = value2;
				}
			}
		}
		else if (element.ValueKind == JsonValueKind.Array)
		{
			foreach (JsonElement item2 in element.EnumerateArray())
			{
				if (TryFindLongestText(item2, propertyName, out string value3) && value3.Length > value.Length)
				{
					value = value3;
				}
			}
		}
		return value.Length > 0;
	}

	private static bool IsMetadataProperty(string? propertyName)
	{
		if (propertyName == null)
		{
			return false;
		}
		if (!propertyName.Equals("id", StringComparison.OrdinalIgnoreCase) && !propertyName.EndsWith("_id", StringComparison.OrdinalIgnoreCase) && !propertyName.Equals("timestamp", StringComparison.OrdinalIgnoreCase) && !propertyName.Equals("sender", StringComparison.OrdinalIgnoreCase) && !propertyName.Equals("sender_name", StringComparison.OrdinalIgnoreCase) && !propertyName.Equals("status", StringComparison.OrdinalIgnoreCase) && !propertyName.Equals("type", StringComparison.OrdinalIgnoreCase) && !propertyName.Equals("warning", StringComparison.OrdinalIgnoreCase) && !propertyName.Equals("error", StringComparison.OrdinalIgnoreCase) && !propertyName.Equals("duration", StringComparison.OrdinalIgnoreCase))
		{
			return propertyName.Equals("timedelta", StringComparison.OrdinalIgnoreCase);
		}
		return true;
	}

	private static bool TryGetProperty(JsonElement element, string name, out JsonElement value)
	{
		foreach (JsonProperty item in element.EnumerateObject())
		{
			if (item.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
			{
				value = item.Value;
				return true;
			}
		}
		value = default(JsonElement);
		return false;
	}

	internal static bool TrySelectJsonPath(JsonElement root, string path, out JsonElement selected, out string error)
	{
		selected = root;
		error = "";
		if (string.IsNullOrWhiteSpace(path) || path[0] != '$')
		{
			error = "Path must start with '$'";
			return false;
		}
		int num = 1;
		while (num < path.Length)
		{
			if (path[num] == '.')
			{
				num++;
				int num2 = num;
				while (true)
				{
					bool flag = num < path.Length;
					if (flag)
					{
						char c = path[num];
						bool flag2 = ((c == '.' || c == '[') ? true : false);
						flag = !flag2;
					}
					if (!flag)
					{
						break;
					}
					num++;
				}
				if (num == num2)
				{
					error = $"Missing property name at position {num2}";
					return false;
				}
				int num3 = num2;
				string text = path.Substring(num3, num - num3);
				if (selected.ValueKind != JsonValueKind.Object || !selected.TryGetProperty(text, out selected))
				{
					error = "Property '" + text + "' was not found";
					return false;
				}
				continue;
			}
			if (path[num] == '[')
			{
				int num4 = path.IndexOf(']', num + 1);
				if (num4 >= 0)
				{
					int num3 = num + 1;
					if (int.TryParse(path.Substring(num3, num4 - num3), out var result) && result >= 0)
					{
						if (selected.ValueKind != JsonValueKind.Array || result >= selected.GetArrayLength())
						{
							error = $"Array index [{result}] was not found";
							return false;
						}
						selected = selected[result];
						num = num4 + 1;
						continue;
					}
				}
				error = $"Invalid array index at position {num}";
				return false;
			}
			error = $"Unexpected character '{path[num]}' at position {num}";
			return false;
		}
		return true;
	}
}
