using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AutoMake.Abstractions.Licensing;

public static class LicenseProtocol
{
	public const string PublicKeyB64 = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAE2Yg1O3j5USB1sB8XKcotehXe4RrePMeLUHooWs71IkOaI2SgIclp2SPI7gtEINgewVnTSdTnDCCehc58ZbS4YA==";

	public const string RequestPrefix = "RPAREQ-";

	private const string KeyPrefix = "RPA2-";

	private const string MessagePrefix = "RPA2|";

	private const string LegacyKeyPrefix = "RPA1-";

	private const string LegacyMessagePrefix = "RPA1|";

	private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

	public static string FormatMachineId(string raw)
	{
		string text = NormalizeMachineId(raw);
		if (text.Length == 16)
		{
			return $"{text.Substring(0, 4)}-{text.Substring(4, 4)}-{text.Substring(8, 4)}-{text.Substring(12)}";
		}
		return text;
	}

	public static string CreateRegistrationCode(string machineId, string pcName, string ipAddress, string macAddress)
	{
		string s = JsonSerializer.Serialize(new MachineRegistrationInfo
		{
			MachineId = FormatMachineId(machineId),
			PcName = (pcName?.Trim() ?? string.Empty),
			IpAddress = (ipAddress?.Trim() ?? string.Empty),
			MacAddress = (macAddress?.Trim() ?? string.Empty),
			Timestamp = DateTimeOffset.UtcNow
		});
		byte[] bytes = Encoding.UTF8.GetBytes(s);
		for (int i = 0; i < bytes.Length; i++)
		{
			bytes[i] ^= (byte)(0x5A ^ (i % 7));
		}
		return "RPAREQ-" + Base64UrlEncode(bytes);
	}

	public static bool TryParseRegistrationCode(string input, out MachineRegistrationInfo? info)
	{
		info = null;
		if (string.IsNullOrWhiteSpace(input))
		{
			return false;
		}
		string text = input.Trim();
		if (text.StartsWith("RPAREQ-", StringComparison.OrdinalIgnoreCase))
		{
			try
			{
				byte[] array = Base64UrlDecode(text.Substring("RPAREQ-".Length));
				for (int i = 0; i < array.Length; i++)
				{
					array[i] ^= (byte)(0x5A ^ (i % 7));
				}
				string json = Encoding.UTF8.GetString(array);
				info = JsonSerializer.Deserialize<MachineRegistrationInfo>(json);
				if (info != null && !string.IsNullOrWhiteSpace(info.MachineId))
				{
					info = info with
					{
						MachineId = FormatMachineId(info.MachineId)
					};
					return true;
				}
				return false;
			}
			catch
			{
				return false;
			}
		}
		if (Regex.IsMatch(text, "^[A-Z2-7]{4}(?:-[A-Z2-7]{4}){3}$", RegexOptions.IgnoreCase))
		{
			info = new MachineRegistrationInfo
			{
				MachineId = FormatMachineId(text),
				PcName = "Unknown",
				IpAddress = "Unknown",
				MacAddress = "Unknown"
			};
			return true;
		}
		return false;
	}

	public static string MachineIdFromMac(string macHex)
	{
		byte[] array = SHA256.HashData(Encoding.UTF8.GetBytes(macHex.ToUpperInvariant()));
		string raw = Base32Encode(array.AsSpan(0, 10).ToArray());
		return string.Join('-', from index in Enumerable.Range(0, 4)
			select raw.Substring(index * 4, 4));
	}

	public static string Sign(string machineId, ECDsa privateKey)
	{
		string text = Base64UrlEncode(RandomNumberGenerator.GetBytes(16));
		byte[] bytes = Encoding.UTF8.GetBytes(CanonicalMessage(machineId, text));
		byte[] data = privateKey.SignData(bytes, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
		return "RPA2-" + text + "." + Base64UrlEncode(data);
	}

	public static bool Verify(string machineId, string licenseKey)
	{
		if (string.IsNullOrWhiteSpace("MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAE2Yg1O3j5USB1sB8XKcotehXe4RrePMeLUHooWs71IkOaI2SgIclp2SPI7gtEINgewVnTSdTnDCCehc58ZbS4YA==") || string.IsNullOrWhiteSpace(licenseKey))
		{
			return false;
		}
		try
		{
			string text = NormalizeKey(licenseKey);
			if (!text.StartsWith("RPA2-", StringComparison.OrdinalIgnoreCase))
			{
				return false;
			}
			string[] array = text.Substring("RPA2-".Length).Split('.');
			if (array.Length != 2 || string.IsNullOrWhiteSpace(array[0]))
			{
				return false;
			}
			return VerifySignature(CanonicalMessage(machineId, array[0]), Base64UrlDecode(array[1]));
		}
		catch
		{
			return false;
		}
	}

	public static bool VerifyLegacy(string machineId, string licenseKey)
	{
		if (string.IsNullOrWhiteSpace(licenseKey))
		{
			return false;
		}
		try
		{
			string text = NormalizeKey(licenseKey);
			if (!text.StartsWith("RPA1-", StringComparison.OrdinalIgnoreCase))
			{
				return false;
			}
			return VerifySignature("RPA1|" + NormalizeMachineId(machineId), Base64UrlDecode(text.Substring("RPA1-".Length)));
		}
		catch
		{
			return false;
		}
	}

	private static string CanonicalMessage(string machineId, string keyId)
	{
		return "RPA2|" + NormalizeMachineId(machineId) + "|" + keyId;
	}

	private static string NormalizeMachineId(string machineId)
	{
		return new string(machineId.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
	}

	private static string NormalizeKey(string key)
	{
		return new string(key.Where((char character) => !char.IsWhiteSpace(character)).ToArray());
	}

	private static bool VerifySignature(string message, byte[] signature)
	{
		using ECDsa eCDsa = ECDsa.Create();
		eCDsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String("MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAE2Yg1O3j5USB1sB8XKcotehXe4RrePMeLUHooWs71IkOaI2SgIclp2SPI7gtEINgewVnTSdTnDCCehc58ZbS4YA=="), out var _);
		return eCDsa.VerifyData(Encoding.UTF8.GetBytes(message), signature, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
	}

	private static string Base32Encode(byte[] data)
	{
		StringBuilder stringBuilder = new StringBuilder();
		int num = 0;
		int num2 = 0;
		foreach (byte b in data)
		{
			num = (num << 8) | b;
			num2 += 8;
			while (num2 >= 5)
			{
				num2 -= 5;
				stringBuilder.Append("ABCDEFGHIJKLMNOPQRSTUVWXYZ234567"[(num >> num2) & 0x1F]);
			}
		}
		if (num2 > 0)
		{
			stringBuilder.Append("ABCDEFGHIJKLMNOPQRSTUVWXYZ234567"[(num << 5 - num2) & 0x1F]);
		}
		return stringBuilder.ToString();
	}

	private static string Base64UrlEncode(byte[] data)
	{
		return Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-')
			.Replace('/', '_');
	}

	private static byte[] Base64UrlDecode(string value)
	{
		string text = value.Replace('-', '+').Replace('_', '/');
		switch (text.Length % 4)
		{
		case 2:
			text += "==";
			break;
		case 3:
			text += "=";
			break;
		}
		return Convert.FromBase64String(text);
	}
}
