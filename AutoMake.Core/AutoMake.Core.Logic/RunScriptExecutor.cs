using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Scripting;
using Microsoft.CodeAnalysis.Scripting;
using AutoMake.Abstractions.Enums;
using AutoMake.Abstractions.Interfaces;
using AutoMake.Abstractions.Models;

namespace AutoMake.Core.Logic;

public class RunScriptExecutor(IVariableService variables) : IStepExecutor
{
	private static readonly ConcurrentDictionary<string, Script<object?>> _cache = new ConcurrentDictionary<string, Script<object>>();

	private static readonly ScriptOptions _options = ScriptOptions.Default.WithImports("System", "System.Linq", "System.Text", "System.Collections.Generic", "System.IO", "System.Text.RegularExpressions", "System.Math").WithReferences(typeof(object).Assembly, typeof(Enumerable).Assembly);

	public StepType SupportedType => StepType.RunScript;

	public async Task<StepResult> ExecuteAsync(WorkflowStep step, JobContext context, CancellationToken ct = default(CancellationToken))
	{
		Stopwatch sw = Stopwatch.StartNew();
		object value;
		string text = ((!step.Parameters.TryGetValue("script", out value)) ? "" : (value?.ToString() ?? ""));
		object value2;
		string outputVar = ((!step.Parameters.TryGetValue("outputVariable", out value2)) ? "" : (value2?.ToString() ?? ""));
		if (string.IsNullOrWhiteSpace(text))
		{
			return StepResult.Fail(step.Id, step.Name, "Script trống");
		}
		Dictionary<string, object> scriptVars = new Dictionary<string, object>(context.Variables);
		ScriptGlobals globals = new ScriptGlobals
		{
			Variables = scriptVars,
			SetVar = delegate(string name, object? val)
			{
				variables.Set(name, val);
			},
			GetVar = (string name) => variables.Resolve("{{" + name + "}}")
		};
		try
		{
			object returnValue = (await _cache.GetOrAdd(text, (string src) => CSharpScript.Create<object>(src, _options, typeof(ScriptGlobals))).RunAsync(globals, ct)).ReturnValue;
			if (!string.IsNullOrWhiteSpace(outputVar) && returnValue != null)
			{
				variables.Set(outputVar, returnValue);
			}
			StepResult stepResult = StepResult.Ok(step.Id, step.Name, sw.Elapsed);
			stepResult.Outputs["message"] = ((returnValue != null) ? (returnValue.ToString() ?? "") : "(no return value)");
			return stepResult;
		}
		catch (CompilationErrorException ex)
		{
			return StepResult.Fail(step.Id, step.Name, "Script compile error: " + string.Join("; ", ex.Diagnostics.Select((Diagnostic d) => d.GetMessage())));
		}
		catch (Exception ex2)
		{
			return StepResult.Fail(step.Id, step.Name, "Script runtime error: " + ex2.Message);
		}
	}
}
