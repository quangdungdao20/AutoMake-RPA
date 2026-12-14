using System.Collections.Generic;
using AutoMake.Abstractions.Enums;

namespace AutoMake.App.Services;

public sealed record AssistantStepSuggestion(StepType StepType, string Name, string Reason, Dictionary<string, object?> Parameters);
