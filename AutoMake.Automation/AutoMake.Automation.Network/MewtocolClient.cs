using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace AutoMake.Automation.Network;

public sealed class MewtocolClient(IMewtocolTransport transport, int station, int timeoutMs)
{
	public async Task<ushort[]> ReadWordsAsync(MewtocolDevice device, int count, CancellationToken ct)
	{
		int value = device.Address + count - 1;
		string body = $"#RD{device.AreaCode}{device.Address:D5}{value:D5}";
		string text = await SendAsync(body, ct).ConfigureAwait(continueOnCapturedContext: false);
		if (text.Length < count * 4)
		{
			throw new InvalidOperationException($"PLC trả về thiếu dữ liệu ({text.Length} ký tự).");
		}
		ushort[] array = new ushort[count];
		for (int i = 0; i < count; i++)
		{
			byte b = Convert.ToByte(text.Substring(i * 4, 2), 16);
			byte b2 = Convert.ToByte(text.Substring(i * 4 + 2, 2), 16);
			array[i] = (ushort)((b2 << 8) | b);
		}
		return array;
	}

	public async Task WriteWordsAsync(MewtocolDevice device, ushort[] values, CancellationToken ct)
	{
		int value = device.Address + values.Length - 1;
		StringBuilder stringBuilder = new StringBuilder($"#WD{device.AreaCode}{device.Address:D5}{value:D5}");
		foreach (ushort num in values)
		{
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(0, 2, stringBuilder2);
			handler.AppendFormatted(num & 0xFF, "X2");
			handler.AppendFormatted((num >> 8) & 0xFF, "X2");
			stringBuilder2.Append(ref handler);
		}
		await SendAsync(stringBuilder.ToString(), ct).ConfigureAwait(continueOnCapturedContext: false);
	}

	public async Task FillWordsAsync(MewtocolDevice device, int count, ushort value, CancellationToken ct)
	{
		int value2 = device.Address + count - 1;
		string body = $"#SD{device.AreaCode}{device.Address:D5}{value2:D5}{value & 0xFF:X2}{(value >> 8) & 0xFF:X2}";
		await SendAsync(body, ct).ConfigureAwait(continueOnCapturedContext: false);
	}

	public async Task<bool> ReadBitAsync(MewtocolDevice device, CancellationToken ct)
	{
		return (await SendAsync("#RCS" + device.ContactSpec(), ct).ConfigureAwait(continueOnCapturedContext: false)).StartsWith('1');
	}

	public async Task WriteBitAsync(MewtocolDevice device, bool on, CancellationToken ct)
	{
		await SendAsync($"#WCS{device.ContactSpec()}{(on ? 49 : 48)}", ct).ConfigureAwait(continueOnCapturedContext: false);
	}

	public async Task<bool> ToggleBitAsync(MewtocolDevice device, CancellationToken ct)
	{
		bool current = await ReadBitAsync(device, ct).ConfigureAwait(continueOnCapturedContext: false);
		await WriteBitAsync(device, !current, ct).ConfigureAwait(continueOnCapturedContext: false);
		return !current;
	}

	public async Task<string> SendRawAsync(string commandBody, CancellationToken ct)
	{
		string text = (commandBody ?? "").Trim();
		if (text.StartsWith('%'))
		{
			text = ((text.Length > 3) ? text.Substring(3) : text);
		}
		if (!text.StartsWith('#'))
		{
			text = "#" + text.TrimStart('#');
		}
		string obj = $"%{station:D2}{text}";
		string frame = obj + Bcc(obj) + "\r";
		return (await transport.QueryAsync(frame, timeoutMs, ct).ConfigureAwait(continueOnCapturedContext: false)).TrimEnd('\r', '\n');
	}

	private async Task<string> SendAsync(string body, CancellationToken ct)
	{
		string obj = $"%{station:D2}{body}";
		string frame = obj + Bcc(obj) + "\r";
		string text = (await transport.QueryAsync(frame, timeoutMs, ct).ConfigureAwait(continueOnCapturedContext: false)).TrimEnd('\r', '\n');
		if (text.Length < 4)
		{
			throw new InvalidOperationException("Phản hồi MEWTOCOL quá ngắn: '" + text + "'.");
		}
		switch (text[3])
		{
		case '!':
		{
			string text4 = ((text.Length >= 6) ? text.Substring(4, 2) : "??");
			throw new InvalidOperationException("PLC báo lỗi MEWTOCOL (code " + text4 + "). Kiểm tra device/địa chỉ/station.");
		}
		default:
			throw new InvalidOperationException("Phản hồi MEWTOCOL không hợp lệ: '" + text + "'.");
		case '$':
		{
			string text2 = ((text.Length >= 6) ? text.Substring(6) : "");
			object result;
			if (text2.Length < 2)
			{
				result = "";
			}
			else
			{
				string text3 = text2;
				result = text3.Substring(0, text3.Length - 2);
			}
			return (string)result;
		}
		}
	}

	internal static string Bcc(string s)
	{
		byte b = 0;
		foreach (char c in s)
		{
			b ^= (byte)c;
		}
		return b.ToString("X2");
	}
}
