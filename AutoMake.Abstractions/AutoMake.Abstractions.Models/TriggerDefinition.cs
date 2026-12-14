using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace AutoMake.Abstractions.Models;

public class TriggerDefinition
{
	public string TriggerId { get; set; } = Guid.NewGuid().ToString();

	public string WorkflowId { get; set; } = string.Empty;

	public string WorkflowName { get; set; } = string.Empty;

	public int Priority { get; set; }

	public Dictionary<string, object?> Variables { get; set; } = new Dictionary<string, object>();

	public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

	public string Source { get; set; } = "file";

	public string? Title { get; set; }

	public List<string>? Columns { get; set; }

	[JsonIgnore]
	public List<List<string?>>? Rows { get; set; }

	[JsonIgnore]
	public Dictionary<string, CellSpan?>? Spans { get; set; }
}
