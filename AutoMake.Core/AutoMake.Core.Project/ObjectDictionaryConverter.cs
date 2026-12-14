using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AutoMake.Core.Project;

public class ObjectDictionaryConverter : JsonConverter<Dictionary<string, object?>>
{
	public override Dictionary<string, object?> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
	{
		using JsonDocument jsonDocument = JsonDocument.ParseValue(ref reader);
		return jsonDocument.RootElement.EnumerateObject().ToDictionary((JsonProperty p) => p.Name, (JsonProperty p) => Unwrap(p.Value));
	}

	public override void Write(Utf8JsonWriter writer, Dictionary<string, object?> value, JsonSerializerOptions options)
	{
		writer.WriteStartObject();
		foreach (var (propertyName, value2) in value)
		{
			writer.WritePropertyName(propertyName);
			JsonSerializer.Serialize(writer, value2, options);
		}
		writer.WriteEndObject();
	}

	public static object? Unwrap(JsonElement el)
	{
		long value;
		double value2;
		return el.ValueKind switch
		{
			JsonValueKind.String => el.GetString(), 
			JsonValueKind.True => true, 
			JsonValueKind.False => false, 
			JsonValueKind.Null => null, 
			JsonValueKind.Number => el.TryGetInt64(out value) ? ((object)value) : (el.TryGetDouble(out value2) ? ((object)value2) : el.GetRawText()), 
			JsonValueKind.Array => el.EnumerateArray().Select(Unwrap).ToList(), 
			JsonValueKind.Object => el.EnumerateObject().ToDictionary((JsonProperty p) => p.Name, (JsonProperty p) => Unwrap(p.Value)), 
			_ => el.GetRawText(), 
		};
	}
}
