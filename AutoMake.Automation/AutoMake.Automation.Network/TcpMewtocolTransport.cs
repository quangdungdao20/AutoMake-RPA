using System;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace AutoMake.Automation.Network;

public sealed class TcpMewtocolTransport(string host, int port) : IMewtocolTransport, IDisposable
{
	public async Task<string> QueryAsync(string frame, int timeoutMs, CancellationToken ct)
	{
		using TcpClient client = new TcpClient
		{
			NoDelay = true
		};
		using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
		cts.CancelAfter((timeoutMs > 0) ? timeoutMs : 3000);
		try
		{
			await client.ConnectAsync(host, port, cts.Token).ConfigureAwait(continueOnCapturedContext: false);
		}
		catch (OperationCanceledException) when (!ct.IsCancellationRequested)
		{
			throw new TimeoutException($"Không kết nối được PLC {host}:{port}.");
		}
		using NetworkStream stream = client.GetStream();
		byte[] bytes = Encoding.ASCII.GetBytes(frame);
		await stream.WriteAsync(bytes, cts.Token).ConfigureAwait(continueOnCapturedContext: false);
		StringBuilder sb = new StringBuilder();
		byte[] buf = new byte[512];
		while (true)
		{
			int num;
			try
			{
				num = await stream.ReadAsync(buf, cts.Token).ConfigureAwait(continueOnCapturedContext: false);
			}
			catch (OperationCanceledException) when (!ct.IsCancellationRequested)
			{
				throw new TimeoutException("PLC không phản hồi (timeout).");
			}
			if (num <= 0)
			{
				break;
			}
			for (int i = 0; i < num; i++)
			{
				if (buf[i] == 13)
				{
					return sb.ToString();
				}
				sb.Append((char)buf[i]);
			}
		}
		return sb.ToString();
	}

	public void Dispose()
	{
	}
}
