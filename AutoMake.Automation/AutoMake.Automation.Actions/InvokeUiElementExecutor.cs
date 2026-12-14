using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Automation.Actions;

public sealed class InvokeUiElementExecutor(IDetectionEngine detection, IVariableService variables) : IStepExecutor
{
    public StepType SupportedType => StepType.InvokeUiElement;

    public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var (element, error) = await UiControlActionHelper.FindAsync(detection, variables, step, ct);
        if (error != null || element == null)
        {
            return StepResult.Fail(step.Id, step.Name, error ?? "UI element not found");
        }

        if (!UiControlActionHelper.TryInvokeDefaultAction(element, out var patternName))
        {
            return StepResult.Fail(step.Id, step.Name, "Control does not expose an invokable UI Automation pattern");
        }

        context.LiveLog?.Invoke($"[FlaUI] Invoked '{element.Name}' with {patternName}.");
        return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
    }
}
