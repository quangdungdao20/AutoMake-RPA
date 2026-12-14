using System;
using System.Globalization;

namespace AutoMake.Automation.Network;

public readonly record struct MewtocolDevice(string Name, char AreaCode, int Address, int Bit, bool IsBit)
{
	public string ContactSpec()
	{
		return $"{AreaCode}{Address:D3}{Bit:X1}";
	}

	public static MewtocolDevice ParseWord(string text)
	{
		var (text2, text3) = SplitLetters(text);
		char c;
		switch (text2)
		{
		case "DT":
		case "D":
			c = 'D';
			break;
		case "LD":
		case "L":
			c = 'L';
			break;
		case "FL":
		case "F":
			c = 'F';
			break;
		default:
			throw new ArgumentException("Word device '" + text2 + "' chưa hỗ trợ (dùng DT, LD, FL).");
		}
		char areaCode = c;
		if (!int.TryParse(text3, out var result))
		{
			throw new ArgumentException("Địa chỉ word '" + text3 + "' không hợp lệ (dùng số thập phân, vd DT100).");
		}
		return new MewtocolDevice(text2, areaCode, result, 0, IsBit: false);
	}

	public static MewtocolDevice ParseBit(string text)
	{
		(string Letters, string Digits) tuple = SplitLetters(text);
		string item = tuple.Letters;
		string item2 = tuple.Digits;
		char areaCode = item switch
		{
			"X" => 'X', 
			"Y" => 'Y', 
			"R" => 'R', 
			"L" => 'L', 
			_ => throw new ArgumentException("Bit device '" + item + "' chưa hỗ trợ (dùng X, Y, R, L)."), 
		};
		if (item2.Length == 0)
		{
			throw new ArgumentException("Device '" + text + "' thiếu địa chỉ (vd R10, X1A).");
		}
		int bit = Convert.ToInt32(item2.Substring(item2.Length - 1), 16);
		string text2 = item2;
		string text3 = text2.Substring(0, text2.Length - 1);
		int address = ((text3.Length != 0) ? int.Parse(text3, CultureInfo.InvariantCulture) : 0);
		return new MewtocolDevice(item, areaCode, address, bit, IsBit: true);
	}

	private static (string Letters, string Digits) SplitLetters(string text)
	{
		string text2 = (text ?? "").Trim().ToUpperInvariant();
		if (text2.Length == 0)
		{
			throw new ArgumentException("Chưa nhập device.");
		}
		int i;
		for (i = 0; i < text2.Length && char.IsLetter(text2[i]); i++)
		{
		}
		if (i == 0)
		{
			throw new ArgumentException("Device '" + text + "' thiếu chữ đầu.");
		}
		return (Letters: text2.Substring(0, i), Digits: text2.Substring(i));
	}
}
