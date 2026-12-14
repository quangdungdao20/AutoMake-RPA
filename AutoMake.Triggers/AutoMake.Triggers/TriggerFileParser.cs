using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using AutoMake.Abstractions.Models;
using AutoMake.Core.Project;

namespace AutoMake.Triggers;

public static class TriggerFileParser
{
	private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
	{
		PropertyNameCaseInsensitive = true,
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
		Converters = 
		{
			(JsonConverter)new JsonStringEnumConverter(),
			(JsonConverter)new ObjectDictionaryConverter()
		}
	};

	private static readonly HashSet<string> KnownFields = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		"triggerId", "workflowId", "workflowName", "priority", "variables", "createdAt", "source", "title", "columns", "rows",
		"rowCount", "spans"
	};

	public static async Task<TriggerDefinition?> ParseAsync(string filePath)
	{
		return (await ParseWithContentAsync(filePath)).Item1;
	}

	public static async Task<(TriggerDefinition? trigger, string rawContent)> ParseWithContentAsync(string filePath)
	{
		await WaitForFileReadyAsync(filePath);
		string text = await File.ReadAllTextAsync(filePath);
		TriggerDefinition triggerDefinition = JsonSerializer.Deserialize<TriggerDefinition>(text, Options) ?? new TriggerDefinition();
		if (triggerDefinition.Variables.Count == 0)
		{
			try
			{
				using JsonDocument jsonDocument = JsonDocument.Parse(text);
				foreach (JsonProperty item2 in jsonDocument.RootElement.EnumerateObject())
				{
					if (!KnownFields.Contains(item2.Name))
					{
						triggerDefinition.Variables[item2.Name] = ObjectDictionaryConverter.Unwrap(item2.Value);
					}
				}
			}
			catch
			{
			}
		}
		try
		{
			using JsonDocument jsonDocument2 = JsonDocument.Parse(text);
			JsonElement rootElement = jsonDocument2.RootElement;
			if (rootElement.TryGetProperty("title", out var value) && value.ValueKind == JsonValueKind.String)
			{
				triggerDefinition.Title = value.GetString();
			}
			if (rootElement.TryGetProperty("columns", out var value2) && value2.ValueKind == JsonValueKind.Array)
			{
				triggerDefinition.Columns = (from e in value2.EnumerateArray()
					where e.ValueKind == JsonValueKind.String
					select e.GetString()).ToList();
			}
			if (rootElement.TryGetProperty("rows", out var value3) && value3.ValueKind == JsonValueKind.Array)
			{
				List<string>? columns = triggerDefinition.Columns;
				if (columns != null && columns.Count > 0)
				{
					List<List<string>> list = new List<List<string>>();
					foreach (JsonElement item3 in value3.EnumerateArray())
					{
						List<string> list2 = new List<string>();
						foreach (string column in triggerDefinition.Columns)
						{
							string item = null;
							if (item3.ValueKind == JsonValueKind.Object && item3.TryGetProperty(column, out var value4) && value4.ValueKind != JsonValueKind.Null)
							{
								item = value4.ToString();
							}
							list2.Add(item);
						}
						list.Add(list2);
					}
					triggerDefinition.Rows = list;
				}
			}
			if (rootElement.TryGetProperty("spans", out var value5) && value5.ValueKind == JsonValueKind.Object)
			{
				Dictionary<string, CellSpan> dictionary = new Dictionary<string, CellSpan>(StringComparer.OrdinalIgnoreCase);
				foreach (JsonProperty item4 in value5.EnumerateObject())
				{
					string key = item4.Name.Trim();
					if (item4.Value.ValueKind == JsonValueKind.Null)
					{
						dictionary[key] = null;
					}
					else if (item4.Value.ValueKind == JsonValueKind.Object)
					{
						CellSpan cellSpan = new CellSpan();
						if (item4.Value.TryGetProperty("colspan", out var value6) && value6.ValueKind == JsonValueKind.Number)
						{
							cellSpan.Colspan = Math.Max(1, value6.GetInt32());
						}
						if (item4.Value.TryGetProperty("rowspan", out var value7) && value7.ValueKind == JsonValueKind.Number)
						{
							cellSpan.Rowspan = Math.Max(1, value7.GetInt32());
						}
						dictionary[key] = cellSpan;
					}
				}
				triggerDefinition.Spans = dictionary;
			}
		}
		catch
		{
		}
		return (trigger: triggerDefinition, rawContent: text);
	}

	private static async Task WaitForFileReadyAsync(string path, int maxAttempts = 10, int delayMs = 100)
	{
		for (int i = 0; i < maxAttempts; i++)
		{
			try
			{
				using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
				{
					break;
				}
			}
			catch (IOException)
			{
				await Task.Delay(delayMs);
			}
		}
	}
}
