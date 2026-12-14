using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AutoMake.Core.Logic;

public static class ApiResponseParser
{
	public static bool TryParse(string source, string mode, string jsonPaths, string fieldNames, string regexPattern, int regexGroup, out string result, out string error)
	{
		result = "";
		error = "";
		switch (mode)
		{
		case "AutoExtract":
			result = HttpRequestExecutor.ExtractApiResult(source);
			return true;
		case "RawResponse":
			result = source;
			return true;
		case "JsonPaths":
			return TryJsonPaths(source, jsonPaths, out result, out error);
		case "FieldNames":
			return TryFieldNames(source, fieldNames, out result, out error);
		case "Regex":
			return TryRegex(source, regexPattern, regexGroup, out result, out error);
		default:
			error = "Unsupported parse mode: '" + mode + "'";
			return false;
		}
	}

	private static bool TryJsonPaths(string source, string jsonPaths, out string result, out string error)
	{
		result = "";
		error = "";
		string[] array = jsonPaths.Split(new char[2] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		if (array.Length == 0)
		{
			error = "At least one JSON Path is required";
			return false;
		}
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(source);
			List<string> list = new List<string>();
			string[] array2 = array;
			foreach (string text in array2)
			{
				if (!HttpRequestExecutor.TrySelectJsonPath(jsonDocument.RootElement, text, out JsonElement selected, out string error2))
				{
					list.Add(text + ": " + error2);
					continue;
				}
				result = ((selected.ValueKind == JsonValueKind.String) ? (selected.GetString() ?? "") : selected.GetRawText());
				return true;
			}
			error = "No JSON Path matched. " + string.Join(" | ", list);
			return false;
		}
		catch (JsonException ex)
		{
			error = "Input is not valid JSON: " + ex.Message;
			return false;
		}
	}

	private static bool TryFieldNames(string source, string fieldNames, out string result, out string error)
	{
		result = "";
		error = "";
		string[] array = fieldNames.Split(new char[4] { ',', ';', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		if (array.Length == 0)
		{
			error = "At least one field name is required";
			return false;
		}
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(source);
			string[] array2 = array;
			foreach (string fieldName in array2)
			{
				if (TryFindField(jsonDocument.RootElement, fieldName, out var value))
				{
					result = ((value.ValueKind == JsonValueKind.String) ? (value.GetString() ?? "") : value.GetRawText());
					return true;
				}
			}
			error = "None of these fields were found: " + string.Join(", ", array);
			return false;
		}
		catch (JsonException ex)
		{
			error = "Input is not valid JSON: " + ex.Message;
			return false;
		}
	}

	private static bool TryFindField(JsonElement element, string fieldName, out JsonElement value)
	{
		if (element.ValueKind == JsonValueKind.Object)
		{
			foreach (JsonProperty item in element.EnumerateObject())
			{
				if (item.Name.Equals(fieldName, StringComparison.OrdinalIgnoreCase))
				{
					value = item.Value;
					return true;
				}
			}
			foreach (JsonProperty item2 in element.EnumerateObject())
			{
				if (TryFindField(item2.Value, fieldName, out value))
				{
					return true;
				}
			}
		}
		else if (element.ValueKind == JsonValueKind.Array)
		{
			foreach (JsonElement item3 in element.EnumerateArray())
			{
				if (TryFindField(item3, fieldName, out value))
				{
					return true;
				}
			}
		}
		value = default(JsonElement);
		return false;
	}

	private static bool TryRegex(string source, string pattern, int group, out string result, out string error)
	{
		result = "";
		error = "";
		if (string.IsNullOrWhiteSpace(pattern))
		{
			error = "Regex pattern is required";
			return false;
		}
		try
		{
			Match match = Regex.Match(source, pattern, RegexOptions.Singleline, TimeSpan.FromSeconds(2.0));
			if (!match.Success)
			{
				error = "Regex did not match the input";
				return false;
			}
			if (group < 0 || group >= match.Groups.Count)
			{
				error = $"Regex group {group} does not exist";
				return false;
			}
			result = match.Groups[group].Value;
			return true;
		}
		catch (ArgumentException ex)
		{
			error = "Invalid Regex: " + ex.Message;
			return false;
		}
		catch (RegexMatchTimeoutException)
		{
			error = "Regex timed out after 2 seconds";
			return false;
		}
	}
}
