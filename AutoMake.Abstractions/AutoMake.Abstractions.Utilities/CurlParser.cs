using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AutoMake.Abstractions.Utilities;

public static class CurlParser
{
	public static (string Url, string Method, string HeadersJson, string Body) Parse(string curlCommand)
	{
		if (string.IsNullOrWhiteSpace(curlCommand))
		{
			return (Url: "", Method: "POST", HeadersJson: "{}", Body: "");
		}
		string text = "";
		string item = "POST";
		Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		string text2 = "";
		IEnumerable<string> values = from l in curlCommand.Split('\n')
			select l.Trim().TrimEnd('\\', '^', '\r') into l
			where !string.IsNullOrEmpty(l)
			select l;
		List<string> list = TokenizeCommandLine(string.Join(" ", values));
		for (int num = 0; num < list.Count; num++)
		{
			string text3 = list[num];
			if (text3.Equals("-X", StringComparison.OrdinalIgnoreCase) || text3.Equals("--request", StringComparison.OrdinalIgnoreCase))
			{
				if (num + 1 < list.Count)
				{
					item = list[++num].ToUpperInvariant();
				}
			}
			else if (text3.Equals("-H", StringComparison.OrdinalIgnoreCase) || text3.Equals("--header", StringComparison.OrdinalIgnoreCase))
			{
				if (num + 1 < list.Count)
				{
					string text4 = list[++num];
					int num2 = text4.IndexOf(':');
					if (num2 > 0)
					{
						string key = text4.Substring(0, num2).Trim();
						string value = text4.Substring(num2 + 1).Trim();
						dictionary[key] = value;
					}
				}
			}
			else if (text3.Equals("-d", StringComparison.OrdinalIgnoreCase) || text3.Equals("--data", StringComparison.OrdinalIgnoreCase) || text3.Equals("--data-raw", StringComparison.OrdinalIgnoreCase) || text3.Equals("--data-binary", StringComparison.OrdinalIgnoreCase))
			{
				if (num + 1 < list.Count)
				{
					text2 = list[++num];
					item = "POST";
				}
			}
			else if (text3.Equals("--url", StringComparison.OrdinalIgnoreCase))
			{
				if (num + 1 < list.Count)
				{
					text = list[++num];
				}
			}
			else if (text3.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || text3.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
			{
				text = text3;
			}
		}
		if (string.IsNullOrEmpty(text))
		{
			foreach (string item3 in list)
			{
				if (Uri.TryCreate(item3, UriKind.Absolute, out Uri result) && (result.Scheme == Uri.UriSchemeHttp || result.Scheme == Uri.UriSchemeHttps))
				{
					text = item3;
					break;
				}
			}
		}
		string item2 = JsonSerializer.Serialize(dictionary, new JsonSerializerOptions
		{
			WriteIndented = true
		});
		if (!string.IsNullOrEmpty(text2) && text2.Trim().StartsWith("{") && text2.Trim().EndsWith("}"))
		{
			try
			{
				text2 = Regex.Replace(text2, "(\"content\"\\s*:\\s*\")[^\"]+(\")", "$1{{question}}$2");
				text2 = Regex.Replace(text2, "(\"prompt\"\\s*:\\s*\")[^\"]+(\")", "$1{{question}}$2");
				text2 = Regex.Replace(text2, "(\"query\"\\s*:\\s*\")[^\"]+(\")", "$1{{question}}$2");
			}
			catch
			{
			}
		}
		return (Url: text, Method: item, HeadersJson: item2, Body: text2);
	}

	private static List<string> TokenizeCommandLine(string commandLine)
	{
		List<string> list = new List<string>();
		if (string.IsNullOrWhiteSpace(commandLine))
		{
			return list;
		}
		StringBuilder stringBuilder = new StringBuilder();
		bool flag = false;
		bool flag2 = false;
		bool flag3 = false;
		foreach (char c in commandLine)
		{
			if (flag3)
			{
				stringBuilder.Append(c);
				flag3 = false;
				continue;
			}
			switch (c)
			{
			case '\\':
				flag3 = true;
				continue;
			case '"':
				if (!flag2)
				{
					flag = !flag;
					continue;
				}
				break;
			}
			if (c == '\'' && !flag)
			{
				flag2 = !flag;
			}
			else if (char.IsWhiteSpace(c) && !flag && !flag2)
			{
				if (stringBuilder.Length > 0)
				{
					list.Add(stringBuilder.ToString());
					stringBuilder.Clear();
				}
			}
			else
			{
				stringBuilder.Append(c);
			}
		}
		if (stringBuilder.Length > 0)
		{
			list.Add(stringBuilder.ToString());
		}
		return list;
	}
}
