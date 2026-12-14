using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Ports;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Automation.Actions;

public sealed class SerialPortExecutor(IVariableService variables) : IStepExecutor
{
	private const int WholeRow = -1;

	private const int ColumnNotFound = -2;

	public StepType SupportedType => StepType.SerialPort;

	public static string[] GetAvailablePorts()
	{
		int result;
		return (from p in SerialPort.GetPortNames().Distinct<string>(StringComparer.OrdinalIgnoreCase)
			orderby (!p.StartsWith("COM", StringComparison.OrdinalIgnoreCase) || !int.TryParse(p.AsSpan(3), out result)) ? int.MaxValue : result
			select p).ThenBy<string, string>((string p) => p, StringComparer.OrdinalIgnoreCase).ToArray();
	}

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		string portName = Get(step, "portName", "");
		if (string.IsNullOrWhiteSpace(portName))
		{
			return StepResult.Fail(step.Id, step.Name, "Cần nhập tên cổng COM (ví dụ: COM3)");
		}
		if (!int.TryParse(Get(step, "baudRate", "9600"), out var result) || result <= 0)
		{
			return StepResult.Fail(step.Id, step.Name, "Baud rate không hợp lệ");
		}
		if (!int.TryParse(Get(step, "dataBits", "8"), out var result2))
		{
			result2 = 8;
		}
		if (!Enum.TryParse<Parity>(Get(step, "parity", "None"), ignoreCase: true, out var result3))
		{
			result3 = Parity.None;
		}
		if (!Enum.TryParse<StopBits>(Get(step, "stopBits", "One"), ignoreCase: true, out var result4))
		{
			result4 = StopBits.One;
		}
		bool flag = Get(step, "mode", "Send").Equals("Listen", StringComparison.OrdinalIgnoreCase);
		bool flag2 = !flag && Get(step, "source", "Text").Equals("TableRows", StringComparison.OrdinalIgnoreCase);
		string lineEnding = LineEndingFor(Get(step, "lineEnding", "None"));
		bool readResponse = Get(step, "readResponse", "true").Equals("true", StringComparison.OrdinalIgnoreCase);
		if (!int.TryParse(Get(step, "readTimeoutMs", "1000"), out var result5) || result5 < 0)
		{
			result5 = 1000;
		}
		bool showPopup = Get(step, "showProgressPopup", "true").Equals("true", StringComparison.OrdinalIgnoreCase);
		List<string> columns = null;
		List<List<string>> list = null;
		if (flag2)
		{
			string text = Get(step, "rowRange", "").Trim();
			string text2 = Get(step, "filePath", "");
			if (!string.IsNullOrWhiteSpace(text2))
			{
				if (!File.Exists(text2))
				{
					return StepResult.Fail(step.Id, step.Name, "File dữ liệu không tồn tại: " + text2);
				}
				try
				{
					(columns, list) = TableFileReader.Read(text2, Get(step, "sheetName", ""), Get(step, "hasHeader", "true").Equals("true", StringComparison.OrdinalIgnoreCase), Get(step, "csvDelimiter", ","), "", ct);
				}
				catch (Exception ex)
				{
					return StepResult.Fail(step.Id, step.Name, "Lỗi đọc file dữ liệu: " + ex.Message, ex);
				}
			}
			else
			{
				(string? title, List<string>? columns, List<List<string?>>? rows) tableData = variables.GetTableData();
				columns = tableData.columns;
				list = tableData.rows;
			}
			if (list != null && text.Length > 0)
			{
				list = LimitRows(list, text);
			}
			if (list == null || list.Count == 0)
			{
				return StepResult.Fail(step.Id, step.Name, "Không có dữ liệu để gửi. Đặt 'File dữ liệu'/'Row range' trên bước này, hoặc chạy Read Excel / Read CSV / Database Query trước.");
			}
		}
		SerialPort port = null;
		int sentCount = 0;
		try
		{
			port = new SerialPort(portName, result, result3, result2, result4)
			{
				Encoding = Encoding.ASCII,
				WriteTimeout = 2000,
				ReadTimeout = 500
			};
			port.Open();
			if (flag)
			{
				return await ListenAsync(step, context, port, portName, sw, ct);
			}
			return (!flag2) ? (await SendTextAsync(step, port, portName, lineEnding, readResponse, result5, showPopup, sw, ct)) : (await SendTableRowsAsync(step, context, port, portName, columns, list, lineEnding, readResponse, result5, showPopup, sw, ct, delegate(int i)
			{
				sentCount = i;
			}));
		}
		catch (UnauthorizedAccessException)
		{
			return StepResult.Fail(step.Id, step.Name, "Cổng '" + portName + "' đang được dùng bởi ứng dụng khác");
		}
		catch (IOException ex3)
		{
			return StepResult.Fail(step.Id, step.Name, "Không mở được cổng '" + portName + "': " + ex3.Message, ex3);
		}
		catch (ArgumentException ex4)
		{
			return StepResult.Fail(step.Id, step.Name, "Cấu hình cổng COM không hợp lệ: " + ex4.Message, ex4);
		}
		catch (TimeoutException)
		{
			return StepResult.Fail(step.Id, step.Name, $"Ghi ra cổng '{portName}' bị timeout (đã gửi {sentCount} dòng)");
		}
		finally
		{
			if (port != null && port.IsOpen)
			{
				port.Close();
			}
			port?.Dispose();
		}
	}

	private async Task<StepResult> ListenAsync(WorkflowStep step, JobContext context, SerialPort port, string portName, Stopwatch sw, CancellationToken ct)
	{
		string outputVariable = Get(step, "outputVariable", "serialData");
		string terminator = LineEndingFor(Get(step, "terminator", "None"));
		if (!int.TryParse(Get(step, "listenTimeoutMs", "0"), out var timeoutMs) || timeoutMs < 0)
		{
			timeoutMs = 0;
		}
		context.LiveLog?.Invoke((timeoutMs > 0) ? $"Đang chờ dữ liệu trên {portName} (tối đa {timeoutMs}ms)…" : ("Đang chờ dữ liệu trên " + portName + " (vô hạn — dừng bằng Stop)…"));
		StringBuilder buffer = new StringBuilder();
		DateTime deadline = ((timeoutMs > 0) ? DateTime.UtcNow.AddMilliseconds(timeoutMs) : DateTime.MaxValue);
		DateTime idleDeadline = DateTime.MaxValue;
		string message = null;
		while (message == null && DateTime.UtcNow < deadline)
		{
			ct.ThrowIfCancellationRequested();
			string text = port.ReadExisting();
			if (text.Length > 0)
			{
				buffer.Append(text);
				if (terminator.Length > 0)
				{
					string text2 = buffer.ToString();
					int num = text2.IndexOf(terminator, StringComparison.Ordinal);
					if (num >= 0)
					{
						message = text2.Substring(0, num);
					}
				}
				else
				{
					idleDeadline = DateTime.UtcNow.AddMilliseconds(150.0);
				}
			}
			else if (terminator.Length != 0 || buffer.Length <= 0 || !(DateTime.UtcNow >= idleDeadline))
			{
				await Task.Delay(30, ct).ConfigureAwait(continueOnCapturedContext: false);
			}
			else
			{
				message = buffer.ToString();
			}
		}
		if (message == null)
		{
			message = ((buffer.Length > 0) ? buffer.ToString() : null);
		}
		if (message == null)
		{
			return StepResult.Fail(step.Id, step.Name, $"Hết thời gian chờ ({timeoutMs}ms) — không nhận được dữ liệu trên {portName}");
		}
		variables.Set(outputVariable, message);
		StepResult stepResult = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
		stepResult.Outputs[outputVariable] = message;
		return stepResult;
	}

	private async Task<StepResult> SendTextAsync(WorkflowStep step, SerialPort port, string portName, string lineEnding, bool readResponse, int readTimeoutMs, bool showPopup, Stopwatch sw, CancellationToken ct)
	{
		string sendData = Get(step, "sendData", "");
		string outputVariable = Get(step, "outputVariable", "serialResponse");
		SerialProgressPopup popup = (showPopup ? SerialProgressPopup.TryCreate(portName, 1) : null);
		try
		{
			if (!string.IsNullOrEmpty(sendData))
			{
				port.Write(sendData + lineEnding);
			}
			string text = ((!readResponse) ? "" : (await ReadResponseAsync(port, readTimeoutMs, ct).ConfigureAwait(continueOnCapturedContext: false)));
			string text2 = text;
			popup?.Report(1, 1, string.IsNullOrEmpty(sendData) ? "(read only)" : sendData, readResponse ? text2 : null);
			popup?.Finish(1);
			variables.Set(outputVariable, text2);
			StepResult stepResult = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
			stepResult.Outputs[outputVariable] = text2;
			return stepResult;
		}
		catch
		{
			popup?.Close();
			throw;
		}
	}

	private async Task<StepResult> SendTableRowsAsync(WorkflowStep step, JobContext context, SerialPort port, string portName, List<string>? columns, List<List<string?>> rows, string lineEnding, bool readResponse, int readTimeoutMs, bool showPopup, Stopwatch sw, CancellationToken ct, Action<int> reportSent)
	{
		string text = Get(step, "sendColumn", "");
		int columnIndex = ResolveColumnIndex(text, columns);
		if (columnIndex == -2)
		{
			return StepResult.Fail(step.Id, step.Name, $"Không tìm thấy cột '{text}'. Các cột hiện có: {string.Join(" | ", columns ?? new List<string>())}. " + "Kiểm tra 'Has header' đã bật và tên cột khớp (hoặc dùng col1, col2…).");
		}
		string rowDelimiter = Get(step, "rowDelimiter", ",").Replace("\\t", "\t");
		if (!int.TryParse(Get(step, "delayBetweenMs", "200"), out var delayMs) || delayMs < 0)
		{
			delayMs = 200;
		}
		string outputVariable = Get(step, "outputVariable", "serialRowsSent");
		int total = rows.Count;
		int logEvery = Math.Max(1, total / 100);
		List<string> responses = new List<string>();
		int sentCount = 0;
		SerialProgressPopup popup = (showPopup ? SerialProgressPopup.TryCreate(portName, total) : null);
		try
		{
			for (int r = 0; r < total; r++)
			{
				ct.ThrowIfCancellationRequested();
				List<string> list = rows[r];
				string payload = ((columnIndex < 0) ? string.Join(rowDelimiter, list.Select((string c) => c ?? "")) : ((columnIndex < list.Count) ? (list[columnIndex] ?? "") : ""));
				port.Write(payload + lineEnding);
				int num = sentCount + 1;
				sentCount = num;
				reportSent(num);
				string text2 = null;
				if (readResponse)
				{
					text2 = await ReadResponseAsync(port, readTimeoutMs, ct).ConfigureAwait(continueOnCapturedContext: false);
					responses.Add(text2);
				}
				popup?.Report(sentCount, total, payload, text2);
				if (r % logEvery == 0 || r == total - 1)
				{
					context.LiveLog?.Invoke($"Sending row {r + 1}/{total} ({total - r - 1} left): {Preview(payload)}");
				}
				if (delayMs > 0 && r < total - 1)
				{
					await Task.Delay(delayMs, ct).ConfigureAwait(continueOnCapturedContext: false);
				}
			}
		}
		catch
		{
			popup?.Close();
			throw;
		}
		popup?.Finish(sentCount);
		variables.Set(outputVariable, sentCount);
		if (readResponse)
		{
			variables.Set("serialResponses", JsonSerializer.Serialize(responses));
		}
		StepResult stepResult = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
		stepResult.Outputs[outputVariable] = sentCount;
		stepResult.Outputs["message"] = $"Đã gửi {sentCount} dòng qua {portName}";
		return stepResult;
	}

	internal static async Task<string> ReadResponseAsync(SerialPort port, int readTimeoutMs, CancellationToken ct)
	{
		StringBuilder response = new StringBuilder();
		DateTime overallDeadline = DateTime.UtcNow.AddMilliseconds(readTimeoutMs);
		DateTime idleDeadline = overallDeadline;
		while (DateTime.UtcNow < overallDeadline)
		{
			ct.ThrowIfCancellationRequested();
			string text = port.ReadExisting();
			if (text.Length > 0)
			{
				response.Append(text);
				idleDeadline = DateTime.UtcNow.AddMilliseconds(150.0);
				continue;
			}
			if (response.Length > 0 && DateTime.UtcNow >= idleDeadline)
			{
				break;
			}
			await Task.Delay(30, ct).ConfigureAwait(continueOnCapturedContext: false);
		}
		return response.ToString();
	}

	internal static int ResolveColumnIndex(string sendColumn, List<string>? columns)
	{
		if (string.IsNullOrWhiteSpace(sendColumn))
		{
			return -1;
		}
		string s = sendColumn.Trim();
		if (s.StartsWith("col", StringComparison.OrdinalIgnoreCase) && int.TryParse(s.AsSpan(3), out var result) && result >= 1)
		{
			return result - 1;
		}
		int num = columns?.FindIndex((string c) => string.Equals(c?.Trim(), s, StringComparison.OrdinalIgnoreCase)) ?? (-1);
		if (num < 0)
		{
			return -2;
		}
		return num;
	}

	internal static List<List<string?>> LimitRows(List<List<string?>> rows, string spec)
	{
		spec = spec.Trim();
		Match match = Regex.Match(spec, "^[A-Za-z]{1,3}(\\d+)\\s*:\\s*[A-Za-z]{1,3}(\\d+)$");
		if (match.Success)
		{
			return Window(rows, int.Parse(match.Groups[1].Value), int.Parse(match.Groups[2].Value));
		}
		if (int.TryParse(spec, out var result))
		{
			if (result <= 0)
			{
				return rows;
			}
			return rows.Take(result).ToList();
		}
		Match match2 = Regex.Match(spec, "^(\\d+)\\s*-\\s*(\\d+)$");
		if (!match2.Success)
		{
			return rows;
		}
		return Window(rows, int.Parse(match2.Groups[1].Value), int.Parse(match2.Groups[2].Value));
	}

	private static List<List<string?>> Window(List<List<string?>> rows, int a, int b)
	{
		int num = Math.Max(1, Math.Min(a, b));
		int num2 = Math.Max(a, b);
		return rows.Skip(num - 1).Take(num2 - num + 1).ToList();
	}

	private static string Preview(string s)
	{
		s = s.Replace("\r", " ").Replace("\n", " ");
		if (s.Length > 40)
		{
			return s.Substring(0, 40) + "…";
		}
		return s;
	}

	private static string LineEndingFor(string value)
	{
		return value.ToUpperInvariant() switch
		{
			"LF" => "\n", 
			"CR" => "\r", 
			"CRLF" => "\r\n", 
			_ => "", 
		};
	}

	private string Get(WorkflowStep step, string key, string fallback)
	{
		if (!step.Parameters.TryGetValue(key, out object value))
		{
			return fallback;
		}
		return variables.Resolve(value?.ToString() ?? fallback);
	}
}
