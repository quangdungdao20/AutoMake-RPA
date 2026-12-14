using System;
using System.Collections.Generic;

namespace AutoMake.Automation.Network;

public static class ProtocolCodecs
{
	private static readonly Dictionary<string, IProtocolCodec> Registry = new Dictionary<string, IProtocolCodec>(StringComparer.OrdinalIgnoreCase) { ["Raw"] = new RawProtocolCodec() };

	public static IReadOnlyCollection<string> Names => Registry.Keys;

	public static IProtocolCodec Get(string name)
	{
		if (!Registry.TryGetValue(name ?? "", out IProtocolCodec value))
		{
			return Registry["Raw"];
		}
		return value;
	}
}
