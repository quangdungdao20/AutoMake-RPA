using System;
using System.IO.Ports;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace AutoMake.Automation.Network;

public sealed class SerialMewtocolTransport(string portName, int baudRate, int dataBits, Parity parity, StopBits stopBits) : IMewtocolTransport, IDisposable
{
	public Task<string> QueryAsync(string frame, int timeoutMs, CancellationToken ct)
	{
		return Task.Run(delegate
		{
			using SerialPort serialPort = new SerialPort(portName, baudRate, parity, dataBits, stopBits)
			{
				Encoding = Encoding.ASCII,
				ReadTimeout = ((timeoutMs > 0) ? timeoutMs : 3000),
				WriteTimeout = 2000,
				NewLine = "\r"
			};
			serialPort.Open();
			serialPort.DiscardInBuffer();
			serialPort.Write(frame);
			try
			{
				return serialPort.ReadTo("\r");
			}
			catch (TimeoutException)
			{
				throw new TimeoutException("PLC không phản hồi qua " + portName + " (timeout).");
			}
		}, ct);
	}

	public void Dispose()
	{
	}
}
