using System.Collections.Generic;
using AutoMake.Abstractions.Enums;

namespace AutoMake.App.Views;

public class RecordedStepData
{
	public StepType Type { get; set; }

	public Dictionary<string, object?> Parameters { get; set; } = new Dictionary<string, object>();
}
