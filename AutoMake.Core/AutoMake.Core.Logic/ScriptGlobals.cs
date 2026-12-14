using System;
using System.Collections.Generic;

namespace AutoMake.Core.Logic;

public sealed class ScriptGlobals
{
	public Dictionary<string, object?> Variables { get; set; } = new Dictionary<string, object>();

	public Action<string, object?> SetVar { get; set; } = delegate
	{
	};

	public Func<string, string> GetVar { get; set; } = (string _) => "";

	public string Get(string name)
	{
		return GetVar(name);
	}

	public void Set(string name, object? value)
	{
		SetVar(name, value);
	}
}
