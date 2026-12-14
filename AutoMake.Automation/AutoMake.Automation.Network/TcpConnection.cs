using System;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace AutoMake.Automation.Network;

public sealed class TcpConnection : IDisposable
{
	private TcpClient? _client;

	private NetworkStream? _stream;

	public string Host { get; private set; } = "";

	public int Port { get; private set; }

	public bool IsConnected => _client?.Connected ?? false;

	public async Task ConnectAsync(string host, int port, int timeoutMs, CancellationToken ct)
	{
		Close();
		Host = host;
		Port = port;
		_client = new TcpClient
		{
			NoDelay = true
		};
		using CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
		if (timeoutMs > 0)
		{
			linked.CancelAfter(timeoutMs);
		}
		try
		{
			await _client.ConnectAsync(host, port, linked.Token).ConfigureAwait(continueOnCapturedContext: false);
		}
		catch (OperationCanceledException) when (!ct.IsCancellationRequested)
		{
			Close();
			throw new TimeoutException($"Kết nối {host}:{port} quá thời gian ({timeoutMs} ms)");
		}
		_stream = _client.GetStream();
	}

	public async Task SendAsync(byte[] data, CancellationToken ct)
	{
		if (_stream == null)
		{
			throw new InvalidOperationException("Chưa kết nối (Connect trước khi Send)");
		}
		await _stream.WriteAsync(data, ct).ConfigureAwait(continueOnCapturedContext: false);
		await _stream.FlushAsync(ct).ConfigureAwait(continueOnCapturedContext: false);
	}

	public async Task<byte[]> ReceiveAsync(int timeoutMs, byte[]? terminator, int idleMs, CancellationToken ct)
	{
		if (_stream == null)
		{
			throw new InvalidOperationException("Chưa kết nối (Connect trước khi Receive)");
		}
		byte[] buffer = new byte[8192];
		using MemoryStream acc = new MemoryStream();
		DateTime overallDeadline = DateTime.UtcNow.AddMilliseconds((timeoutMs <= 0) ? 1000 : timeoutMs);
		int chunkMs = ((idleMs > 0) ? idleMs : 200);
		while (DateTime.UtcNow < overallDeadline)
		{
			ct.ThrowIfCancellationRequested();
			int num = (int)(overallDeadline - DateTime.UtcNow).TotalMilliseconds;
			if (num <= 0)
			{
				break;
			}
			using CancellationTokenSource readCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
			readCts.CancelAfter(Math.Min(num, chunkMs));
			int num2;
			try
			{
				num2 = await _stream.ReadAsync(buffer.AsMemory(), readCts.Token).ConfigureAwait(continueOnCapturedContext: false);
			}
			catch (OperationCanceledException) when (!ct.IsCancellationRequested)
			{
				if ((terminator == null || terminator.Length == 0) && acc.Length > 0)
				{
					break;
				}
				goto end_IL_00d5;
			}
			if (num2 <= 0)
			{
				break;
			}
			acc.Write(buffer, 0, num2);
			if (terminator != null && terminator.Length > 0 && EndsWith(acc, terminator))
			{
				break;
			}
			end_IL_00d5:;
		}
		return acc.ToArray();
	}

	private static bool EndsWith(MemoryStream ms, byte[] suffix)
	{
		if (ms.Length < suffix.Length)
		{
			return false;
		}
		byte[] buffer = ms.GetBuffer();
		int num = (int)ms.Length - suffix.Length;
		for (int i = 0; i < suffix.Length; i++)
		{
			if (buffer[num + i] != suffix[i])
			{
				return false;
			}
		}
		return true;
	}

	public void Close()
	{
		try
		{
			_stream?.Dispose();
		}
		catch
		{
		}
		try
		{
			_client?.Close();
		}
		catch
		{
		}
		_stream = null;
		_client = null;
	}

	public void Dispose()
	{
		Close();
	}
}
