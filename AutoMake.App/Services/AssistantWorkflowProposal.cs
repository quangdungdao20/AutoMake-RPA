using System.Collections.Generic;

namespace AutoMake.App.Services;

public sealed record AssistantWorkflowProposal(string Name, string Description, IReadOnlyList<AssistantStepSuggestion> Steps);
