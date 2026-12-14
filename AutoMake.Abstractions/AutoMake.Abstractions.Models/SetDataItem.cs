using System.Collections.Generic;
using System.Text.Json;

namespace AutoMake.Abstractions.Models;

public class SetDataItem
{
	public string VariableName { get; set; } = "{{GetData_Data1}}";

	public string DataType { get; set; } = "Auto";

	public string ActionAfter { get; set; } = "None";

	public string ImageResizeMode { get; set; } = "Original";

	public int ImageScalePercent { get; set; } = 100;

	public int ImageWidth { get; set; }

	public int ImageHeight { get; set; }

	public bool ImageKeepAspectRatio { get; set; } = true;

	public static List<SetDataItem> DeserializeList(string? json)
	{
		if (string.IsNullOrWhiteSpace(json))
		{
			return new List<SetDataItem>();
		}
		try
		{
			return JsonSerializer.Deserialize<List<SetDataItem>>(json, new JsonSerializerOptions
			{
				PropertyNameCaseInsensitive = true
			}) ?? new List<SetDataItem>();
		}
		catch
		{
			return new List<SetDataItem>();
		}
	}

	public static string SerializeList(List<SetDataItem> list)
	{
		return JsonSerializer.Serialize(list, new JsonSerializerOptions
		{
			WriteIndented = true
		});
	}
}
