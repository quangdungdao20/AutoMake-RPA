using AutoMake.Abstractions.Enums;

namespace AutoMake.App.Services;

public sealed record OfflineAssistantReply(string Message, AssistantWorkflowProposal? Proposal = null, StepType? ContextAction = null);
