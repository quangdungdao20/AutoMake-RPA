using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;
using AutoMake.Core.Engine;

namespace AutoMake.Core.Logic;

public sealed class ForEachBlockExecutor(Lazy<WorkflowEngine> engine, IVariableService variables) : IStepExecutor
{
	public StepType SupportedType => StepType.ForEach;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default)
	{
		var sw = Stopwatch.StartNew();
		string source = Parameter(step, "collection", "");
		string itemVariable = Parameter(step, "itemVariable", "item");
		string indexVariable = Parameter(step, "indexVariable", "index");
		List<object?> items = ResolveItems(source, Parameter(step, "delimiter", "NewLine"));
		variables.Set(Parameter(step, "countVariable", "itemCount"), items.Count);

		for (var index = 0; index < items.Count; index++)
		{
			ct.ThrowIfCancellationRequested();
			variables.Set(itemVariable, items[index]);
			variables.Set(indexVariable, index);
			bool success = await engine.Value.RunStepsAsync(step.LoopSteps, context, ct);
			if (context.WorkflowEndRequested || context.PendingJumpStepNumber.HasValue || !success)
			{
				break;
			}
			if (context.LoopBreakRequested)
			{
				context.LoopBreakRequested = false;
				break;
			}
		}

		return StepResult.Ok(step.Id, step.Name, sw.Elapsed);
	}

	private List<object?> ResolveItems(string source, string delimiter)
	{
		string trimmed = source.Trim();
		if (trimmed.StartsWith("{{") && trimmed.EndsWith("}}"))
		{
			string name = trimmed[2..^2].Trim();
			object? value = variables.Get(name);
			if (value is IEnumerable enumerable and not string)
			{
				return enumerable.Cast<object?>().ToList();
			}
			if (value != null)
			{
				trimmed = value.ToString() ?? string.Empty;
			}
		}
		else
		{
			trimmed = variables.Resolve(source);
		}

		try
		{
			using JsonDocument document = JsonDocument.Parse(trimmed);
			if (document.RootElement.ValueKind == JsonValueKind.Array)
			{
				return document.RootElement.EnumerateArray()
					.Select(item => (object?)item.Clone())
					.ToList();
			}
		}
		catch (JsonException)
		{
		}

		string[] separators = delimiter.Equals("Comma", StringComparison.OrdinalIgnoreCase)
			? new[] { "," }
			: delimiter.Equals("Semicolon", StringComparison.OrdinalIgnoreCase) ? new[] { ";" } : new[] { "\r\n", "\n" };
		return trimmed.Split(separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
			.Cast<object?>().ToList();
	}

	private static string Parameter(WorkflowStep step, string name, string defaultValue)
	{
		return step.Parameters.TryGetValue(name, out var value) ? value?.ToString() ?? defaultValue : defaultValue;
	}
}
