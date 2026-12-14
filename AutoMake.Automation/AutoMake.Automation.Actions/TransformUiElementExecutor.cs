using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Automation.Actions;

public sealed class TransformUiElementExecutor(IDetectionEngine detection, IVariableService variables) : IStepExecutor
{
    public StepType SupportedType => StepType.TransformUiElement;

    public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var (element, error) = await UiControlActionHelper.FindAsync(detection, variables, step, ct);
        if (element == null)
        {
            return StepResult.Fail(step.Id, step.Name, error ?? "UI element not found");
        }
        var pattern = element.Patterns.Transform.PatternOrDefault;
        if (pattern == null)
        {
            return StepResult.Fail(step.Id, step.Name, "Target does not expose TransformPattern");
        }
        var operation = UiControlActionHelper.Parameter(step, "operation", "Move");
        if (operation.Equals("Resize", StringComparison.OrdinalIgnoreCase))
        {
            if (!pattern.CanResize)
            {
                return StepResult.Fail(step.Id, step.Name, "Target cannot be resized");
            }
            pattern.Resize(Number(step, "width"), Number(step, "height"));
        }
        else
        {
            if (!pattern.CanMove)
            {
                return StepResult.Fail(step.Id, step.Name, "Target cannot be moved");
            }
            pattern.Move(Number(step, "x"), Number(step, "y"));
        }
        context.LiveLog?.Invoke($"[FlaUI] TransformPattern performed {operation} on '{element.Name}'.");
        return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
    }

    private double Number(WorkflowStep step, string name)
    {
        var raw = variables.Resolve(UiControlActionHelper.Parameter(step, name, "0"));
        return double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0;
    }
}
