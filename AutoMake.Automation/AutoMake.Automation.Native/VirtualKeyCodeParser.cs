using System;
using System.Collections.Generic;
using System.Windows.Input;
using InputSimulatorStandard.Native;

namespace AutoMake.Automation.Native;

public static class VirtualKeyCodeParser
{
	private static readonly IReadOnlyDictionary<string, Key> KeyAliases = new Dictionary<string, Key>(StringComparer.OrdinalIgnoreCase)
	{
		["Enter"] = Key.Return,
		["Esc"] = Key.Escape,
		["Backspace"] = Key.Back,
		["PageUp"] = Key.Prior,
		["PageDown"] = Key.Next
	};

	public static bool TryParse(string? value, out VirtualKeyCode keyCode)
	{
		keyCode = default;
		if (string.IsNullOrWhiteSpace(value))
		{
			return false;
		}

		if (!KeyAliases.TryGetValue(value.Trim(), out Key key) && !Enum.TryParse(value, ignoreCase: true, out key))
		{
			return false;
		}

		int virtualKey = KeyInterop.VirtualKeyFromKey(key);
		if (virtualKey == 0)
		{
			return false;
		}

		keyCode = (VirtualKeyCode)virtualKey;
		return true;
	}
}
