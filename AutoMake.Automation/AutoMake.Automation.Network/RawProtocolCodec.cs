using System;
using System.Text;

namespace AutoMake.Automation.Network;

public sealed class RawProtocolCodec : IProtocolCodec
{
	public string Name => "Raw";

	public byte[] Encode(string command, TcpCodecOptions options)
	{
		if (options.DataFormat.Equals("Hex", StringComparison.OrdinalIgnoreCase))
		{
			return HexToBytes(command);
		}
		return Encoding.ASCII.GetBytes(command + LineEndingFor(options.LineEnding));
	}

	public string Decode(byte[] response, TcpCodecOptions options)
	{
		if (!options.ResponseFormat.Equals("Hex", StringComparison.OrdinalIgnoreCase))
		{
			return Encoding.ASCII.GetString(response);
		}
		return BytesToHex(response);
	}

	internal static string LineEndingFor(string value)
	{
		return value.ToUpperInvariant() switch
		{
			"LF" => "\n", 
			"CR" => "\r", 
			"CRLF" => "\r\n", 
			_ => "", 
		};
	}

	internal static byte[] HexToBytes(string hex)
	{
		StringBuilder stringBuilder = new StringBuilder(hex.Length);
		foreach (char c in hex)
		{
			if (Uri.IsHexDigit(c))
			{
				stringBuilder.Append(c);
			}
		}
		string text = stringBuilder.ToString();
		if (text.Length % 2 != 0)
		{
			text = "0" + text;
		}
		byte[] array = new byte[text.Length / 2];
		for (int j = 0; j < array.Length; j++)
		{
			array[j] = Convert.ToByte(text.Substring(j * 2, 2), 16);
		}
		return array;
	}

	internal static string BytesToHex(byte[] data)
	{
		return Convert.ToHexString(data);
	}
}
