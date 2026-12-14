using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using AutoMake.Abstractions.Models;

namespace AutoMake.Core.Project;

public static class WorkflowSerializer
{
	private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
	{
		WriteIndented = true,
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
		DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
		Converters = 
		{
			(JsonConverter)new JsonStringEnumConverter(),
			(JsonConverter)new ObjectDictionaryConverter()
		}
	};

	public static string Serialize(WorkflowDefinition workflow)
	{
		workflow.ModifiedAt = DateTime.UtcNow;
		return JsonSerializer.Serialize(workflow, Options);
	}

	public static WorkflowDefinition? Deserialize(string json)
	{
		return JsonSerializer.Deserialize<WorkflowDefinition>(json, Options);
	}

	public static async Task SaveAsync(WorkflowDefinition workflow, string path)
	{
		string contents = Serialize(workflow);
		await File.WriteAllTextAsync(path, contents);
	}

	public static async Task<WorkflowDefinition?> LoadAsync(string path)
	{
		if (!File.Exists(path))
		{
			return null;
		}
		return Deserialize(await File.ReadAllTextAsync(path));
	}
}
