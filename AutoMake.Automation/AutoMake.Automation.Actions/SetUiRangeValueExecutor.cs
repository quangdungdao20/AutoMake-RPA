using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Automation.Actions;

public sealed class SetUiRangeValueExecutor(IDetectionEngine detection, IVariableService variables) : IStepExecutor
{
    public StepType SupportedType => StepType.SetUiRangeValue;

    public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var (element, error) = await UiControlActionHelper.FindAsync(detection, variables, step, ct);
        if (element == null)
        {
            return StepResult.Fail(step.Id, step.Name, error ?? "UI element not found");
        }
        var pattern = element.Patterns.RangeValue.PatternOrDefault;
        if (pattern == null || pattern.IsReadOnly)
        {
            return StepResult.Fail(step.Id, step.Name, "Target does not expose a writable RangeValuePattern");
        }
        var raw = variables.Resolve(UiControlActionHelper.Parameter(step, "value", "0"));
        if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
        {
            return StepResult.Fail(step.Id, step.Name, $"Invalid range value: {raw}");
        }
        value = Math.Clamp(value, pattern.Minimum, pattern.Maximum);
        pattern.SetValue(value);
        context.LiveLog?.Invoke($"[FlaUI] RangeValuePattern set '{element.Name}' to {value}.");
        return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
    }
}
