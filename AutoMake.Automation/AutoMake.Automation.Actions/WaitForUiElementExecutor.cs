using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Automation.Actions;

public sealed class WaitForUiElementExecutor(IDetectionEngine detection, IVariableService variables) : IStepExecutor
{
    public StepType SupportedType => StepType.WaitForUiElement;

    public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var (element, error) = await UiControlActionHelper.FindAsync(detection, variables, step, ct);
        if (element == null)
        {
            return StepResult.Fail(step.Id, step.Name, error ?? "UI element not found");
        }

        var requiredState = UiControlActionHelper.Parameter(step, "requiredState", "Exists");
        while ((requiredState == "Enabled" && !element.IsEnabled) ||
               (requiredState == "Visible" && element.IsOffscreen))
        {
            ct.ThrowIfCancellationRequested();
            await Task.Delay(150, ct);
        }

        context.LiveLog?.Invoke($"[FlaUI] Element '{element.Name}' reached state {requiredState}.");
        return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
    }
}
