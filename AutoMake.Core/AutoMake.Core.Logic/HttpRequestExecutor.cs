using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Core.Logic;

public class HttpRequestExecutor(IVariableService variables) : IStepExecutor
{
	private static readonly SocketsHttpHandler _httpHandler = new SocketsHttpHandler
	{
		PooledConnectionLifetime = TimeSpan.FromMinutes(2.0),
		PooledConnectionIdleTimeout = TimeSpan.FromSeconds(15.0),
		ConnectTimeout = TimeSpan.FromSeconds(15.0),
		EnableMultipleHttp2Connections = true,
		SslOptions = new SslClientAuthenticationOptions
		{
			RemoteCertificateValidationCallback = (object sender, X509Certificate? certificate, X509Chain? chain, SslPolicyErrors sslPolicyErrors) => true
		}
	};

	private static readonly HttpClient _http = new HttpClient(_httpHandler)
	{
		Timeout = Timeout.InfiniteTimeSpan
	};

	public StepType SupportedType => StepType.HttpRequest;

	public static Func<string, string, string, int, int?, int?, IHttpProcessingPopup?>? ProcessingPopupFactory { get; set; }

	public static Action<string, string, string, int, CancellationToken>? StreamTokenHandler { get; set; }

	public static Action<string>? FocusWindowHandler { get; set; }

	public static Action<int, int>? ClickTargetHandler { get; set; }

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		string url = Resolve(step, "url").Trim().Trim('\'', '"');
		string method = Resolve(step, "method", "GET").ToUpperInvariant().Trim().Trim('\'', '"');
		string text = Resolve(step, "authType", "None").Trim();
		string text2 = Resolve(step, "authValue").Trim().Trim('\'', '"');
		string text3 = Resolve(step, "authHeader", "X-API-Key").Trim().Trim('\'', '"');
		string text4 = Resolve(step, "contentType", "application/json");
		string text5 = ResolveBody(step, text4);
		string headersJson = Resolve(step, "headers");
		string outBody = Resolve(step, "outputBody", "responseBody");
		string outStatus = Resolve(step, "outputStatus", "responseStatus");
		string responseJsonPath = Resolve(step, "responseJsonPath");
		string fallback = Resolve(step, "jsonPathOutput", "apiResult");
		string fallback2 = Resolve(step, "resultMode", "AutoExtract");
		string streamMode = Resolve(step, "streamMode", "PasteRichFormat");
		string text6 = Resolve(step, "enableStreaming");
		bool enableStreaming = (string.IsNullOrWhiteSpace(text6) ? (streamMode.Equals("TypeText", StringComparison.OrdinalIgnoreCase) || streamMode.Equals("LivePopup", StringComparison.OrdinalIgnoreCase)) : text6.Equals("true", StringComparison.OrdinalIgnoreCase));
		string text7 = Resolve(step, "streamTargetPositionMode", "Caret");
		string streamTargetWindow = Resolve(step, "streamTargetWindow");
		string streamTokenPath = Resolve(step, "streamTokenJsonPath");
		int result;
		int streamDelayMs = (int.TryParse(Resolve(step, "streamDelayMs", "0"), out result) ? Math.Max(0, result) : 0);
		int result2;
		int? streamX = (int.TryParse(Resolve(step, "streamX"), out result2) ? new int?(result2) : ((int?)null));
		int result3;
		int? streamY = (int.TryParse(Resolve(step, "streamY"), out result3) ? new int?(result3) : ((int?)null));
		bool shouldClickCoordinate = text7.Equals("Coordinate", StringComparison.OrdinalIgnoreCase) && streamX.HasValue && streamY.HasValue && (streamX.Value > 0 || streamY.Value > 0);
		string parseMode = Resolve(step, "parseMode", fallback2);
		string outputVar = Resolve(step, "outputVariable", fallback).Trim();
		string jsonPaths = Resolve(step, "jsonPaths", responseJsonPath);
		string fieldNames = Resolve(step, "fieldNames", "text, answer, result, content, output");
		string regexPattern = Resolve(step, "regexPattern");
		int result4;
		int regexGroup = ((!int.TryParse(Resolve(step, "regexGroup", "1"), out result4)) ? 1 : result4);
		string pythonCode = Resolve(step, "pythonCode");
		string pythonExecutable = Resolve(step, "pythonExecutable", "python");
		int result5;
		int pythonTimeoutSeconds = (int.TryParse(Resolve(step, "pythonTimeoutSeconds", "30"), out result5) ? result5 : 30);
		string text8 = Resolve(step, "timeoutMs");
		if (string.IsNullOrWhiteSpace(text8))
		{
			text8 = Resolve(step, "_timeout");
		}
		int timeoutMs = ParseTimeoutMs(text8, step.TimeoutMs);
		bool flag = !Resolve(step, "showProcessingPopup", "true").Equals("false", StringComparison.OrdinalIgnoreCase);
		int delayAfterMs = 0;
		if (step.Parameters.TryGetValue("_delayAfterMs", out object value) && int.TryParse(value?.ToString(), out var result6))
		{
			delayAfterMs = Math.Max(0, result6);
		}
		if (string.IsNullOrWhiteSpace(url))
		{
			return StepResult.Fail(step.Id, step.Name, "URL is required");
		}
		if (!enableStreaming)
		{
			if (url.Contains("stream=true", StringComparison.OrdinalIgnoreCase))
			{
				url = url.Replace("stream=true", "stream=false", StringComparison.OrdinalIgnoreCase);
			}
			if (!string.IsNullOrWhiteSpace(text5) && text5.Contains("\"stream\": true", StringComparison.OrdinalIgnoreCase))
			{
				text5 = Regex.Replace(text5, "\"stream\"\\s*:\\s*true", "\"stream\": false", RegexOptions.IgnoreCase);
			}
		}
		if (!Uri.TryCreate(url, UriKind.Absolute, out Uri result7) || (result7.Scheme != Uri.UriSchemeHttp && result7.Scheme != Uri.UriSchemeHttps))
		{
			return StepResult.Fail(step.Id, step.Name, "URL must be an absolute HTTP or HTTPS address");
		}
		if (timeoutMs <= 0)
		{
			return StepResult.Fail(step.Id, step.Name, "Timeout must be greater than 0 ms");
		}
		if ((!string.IsNullOrWhiteSpace(responseJsonPath) || !string.IsNullOrWhiteSpace(jsonPaths)) && string.IsNullOrWhiteSpace(outputVar))
		{
			return StepResult.Fail(step.Id, step.Name, "JSON Path output variable is required");
		}
		string key = parseMode;
		bool flag2;
		switch (key)
		{
		case "AutoExtract":
		case "JsonPaths":
		case "FieldNames":
		case "Regex":
		case "Python":
		case "RawResponse":
			flag2 = true;
			break;
		default:
			flag2 = false;
			break;
		}
		if (!flag2)
		{
			return StepResult.Fail(step.Id, step.Name, "Unsupported API parse mode: '" + parseMode + "'");
		}
		switch (text)
		{
		case "None":
		case "BearerToken":
		case "ApiKey":
		case "BasicAuth":
			flag2 = true;
			break;
		default:
			flag2 = false;
			break;
		}
		if (!flag2)
		{
			return StepResult.Fail(step.Id, step.Name, "Unsupported authentication type: '" + text + "'");
		}
		if (text == "BearerToken" && string.IsNullOrWhiteSpace(text2))
		{
			return StepResult.Fail(step.Id, step.Name, "Bearer token is required");
		}
		if (text == "ApiKey" && (string.IsNullOrWhiteSpace(text3) || string.IsNullOrWhiteSpace(text2)))
		{
			return StepResult.Fail(step.Id, step.Name, "API key header and value are required");
		}
		if (text == "BasicAuth" && !text2.Contains(':'))
		{
			return StepResult.Fail(step.Id, step.Name, "Basic Auth value must use the format user:password");
		}
		flag2 = !string.IsNullOrWhiteSpace(text5);
		if (flag2)
		{
			key = method;
			bool flag3 = ((key == "GET" || key == "HEAD") ? true : false);
			flag2 = !flag3;
		}
		if (flag2 && !MediaTypeHeaderValue.TryParse(text4, out MediaTypeHeaderValue _))
		{
			return StepResult.Fail(step.Id, step.Name, "Invalid Content-Type: '" + text4 + "'");
		}
		Dictionary<string, string> dictionary;
		try
		{
			dictionary = ParseHeaders(headersJson);
		}
		catch (JsonException ex)
		{
			return StepResult.Fail(step.Id, step.Name, "Invalid headers JSON: " + ex.Message);
		}
		using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
		cts.CancelAfter(timeoutMs);
		IHttpProcessingPopup popup = null;
		if (flag && ProcessingPopupFactory != null)
		{
			try
			{
				popup = ProcessingPopupFactory(method, url, step.Name, delayAfterMs, streamX, streamY);
			}
			catch
			{
			}
		}
		try
		{
			using HttpRequestMessage request = new HttpRequestMessage(new HttpMethod(method), result7);
			switch (text)
			{
			case "BearerToken":
				request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", text2);
				break;
			case "ApiKey":
				request.Headers.TryAddWithoutValidation(text3, text2);
				break;
			case "BasicAuth":
			{
				string parameter = Convert.ToBase64String(Encoding.UTF8.GetBytes(text2));
				request.Headers.Authorization = new AuthenticationHeaderValue("Basic", parameter);
				break;
			}
			}
			if (!string.IsNullOrWhiteSpace(text5) && method != "GET" && method != "HEAD")
			{
				request.Content = new StringContent(text5, Encoding.UTF8, text4);
			}
			string value2;
			foreach (KeyValuePair<string, string> item in dictionary)
			{
				item.Deconstruct(out key, out value2);
				string text9 = key;
				string text10 = value2;
				if (text9.Equals("Content-Type", StringComparison.OrdinalIgnoreCase))
				{
					if (request.Content == null)
					{
						request.Content = new ByteArrayContent(Array.Empty<byte>());
					}
					if (!MediaTypeHeaderValue.TryParse(text10, out MediaTypeHeaderValue parsedValue2))
					{
						return StepResult.Fail(step.Id, step.Name, "Invalid Content-Type header: '" + text10 + "'");
					}
					request.Content.Headers.ContentType = parsedValue2;
				}
				else if (!request.Headers.TryAddWithoutValidation(text9, text10) && !(request.Content?.Headers.TryAddWithoutValidation(text9, text10) ?? false))
				{
					return StepResult.Fail(step.Id, step.Name, "Header is not valid for this request: '" + text9 + "'");
				}
			}
			string reasonPhrase = null;
			bool firstTokenTyped = false;
			StringBuilder fullAccumulatedText = new StringBuilder();
			int debugLinesCount = 0;
			string breakReason = null;
			string errorDetail = "";
			int statusCode;
			bool ok;
			string responseBody;
			if (enableStreaming)
			{
				using HttpResponseMessage response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cts.Token);
				statusCode = (int)response.StatusCode;
				ok = response.IsSuccessStatusCode;
				reasonPhrase = response.ReasonPhrase;
				if (!ok)
				{
					try
					{
						using CancellationTokenSource errCts = new CancellationTokenSource(TimeSpan.FromSeconds(3.0));
						value2 = await response.Content.ReadAsStringAsync(errCts.Token);
						responseBody = value2;
					}
					catch
					{
						responseBody = "";
					}
					switch (statusCode)
					{
					case 503:
						errorDetail = " — Máy chủ AI đang tạm thời không khả dụng (503 Service Unavailable / Quá tải container). Vui lòng thử lại sau.";
						break;
					case 502:
						errorDetail = " — Cổng kết nối AI không nhận được phản hồi từ backend (502 Bad Gateway).";
						break;
					case 504:
						errorDetail = " — Cổng kết nối AI quá thời gian chờ từ backend (504 Gateway Timeout).";
						break;
					case 401:
					case 403:
						errorDetail = " — Lỗi xác thực hoặc không có quyền truy cập (API Key không hợp lệ).";
						break;
					default:
						if (!string.IsNullOrWhiteSpace(responseBody) && responseBody.Length < 300)
						{
							errorDetail = " — " + responseBody.Trim();
						}
						break;
					}
					if (popup != null)
					{
						popup.ReportResult(statusCode, isSuccess: false, sw.ElapsedMilliseconds, $"HTTP {statusCode}: {reasonPhrase}{errorDetail}");
						await popup.WaitForCompletionAsync(0, ct);
					}
					StepResult stepResult = StepResult.Fail(step.Id, step.Name, $"HTTP {statusCode}: {reasonPhrase}{errorDetail}");
					stepResult.Outputs[outBody] = responseBody;
					stepResult.Outputs[outStatus] = statusCode.ToString();
					if (popup != null)
					{
						stepResult.Outputs["_delayHandled"] = "true";
					}
					return stepResult;
				}
				MediaTypeHeaderValue? contentType = response.Content.Headers.ContentType;
				if (contentType == null || contentType.MediaType?.Equals("text/event-stream", StringComparison.OrdinalIgnoreCase) != true)
				{
					value2 = await response.Content.ReadAsStringAsync(cts.Token);
					responseBody = value2;
				}
				else
				{
					using Stream stream = await response.Content.ReadAsStreamAsync(cts.Token);
					using StreamReader reader = new StreamReader(stream, Encoding.UTF8);
					StringBuilder fullRawBody = new StringBuilder();
					string lastCumulativeText = "";
					bool receivedAnyLine = false;
					try
					{
						while (true)
						{
							ct.ThrowIfCancellationRequested();
							string text11;
							if (!receivedAnyLine)
							{
								int firstLineTimeoutMs = Math.Min(20000, timeoutMs);
								using CancellationTokenSource errCts = CancellationTokenSource.CreateLinkedTokenSource(cts.Token);
								errCts.CancelAfter(firstLineTimeoutMs);
								try
								{
									text11 = await reader.ReadLineAsync(errCts.Token);
								}
								catch (OperationCanceledException) when (!cts.IsCancellationRequested && !ct.IsCancellationRequested)
								{
									throw new TimeoutException($"Máy chủ AI đã mở kết nối luồng (SSE) nhưng không truyền bất kỳ dữ liệu nào sau {firstLineTimeoutMs / 1000}s (Cổng kết nối hoặc máy chủ AI đang bị quá tải/không phản hồi). Hãy thử lại hoặc chuyển sang chế độ không stream (stream=false).");
								}
							}
							else
							{
								text11 = await reader.ReadLineAsync(cts.Token);
							}
							if (text11 == null)
							{
								break;
							}
							receivedAnyLine = true;
							fullRawBody.AppendLine(text11);
							debugLinesCount++;
							string text12 = text11.Trim();
							if (text12.Equals("data: [DONE]", StringComparison.OrdinalIgnoreCase) || text12.Equals("[DONE]", StringComparison.OrdinalIgnoreCase) || text12.StartsWith("data: [DONE]", StringComparison.OrdinalIgnoreCase) || text12.Equals("event: done", StringComparison.OrdinalIgnoreCase) || text12.Equals("event: close", StringComparison.OrdinalIgnoreCase) || text12.Contains("\"event\": \"end\"") || text12.Contains("\"event\":\"end\"") || text12.Contains("\"finish_reason\": \"stop\"") || text12.Contains("\"finish_reason\":\"stop\"") || text12.Contains("\"finish_reason\": \"length\"") || text12.Contains("\"finish_reason\":\"length\"") || text12.Contains("\"event\": \"message_end\"") || text12.Contains("\"event\":\"message_end\"") || text12.Contains("\"event\": \"workflow_finished\"") || text12.Contains("\"event\":\"workflow_finished\"") || (text12.Contains("\"sender\": \"Machine\"") && text12.Contains("\"state\": \"complete\"")) || text12.Contains("\"status\": \"completed\"") || text12.Contains("\"status\":\"completed\""))
							{
								breakReason = "break on marker: '" + text11.Substring(0, Math.Min(60, text11.Length)) + "'";
								string value3 = ExtractStreamToken(text11, streamTokenPath);
								if (!string.IsNullOrEmpty(value3))
								{
									fullAccumulatedText.Clear();
									fullAccumulatedText.Append(value3);
								}
								break;
							}
							string text13 = ExtractStreamToken(text11, streamTokenPath);
							if (string.IsNullOrEmpty(text13))
							{
								continue;
							}
							ct.ThrowIfCancellationRequested();
							string tokenToType;
							if (!string.IsNullOrEmpty(lastCumulativeText) && text13.StartsWith(lastCumulativeText))
							{
								tokenToType = text13.Substring(lastCumulativeText.Length);
								lastCumulativeText = text13;
								fullAccumulatedText.Clear();
								fullAccumulatedText.Append(text13);
							}
							else if (text13.Length > lastCumulativeText.Length && lastCumulativeText.Length > 0 && text13.Contains(lastCumulativeText))
							{
								tokenToType = text13.Substring(lastCumulativeText.Length);
								lastCumulativeText = text13;
								fullAccumulatedText.Clear();
								fullAccumulatedText.Append(text13);
							}
							else
							{
								tokenToType = text13;
								lastCumulativeText += text13;
								fullAccumulatedText.Append(text13);
							}
							if (string.IsNullOrEmpty(tokenToType))
							{
								continue;
							}
							if (!firstTokenTyped)
							{
								tokenToType = tokenToType.TrimStart('\r', '\n');
								if (string.IsNullOrEmpty(tokenToType))
								{
									continue;
								}
								popup?.NotifyStreaming();
								if (streamMode.Equals("TypeText", StringComparison.OrdinalIgnoreCase))
								{
									if (!string.IsNullOrWhiteSpace(streamTargetWindow))
									{
										FocusWindowHandler?.Invoke(streamTargetWindow);
										await Task.Delay(150, ct);
									}
									if (shouldClickCoordinate)
									{
										ClickTargetHandler?.Invoke(streamX.Value, streamY.Value);
										await Task.Delay(100, ct);
									}
								}
								firstTokenTyped = true;
							}
							ct.ThrowIfCancellationRequested();
							if (streamMode.Equals("TypeText", StringComparison.OrdinalIgnoreCase) || streamMode.Equals("LivePopup", StringComparison.OrdinalIgnoreCase))
							{
								StreamTokenHandler?.Invoke(tokenToType, streamMode, streamTargetWindow, streamDelayMs, ct);
							}
							if (streamDelayMs > 0 && streamMode.Equals("TypeText", StringComparison.OrdinalIgnoreCase))
							{
								await Task.Delay(streamDelayMs, ct);
							}
						}
					}
					catch (OperationCanceledException) when (!ct.IsCancellationRequested && (fullAccumulatedText.Length > 0 || fullRawBody.Length > 0))
					{
						if (fullAccumulatedText.Length == 0 && fullRawBody.Length > 0)
						{
							string value4 = ExtractApiResult(fullRawBody.ToString());
							if (!string.IsNullOrWhiteSpace(value4))
							{
								fullAccumulatedText.Append(value4);
							}
						}
					}
					responseBody = ((fullAccumulatedText.Length > 0) ? fullAccumulatedText.ToString() : fullRawBody.ToString());
				}
			}
			else
			{
				using HttpResponseMessage response = await _http.SendAsync(request, cts.Token);
				value2 = await response.Content.ReadAsStringAsync(cts.Token);
				responseBody = value2;
				statusCode = (int)response.StatusCode;
				ok = response.IsSuccessStatusCode;
				reasonPhrase = response.ReasonPhrase;
			}
			if (!string.IsNullOrEmpty(outBody))
			{
				variables.Set(outBody, responseBody);
			}
			if (!string.IsNullOrEmpty(outStatus))
			{
				variables.Set(outStatus, statusCode.ToString());
			}
			if (!string.IsNullOrWhiteSpace(outBody) && !string.IsNullOrWhiteSpace(responseBody))
			{
				try
				{
					using JsonDocument jsonDocument = JsonDocument.Parse(responseBody);
					if (jsonDocument.RootElement.ValueKind == JsonValueKind.Object)
					{
						foreach (JsonProperty item2 in jsonDocument.RootElement.EnumerateObject())
						{
							variables.Set(outBody + "." + item2.Name, item2.Value.ToString());
						}
					}
				}
				catch
				{
				}
			}
			errorDetail = "";
			if (!ok)
			{
				switch (statusCode)
				{
				case 503:
					errorDetail = " — Máy chủ AI đang tạm thời không khả dụng (503 Service Unavailable / Quá tải container). Vui lòng thử lại sau.";
					break;
				case 502:
					errorDetail = " — Cổng kết nối AI không nhận được phản hồi từ backend (502 Bad Gateway).";
					break;
				case 504:
					errorDetail = " — Cổng kết nối AI quá thời gian chờ từ backend (504 Gateway Timeout).";
					break;
				case 401:
				case 403:
					errorDetail = " — Lỗi xác thực hoặc không có quyền truy cập (API Key không hợp lệ).";
					break;
				default:
					if (!string.IsNullOrWhiteSpace(responseBody) && responseBody.Length < 300)
					{
						errorDetail = " — " + responseBody.Trim();
					}
					break;
				}
			}
			string parsedResult;
			if (ok)
			{
				if (enableStreaming && fullAccumulatedText.Length > 0)
				{
					parsedResult = fullAccumulatedText.ToString();
				}
				else
				{
					string text14 = ((!string.IsNullOrWhiteSpace(parseMode)) ? parseMode : "AutoExtract");
					string text15 = ((!string.IsNullOrWhiteSpace(jsonPaths)) ? jsonPaths : responseJsonPath);
					if (!string.IsNullOrWhiteSpace(text15) && text14 == "AutoExtract" && !step.Parameters.ContainsKey("parseMode"))
					{
						text14 = "JsonPaths";
					}
					if (!(text14 == "Python"))
					{
						parsedResult = ((!ApiResponseParser.TryParse(responseBody, text14, text15, fieldNames, regexPattern, regexGroup, out string result8, out value2)) ? ExtractApiResult(responseBody) : result8);
					}
					else
					{
						(bool, string, string) tuple = await PythonResponseParser.ExecuteAsync(responseBody, pythonCode, pythonExecutable, pythonTimeoutSeconds, cts.Token);
						if (!tuple.Item1)
						{
							return StepResult.Fail(step.Id, step.Name, "Python parse error: " + tuple.Item3);
						}
						parsedResult = tuple.Item2;
					}
				}
			}
			else
			{
				parsedResult = responseBody;
			}
			string targetOutputVar = ((!string.IsNullOrWhiteSpace(outputVar)) ? outputVar : "apiResult");
			variables.Set(targetOutputVar, parsedResult);
			if (targetOutputVar != "apiResult")
			{
				variables.Set("apiResult", parsedResult);
			}
			if (ok && (enableStreaming || !string.IsNullOrWhiteSpace(streamMode)))
			{
				string lastCumulativeText = ((!string.IsNullOrWhiteSpace(parsedResult)) ? parsedResult : responseBody);
				if (!string.IsNullOrWhiteSpace(lastCumulativeText))
				{
					lastCumulativeText = lastCumulativeText.TrimStart('\r', '\n');
					if (streamMode.Equals("PasteRichFormat", StringComparison.OrdinalIgnoreCase))
					{
						if (!string.IsNullOrWhiteSpace(streamTargetWindow))
						{
							FocusWindowHandler?.Invoke(streamTargetWindow);
							await Task.Delay(150, ct);
						}
						if (shouldClickCoordinate)
						{
							ClickTargetHandler?.Invoke(streamX.Value, streamY.Value);
							await Task.Delay(100, ct);
						}
						StreamTokenHandler?.Invoke(lastCumulativeText, "PasteRichFormat", streamTargetWindow, streamDelayMs, ct);
					}
					else if (streamMode.Equals("TypeText", StringComparison.OrdinalIgnoreCase) && !firstTokenTyped)
					{
						if (!string.IsNullOrWhiteSpace(streamTargetWindow))
						{
							FocusWindowHandler?.Invoke(streamTargetWindow);
							await Task.Delay(150, ct);
						}
						if (shouldClickCoordinate)
						{
							ClickTargetHandler?.Invoke(streamX.Value, streamY.Value);
							await Task.Delay(100, ct);
						}
						StreamTokenHandler?.Invoke(lastCumulativeText, "TypeText", streamTargetWindow, streamDelayMs, ct);
					}
					else if (streamMode.Equals("LivePopup", StringComparison.OrdinalIgnoreCase) && !firstTokenTyped)
					{
						StreamTokenHandler?.Invoke(lastCumulativeText, "LivePopup", streamTargetWindow, streamDelayMs, ct);
					}
				}
			}
			StepResult result9 = (ok ? StepResult.Ok(step.Id, step.Name, sw.Elapsed) : StepResult.Fail(step.Id, step.Name, $"HTTP {statusCode}: {reasonPhrase}{errorDetail}"));
			result9.Outputs[outBody] = responseBody;
			result9.Outputs[outStatus] = statusCode.ToString();
			result9.Outputs["message"] = parsedResult;
			result9.Outputs[targetOutputVar] = parsedResult;
			result9.Outputs["apiResult"] = parsedResult;
			result9.Outputs["_debug"] = $"[HttpRequest] {method} {url} → {statusCode} ({sw.ElapsedMilliseconds}ms, lines={debugLinesCount}, break={breakReason ?? "EOF"})";
			if (popup != null)
			{
				popup.ReportResult(statusCode, ok, sw.ElapsedMilliseconds, ok ? null : reasonPhrase);
				await popup.WaitForCompletionAsync(delayAfterMs, ct);
				result9.Outputs["_delayHandled"] = "true";
			}
			return result9;
		}
		catch (TimeoutException ex4)
		{
			if (popup != null)
			{
				popup.ReportResult(408, isSuccess: false, sw.ElapsedMilliseconds, ex4.Message);
				await popup.WaitForCompletionAsync(0, ct);
			}
			StepResult stepResult2 = StepResult.Fail(step.Id, step.Name, ex4.Message);
			if (popup != null)
			{
				stepResult2.Outputs["_delayHandled"] = "true";
			}
			return stepResult2;
		}
		catch (OperationCanceledException) when (!ct.IsCancellationRequested)
		{
			if (popup != null)
			{
				popup.ReportResult(408, isSuccess: false, sw.ElapsedMilliseconds, $"Request timed out after {timeoutMs}ms");
				await popup.WaitForCompletionAsync(0, ct);
			}
			StepResult stepResult3 = StepResult.Fail(step.Id, step.Name, $"Request timed out after {timeoutMs}ms");
			if (popup != null)
			{
				stepResult3.Outputs["_delayHandled"] = "true";
			}
			return stepResult3;
		}
		catch (HttpRequestException ex6)
		{
			if (popup != null)
			{
				popup.ReportResult(0, isSuccess: false, sw.ElapsedMilliseconds, ex6.Message);
				await popup.WaitForCompletionAsync(0, ct);
			}
			StepResult stepResult4 = StepResult.Fail(step.Id, step.Name, "HTTP request failed: " + ex6.Message, ex6);
			if (popup != null)
			{
				stepResult4.Outputs["_delayHandled"] = "true";
			}
			return stepResult4;
		}
		finally
		{
			popup?.Dispose();
		}
	}

	public static int ParseTimeoutMs(string? timeoutStr, int stepTimeoutMs)
	{
		if (string.IsNullOrWhiteSpace(timeoutStr))
		{
			if (stepTimeoutMs <= 0)
			{
				return 60000;
			}
			return stepTimeoutMs;
		}
		string text = timeoutStr.Trim();
		if (text.EndsWith("ms", StringComparison.OrdinalIgnoreCase))
		{
			string text2 = text;
			if (int.TryParse(text2.Substring(0, text2.Length - 2).Trim(), out var result))
			{
				return result;
			}
		}
		else if (text.EndsWith("s", StringComparison.OrdinalIgnoreCase))
		{
			string text2 = text;
			if (double.TryParse(text2.Substring(0, text2.Length - 1).Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var result2))
			{
				return (int)Math.Round(result2 * 1000.0);
			}
		}
		if (int.TryParse(text, out var result3))
		{
			if (result3 <= 0)
			{
				return result3;
			}
			if (result3 <= 120)
			{
				return result3 * 1000;
			}
			return result3;
		}
		if (stepTimeoutMs <= 0)
		{
			return 60000;
		}
		return stepTimeoutMs;
	}

	private static Dictionary<string, string> ParseHeaders(string headersJson)
	{
		if (string.IsNullOrWhiteSpace(headersJson))
		{
			return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		}
		using JsonDocument jsonDocument = JsonDocument.Parse(headersJson);
		if (jsonDocument.RootElement.ValueKind != JsonValueKind.Object)
		{
			throw new JsonException("Headers must be a JSON object");
		}
		Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		foreach (JsonProperty item in jsonDocument.RootElement.EnumerateObject())
		{
			if (string.IsNullOrWhiteSpace(item.Name))
			{
				throw new JsonException("Header name cannot be empty");
			}
			dictionary[item.Name] = ((item.Value.ValueKind == JsonValueKind.String) ? (item.Value.GetString() ?? "") : item.Value.ToString());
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
		if (string.IsNullOrWhiteSpace(path))
		{
			error = "Path cannot be empty";
			return false;
		}
		path = path.Trim();
		if (path[0] != '$')
		{
			path = ((path[0] == '[') ? ("$" + path) : ("$." + path));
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
				string text = path;
				int num3 = num2;
				string text2 = text.Substring(num3, num - num3);
				if (selected.ValueKind != JsonValueKind.Object || !selected.TryGetProperty(text2, out selected))
				{
					error = "Property '" + text2 + "' was not found";
					return false;
				}
				continue;
			}
			if (path[num] == '[')
			{
				int num4 = path.IndexOf(']', num + 1);
				if (num4 >= 0)
				{
					string text3 = path;
					int num3 = num + 1;
					if (int.TryParse(text3.Substring(num3, num4 - num3), out var result) && result >= 0)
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

	private string Resolve(WorkflowStep step, string key, string fallback = "")
	{
		if (!step.Parameters.TryGetValue(key, out object value))
		{
			return fallback;
		}
		string template = value?.ToString() ?? fallback;
		return variables.Resolve(template);
	}

	private string ResolveBody(WorkflowStep step, string contentType)
	{
		if (!step.Parameters.TryGetValue("body", out object value) || value == null)
		{
			return "";
		}
		string text = value.ToString() ?? "";
		if (string.IsNullOrEmpty(text))
		{
			return "";
		}
		if (!contentType.Contains("json", StringComparison.OrdinalIgnoreCase) && (!text.TrimStart().StartsWith("{") || !text.TrimEnd().EndsWith("}")) && (!text.TrimStart().StartsWith("[") || !text.TrimEnd().EndsWith("]")))
		{
			return variables.Resolve(text);
		}
		return ResolveJsonBodyTemplate(text);
	}

	private string ResolveJsonBodyTemplate(string template)
	{
		return Regex.Replace(template, "\\{\\{\\s*(.*?)\\s*\\}\\}", delegate(Match match)
		{
			string text = match.Groups[1].Value.Trim();
			if (string.IsNullOrEmpty(text))
			{
				return "";
			}
			int num = 0;
			bool flag = false;
			for (int i = 0; i < match.Index; i++)
			{
				if (template[i] == '\\' && !flag)
				{
					flag = true;
				}
				else
				{
					if (template[i] == '"' && !flag)
					{
						num++;
					}
					flag = false;
				}
			}
			bool flag2 = num % 2 != 0;
			try
			{
				string text2 = variables.Resolve("{{" + text + "}}");
				if (flag2)
				{
					return EscapeForJsonString(text2);
				}
				return text2;
			}
			catch
			{
				return match.Value;
			}
		});
	}

	private static string EscapeForJsonString(string value)
	{
		if (string.IsNullOrEmpty(value))
		{
			return "";
		}
		StringBuilder stringBuilder = new StringBuilder(value.Length + 16);
		for (int i = 0; i < value.Length; i++)
		{
			char c = value[i];
			switch (c)
			{
			case '\\':
				stringBuilder.Append("\\\\");
				break;
			case '"':
				stringBuilder.Append("\\\"");
				break;
			case '\r':
				if (i + 1 < value.Length && value[i + 1] == '\n')
				{
					i++;
				}
				stringBuilder.Append("\\n");
				break;
			case '\n':
				stringBuilder.Append("\\n");
				break;
			case '\t':
				stringBuilder.Append("\\t");
				break;
			case '\b':
				stringBuilder.Append("\\b");
				break;
			case '\f':
				stringBuilder.Append("\\f");
				break;
			default:
				if (c < ' ')
				{
					stringBuilder.AppendFormat("\\u{0:x4}", (int)c);
				}
				else
				{
					stringBuilder.Append(c);
				}
				break;
			}
		}
		return stringBuilder.ToString();
	}

	public static string? ExtractStreamToken(string rawLine, string? customJsonPath = null)
	{
		if (string.IsNullOrWhiteSpace(rawLine))
		{
			return null;
		}
		string text = rawLine.Trim();
		if (text.Equals("data: [DONE]", StringComparison.OrdinalIgnoreCase) || text.Equals("[DONE]", StringComparison.OrdinalIgnoreCase))
		{
			return null;
		}
		if (text.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
		{
			text = text.Substring(5).Trim();
			if (string.IsNullOrWhiteSpace(text))
			{
				return null;
			}
		}
		if (text.StartsWith(":"))
		{
			return null;
		}
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(text);
			JsonElement rootElement = jsonDocument.RootElement;
			if (!string.IsNullOrWhiteSpace(customJsonPath) && TrySelectJsonPath(rootElement, customJsonPath, out JsonElement selected, out string _) && selected.ValueKind == JsonValueKind.String)
			{
				return selected.GetString();
			}
			if (rootElement.TryGetProperty("choices", out var value) && value.ValueKind == JsonValueKind.Array && value.GetArrayLength() > 0)
			{
				JsonElement jsonElement = value[0];
				if (jsonElement.TryGetProperty("delta", out var value2))
				{
					if (value2.TryGetProperty("content", out var value3) && value3.ValueKind == JsonValueKind.String)
					{
						return value3.GetString();
					}
					if (value2.TryGetProperty("text", out var value4) && value4.ValueKind == JsonValueKind.String)
					{
						return value4.GetString();
					}
				}
				if (jsonElement.TryGetProperty("text", out var value5) && value5.ValueKind == JsonValueKind.String)
				{
					return value5.GetString();
				}
			}
			if (rootElement.TryGetProperty("delta", out var value6) && value6.TryGetProperty("text", out var value7) && value7.ValueKind == JsonValueKind.String)
			{
				return value7.GetString();
			}
			if (rootElement.TryGetProperty("message", out var value8))
			{
				if (value8.TryGetProperty("content", out var value9) && value9.ValueKind == JsonValueKind.String)
				{
					return value9.GetString();
				}
				if (value8.TryGetProperty("text", out var value10) && value10.ValueKind == JsonValueKind.String)
				{
					return value10.GetString();
				}
			}
			if (rootElement.TryGetProperty("chunk", out var value11) && value11.ValueKind == JsonValueKind.String)
			{
				return value11.GetString();
			}
			if (rootElement.TryGetProperty("token", out var value12) && value12.ValueKind == JsonValueKind.String)
			{
				return value12.GetString();
			}
			if (rootElement.TryGetProperty("data", out var value13) && value13.ValueKind == JsonValueKind.Object)
			{
				bool flag = true;
				if (value13.TryGetProperty("sender", out var value14) && value14.ValueKind == JsonValueKind.String && string.Equals(value14.GetString(), "User", StringComparison.OrdinalIgnoreCase))
				{
					flag = false;
				}
				if (flag)
				{
					if (value13.TryGetProperty("text", out var value15) && value15.ValueKind == JsonValueKind.String)
					{
						string text2 = value15.GetString();
						if (text2 != null)
						{
							return text2;
						}
					}
					if (value13.TryGetProperty("result", out var value16) && TryFindMessageText(value16, out string value17) && !string.IsNullOrWhiteSpace(value17))
					{
						return value17;
					}
				}
			}
			if (TryFindMessageText(rootElement, out string value18) && !string.IsNullOrWhiteSpace(value18))
			{
				return value18;
			}
			if (rootElement.TryGetProperty("response", out var value19) && value19.ValueKind == JsonValueKind.String)
			{
				return value19.GetString();
			}
			if (rootElement.TryGetProperty("content", out var value20) && value20.ValueKind == JsonValueKind.String)
			{
				return value20.GetString();
			}
			if (rootElement.TryGetProperty("text", out var value21) && value21.ValueKind == JsonValueKind.String)
			{
				return value21.GetString();
			}
		}
		catch
		{
			if (!rawLine.StartsWith("event:", StringComparison.OrdinalIgnoreCase) && !rawLine.StartsWith("id:", StringComparison.OrdinalIgnoreCase) && !rawLine.StartsWith("retry:", StringComparison.OrdinalIgnoreCase))
			{
				return text;
			}
		}
		return null;
	}
}
