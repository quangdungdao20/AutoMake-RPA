using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;
using AutoMake.Abstractions.Licensing;

namespace AutoMake.App.Services;

public sealed class LicenseService
{
	private sealed class LicenseState
	{
		public string KeyHash { get; set; } = string.Empty;

		public DateTimeOffset ActivatedUtc { get; set; }

		public DateTimeOffset LastOpenedUtc { get; set; }
	}

	private static readonly string LicenseFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AutoMake");

	private static readonly string LicenseFile = Path.Combine(LicenseFolder, "license.key");

	private static readonly string StateFile = Path.Combine(LicenseFolder, "license.state.json");

	private static readonly string UsedKeysFile = Path.Combine(LicenseFolder, "license.used");

	private static readonly string[] VirtualHints = new string[11]
	{
		"virtual", "vmware", "vethernet", "hyper-v", "hyperv", "loopback", "pseudo", "bluetooth", "tap", "vpn",
		"wan miniport"
	};

	public string GetMachineId()
	{
		return LicenseProtocol.MachineIdFromMac(GetHardwareId());
	}

	public string GetRegistrationCode()
	{
		return LicenseProtocol.CreateRegistrationCode(GetMachineId(), Environment.MachineName, GetLocalIpAddress(), GetStableMac());
	}

	public MachineRegistrationInfo GetMachineRegistrationInfo()
	{
		return new MachineRegistrationInfo
		{
			MachineId = GetMachineId(),
			PcName = Environment.MachineName,
			IpAddress = GetLocalIpAddress(),
			MacAddress = GetStableMac(),
			Timestamp = DateTimeOffset.UtcNow
		};
	}

	public static string GetLocalIpAddress()
	{
		try
		{
			IPAddress[] addressList = Dns.GetHostEntry(Dns.GetHostName()).AddressList;
			foreach (IPAddress iPAddress in addressList)
			{
				if (iPAddress.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(iPAddress))
				{
					string text = iPAddress.ToString();
					if (!text.StartsWith("169.254."))
					{
						return text;
					}
				}
			}
		}
		catch
		{
		}
		try
		{
			NetworkInterface[] allNetworkInterfaces = NetworkInterface.GetAllNetworkInterfaces();
			foreach (NetworkInterface networkInterface in allNetworkInterfaces)
			{
				if (networkInterface.OperationalStatus != OperationalStatus.Up || IsVirtual(networkInterface))
				{
					continue;
				}
				foreach (UnicastIPAddressInformation unicastAddress in networkInterface.GetIPProperties().UnicastAddresses)
				{
					if (unicastAddress.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(unicastAddress.Address))
					{
						return unicastAddress.Address.ToString();
					}
				}
			}
		}
		catch
		{
		}
		return "127.0.0.1";
	}

	public IEnumerable<string> GetAllCandidateMachineIds()
	{
		yield return GetMachineId();
		foreach (string allPhysicalMac in GetAllPhysicalMacs())
		{
			string text = LicenseProtocol.MachineIdFromMac(allPhysicalMac);
			if (!string.Equals(text, GetMachineId(), StringComparison.OrdinalIgnoreCase))
			{
				yield return text;
			}
		}
	}

	public static string GetHardwareId()
	{
		try
		{
			using RegistryKey registryKey = Registry.LocalMachine.OpenSubKey("SOFTWARE\\Microsoft\\Cryptography");
			string text = registryKey?.GetValue("MachineGuid")?.ToString();
			if (!string.IsNullOrWhiteSpace(text))
			{
				return "HWID:" + text.Trim().ToUpperInvariant();
			}
		}
		catch
		{
		}
		try
		{
			using RegistryKey registryKey2 = Registry.LocalMachine.OpenSubKey("HARDWARE\\DESCRIPTION\\System\\BIOS");
			string text2 = registryKey2?.GetValue("SystemSerialNumber")?.ToString() ?? registryKey2?.GetValue("BaseBoardSerialNumber")?.ToString();
			if (!string.IsNullOrWhiteSpace(text2) && text2 != "None" && text2 != "Default string")
			{
				return "BIOS:" + text2.Trim().ToUpperInvariant();
			}
		}
		catch
		{
		}
		return GetStableMac();
	}

	private static List<string> GetAllPhysicalMacs()
	{
		try
		{
			return (from ni in NetworkInterface.GetAllNetworkInterfaces().Where(delegate(NetworkInterface ni)
				{
					NetworkInterfaceType networkInterfaceType = ni.NetworkInterfaceType;
					return (networkInterfaceType == NetworkInterfaceType.Ethernet || networkInterfaceType == NetworkInterfaceType.Wireless80211) ? true : false;
				})
				where !IsVirtual(ni)
				select ni.GetPhysicalAddress().GetAddressBytes()).Where(IsRealMac).Select(Convert.ToHexString).Distinct<string>(StringComparer.OrdinalIgnoreCase)
				.ToList();
		}
		catch
		{
			return new List<string>();
		}
	}

	public bool IsActivated()
	{
		return true;
	}

	public bool TryActivate(string inputKey)
	{
		try
		{
			string key = NormalizeKey(inputKey);
			if (!GetAllCandidateMachineIds().Any((string machineId) => LicenseProtocol.Verify(machineId, key) || LicenseProtocol.VerifyLegacy(machineId, key)))
			{
				return false;
			}
			string text = HashKey(key);
			if (ReadUsedKeyHashes().Contains(text))
			{
				return false;
			}
			string text2 = ReadStoredKey();
			if (!string.IsNullOrWhiteSpace(text2))
			{
				MarkKeyAsUsed(HashKey(text2));
			}
			DateTimeOffset utcNow = DateTimeOffset.UtcNow;
			Directory.CreateDirectory(LicenseFolder);
			File.WriteAllText(LicenseFile, key);
			SaveState(CreateState(text, utcNow));
			return true;
		}
		catch
		{
			return false;
		}
	}

	private static string? ReadStoredKey()
	{
		try
		{
			return File.Exists(LicenseFile) ? NormalizeKey(File.ReadAllText(LicenseFile)) : null;
		}
		catch
		{
			return null;
		}
	}

	private static LicenseState? ReadState()
	{
		return JsonSerializer.Deserialize<LicenseState>(File.ReadAllText(StateFile));
	}

	private static void SaveState(LicenseState state)
	{
		Directory.CreateDirectory(LicenseFolder);
		File.WriteAllText(StateFile, JsonSerializer.Serialize(state));
	}

	private static HashSet<string> ReadUsedKeyHashes()
	{
		if (!File.Exists(UsedKeysFile))
		{
			return new HashSet<string>();
		}
		return (from line in File.ReadAllLines(UsedKeysFile)
			where !string.IsNullOrWhiteSpace(line)
			select line).ToHashSet<string>(StringComparer.Ordinal);
	}

	private static void MarkKeyAsUsed(string keyHash)
	{
		HashSet<string> hashSet = ReadUsedKeyHashes();
		if (hashSet.Add(keyHash))
		{
			Directory.CreateDirectory(LicenseFolder);
			File.WriteAllLines(UsedKeysFile, hashSet.Order<string>(StringComparer.Ordinal));
		}
	}

	private static string HashKey(string key)
	{
		return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(NormalizeKey(key))));
	}

	private static string NormalizeKey(string key)
	{
		return new string(key.Where((char character) => !char.IsWhiteSpace(character)).ToArray());
	}

	private static LicenseState CreateState(string keyHash, DateTimeOffset currentUtc)
	{
		return new LicenseState
		{
			KeyHash = keyHash,
			ActivatedUtc = currentUtc,
			LastOpenedUtc = currentUtc
		};
	}

	private static string GetStableMac()
	{
		NetworkInterface[] allNetworkInterfaces = NetworkInterface.GetAllNetworkInterfaces();
		List<string> list = (from networkInterface in allNetworkInterfaces.Where(delegate(NetworkInterface networkInterface)
			{
				NetworkInterfaceType networkInterfaceType = networkInterface.NetworkInterfaceType;
				return (networkInterfaceType == NetworkInterfaceType.Ethernet || networkInterfaceType == NetworkInterfaceType.Wireless80211) ? true : false;
			})
			where !IsVirtual(networkInterface)
			select networkInterface.GetPhysicalAddress().GetAddressBytes()).Where(IsRealMac).Select(Convert.ToHexString).OrderBy<string, string>((string value) => value, StringComparer.Ordinal)
			.ToList();
		if (list.Count > 0)
		{
			return list[0];
		}
		return allNetworkInterfaces.Select((NetworkInterface networkInterface) => networkInterface.GetPhysicalAddress().GetAddressBytes()).Where(IsRealMac).Select(Convert.ToHexString)
			.OrderBy<string, string>((string value) => value, StringComparer.Ordinal)
			.FirstOrDefault() ?? ("HOST:" + Environment.MachineName.ToUpperInvariant());
	}

	private static bool IsVirtual(NetworkInterface networkInterface)
	{
		string text = (networkInterface.Description + " " + networkInterface.Name).ToLowerInvariant();
		return VirtualHints.Any(text.Contains);
	}

	private static bool IsRealMac(byte[] mac)
	{
		if (mac.Length == 6)
		{
			return mac.Any((byte value) => value != 0);
		}
		return false;
	}
}
