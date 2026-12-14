using System;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Automation.Network;

namespace AutoMake.Automation.Actions;

public sealed class TcpCommunicationExecutor(IVariableService variables, TcpConnectionManager connections) : IStepExecutor
{
	public StepType SupportedType => StepType.TcpCommunication;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		string text = Get(step, "operation", "Connect");
		string name = Get(step, "connectionName", "tcp1");
		try
		{
			return text switch
			{
				"Connect" => await ConnectAsync(step, name, sw, ct), 
				"Disconnect" => Disconnect(step, name, sw), 
				"Send" => await SendAsync(step, name, sw, ct), 
				"Receive" => await ReceiveAsync(step, name, sw, ct), 
				"SendAndReceive" => await SendAndReceiveAsync(step, name, sw, ct), 
				_ => StepResult.Fail(step.Id, step.Name, "Operation không hỗ trợ: '" + text + "'"), 
			};
		}
		catch (TimeoutException ex)
		{
			return StepResult.Fail(step.Id, step.Name, ex.Message, ex);
		}
		catch (SocketException ex2)
		{
			return StepResult.Fail(step.Id, step.Name, "Lỗi socket: " + ex2.Message, ex2);
		}
		catch (InvalidOperationException ex3)
		{
			return StepResult.Fail(step.Id, step.Name, ex3.Message, ex3);
		}
		catch (IOException ex4)
		{
			return StepResult.Fail(step.Id, step.Name, "Lỗi truyền dữ liệu TCP: " + ex4.Message, ex4);
		}
		catch (FormatException ex5)
		{
			return StepResult.Fail(step.Id, step.Name, "Dữ liệu hex không hợp lệ: " + ex5.Message, ex5);
		}
	}

	private async Task<StepResult> ConnectAsync(WorkflowStep step, string name, Stopwatch sw, CancellationToken ct)
	{
		string host = Get(step, "host", "");
		if (string.IsNullOrWhiteSpace(host))
		{
			return StepResult.Fail(step.Id, step.Name, "Cần nhập Host / IP");
		}
		int port;
		bool flag = !int.TryParse(Get(step, "port", "502"), out port);
		if (!flag)
		{
			bool flag2 = ((port < 1 || port > 65535) ? true : false);
			flag = flag2;
		}
		if (flag)
		{
			return StepResult.Fail(step.Id, step.Name, "Port không hợp lệ (1–65535)");
		}
		if (!int.TryParse(Get(step, "timeoutMs", "5000"), out var result) || result < 0)
		{
			result = 5000;
		}
		await connections.Create(name).ConnectAsync(host, port, result, ct).ConfigureAwait(continueOnCapturedContext: false);
		StepResult stepResult = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
		stepResult.Outputs["message"] = $"Đã kết nối {host}:{port} (tên: {name})";
		return stepResult;
	}

	private async Task<TcpConnection?> EnsureConnectedAsync(WorkflowStep step, string name, CancellationToken ct)
	{
		if (connections.TryGet(name, out TcpConnection connection) && connection.IsConnected)
		{
			return connection;
		}
		string text = Get(step, "host", "");
		if (string.IsNullOrWhiteSpace(text))
		{
			return null;
		}
		int result;
		bool flag = !int.TryParse(Get(step, "port", "502"), out result);
		if (!flag)
		{
			bool flag2 = ((result < 1 || result > 65535) ? true : false);
			flag = flag2;
		}
		if (flag)
		{
			throw new InvalidOperationException("Port không hợp lệ (1–65535)");
		}
		if (!int.TryParse(Get(step, "timeoutMs", "5000"), out var result2) || result2 < 0)
		{
			result2 = 5000;
		}
		TcpConnection conn = connections.Create(name);
		await conn.ConnectAsync(text, result, result2, ct).ConfigureAwait(continueOnCapturedContext: false);
		return conn;
	}

	private StepResult Disconnect(WorkflowStep step, string name, Stopwatch sw)
	{
		connections.Remove(name);
		StepResult stepResult = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
		stepResult.Outputs["message"] = "Đã đóng kết nối '" + name + "'";
		return stepResult;
	}

	private async Task<StepResult> SendAsync(WorkflowStep step, string name, Stopwatch sw, CancellationToken ct)
	{
		TcpConnection tcpConnection = await EnsureConnectedAsync(step, name, ct).ConfigureAwait(continueOnCapturedContext: false);
		if (tcpConnection == null)
		{
			return StepResult.Fail(step.Id, step.Name, "Kết nối '" + name + "' chưa mở. Hãy chạy Connect trước, hoặc điền Host/Port để tự kết nối.");
		}
		IProtocolCodec protocolCodec = ProtocolCodecs.Get(Get(step, "protocol", "Raw"));
		byte[] payload = protocolCodec.Encode(Get(step, "data", ""), Options(step));
		await tcpConnection.SendAsync(payload, ct).ConfigureAwait(continueOnCapturedContext: false);
		StepResult stepResult = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
		stepResult.Outputs["message"] = $"Đã gửi {payload.Length} byte qua '{name}'";
		return stepResult;
	}

	private async Task<StepResult> ReceiveAsync(WorkflowStep step, string name, Stopwatch sw, CancellationToken ct)
	{
		TcpConnection tcpConnection = await EnsureConnectedAsync(step, name, ct).ConfigureAwait(continueOnCapturedContext: false);
		if (tcpConnection == null)
		{
			return StepResult.Fail(step.Id, step.Name, "Kết nối '" + name + "' chưa mở. Hãy chạy Connect trước, hoặc điền Host/Port để tự kết nối.");
		}
		return StoreResponse(step, name, await ReceiveDecodeAsync(step, tcpConnection, ct).ConfigureAwait(continueOnCapturedContext: false), sw);
	}

	private async Task<StepResult> SendAndReceiveAsync(WorkflowStep step, string name, Stopwatch sw, CancellationToken ct)
	{
		TcpConnection conn = await EnsureConnectedAsync(step, name, ct).ConfigureAwait(continueOnCapturedContext: false);
		if (conn == null)
		{
			return StepResult.Fail(step.Id, step.Name, "Kết nối '" + name + "' chưa mở. Hãy chạy Connect trước, hoặc điền Host/Port để tự kết nối.");
		}
		byte[] data = ProtocolCodecs.Get(Get(step, "protocol", "Raw")).Encode(Get(step, "data", ""), Options(step));
		await conn.SendAsync(data, ct).ConfigureAwait(continueOnCapturedContext: false);
		return StoreResponse(step, name, await ReceiveDecodeAsync(step, conn, ct).ConfigureAwait(continueOnCapturedContext: false), sw);
	}

	private async Task<string> ReceiveDecodeAsync(WorkflowStep step, TcpConnection conn, CancellationToken ct)
	{
		if (!int.TryParse(Get(step, "readTimeoutMs", "2000"), out var result) || result < 0)
		{
			result = 2000;
		}
		if (!int.TryParse(Get(step, "readIdleMs", "100"), out var result2) || result2 < 0)
		{
			result2 = 100;
		}
		byte[] terminator = ParseTerminator(Get(step, "terminator", ""));
		byte[] response = await conn.ReceiveAsync(result, terminator, result2, ct).ConfigureAwait(continueOnCapturedContext: false);
		return ProtocolCodecs.Get(Get(step, "protocol", "Raw")).Decode(response, Options(step));
	}

	private StepResult StoreResponse(WorkflowStep step, string name, string response, Stopwatch sw)
	{
		string text = Get(step, "outputVariable", "tcpResponse");
		variables.Set(text, response);
		StepResult stepResult = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
		stepResult.Outputs[text] = response;
		stepResult.Outputs["message"] = $"Nhận {response.Length} ký tự qua '{name}'";
		return stepResult;
	}

	private TcpCodecOptions Options(WorkflowStep step)
	{
		return new TcpCodecOptions(Get(step, "dataFormat", "Text"), Get(step, "responseFormat", "Text"), Get(step, "lineEnding", "None"));
	}

	private static byte[]? ParseTerminator(string value)
	{
		if (string.IsNullOrEmpty(value))
		{
			return null;
		}
		string s = value.Replace("\\r", "\r").Replace("\\n", "\n").Replace("\\t", "\t");
		return Encoding.ASCII.GetBytes(s);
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
